#pragma once

#include "../../../libs/global_data.h"
#include "box_base.h"

class DanBox : public BaseBox {
public:
    std::string dan_title;
    int dan_color = 0;
    std::vector<bool> song_masked; // hidden songs not yet reached
    int clear_mark = 0;            // 0 none, 1 passed, 2 perfect (from the saved dan record)
    int dan_rank = -1;             // -1 = unearned/not yet ranked
    int dan_index = -1;            // -1 = unselected
    bool gaiden = false;
    bool gen3 = false;
    bool is_back = false; // the "back" folder: no course, leaves to song select
    std::vector<DanSongEntry> songs;
    std::vector<Exam> exams;
    int total_notes = 0;
    std::vector<std::pair<std::string, std::string>> song_titles;

    // TaikoNauts-style dan.json images (paths resolved by DanNavigator)
    fs::path plate_path;
    fs::path panel_side_path;
    fs::path title_plate_path;
    fs::path mini_plate_path;
    std::optional<Texture> plate_image;
    std::optional<Texture> panel_side_image;
    std::optional<Texture> title_plate_image;
    std::optional<Texture> mini_plate_image;
    bool dan_images_tried = false;

    void load_dan_images();
    void unload_dan_images();
    bool has_dan_plate() const {
        return plate_image.has_value() || mini_plate_image.has_value() || title_plate_image.has_value();
    }
    // Draws the dan mini/title plate image (tall plate as fallback), contain-fitted and
    // centred. Returns false when the course has no plate image.
    bool draw_dan_plate(Rect rect, float fade);

    std::unique_ptr<OutlinedText> hori_name;
    std::vector<std::pair<std::unique_ptr<OutlinedText>, std::unique_ptr<OutlinedText>>> song_texts;

    DanBox(const fs::path& path, const std::string& title, int color, const std::vector<DanSongEntry>& songs,
           const std::vector<Exam>& exams, int total_notes);

    ~DanBox() override { unload_dan_images(); }

    void load_text() override;
    void unload_text() override;
    void update(double current_ms) override;
};
