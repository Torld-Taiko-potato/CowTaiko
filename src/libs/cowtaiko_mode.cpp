#include "cowtaiko_mode.h"

#include <algorithm>
#include <spdlog/spdlog.h>

#include "gfx.h"
#include "gfx/text.h"
#include "gfx/texture.h"

namespace cowtaiko {

    namespace {

        const std::vector<fs::path>& configured_song_paths(const Config& config, CowTaikoMode mode) {
            switch (mode) {
            case CowTaikoMode::Ese:
                return config.paths.ese_path;
            case CowTaikoMode::Official:
                return config.paths.official_path;
            case CowTaikoMode::Creative:
            default:
                return config.paths.creative_path;
            }
        }

        const std::vector<fs::path>& configured_dan_paths(const Config& config, CowTaikoMode mode) {
            switch (mode) {
            case CowTaikoMode::Ese:
                return config.paths.ese_dan_path;
            case CowTaikoMode::Official:
                return config.paths.official_dan_path;
            case CowTaikoMode::Creative:
            default:
                return config.paths.creative_dan_path;
            }
        }

        fs::path normalized(fs::path path) {
            path = path.lexically_normal();
            if (!path.empty() && path.filename().empty()) {
                path = path.parent_path();
            }
            return path;
        }

        void append_existing(std::vector<fs::path>& out, const std::vector<fs::path>& paths, const char* what) {
            for (const fs::path& raw : paths) {
                if (raw.empty()) {
                    continue;
                }
                const fs::path path = normalized(raw);
                std::error_code ec;
                if (!fs::is_directory(path, ec)) {
                    spdlog::warn("CowTaiko mode: {} folder {} does not exist, skipping", what, path.string());
                    continue;
                }
                if (!std::ranges::contains(out, path)) {
                    out.push_back(path);
                }
            }
        }

        bool within(const fs::path& path, const fs::path& root) {
            const fs::path p = normalized(path);
            const fs::path r = normalized(root);
            auto pi = p.begin();
            for (auto ri = r.begin(); ri != r.end(); ++ri, ++pi) {
                if (pi == p.end() || *pi != *ri) {
                    return false;
                }
            }
            return !r.empty();
        }

    } // namespace

    CowTaikoMode mode_from_string(const std::string& name) {
        if (name == "ese") {
            return CowTaikoMode::Ese;
        }
        if (name == "official") {
            return CowTaikoMode::Official;
        }
        return CowTaikoMode::Creative;
    }

    const char* mode_name(CowTaikoMode mode) {
        switch (mode) {
        case CowTaikoMode::Ese:
            return "ese";
        case CowTaikoMode::Official:
            return "official";
        case CowTaikoMode::Creative:
        default:
            return "creative";
        }
    }

    const char* mode_label(CowTaikoMode mode) {
        switch (mode) {
        case CowTaikoMode::Ese:
            return "ESE（本家譜面）";
        case CowTaikoMode::Official:
            return "CowTaiko公式";
        case CowTaikoMode::Creative:
        default:
            return "創作譜面";
        }
    }

    CowTaikoMode next_mode(CowTaikoMode mode) {
        switch (mode) {
        case CowTaikoMode::Creative:
            return CowTaikoMode::Ese;
        case CowTaikoMode::Ese:
            return CowTaikoMode::Official;
        case CowTaikoMode::Official:
        default:
            return CowTaikoMode::Creative;
        }
    }

    CowTaikoMode current_mode(const Config& config) {
        return mode_from_string(config.paths.song_mode);
    }

    std::vector<fs::path> song_paths(const Config& config, CowTaikoMode mode) {
        std::vector<fs::path> out;
        const auto& configured = configured_song_paths(config, mode);
        append_existing(out, configured.empty() ? config.paths.tja_path : configured, mode_name(mode));
        if (out.empty()) {
            append_existing(out, config.paths.tja_path, "tja_path");
        }
        return out;
    }

    std::vector<fs::path> active_song_paths(const Config& config) {
        return song_paths(config, current_mode(config));
    }

    std::vector<fs::path> dan_paths(const Config& config, CowTaikoMode mode) {
        std::vector<fs::path> out;
        append_existing(out, configured_dan_paths(config, mode), "dan");
        return out;
    }

    std::vector<fs::path> active_dan_paths(const Config& config) {
        return dan_paths(config, current_mode(config));
    }

    std::vector<fs::path> library_paths(const Config& config) {
        std::vector<fs::path> out;
        append_existing(out, config.paths.tja_path, "tja_path");
        for (const CowTaikoMode mode : {CowTaikoMode::Creative, CowTaikoMode::Ese, CowTaikoMode::Official}) {
            append_existing(out, configured_song_paths(config, mode), mode_name(mode));
            append_existing(out, configured_dan_paths(config, mode), "dan");
        }
        append_existing(out, {fs::path("Songs")}, "collections");
        return out;
    }

    std::vector<fs::path> all_dan_paths(const Config& config) {
        std::vector<fs::path> out;
        for (const CowTaikoMode mode : {CowTaikoMode::Creative, CowTaikoMode::Ese, CowTaikoMode::Official}) {
            append_existing(out, configured_dan_paths(config, mode), "dan");
        }
        return out;
    }

    bool path_within(const fs::path& path, const fs::path& root) {
        return within(path, root);
    }

    bool is_any_dan_path(const Config& config, const fs::path& path) {
        if (path.empty()) {
            return false;
        }
        return std::ranges::any_of(all_dan_paths(config),
                                   [&](const fs::path& root) { return within(path, root); });
    }

    bool is_dan_path(const Config& config, CowTaikoMode mode, const fs::path& path) {
        if (path.empty()) {
            return false;
        }
        return std::ranges::any_of(configured_dan_paths(config, mode),
                                   [&](const fs::path& root) { return within(path, root); });
    }

    bool dan_entry_board(const Config& config) {
        return config.paths.skin.string().find("Nijiiro") != std::string::npos && current_mode(config) != CowTaikoMode::Ese &&
               !active_dan_paths(config).empty();
    }

    void draw_mode_overlay(const Config& config) {
        const std::string text = std::string(mode_label(current_mode(config))) + "  [F6]";
        const float s = tex.screen_height / 720.0f;
        const int font_size = static_cast<int>(24 * s);
        Font font = font_manager.get_font(text, font_size);
        const Vec2 dim = measure_text_ex(font, text.c_str(), static_cast<float>(font_size), 1.0f);
        const float pad_x = 14 * s;
        const float pad_y = 6 * s;
        const Rect pill{12 * s, 12 * s, dim.x + pad_x * 2, dim.y + pad_y * 2};
        draw_rectangle_rounded(pill, 0.5f, 8, Color(0, 0, 0, 160));
        draw_rectangle_rounded_lines_ex(pill, 0.5f, 8, 2.0f * s, Color(255, 255, 255, 200));
        draw_text_ex(font, text.c_str(), Vec2{pill.x + pad_x, pill.y + pad_y}, static_cast<float>(font_size), 1.0f,
                     Color::WHITE);
    }

} // namespace cowtaiko
