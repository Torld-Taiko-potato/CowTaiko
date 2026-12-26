#include "cowtaiko_save_guard.h"

#include <cstdint>
#include <fstream>

#include <rapidjson/document.h>
#include <rapidjson/prettywriter.h>
#include <rapidjson/stringbuffer.h>
#include <rapidjson/writer.h>

#include "math/sha256.h"

namespace cowtaiko::save_guard {

    namespace {

        constexpr const char* kChecksumMember = "_checksum";

        // Embedded HMAC key, XOR-obfuscated so it does not sit in the binary
        // as plain text. Obfuscation only, NOT DRM (same stance as cowpack).
        std::string hmac_key() {
            static constexpr uint8_t obfuscated[] = {
                0xE6, 0xC9, 0xD0, 0xFC, 0xC8, 0xC3, 0xC0, 0xC3, 0xFE, 0xCF, 0xD9, 0xD5, 0xF6, 0xC7, 0xD2, 0xC6,
                0xD1, 0x8C, 0x8D, 0xD5, 0xD6, 0xD5, 0x96, 0xD1, 0xD2, 0xD1, 0x92, 0xB4, 0xA0, 0xAF, 0xB3, 0xA1,
                0xB7, 0xEB, 0xA2, 0xBE, 0xA0, 0xAE, 0xAE, 0xA2, 0xB9, 0xE3, 0xB9, 0xE1, 0xEB, 0xE8, 0xB2, 0xBA,
                0xBA, 0xA2, 0xBF, 0xBD, 0xAB, 0xF7, 0xAF, 0xB5, 0xB0, 0xBB, 0xB3, 0x89, 0x8F, 0x87,
            };
            std::string result;
            result.reserve(sizeof(obfuscated));
            for (size_t i = 0; i < sizeof(obfuscated); i++) {
                result.push_back(static_cast<char>(obfuscated[i] ^ static_cast<uint8_t>(0xA5 + i)));
            }
            return result;
        }

        // Canonical form the HMAC covers: compact serialisation of the
        // document with any "_checksum" member removed. RapidJSON keeps
        // member order, so sign/verify agree as long as both go through
        // here; pretty-printing of the file itself is irrelevant.
        std::string canonical_json(rapidjson::Document& doc) {
            doc.RemoveMember(kChecksumMember);
            rapidjson::StringBuffer buffer;
            rapidjson::Writer<rapidjson::StringBuffer> writer(buffer);
            doc.Accept(writer);
            return buffer.GetString();
        }

        std::string checksum_for(const std::string& kind, rapidjson::Document& doc) {
            const std::string message = "cowtaiko-save-v1:" + kind + "\n" + canonical_json(doc);
            return crypto::to_hex(crypto::hmac_sha256(hmac_key(), message));
        }

        bool constant_time_equal(const std::string& a, const std::string& b) {
            if (a.size() != b.size()) {
                return false;
            }
            uint8_t diff = 0;
            for (size_t i = 0; i < a.size(); i++) {
                diff |= static_cast<uint8_t>(a[i]) ^ static_cast<uint8_t>(b[i]);
            }
            return diff == 0;
        }

        std::vector<TamperRecord> g_records;

    } // namespace

    VerifyResult verify(const std::string& kind, const std::string& json_text) {
        rapidjson::Document doc;
        if (doc.Parse(json_text.c_str()).HasParseError() || !doc.IsObject()) {
            return VerifyResult::Invalid;
        }
#ifndef NDEBUG
        // Debug builds: tamper detection is off so saves can be hand-edited
        // while developing. A mismatched (or missing) checksum is accepted;
        // saving still re-signs, so the file verifies again in Release.
        (void)kind;
        return VerifyResult::Ok;
#endif
        const auto it = doc.FindMember(kChecksumMember);
        if (it == doc.MemberEnd()) {
            return VerifyResult::Legacy;
        }
        if (!it->value.IsString()) {
            return VerifyResult::Tampered;
        }
        const std::string stored = it->value.GetString();
        return constant_time_equal(stored, checksum_for(kind, doc)) ? VerifyResult::Ok
                                                                     : VerifyResult::Tampered;
    }

    std::string sign(const std::string& kind, const std::string& json_text) {
        rapidjson::Document doc;
        if (doc.Parse(json_text.c_str()).HasParseError() || !doc.IsObject()) {
            return {};
        }
        const std::string checksum = checksum_for(kind, doc); // also strips any old member
        auto& alloc = doc.GetAllocator();
        doc.AddMember(rapidjson::Value(kChecksumMember, alloc),
                      rapidjson::Value(checksum.c_str(), alloc), alloc);
        rapidjson::StringBuffer buffer;
        rapidjson::PrettyWriter<rapidjson::StringBuffer> writer(buffer);
        doc.Accept(writer);
        return buffer.GetString();
    }

    const TamperRecord& record_tamper(const std::string& kind, const fs::path& path,
                                      const std::string& raw_json) {
        TamperRecord record;
        record.kind = kind;
        record.original_path = path;
        record.raw_json = raw_json;

        // First free quarantine name: "<path>.tampered", then "-2", "-3", ...
        // An earlier quarantine is staging material / evidence; never
        // overwrite it.
        fs::path quarantine = path.string() + ".tampered";
        std::error_code ec;
        for (int n = 2; fs::exists(quarantine, ec); n++) {
            quarantine = path.string() + ".tampered-" + std::to_string(n);
        }
        fs::rename(path, quarantine, ec);
        if (ec) {
            // Rename failed (cross-device, locked, ...): copy the raw bytes
            // aside and remove the original so it is not re-applied.
            std::ofstream out(quarantine, std::ios::binary | std::ios::trunc);
            if (out) {
                out << raw_json;
            }
            if (out) {
                std::error_code remove_ec;
                fs::remove(path, remove_ec);
            } else {
                quarantine.clear();
            }
        }
        record.quarantine_path = quarantine;
        g_records.push_back(std::move(record));
        return g_records.back();
    }

    bool any_tamper_detected() {
        return !g_records.empty();
    }

    const std::vector<TamperRecord>& tamper_records() {
        return g_records;
    }

    const TamperRecord* tamper_record_for(const std::string& kind) {
        for (auto it = g_records.rbegin(); it != g_records.rend(); ++it) {
            if (it->kind == kind) {
                return &*it;
            }
        }
        return nullptr;
    }

} // namespace cowtaiko::save_guard
