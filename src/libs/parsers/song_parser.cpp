#include "song_parser.h"

#include <algorithm>
#include <cctype>
#include <stdexcept>
#include <system_error>

#include "../cowpack.h"
#include "../encoding.h"

namespace {
    std::string lower_extension(const fs::path& path) {
        std::string ext = path.extension().string();
        std::ranges::transform(ext, ext.begin(), [](unsigned char c) { return static_cast<char>(std::tolower(c)); });
        return ext;
    }
} // namespace

namespace {

    // Chart text from a .cowpack entry, decoded the same way read_lines_once
    // decodes a chart file (UTF-8 with/without BOM, Shift-JIS without BOM).
    std::string cowpack_chart_text(const std::vector<uint8_t>& bytes) {
        std::string raw(bytes.begin(), bytes.end());
        if (raw.size() >= 3 && static_cast<unsigned char>(raw[0]) == 0xEF &&
            static_cast<unsigned char>(raw[1]) == 0xBB && static_cast<unsigned char>(raw[2]) == 0xBF) {
            raw.erase(0, 3);
        }
        return utf8_from_utf8_or_sjis(raw);
    }

    // A WAVE/BGMOVIE/PREIMAGE value from inside a pack, as a virtual path
    // beside the chart entry. The parser resolved it against an empty parent,
    // so it is still the raw relative name here.
    fs::path cowpack_sibling(const cowpack::VirtualPath& chart, const fs::path& relative) {
        if (relative.empty()) {
            return {};
        }
        std::string name = relative.generic_string();
        std::ranges::replace(name, '\\', '/');
        const size_t slash = chart.entry.rfind('/');
        const std::string dir = slash == std::string::npos ? "" : chart.entry.substr(0, slash + 1);
        return cowpack::make_virtual_path(chart.pack, dir + name);
    }

} // namespace

SongParser::SongParser(const fs::path& path, int start_delay, PlayerNum player_num)
    : start_delay(start_delay), player_num(player_num) {
    // A .cowpack chart is decrypted in memory only; the plaintext chart and
    // audio are never written to disk (see libs/cowpack.h).
    if (const auto virtual_path = cowpack::parse_virtual_path(path)) {
        const auto bytes = cowpack::read_entry(path);
        if (!bytes) {
            throw std::runtime_error("SongParser: cannot read chart from pack: " + path.string());
        }
        impl = TJAParser::from_text(cowpack_chart_text(*bytes), start_delay, static_cast<int>(player_num));
        sync();
        file_path = path;
        std::visit([&](auto& p) { p.file_path = path; }, impl);
        metadata.wave = cowpack_sibling(*virtual_path, metadata.wave);
        // BGIMAGE/BGMOVIE/PREIMAGE inside packs are not loaded yet.
        if (!metadata.bgmovie.empty() || !metadata.preimage.empty()) {
            spdlog::info("CowPack: BGMOVIE/PREIMAGE inside a pack are not supported yet: {}", path.string());
        }
        metadata.bgmovie.clear();
        metadata.preimage.clear();
        return;
    }
    // A gen 4 song is a folder of chart files rather than a single file.
    std::string ext = lower_extension(path);
#ifdef SUPPORT_FUMEN
    std::error_code dir_ec;
    const bool is_dir = fs::is_directory(path, dir_ec);
    if (dir_ec) {
        throw fs::filesystem_error("SongParser: cannot stat chart path", path, dir_ec);
    }
    if (is_dir) {
        impl = FumenParser(path, start_delay);
    } else if (ext == ".osu") {
        impl = OsuParser(path);
    } else if (ext == ".bin") {
        impl = FumenParser(path, start_delay);
    } else if (ext == ".tja") {
        impl = TJAParser(path, start_delay, static_cast<int>(player_num));
    } else {
        spdlog::warn("SongParser: unrecognized chart extension '{}' for {} -- treating as TJA", ext, path.string());
        impl = TJAParser(path, start_delay, static_cast<int>(player_num));
    }
#else
    if (ext == ".osu") {
        impl = OsuParser(path);
    } else {
        if (ext != ".tja") {
            spdlog::warn("SongParser: unrecognized chart extension '{}' for {} -- treating as TJA", ext, path.string());
        }
        impl = TJAParser(path, start_delay, static_cast<int>(player_num));
    }
#endif
    sync();
}

SongParser SongParser::from_tja_text(std::string_view text, int start_delay) {
    SongParser parser;
    parser.start_delay = start_delay;
    parser.impl = TJAParser::from_text(text, start_delay);
    parser.sync();
    return parser;
}

void SongParser::sync() {
    std::visit(
        [this](auto& p) {
            metadata = p.metadata;
            ex_data = p.ex_data;
            file_path = p.file_path;
        },
        impl);
}

std::string SongParser::get_difficulty_name() {
    return std::visit([](auto& p) { return p.get_difficulty_name(); }, impl);
}

std::tuple<NoteList, std::deque<NoteList>, std::deque<NoteList>, std::deque<NoteList>>
SongParser::notes_to_position(int diff) {
    return std::visit([diff](auto& p) { return p.notes_to_position(diff); }, impl);
}

std::string SongParser::get_song_hash() {
    return std::visit([](auto& p) { return p.get_song_hash(); }, impl);
}

std::string SongParser::get_diff_hash(int difficulty) {
    return std::visit([difficulty](auto& p) { return p.get_diff_hash(difficulty); }, impl);
}
