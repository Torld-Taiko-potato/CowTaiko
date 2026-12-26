#pragma once

#include <cstdint>
#include <filesystem>
#include <functional>
#include <memory>
#include <optional>
#include <string>
#include <vector>

namespace fs = std::filesystem;

// CowTaiko encrypted song packs (.cowpack), format v1.
//
// A pack is an AES-256-CBC encrypted ZIP of a chart folder (tja + audio etc.),
// laid out as: magic "COWP0001" | salt(16) | iv(16) | HMAC-SHA256(32) |
// ciphertext. Keys are PBKDF2-HMAC-SHA256 derived from a passphrase embedded
// in the exe (lightly XOR-obfuscated) plus the per-pack salt; the HMAC is
// encrypt-then-MAC over everything before it plus the ciphertext.
//
// KEY MANAGEMENT WARNING: anyone who analyses the binary can extract the
// passphrase and decrypt packs. This is casual-copy prevention / obfuscation,
// NOT DRM. See docs/cowpack.md.
//
// Decryption happens in memory only; plaintext chart/audio bytes are never
// written to disk. Songs inside a pack are addressed by virtual paths of the
// form "<pack path>|<entry inside the pack>", e.g.
// "CowTaikoOfficial/official.cowpack|song name/song.tja". The entry keeps its
// real extension, so existing ".tja" checks keep working on virtual paths.
namespace cowpack {

    using LogFn = std::function<void(const std::string&)>;
    void set_log_fn(LogFn fn);

    // True for a ".cowpack" file itself (not a virtual path into one).
    bool is_pack_file(const fs::path& path);

    // True for a virtual path addressing an entry inside a pack.
    bool is_virtual_path(const fs::path& path);

    struct VirtualPath {
        fs::path pack;     // the .cowpack file on disk
        std::string entry; // entry inside the pack, '/'-separated
    };
    std::optional<VirtualPath> parse_virtual_path(const fs::path& path);
    fs::path make_virtual_path(const fs::path& pack, const std::string& entry);

    // fs::exists, extended to virtual paths (entry present in the pack).
    bool path_exists(const fs::path& path);

    // Virtual paths of every .tja chart in the pack, sorted by entry name.
    // Empty (with a log line) when the pack cannot be read or fails its HMAC.
    std::vector<fs::path> chart_paths_in_pack(const fs::path& pack);

    // Decrypted bytes of one entry (exact name, then case-insensitive match,
    // like the Windows filesystem charts are authored on). Null when missing
    // or when the pack fails verification. Memory only.
    std::shared_ptr<const std::vector<uint8_t>> read_entry(const fs::path& virtual_path);
    std::shared_ptr<const std::vector<uint8_t>> read_entry(const fs::path& pack, const std::string& entry);

    // Entry names inside the pack (files only), sorted. Empty on error.
    std::vector<std::string> list_entries(const fs::path& pack, std::string* error = nullptr);

    // Creates a pack from a chart folder (packed recursively) or a .zip file.
    // Skips .cowpack files, player-data.json and any cowpack-manifest.json
    // (a fresh manifest is generated). Requires at least one .tja.
    bool create_pack(const fs::path& input, const fs::path& output, std::string& error);

    // Human-readable pack summary lines for --cowpack-list.
    bool describe_pack(const fs::path& pack, std::vector<std::string>& lines, std::string& error);

} // namespace cowpack
