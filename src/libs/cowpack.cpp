#include "cowpack.h"

#include <algorithm>
#include <array>
#include <cctype>
#include <chrono>
#include <cstdio>
#include <cstring>
#include <ctime>
#include <fstream>
#include <map>
#include <mutex>
#include <random>
#include <utility>

#include "math/sha256.h"
#include "miniz.h" // IWYU pragma: keep

namespace cowpack {

    namespace {

        LogFn g_log_fn;

        void log_line(const std::string& line) {
            if (g_log_fn) {
                g_log_fn(line);
            } else {
                std::fprintf(stderr, "%s\n", line.c_str());
            }
        }

        std::string to_lower(std::string text) {
            std::ranges::transform(text, text.begin(),
                                   [](unsigned char c) { return static_cast<char>(std::tolower(c)); });
            return text;
        }

        bool has_extension(const std::string& name, const char* extension) {
            const std::string lower = to_lower(name);
            const size_t ext_len = std::strlen(extension);
            return lower.size() > ext_len && lower.compare(lower.size() - ext_len, ext_len, extension) == 0;
        }

        // ------------------------------------------------------------------
        // Format v1 constants. See docs/cowpack.md.
        // ------------------------------------------------------------------
        constexpr char kMagic[8] = {'C', 'O', 'W', 'P', '0', '0', '0', '1'};
        constexpr size_t kSaltSize = 16;
        constexpr size_t kIvSize = 16;
        constexpr size_t kMacSize = 32;
        constexpr size_t kHeaderSize = 8 + kSaltSize + kIvSize + kMacSize;
        constexpr int kPbkdf2Iterations = 100000;
        constexpr const char* kManifestName = "cowpack-manifest.json";

        // The embedded passphrase, XOR-obfuscated so it does not sit in the
        // binary as plain text. This is obfuscation only, NOT DRM: anyone who
        // analyses the exe can recover it and decrypt every pack.
        std::string passphrase() {
            static constexpr uint8_t obfuscated[] = {
                0x19, 0x34, 0x2B, 0x09, 0x3F, 0x36, 0x0B, 0x0E, 0x4F, 0x0C, 0x02, 0x03, 0x0F, 0x04, 0x01, 0x08,
                0x06, 0x46, 0x1C, 0x0C, 0x0D, 0x04, 0x5D, 0x07, 0x43, 0x49, 0x4E, 0x11, 0x19, 0x19, 0x13, 0x18,
                0x0E, 0x08, 0x09, 0x50, 0x4C, 0x4F, 0xB2, 0xB7,
            };
            std::string result;
            result.reserve(sizeof(obfuscated));
            for (size_t i = 0; i < sizeof(obfuscated); i++) {
                result.push_back(static_cast<char>(obfuscated[i] ^ static_cast<uint8_t>(0x5A + i)));
            }
            return result;
        }

        // ------------------------------------------------------------------
        // HMAC-SHA256 / PBKDF2 on top of the in-tree SHA-256.
        // ------------------------------------------------------------------
        std::array<uint8_t, 32> hmac_sha256(const uint8_t* key, size_t key_len, const uint8_t* data, size_t data_len,
                                            const uint8_t* data2 = nullptr, size_t data2_len = 0) {
            std::array<uint8_t, 64> key_block{};
            if (key_len > key_block.size()) {
                const auto hashed = crypto::Sha256::hash(key, key_len);
                std::memcpy(key_block.data(), hashed.data(), hashed.size());
            } else {
                std::memcpy(key_block.data(), key, key_len);
            }
            std::array<uint8_t, 64> inner_pad;
            std::array<uint8_t, 64> outer_pad;
            for (size_t i = 0; i < key_block.size(); i++) {
                inner_pad[i] = static_cast<uint8_t>(key_block[i] ^ 0x36);
                outer_pad[i] = static_cast<uint8_t>(key_block[i] ^ 0x5C);
            }
            crypto::Sha256 inner;
            inner.update(inner_pad.data(), inner_pad.size());
            inner.update(data, data_len);
            if (data2 != nullptr) {
                inner.update(data2, data2_len);
            }
            const auto inner_digest = inner.finalize();
            crypto::Sha256 outer;
            outer.update(outer_pad.data(), outer_pad.size());
            outer.update(inner_digest.data(), inner_digest.size());
            return outer.finalize();
        }

        // Derives 64 bytes: AES-256 key (first 32) + HMAC key (last 32).
        std::array<uint8_t, 64> derive_keys(const uint8_t* salt, size_t salt_len) {
            const std::string pass = passphrase();
            const auto* pass_bytes = reinterpret_cast<const uint8_t*>(pass.data());
            std::array<uint8_t, 64> derived{};
            for (uint32_t block = 1; block <= 2; block++) {
                std::vector<uint8_t> first(salt, salt + salt_len);
                first.push_back(static_cast<uint8_t>(block >> 24));
                first.push_back(static_cast<uint8_t>(block >> 16));
                first.push_back(static_cast<uint8_t>(block >> 8));
                first.push_back(static_cast<uint8_t>(block));
                auto u = hmac_sha256(pass_bytes, pass.size(), first.data(), first.size());
                std::array<uint8_t, 32> t = u;
                for (int i = 1; i < kPbkdf2Iterations; i++) {
                    u = hmac_sha256(pass_bytes, pass.size(), u.data(), u.size());
                    for (size_t j = 0; j < t.size(); j++) {
                        t[j] = static_cast<uint8_t>(t[j] ^ u[j]);
                    }
                }
                std::memcpy(derived.data() + (block - 1) * 32, t.data(), t.size());
            }
            return derived;
        }

        // ------------------------------------------------------------------
        // AES-256 (encrypt + decrypt), S-boxes generated from the GF(2^8)
        // definition so there are no long tables to mistype.
        // ------------------------------------------------------------------
        uint8_t gf_mul(uint8_t a, uint8_t b) {
            uint8_t result = 0;
            while (b != 0) {
                if ((b & 1) != 0) {
                    result = static_cast<uint8_t>(result ^ a);
                }
                a = static_cast<uint8_t>((a << 1) ^ ((a & 0x80) != 0 ? 0x1B : 0x00));
                b = static_cast<uint8_t>(b >> 1);
            }
            return result;
        }

        struct AesTables {
            std::array<uint8_t, 256> sbox{};
            std::array<uint8_t, 256> inv_sbox{};

            AesTables() {
                for (int i = 0; i < 256; i++) {
                    uint8_t inverse = 0;
                    if (i != 0) {
                        // a^254 is the multiplicative inverse of a.
                        uint8_t power = 1;
                        uint8_t base = static_cast<uint8_t>(i);
                        int exponent = 254;
                        while (exponent != 0) {
                            if ((exponent & 1) != 0) {
                                power = gf_mul(power, base);
                            }
                            base = gf_mul(base, base);
                            exponent >>= 1;
                        }
                        inverse = power;
                    }
                    uint8_t s = inverse;
                    for (int shift = 1; shift <= 4; shift++) {
                        const auto rotated = static_cast<uint8_t>((inverse << shift) | (inverse >> (8 - shift)));
                        s = static_cast<uint8_t>(s ^ rotated);
                    }
                    s = static_cast<uint8_t>(s ^ 0x63);
                    sbox[static_cast<size_t>(i)] = s;
                    inv_sbox[s] = static_cast<uint8_t>(i);
                }
            }
        };

        const AesTables& aes_tables() {
            static const AesTables tables;
            return tables;
        }

        class Aes256 {
        public:
            explicit Aes256(const uint8_t* key) {
                const auto& sbox = aes_tables().sbox;
                std::memcpy(round_keys_.data(), key, 32);
                static constexpr uint8_t rcon[] = {0x01, 0x02, 0x04, 0x08, 0x10, 0x20, 0x40};
                for (size_t i = 8; i < 60; i++) {
                    uint8_t temp[4];
                    std::memcpy(temp, &round_keys_[(i - 1) * 4], 4);
                    if (i % 8 == 0) {
                        const uint8_t first = temp[0];
                        temp[0] = static_cast<uint8_t>(sbox[temp[1]] ^ rcon[i / 8 - 1]);
                        temp[1] = sbox[temp[2]];
                        temp[2] = sbox[temp[3]];
                        temp[3] = sbox[first];
                    } else if (i % 8 == 4) {
                        for (uint8_t& byte : temp) {
                            byte = sbox[byte];
                        }
                    }
                    for (size_t j = 0; j < 4; j++) {
                        round_keys_[i * 4 + j] = static_cast<uint8_t>(round_keys_[(i - 8) * 4 + j] ^ temp[j]);
                    }
                }
            }

            void encrypt_block(const uint8_t in[16], uint8_t out[16]) const {
                const auto& sbox = aes_tables().sbox;
                std::array<uint8_t, 16> state;
                std::memcpy(state.data(), in, 16);
                add_round_key(state, 0);
                for (int round = 1; round < 14; round++) {
                    for (uint8_t& byte : state) {
                        byte = sbox[byte];
                    }
                    shift_rows(state);
                    mix_columns(state);
                    add_round_key(state, round);
                }
                for (uint8_t& byte : state) {
                    byte = sbox[byte];
                }
                shift_rows(state);
                add_round_key(state, 14);
                std::memcpy(out, state.data(), 16);
            }

            void decrypt_block(const uint8_t in[16], uint8_t out[16]) const {
                const auto& inv_sbox = aes_tables().inv_sbox;
                std::array<uint8_t, 16> state;
                std::memcpy(state.data(), in, 16);
                add_round_key(state, 14);
                for (int round = 13; round >= 1; round--) {
                    inv_shift_rows(state);
                    for (uint8_t& byte : state) {
                        byte = inv_sbox[byte];
                    }
                    add_round_key(state, round);
                    inv_mix_columns(state);
                }
                inv_shift_rows(state);
                for (uint8_t& byte : state) {
                    byte = inv_sbox[byte];
                }
                add_round_key(state, 0);
                std::memcpy(out, state.data(), 16);
            }

        private:
            std::array<uint8_t, 240> round_keys_{};

            void add_round_key(std::array<uint8_t, 16>& state, int round) const {
                for (size_t i = 0; i < 16; i++) {
                    state[i] = static_cast<uint8_t>(state[i] ^ round_keys_[static_cast<size_t>(round) * 16 + i]);
                }
            }

            static void shift_rows(std::array<uint8_t, 16>& s) {
                // State is column-major: s[row + 4 * col].
                const std::array<uint8_t, 16> old = s;
                for (int row = 0; row < 4; row++) {
                    for (int col = 0; col < 4; col++) {
                        s[static_cast<size_t>(row + 4 * col)] =
                            old[static_cast<size_t>(row + 4 * ((col + row) % 4))];
                    }
                }
            }

            static void inv_shift_rows(std::array<uint8_t, 16>& s) {
                const std::array<uint8_t, 16> old = s;
                for (int row = 0; row < 4; row++) {
                    for (int col = 0; col < 4; col++) {
                        s[static_cast<size_t>(row + 4 * col)] =
                            old[static_cast<size_t>(row + 4 * ((col - row + 4) % 4))];
                    }
                }
            }

            static void mix_columns(std::array<uint8_t, 16>& s) {
                for (int col = 0; col < 4; col++) {
                    uint8_t* c = &s[static_cast<size_t>(col) * 4];
                    const uint8_t a0 = c[0], a1 = c[1], a2 = c[2], a3 = c[3];
                    c[0] = static_cast<uint8_t>(gf_mul(a0, 2) ^ gf_mul(a1, 3) ^ a2 ^ a3);
                    c[1] = static_cast<uint8_t>(a0 ^ gf_mul(a1, 2) ^ gf_mul(a2, 3) ^ a3);
                    c[2] = static_cast<uint8_t>(a0 ^ a1 ^ gf_mul(a2, 2) ^ gf_mul(a3, 3));
                    c[3] = static_cast<uint8_t>(gf_mul(a0, 3) ^ a1 ^ a2 ^ gf_mul(a3, 2));
                }
            }

            static void inv_mix_columns(std::array<uint8_t, 16>& s) {
                for (int col = 0; col < 4; col++) {
                    uint8_t* c = &s[static_cast<size_t>(col) * 4];
                    const uint8_t a0 = c[0], a1 = c[1], a2 = c[2], a3 = c[3];
                    c[0] = static_cast<uint8_t>(gf_mul(a0, 14) ^ gf_mul(a1, 11) ^ gf_mul(a2, 13) ^ gf_mul(a3, 9));
                    c[1] = static_cast<uint8_t>(gf_mul(a0, 9) ^ gf_mul(a1, 14) ^ gf_mul(a2, 11) ^ gf_mul(a3, 13));
                    c[2] = static_cast<uint8_t>(gf_mul(a0, 13) ^ gf_mul(a1, 9) ^ gf_mul(a2, 14) ^ gf_mul(a3, 11));
                    c[3] = static_cast<uint8_t>(gf_mul(a0, 11) ^ gf_mul(a1, 13) ^ gf_mul(a2, 9) ^ gf_mul(a3, 14));
                }
            }
        };

        std::vector<uint8_t> aes_cbc_encrypt(const uint8_t* key, const uint8_t* iv, const std::vector<uint8_t>& plain) {
            const Aes256 aes(key);
            const size_t padded = (plain.size() / 16 + 1) * 16;
            const uint8_t pad = static_cast<uint8_t>(padded - plain.size());
            std::vector<uint8_t> out(padded);
            std::array<uint8_t, 16> previous;
            std::memcpy(previous.data(), iv, 16);
            for (size_t offset = 0; offset < padded; offset += 16) {
                std::array<uint8_t, 16> block;
                for (size_t i = 0; i < 16; i++) {
                    const size_t pos = offset + i;
                    const uint8_t byte = pos < plain.size() ? plain[pos] : pad;
                    block[i] = static_cast<uint8_t>(byte ^ previous[i]);
                }
                aes.encrypt_block(block.data(), &out[offset]);
                std::memcpy(previous.data(), &out[offset], 16);
            }
            return out;
        }

        bool aes_cbc_decrypt(const uint8_t* key, const uint8_t* iv, const uint8_t* cipher, size_t cipher_len,
                             std::vector<uint8_t>& plain) {
            if (cipher_len == 0 || cipher_len % 16 != 0) {
                return false;
            }
            const Aes256 aes(key);
            plain.resize(cipher_len);
            std::array<uint8_t, 16> previous;
            std::memcpy(previous.data(), iv, 16);
            for (size_t offset = 0; offset < cipher_len; offset += 16) {
                std::array<uint8_t, 16> block;
                aes.decrypt_block(cipher + offset, block.data());
                for (size_t i = 0; i < 16; i++) {
                    plain[offset + i] = static_cast<uint8_t>(block[i] ^ previous[i]);
                }
                std::memcpy(previous.data(), cipher + offset, 16);
            }
            const uint8_t pad = plain.back();
            if (pad == 0 || pad > 16 || pad > plain.size()) {
                return false;
            }
            for (size_t i = plain.size() - pad; i < plain.size(); i++) {
                if (plain[i] != pad) {
                    return false;
                }
            }
            plain.resize(plain.size() - pad);
            return true;
        }

        // ------------------------------------------------------------------
        // Pack file <-> decrypted ZIP bytes.
        // ------------------------------------------------------------------
        bool read_whole_file(const fs::path& path, std::vector<uint8_t>& out) {
            std::ifstream in(path, std::ios::binary);
            if (!in) {
                return false;
            }
            in.seekg(0, std::ios::end);
            const std::streamoff size = in.tellg();
            if (size < 0) {
                return false;
            }
            in.seekg(0, std::ios::beg);
            out.resize(static_cast<size_t>(size));
            if (size > 0) {
                in.read(reinterpret_cast<char*>(out.data()), size);
                if (in.gcount() != size) {
                    return false;
                }
            }
            return true;
        }

        bool decrypt_pack_bytes(const std::vector<uint8_t>& pack, std::vector<uint8_t>& zip, std::string& error) {
            if (pack.size() < kHeaderSize + 16 || std::memcmp(pack.data(), kMagic, 8) != 0) {
                error = "not a .cowpack v1 file (bad magic or too small)";
                return false;
            }
            const uint8_t* salt = pack.data() + 8;
            const uint8_t* iv = salt + kSaltSize;
            const uint8_t* mac = iv + kIvSize;
            const uint8_t* cipher = mac + kMacSize;
            const size_t cipher_len = pack.size() - kHeaderSize;

            const auto keys = derive_keys(salt, kSaltSize);
            // Encrypt-then-MAC over magic|salt|iv|ciphertext.
            const auto expected = hmac_sha256(keys.data() + 32, 32, pack.data(), 8 + kSaltSize + kIvSize, cipher,
                                              cipher_len);
            uint8_t diff = 0;
            for (size_t i = 0; i < kMacSize; i++) {
                diff = static_cast<uint8_t>(diff | static_cast<uint8_t>(expected[i] ^ mac[i]));
            }
            if (diff != 0) {
                error = "HMAC verification failed (pack is corrupted or was tampered with)";
                return false;
            }
            if (!aes_cbc_decrypt(keys.data(), iv, cipher, cipher_len, zip)) {
                error = "decryption failed (bad padding)";
                return false;
            }
            return true;
        }

        std::vector<uint8_t> encrypt_pack_bytes(const std::vector<uint8_t>& zip) {
            std::random_device random;
            std::array<uint8_t, kSaltSize> salt{};
            std::array<uint8_t, kIvSize> iv{};
            for (uint8_t& byte : salt) {
                byte = static_cast<uint8_t>(random());
            }
            for (uint8_t& byte : iv) {
                byte = static_cast<uint8_t>(random());
            }
            const auto keys = derive_keys(salt.data(), salt.size());
            const std::vector<uint8_t> cipher = aes_cbc_encrypt(keys.data(), iv.data(), zip);

            std::vector<uint8_t> pack;
            pack.reserve(kHeaderSize + cipher.size());
            pack.insert(pack.end(), kMagic, kMagic + 8);
            pack.insert(pack.end(), salt.begin(), salt.end());
            pack.insert(pack.end(), iv.begin(), iv.end());
            const auto mac = hmac_sha256(keys.data() + 32, 32, pack.data(), pack.size(), cipher.data(), cipher.size());
            pack.insert(pack.end(), mac.begin(), mac.end());
            pack.insert(pack.end(), cipher.begin(), cipher.end());
            return pack;
        }

        // ------------------------------------------------------------------
        // ZIP access over the decrypted bytes (miniz, memory only).
        // ------------------------------------------------------------------
        struct ZipReader {
            mz_zip_archive zip{};

            explicit ZipReader(const std::vector<uint8_t>& bytes) {
                ok = mz_zip_reader_init_mem(&zip, bytes.data(), bytes.size(), 0) != MZ_FALSE;
            }
            ~ZipReader() {
                if (ok) {
                    mz_zip_reader_end(&zip);
                }
            }
            ZipReader(const ZipReader&) = delete;
            ZipReader& operator=(const ZipReader&) = delete;

            bool ok = false;
        };

        // Normalizes an entry name to '/'-separated form and rejects names
        // that would escape the pack ("..", absolute paths, drive letters).
        std::optional<std::string> normalize_entry_name(std::string name) {
            std::ranges::replace(name, '\\', '/');
            std::vector<std::string> parts;
            size_t start = 0;
            while (start <= name.size()) {
                const size_t slash = name.find('/', start);
                const std::string part = name.substr(start, slash == std::string::npos ? slash : slash - start);
                if (part == "..") {
                    return std::nullopt;
                }
                if (!part.empty() && part != ".") {
                    if (part.size() == 2 && part[1] == ':' && std::isalpha(static_cast<unsigned char>(part[0])) != 0) {
                        return std::nullopt;
                    }
                    parts.push_back(part);
                }
                if (slash == std::string::npos) {
                    break;
                }
                start = slash + 1;
            }
            if (parts.empty()) {
                return std::nullopt;
            }
            std::string result = parts[0];
            for (size_t i = 1; i < parts.size(); i++) {
                result += "/" + parts[i];
            }
            return result;
        }

        struct PackData {
            std::vector<uint8_t> zip;                 // decrypted ZIP bytes
            std::vector<std::string> entries;         // normalized file entry names, sorted
            std::map<std::string, int> entry_index;   // normalized name -> miniz index
            std::map<std::string, std::string> lower; // lowercased name -> normalized name
        };

        bool load_pack_data(const fs::path& pack, PackData& out, std::string& error) {
            std::vector<uint8_t> pack_bytes;
            if (!read_whole_file(pack, pack_bytes)) {
                error = "cannot read pack file: " + pack.string();
                return false;
            }
            if (!decrypt_pack_bytes(pack_bytes, out.zip, error)) {
                error = pack.string() + ": " + error;
                return false;
            }
            ZipReader reader(out.zip);
            if (!reader.ok) {
                error = pack.string() + ": decrypted contents are not a ZIP archive";
                return false;
            }
            const mz_uint count = mz_zip_reader_get_num_files(&reader.zip);
            for (mz_uint i = 0; i < count; i++) {
                mz_zip_archive_file_stat stat;
                if (mz_zip_reader_file_stat(&reader.zip, i, &stat) == MZ_FALSE || stat.m_is_directory != 0) {
                    continue;
                }
                const auto name = normalize_entry_name(stat.m_filename);
                if (!name) {
                    log_line("CowPack: skipping unsafe entry name in " + pack.string() + ": " + stat.m_filename);
                    continue;
                }
                if (out.entry_index.emplace(*name, static_cast<int>(i)).second) {
                    out.entries.push_back(*name);
                    out.lower.emplace(to_lower(*name), *name);
                }
            }
            std::ranges::sort(out.entries);
            return true;
        }

        // Small cache of decrypted packs: enumeration, preview and gameplay
        // all read the same pack, and PBKDF2 is deliberately not free.
        struct PackCache {
            std::mutex mutex;
            std::map<std::string, std::shared_ptr<const PackData>> packs;
            std::vector<std::string> order; // oldest first
            static constexpr size_t kMaxPacks = 4;
        };

        PackCache& pack_cache() {
            static PackCache cache;
            return cache;
        }

        std::shared_ptr<const PackData> get_pack(const fs::path& pack) {
            std::error_code ec;
            const auto size = fs::file_size(pack, ec);
            const auto written = fs::last_write_time(pack, ec);
            const std::string key = pack.string() + "|" + std::to_string(ec ? 0 : size) + "|" +
                                    std::to_string(ec ? 0 : written.time_since_epoch().count());
            {
                std::scoped_lock lock(pack_cache().mutex);
                if (auto it = pack_cache().packs.find(key); it != pack_cache().packs.end()) {
                    return it->second;
                }
            }
            auto data = std::make_shared<PackData>();
            std::string error;
            if (!load_pack_data(pack, *data, error)) {
                log_line("CowPack: " + error);
                return nullptr;
            }
            std::scoped_lock lock(pack_cache().mutex);
            if (auto it = pack_cache().packs.find(key); it != pack_cache().packs.end()) {
                return it->second;
            }
            pack_cache().packs.emplace(key, data);
            pack_cache().order.push_back(key);
            while (pack_cache().order.size() > PackCache::kMaxPacks) {
                pack_cache().packs.erase(pack_cache().order.front());
                pack_cache().order.erase(pack_cache().order.begin());
            }
            return data;
        }

        std::string json_escape(const std::string& text) {
            std::string out;
            for (const char c : text) {
                switch (c) {
                case '"':
                    out += "\\\"";
                    break;
                case '\\':
                    out += "\\\\";
                    break;
                case '\n':
                    out += "\\n";
                    break;
                case '\r':
                    out += "\\r";
                    break;
                case '\t':
                    out += "\\t";
                    break;
                default:
                    if (static_cast<unsigned char>(c) < 0x20) {
                        char buffer[8];
                        std::snprintf(buffer, sizeof(buffer), "\\u%04x", static_cast<unsigned char>(c));
                        out += buffer;
                    } else {
                        out.push_back(c);
                    }
                }
            }
            return out;
        }

        std::string utc_now_string() {
            const std::time_t now = std::chrono::system_clock::to_time_t(std::chrono::system_clock::now());
            std::tm tm{};
#ifdef _WIN32
            gmtime_s(&tm, &now);
#else
            gmtime_r(&now, &tm);
#endif
            char buffer[32];
            std::strftime(buffer, sizeof(buffer), "%Y-%m-%dT%H:%M:%SZ", &tm);
            return buffer;
        }

        bool skipped_on_create(const std::string& entry) {
            const std::string filename = to_lower(fs::path(entry).filename().string());
            return filename == "player-data.json" || filename == kManifestName || has_extension(filename, ".cowpack");
        }

    } // namespace

    void set_log_fn(LogFn fn) {
        g_log_fn = std::move(fn);
    }

    bool is_pack_file(const fs::path& path) {
        return has_extension(path.filename().string(), ".cowpack") && !is_virtual_path(path);
    }

    bool is_virtual_path(const fs::path& path) {
        return parse_virtual_path(path).has_value();
    }

    std::optional<VirtualPath> parse_virtual_path(const fs::path& path) {
        // '|' cannot appear in a Windows file name, so the first ".cowpack|"
        // unambiguously splits the pack file from the entry inside it.
        const std::string text = path.string();
        const std::string lower = to_lower(text);
        const size_t pos = lower.find(".cowpack|");
        if (pos == std::string::npos) {
            return std::nullopt;
        }
        const size_t entry_start = pos + std::strlen(".cowpack|");
        if (entry_start >= text.size()) {
            return std::nullopt;
        }
        VirtualPath result;
        result.pack = fs::path(text.substr(0, pos + std::strlen(".cowpack")));
        const auto entry = normalize_entry_name(text.substr(entry_start));
        if (!entry) {
            return std::nullopt;
        }
        result.entry = *entry;
        return result;
    }

    fs::path make_virtual_path(const fs::path& pack, const std::string& entry) {
        return fs::path(pack.string() + "|" + entry);
    }

    bool path_exists(const fs::path& path) {
        if (const auto virtual_path = parse_virtual_path(path)) {
            const auto data = get_pack(virtual_path->pack);
            if (!data) {
                return false;
            }
            return data->entry_index.contains(virtual_path->entry) ||
                   data->lower.contains(to_lower(virtual_path->entry));
        }
        std::error_code ec;
        return fs::exists(path, ec);
    }

    std::vector<fs::path> chart_paths_in_pack(const fs::path& pack) {
        std::vector<fs::path> charts;
        const auto data = get_pack(pack);
        if (!data) {
            return charts;
        }
        for (const std::string& entry : data->entries) {
            if (has_extension(entry, ".tja")) {
                charts.push_back(make_virtual_path(pack, entry));
            }
        }
        return charts;
    }

    std::shared_ptr<const std::vector<uint8_t>> read_entry(const fs::path& pack, const std::string& entry) {
        const auto data = get_pack(pack);
        if (!data) {
            return nullptr;
        }
        const auto normalized = normalize_entry_name(entry);
        if (!normalized) {
            return nullptr;
        }
        std::string name = *normalized;
        if (!data->entry_index.contains(name)) {
            const auto it = data->lower.find(to_lower(name));
            if (it == data->lower.end()) {
                return nullptr;
            }
            name = it->second;
        }
        ZipReader reader(data->zip);
        if (!reader.ok) {
            return nullptr;
        }
        size_t size = 0;
        void* bytes = mz_zip_reader_extract_to_heap(&reader.zip, static_cast<mz_uint>(data->entry_index.at(name)),
                                                    &size, 0);
        if (bytes == nullptr) {
            log_line("CowPack: failed to extract " + name + " from " + pack.string());
            return nullptr;
        }
        auto result = std::make_shared<std::vector<uint8_t>>(static_cast<const uint8_t*>(bytes),
                                                             static_cast<const uint8_t*>(bytes) + size);
        mz_free(bytes);
        return result;
    }

    std::shared_ptr<const std::vector<uint8_t>> read_entry(const fs::path& virtual_path) {
        const auto parsed = parse_virtual_path(virtual_path);
        if (!parsed) {
            return nullptr;
        }
        return read_entry(parsed->pack, parsed->entry);
    }

    std::vector<std::string> list_entries(const fs::path& pack, std::string* error) {
        PackData data;
        std::string load_error;
        if (!load_pack_data(pack, data, load_error)) {
            if (error != nullptr) {
                *error = load_error;
            }
            return {};
        }
        return data.entries;
    }

    bool create_pack(const fs::path& input, const fs::path& output, std::string& error) {
        std::map<std::string, std::vector<uint8_t>> files; // entry name -> contents
        std::error_code ec;
        if (fs::is_directory(input, ec)) {
            for (const auto& entry : fs::recursive_directory_iterator(
                     input, fs::directory_options::skip_permission_denied, ec)) {
                if (ec) {
                    error = "cannot scan folder: " + input.string();
                    return false;
                }
                std::error_code type_ec;
                if (!entry.is_regular_file(type_ec)) {
                    continue;
                }
                const fs::path relative = fs::relative(entry.path(), input, type_ec);
                if (type_ec) {
                    continue;
                }
                const auto name = normalize_entry_name(relative.generic_string());
                if (!name || skipped_on_create(*name)) {
                    continue;
                }
                std::vector<uint8_t> contents;
                if (!read_whole_file(entry.path(), contents)) {
                    error = "cannot read file: " + entry.path().string();
                    return false;
                }
                files[*name] = std::move(contents);
            }
        } else if (fs::is_regular_file(input, ec) && has_extension(input.filename().string(), ".zip")) {
            std::vector<uint8_t> zip_bytes;
            if (!read_whole_file(input, zip_bytes)) {
                error = "cannot read zip file: " + input.string();
                return false;
            }
            ZipReader reader(zip_bytes);
            if (!reader.ok) {
                error = "not a ZIP archive: " + input.string();
                return false;
            }
            const mz_uint count = mz_zip_reader_get_num_files(&reader.zip);
            for (mz_uint i = 0; i < count; i++) {
                mz_zip_archive_file_stat stat;
                if (mz_zip_reader_file_stat(&reader.zip, i, &stat) == MZ_FALSE || stat.m_is_directory != 0) {
                    continue;
                }
                const auto name = normalize_entry_name(stat.m_filename);
                if (!name || skipped_on_create(*name)) {
                    continue;
                }
                size_t size = 0;
                void* bytes = mz_zip_reader_extract_to_heap(&reader.zip, i, &size, 0);
                if (bytes == nullptr) {
                    error = std::string("cannot extract from zip: ") + stat.m_filename;
                    return false;
                }
                files[*name] = std::vector<uint8_t>(static_cast<const uint8_t*>(bytes),
                                                    static_cast<const uint8_t*>(bytes) + size);
                mz_free(bytes);
            }
        } else {
            error = "input is neither a folder nor a .zip file: " + input.string();
            return false;
        }

        std::vector<std::string> charts;
        for (const auto& [name, contents] : files) {
            if (has_extension(name, ".tja")) {
                charts.push_back(name);
            }
        }
        if (charts.empty()) {
            error = "no .tja chart found in: " + input.string();
            return false;
        }

        // Manifest: {version, createdUtc, songs:[{id, tja}]} (id = chart folder).
        std::string manifest = "{\"version\":1,\"createdUtc\":\"" + utc_now_string() + "\",\"songs\":[";
        for (size_t i = 0; i < charts.size(); i++) {
            const std::string& chart = charts[i];
            const size_t slash = chart.rfind('/');
            const std::string id = slash == std::string::npos ? chart : chart.substr(0, slash);
            if (i > 0) {
                manifest += ",";
            }
            manifest += "{\"id\":\"" + json_escape(id) + "\",\"tja\":\"" + json_escape(chart) + "\"}";
        }
        manifest += "]}";
        files[kManifestName] = std::vector<uint8_t>(manifest.begin(), manifest.end());

        mz_zip_archive writer{};
        if (mz_zip_writer_init_heap(&writer, 0, 0) == MZ_FALSE) {
            error = "cannot create ZIP archive in memory";
            return false;
        }
        for (const auto& [name, contents] : files) {
            if (mz_zip_writer_add_mem(&writer, name.c_str(), contents.data(), contents.size(),
                                      6) == MZ_FALSE) {
                mz_zip_writer_end(&writer);
                error = "cannot add to ZIP archive: " + name;
                return false;
            }
        }
        void* zip_buffer = nullptr;
        size_t zip_size = 0;
        if (mz_zip_writer_finalize_heap_archive(&writer, &zip_buffer, &zip_size) == MZ_FALSE) {
            mz_zip_writer_end(&writer);
            error = "cannot finalize ZIP archive";
            return false;
        }
        const std::vector<uint8_t> zip(static_cast<const uint8_t*>(zip_buffer),
                                       static_cast<const uint8_t*>(zip_buffer) + zip_size);
        mz_free(zip_buffer);
        mz_zip_writer_end(&writer);

        const std::vector<uint8_t> pack = encrypt_pack_bytes(zip);
        std::ofstream out(output, std::ios::binary | std::ios::trunc);
        if (!out) {
            error = "cannot write pack file: " + output.string();
            return false;
        }
        out.write(reinterpret_cast<const char*>(pack.data()), static_cast<std::streamsize>(pack.size()));
        if (!out) {
            error = "failed while writing pack file: " + output.string();
            return false;
        }
        return true;
    }

    bool describe_pack(const fs::path& pack, std::vector<std::string>& lines, std::string& error) {
        PackData data;
        if (!load_pack_data(pack, data, error)) {
            return false;
        }
        size_t charts = 0;
        for (const std::string& entry : data.entries) {
            if (has_extension(entry, ".tja")) {
                charts++;
            }
        }
        lines.push_back(pack.string());
        lines.push_back("  format: COWP0001 (AES-256-CBC + HMAC-SHA256, ZIP inside)");
        lines.push_back("  entries: " + std::to_string(data.entries.size()) + " files, " + std::to_string(charts) +
                        " chart(s)");
        for (const std::string& entry : data.entries) {
            lines.push_back(std::string(has_extension(entry, ".tja") ? "  [chart] " : "          ") + entry);
        }
        return true;
    }

} // namespace cowpack
