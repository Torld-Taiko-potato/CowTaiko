// Standalone checks for the .cowpack encrypted pack format.
// Build (MSYS2 MINGW64, from the repo root):
//   gcc -I .cmake-deps/miniz-src -I .cmake-deps/miniz-build -c
//       .cmake-deps/miniz-src/miniz.c .cmake-deps/miniz-src/miniz_zip.c
//       .cmake-deps/miniz-src/miniz_tdef.c .cmake-deps/miniz-src/miniz_tinfl.c
//   c++ -std=c++23 -I .cmake-deps/miniz-src -I .cmake-deps/miniz-build
//       tools/cowpack_test.cpp src/libs/cowpack.cpp
//       miniz.o miniz_zip.o miniz_tdef.o miniz_tinfl.o -o /tmp/cowpack_test
#include <algorithm>
#include <cstdio>
#include <filesystem>
#include <fstream>
#include <string>
#include <vector>

#include "../src/libs/cowpack.h"
#include "miniz.h"

namespace fs = std::filesystem;

static int failures = 0;

static void check(bool ok, const char* what) {
    std::printf("%s %s\n", ok ? "ok  " : "FAIL", what);
    if (!ok) {
        failures++;
    }
}

static void write_file(const fs::path& path, const std::string& contents) {
    fs::create_directories(path.parent_path());
    std::ofstream out(path, std::ios::binary);
    out << contents;
}

static std::string read_text(const std::shared_ptr<const std::vector<uint8_t>>& bytes) {
    if (!bytes) {
        return {};
    }
    return {bytes->begin(), bytes->end()};
}

int main() {
    const fs::path dir = fs::temp_directory_path() / "cowtaiko-cowpack-test";
    fs::remove_all(dir);
    const fs::path song_dir = dir / "official" / "test song";
    write_file(song_dir / "test.tja",
               "TITLE:CowPack Test\nBPM:120\nWAVE:test.ogg\nCOURSE:Oni\nLEVEL:5\n#START\n1111,\n#END\n");
    write_file(song_dir / "test.ogg", "fake-ogg-bytes-for-pack-test");
    write_file(song_dir / "player-data.json", "{\"should\":\"be skipped\"}");
    write_file(dir / "official" / "second" / "second.tja",
               "TITLE:Second\nBPM:140\nWAVE:second.wav\nCOURSE:Oni\nLEVEL:7\n#START\n2222,\n#END\n");
    write_file(dir / "official" / "second" / "second.wav", "fake-wav-bytes");

    const fs::path pack = dir / "official.cowpack";
    std::string error;
    check(cowpack::create_pack(dir / "official", pack, error), "create pack from folder");
    if (!error.empty()) {
        std::printf("  error: %s\n", error.c_str());
    }
    check(fs::exists(pack) && fs::file_size(pack) > 72, "pack file written");

    // Plaintext must not be visible in the pack bytes.
    {
        std::ifstream in(pack, std::ios::binary);
        const std::string bytes((std::istreambuf_iterator<char>(in)), std::istreambuf_iterator<char>());
        check(bytes.starts_with("COWP0001"), "magic COWP0001");
        check(bytes.find("CowPack Test") == std::string::npos, "chart title not in plaintext");
        check(bytes.find("fake-ogg-bytes") == std::string::npos, "audio bytes not in plaintext");
    }

    const auto charts = cowpack::chart_paths_in_pack(pack);
    check(charts.size() == 2, "two charts enumerated");
    check(!charts.empty() && charts[0].extension() == ".tja", "virtual path keeps .tja extension");
    check(!charts.empty() && cowpack::is_virtual_path(charts[0]), "virtual path recognised");
    check(!cowpack::is_virtual_path(pack) && cowpack::is_pack_file(pack), "pack file recognised");

    const auto parsed = charts.empty() ? std::nullopt : cowpack::parse_virtual_path(charts[0]);
    check(parsed && parsed->pack == pack, "virtual path parses back to the pack");

    const auto tja = cowpack::read_entry(pack, "test song/test.tja");
    check(read_text(tja).find("TITLE:CowPack Test") != std::string::npos, "chart entry decrypts in memory");
    const auto audio = cowpack::read_entry(cowpack::make_virtual_path(pack, "test song/TEST.OGG"));
    check(read_text(audio) == "fake-ogg-bytes-for-pack-test", "audio entry decrypts (case-insensitive)");
    check(cowpack::read_entry(pack, "test song/player-data.json") == nullptr, "player-data.json skipped on create");
    check(cowpack::read_entry(pack, "nope.tja") == nullptr, "missing entry returns null");
    check(cowpack::path_exists(cowpack::make_virtual_path(pack, "second/second.tja")), "path_exists on virtual path");
    check(!cowpack::path_exists(cowpack::make_virtual_path(pack, "second/missing.tja")),
          "path_exists false for missing entry");

    std::vector<std::string> lines;
    check(cowpack::describe_pack(pack, lines, error) && lines.size() > 3, "describe_pack lists entries");
    const auto entries = cowpack::list_entries(pack, &error);
    check(std::ranges::contains(entries, std::string("cowpack-manifest.json")), "manifest generated");

    // Tamper detection: flip one ciphertext byte and one header byte.
    for (const size_t offset : {size_t{20}, fs::file_size(pack) - 1}) {
        const fs::path tampered = dir / ("tampered-" + std::to_string(offset) + ".cowpack");
        fs::copy_file(pack, tampered);
        {
            std::fstream file(tampered, std::ios::binary | std::ios::in | std::ios::out);
            file.seekg(static_cast<std::streamoff>(offset));
            char byte = 0;
            file.get(byte);
            file.seekp(static_cast<std::streamoff>(offset));
            file.put(static_cast<char>(byte ^ 0xFF));
        }
        std::string tamper_error;
        check(cowpack::list_entries(tampered, &tamper_error).empty() &&
                  tamper_error.find("HMAC") != std::string::npos,
              offset == 20 ? "tampered salt rejected by HMAC" : "tampered ciphertext rejected by HMAC");
        check(cowpack::chart_paths_in_pack(tampered).empty(), "tampered pack enumerates no charts");
    }

    // Zip input: build a plain zip with miniz, then pack it.
    {
        const fs::path zip_path = dir / "input.zip";
        mz_zip_archive writer{};
        bool zip_ok = mz_zip_writer_init_file(&writer, zip_path.string().c_str(), 0) != MZ_FALSE;
        const std::string chart = "TITLE:Zipped\nBPM:120\nWAVE:z.ogg\nCOURSE:Oni\nLEVEL:3\n#START\n1111,\n#END\n";
        zip_ok = zip_ok && mz_zip_writer_add_mem(&writer, "zipped/z.tja", chart.data(), chart.size(),
                                                 6) != MZ_FALSE;
        zip_ok = zip_ok && mz_zip_writer_add_mem(&writer, "zipped/z.ogg", "zip-audio", 9,
                                                 6) != MZ_FALSE;
        zip_ok = zip_ok && mz_zip_writer_finalize_archive(&writer) != MZ_FALSE;
        mz_zip_writer_end(&writer);
        check(zip_ok, "plain zip written for input test");

        const fs::path zip_pack = dir / "from-zip.cowpack";
        std::string error2;
        check(cowpack::create_pack(zip_path, zip_pack, error2), "create pack from zip");
        check(cowpack::chart_paths_in_pack(zip_pack).size() == 1, "zip pack enumerates its chart");
        check(read_text(cowpack::read_entry(zip_pack, "zipped/z.ogg")) == "zip-audio", "zip pack audio decrypts");

        // Random salt/iv: packing the same folder twice differs byte-wise.
        const fs::path second_pack = dir / "official-again.cowpack";
        check(cowpack::create_pack(dir / "official", second_pack, error2), "second pack creation");
        std::ifstream a(pack, std::ios::binary), b(second_pack, std::ios::binary);
        const std::string bytes_a((std::istreambuf_iterator<char>(a)), std::istreambuf_iterator<char>());
        const std::string bytes_b((std::istreambuf_iterator<char>(b)), std::istreambuf_iterator<char>());
        check(bytes_a != bytes_b, "random salt/iv: same input packs differ");
        check(cowpack::chart_paths_in_pack(second_pack).size() == 2, "second pack decrypts");
    }

    // A folder without charts is refused.
    {
        write_file(dir / "empty" / "readme.txt", "no charts here");
        std::string empty_error;
        check(!cowpack::create_pack(dir / "empty", dir / "empty.cowpack", empty_error),
              "folder without .tja refused");
    }

    std::printf("%s (%d failures)\n", failures == 0 ? "ALL PASS" : "FAILURES", failures);
    return failures == 0 ? 0 : 1;
}
