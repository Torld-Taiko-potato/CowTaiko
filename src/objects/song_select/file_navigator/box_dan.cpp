#include "box_dan.h"

#include <algorithm>
#include <array>
#include <cmath>
#include <string>

#include "../../../libs/file/scores.h"
#include "../../../libs/gfx/text.h"
#include "../../../libs/parsers/song_parser.h"

static BoxDef dan_box_def(const std::string& title, int color) {
    static const std::array<std::vector<const char*>, 5> GRADIENTS = {{
        {"#D3DBEC", "#D3DBEC", "#DEE3EF", "#E4EBF4", "#E9F0F7", "#E7F3F4", "#E7F3F4", "#E1F3F4", "#DEF3F1", "#DCF3F1",
         "#DBF3F1", "#D6EBEF", "#CEE1EC", "#C6D7E7", "#BDCFE7", "#B5C5E7", "#B5C5E7"},
        {"#F79242", "#F79242", "#F7A860", "#FFC17E", "#FFD999", "#FFEDAD", "#FFECAF", "#FFE0A7", "#FFD19C", "#FFC494",
         "#FFB68C", "#F79C84", "#E9777B", "#DE5673", "#D0356B", "#C61863", "#C61863"},
        {"#FF596E", "#FF596E", "#FF4682", "#ED35A8", "#D228D9", "#AE2DFF", "#756BFF", "#3FA6FF", "#24CCB7", "#0AF16F",
         "#2CFF4E", "#78FF44", "#B9F938", "#E3EA28", "#FFD823", "#FFC431", "#FFC431"},
        {"#D2A60D", "#D2A60D", "#C0A100", "#B5A200", "#CEB80D", "#E8D329", "#FFEC47", "#FDE240", "#EFC92D", "#DCAC1C",
         "#EFC931", "#FFF552", "#FFFF72", "#FFFF95", "#E8DE58", "#CAB11F", "#CAB11F"},
        {"#5AFD8E", "#5AFD8E", "#57FB94", "#52F79C", "#4CF3A5", "#4AF3AD", "#44EFB5", "#42EBBD", "#42E7C3", "#39E7CE",
         "#39E3D3", "#31DFD8", "#31DFE4", "#29DBEC", "#21D7EF", "#21D3F7", "#21D3F7"},
    }};
    BoxDef def;
    def.name = title;
    def.genre_index = GenreIndex::DAN;
    if (color == 3 || color == 4) {
        def.texture_index = color - 2;
    } else if (color >= 1 && color <= 5) {
        for (const char* hex : GRADIENTS[color - 1]) {
            def.box_color.push_back(parse_hex_color(hex));
        }
    }
    return def;
}

DanBox::DanBox(const fs::path& path, const std::string& title, int color, const std::vector<DanSongEntry>& songs_in,
               const std::vector<Exam>& exams_in, int total_notes_in)
    : BaseBox(path, dan_box_def(title, color)), dan_title(title), dan_color(color), songs(songs_in), exams(exams_in),
      total_notes(total_notes_in) {
    text_name = title;
}

static float dan_shrink_font(float font_size) {
    return std::max(font_size - 10.0f * tex.screen_scale, font_size * 0.6f);
}

void DanBox::load_dan_images() {
    if (dan_images_tried) {
        return;
    }
    dan_images_tried = true;
    // load_texture_mipmapped reads through load_file_bytes, which handles
    // UTF-8 Japanese paths; a missing/undecodable file yields an invalid
    // texture and the course keeps the skin's text plate.
    auto load_one = [](const fs::path& p) -> std::optional<Texture> {
        if (p.empty()) {
            return std::nullopt;
        }
        Texture t = load_texture_mipmapped(p.string().c_str());
        if (!is_texture_valid(t) || t.width <= 0 || t.height <= 0) {
            return std::nullopt;
        }
        return t;
    };
    plate_image = load_one(plate_path);
    panel_side_image = load_one(panel_side_path);
    title_plate_image = load_one(title_plate_path);
    mini_plate_image = load_one(mini_plate_path);
}

void DanBox::unload_dan_images() {
    for (auto* img : {&plate_image, &panel_side_image, &title_plate_image, &mini_plate_image}) {
        if (img->has_value()) {
            unload_texture(img->value());
            img->reset();
        }
    }
    dan_images_tried = false;
}

bool DanBox::draw_dan_plate(Rect rect, float fade) {
    load_dan_images();
    if (rect.width <= 0 || rect.height <= 0) {
        return false;
    }
    // The plate area's shape depends on the skin (a tall board on Nijiiro, a
    // wide banner on Green), so pick the specified image whose aspect is
    // closest to it: danPlatePath for the board, danMiniPlatePath for the
    // banner. Contain-fit keeps the artwork undistorted.
    const float target = rect.width / rect.height;
    const Texture* best = nullptr;
    bool best_is_plate = false;
    float best_score = 0.0f;
    for (const auto* img : {&plate_image, &mini_plate_image, &title_plate_image}) {
        if (!img->has_value()) {
            continue;
        }
        const float aspect = static_cast<float>((*img)->width) / static_cast<float>((*img)->height);
        const float score = std::abs(std::log(aspect / target));
        if (!best || score < best_score) {
            best = &img->value();
            best_is_plate = img == &plate_image;
            best_score = score;
        }
    }
    if (!best) {
        return false;
    }
    const float scale = std::min(rect.width / best->width, rect.height / best->height);
    const float dw = best->width * scale;
    const float dh = best->height * scale;
    Rect src{0, 0, static_cast<float>(best->width), static_cast<float>(best->height)};
    Rect dest{rect.x + (rect.width - dw) / 2.0f, rect.y + (rect.height - dh) / 2.0f, dw, dh};
    draw_texture_pro(*best, src, dest, Vec2{0, 0}, 0, ::fade(Color::WHITE, fade));
    // The mini/title plate art is a blank board in TaikoNauts (the dan name
    // is drawn over it as text), unlike danPlatePath which carries its own
    // lettering. Put the name back on top so it is not covered.
    if (!best_is_plate && hori_name) {
        const float max_w = dest.width * 0.9f;
        const float shrink = hori_name->width > max_w && hori_name->width > 0 ? max_w / hori_name->width : 1.0f;
        hori_name->draw({.x = dest.x + (dest.width - hori_name->width * shrink) / 2.0f - hori_name->x_offset,
                         .y = dest.y + (dest.height - hori_name->height * shrink) / 2.0f - hori_name->y_offset,
                         .x2 = hori_name->width * (shrink - 1.0f),
                         .y2 = hori_name->height * (shrink - 1.0f),
                         .fade = fade});
    }
    return true;
}

void DanBox::load_text() {
    if (is_back) {
        text_loaded = true;
        return;
    }
    BaseBox::load_text(); // populates name (vertical) for closed state
    load_dan_images();
    const SkinInfo* chip_slot = tex.get_skin_config(SC::DAN_SELECT_CHIP_NAME);
    float base_font;
    if (chip_slot && chip_slot->font_size > 0) {
        base_font = chip_slot->font_size;
    } else {
        base_font = tex.get_skin_config(SC::SONG_SELECT_BOX_NAME)->font_size;
    }

    float name_outline = 5.0f;
    if (utf8_char_count(text_name) >= 30) {
        float shrunk = dan_shrink_font(base_font);
        name_outline = 5.0f * (shrunk / base_font);
        base_font = shrunk;
    }
    const bool chip_black = tex.options[SCO::DAN_CHIP_NAME_BLACK];
    name =
        std::make_unique<OutlinedText>(text_name, static_cast<int>(base_font), chip_black ? Color::BLACK : Color::WHITE,
                                       Color::BLACK, true, chip_black ? 0.0f : name_outline);
    int font_size = tex.get_skin_config(SC::DAN_SELECT_TITLE)->font_size;
    hori_name = std::make_unique<OutlinedText>(dan_title, font_size, Color::WHITE, Color::BLACK, false);

    int revealed = 0;
    {
        // rank: 1 = played/failed, 2..7 = passes (7 = rainbow)
        auto rec = scores_manager.get_dan_record(get_player_id(global_data.player_num), dan_course_id(songs, exams));
        if (rec) {
            clear_mark = rec->rank >= 7 ? 2 : (rec->rank >= 2 ? 1 : 0);
        }
        bool any_hidden = false;
        for (const auto& e : songs) {
            any_hidden |= e.hidden;
        }
        if (any_hidden && rec && rec->rank > 0) {
            revealed = rec->arrival;
        }
    }

    const std::string& lang = global_data.config->general.language;
    int song_idx = 0;
    song_masked.clear();
    const bool have_titles = song_titles.size() == songs.size();
    for (auto& entry : songs) {
        std::string title_str, sub_str;
        if (have_titles) {
            title_str = song_titles[song_idx].first;
            sub_str = song_titles[song_idx].second;
        } else {
            SongParser sp(entry.song_path);
            title_str = localized_text(sp.metadata.title, lang, LocalizedTextFallback::ENGLISH);
            sub_str = localized_text(sp.metadata.subtitle, lang, LocalizedTextFallback::NONE);
        }
        const bool masked = entry.hidden && song_idx >= revealed;
        song_masked.push_back(masked);
        if (masked) {
            title_str = "？？？";
            sub_str.clear();
        }
        song_idx++;

        int base_sub_font = tex.get_skin_config(SC::DAN_SELECT_SUBTITLE)->font_size;
        int sub_font = base_sub_font;
        float sub_outline = 5.0f;
        if (utf8_char_count(sub_str) >= 30) {
            float shrunk = dan_shrink_font(base_sub_font);
            sub_outline = 5.0f * (shrunk / base_sub_font);
            sub_font = static_cast<int>(shrunk);
        }

        const bool vertical = !tex.options[SCO::DAN_TITLE_HORIZONTAL];
        song_texts.emplace_back(
            std::make_unique<OutlinedText>(title_str, font_size, Color::WHITE, Color::BLACK, vertical),
            std::make_unique<OutlinedText>(sub_str, sub_font, Color::WHITE, Color::BLACK, vertical, sub_outline));
    }
    text_loaded = true;
}

void DanBox::unload_text() {
    unload_dan_images();
    BaseBox::unload_text();
    hori_name.reset();
    song_texts.clear();
}

void DanBox::update(double current_ms) {
    BaseBox::update(current_ms);
    if (yellow_box_active && yellow_box_opened && !is_diff_select) {
        is_diff_select = true;
    }
}
