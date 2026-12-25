#include "cowtaiko_unlock_draw.h"

#include "cowtaiko_unlock.h"
#include "gfx.h"
#include "gfx/text.h"
#include "gfx/texture.h"

namespace cowtaiko {

    namespace {

        void draw_pill(const std::string& text, float x, float y, bool center_x) {
            const float s = tex.screen_height / 720.0f;
            const int font_size = static_cast<int>(24 * s);
            Font font = font_manager.get_font(text, font_size);
            const Vec2 dim = measure_text_ex(font, text.c_str(), static_cast<float>(font_size), 1.0f);
            const float pad_x = 14 * s;
            const float pad_y = 6 * s;
            const float width = dim.x + pad_x * 2;
            const Rect pill{center_x ? (tex.screen_width - width) / 2.0f : x, y, width, dim.y + pad_y * 2};
            draw_rectangle_rounded(pill, 0.5f, 8, Color(0, 0, 0, 160));
            draw_rectangle_rounded_lines_ex(pill, 0.5f, 8, 2.0f * s, Color(255, 255, 255, 200));
            draw_text_ex(font, text.c_str(), Vec2{pill.x + pad_x, pill.y + pad_y}, static_cast<float>(font_size),
                         1.0f, Color::WHITE);
        }

    } // namespace

    void draw_coin_title_overlay() {
        const float s = tex.screen_height / 720.0f;
        std::string text = "Cowコイン " + std::to_string(cow_coins());
        if (const std::string title = current_title_name(); !title.empty()) {
            text += "　称号: " + title;
        }
        // below the mode pill (which sits at 12s with the same font size)
        draw_pill(text, 12 * s, 58 * s, false);
    }

    void draw_lock_overlay(const std::string& condition_text) {
        const float s = tex.screen_height / 720.0f;
        draw_pill("ロック中: " + condition_text, 0, tex.screen_height - 120 * s, true);
    }

    void draw_grant_overlay(int amount, int balance, const std::string& new_titles_text) {
        const float s = tex.screen_height / 720.0f;
        std::string text;
        if (amount > 0) {
            text = "Cowコイン +" + std::to_string(amount) + "（所持 " + std::to_string(balance) + "）";
        }
        if (!new_titles_text.empty()) {
            if (!text.empty()) {
                text += "　";
            }
            text += "称号ゲット: " + new_titles_text;
        }
        if (!text.empty()) {
            draw_pill(text, 0, tex.screen_height - 64 * s, true);
        }
    }

} // namespace cowtaiko
