#include "story.h"

#include <algorithm>
#include <cmath>

#include "../libs/cowtaiko_mode.h"
#include "../libs/cowtaiko_unlock.h"
#include "../libs/file/scores.h"
#include "../libs/input/input.h"

namespace story_data = cowtaiko::story;

namespace {

    float scale() {
        return tex.screen_height / 720.0f;
    }

    void draw_text(const std::string& text, float x, float y, int size, Color color, bool center = false) {
        const float s = scale();
        const int font_size = static_cast<int>(size * s);
        Font font = font_manager.get_font(text, font_size);
        float draw_x = x * s;
        if (center) {
            const Vec2 dim = measure_text_ex(font, text.c_str(), static_cast<float>(font_size), 1.0f);
            draw_x = (tex.screen_width - dim.x) / 2.0f;
        }
        // simple outline: dark copies offset by a couple of pixels
        for (const Vec2 off : {Vec2{-2, 0}, Vec2{2, 0}, Vec2{0, -2}, Vec2{0, 2}}) {
            draw_text_ex(font, text.c_str(), Vec2{draw_x + off.x * s, y * s + off.y * s},
                         static_cast<float>(font_size), 1.0f, Color(40, 30, 25, 255));
        }
        draw_text_ex(font, text.c_str(), Vec2{draw_x, y * s}, static_cast<float>(font_size), 1.0f, color);
    }

    void draw_image(const std::string& name, float x, float y, float w, float h) {
        const float s = scale();
        if (tex.has_texture(name)) {
            TextureObject* obj = tex.get_texture(name);
            if (obj && obj->width > 0 && obj->height > 0) {
                const float img_scale = (w * s) / static_cast<float>(obj->width);
                tex.draw_texture(obj, {.scale = img_scale,
                                       .x = x * s,
                                       .y = y * s,
                                       .x2 = 0,
                                       .y2 = h * s - static_cast<float>(obj->height) * img_scale});
                return;
            }
        }
        draw_rectangle_rounded(Rect{x * s, y * s, w * s, h * s}, 0.12f, 8, Color(90, 140, 90, 255));
    }

    void draw_panel(float x, float y, float w, float h, Color fill) {
        const float s = scale();
        draw_rectangle_rounded(Rect{x * s, y * s, w * s, h * s}, 0.08f, 8, fill);
        draw_rectangle_rounded_lines_ex(Rect{x * s, y * s, w * s, h * s}, 0.08f, 8, 3.0f * s,
                                        Color(255, 255, 255, 220));
    }

    struct ShopItem {
        const char* name;
        const char* desc;
        int price;
    };
    constexpr ShopItem SHOP_ITEMS[] = {
        {"温かいミルク", "次のバトルで敵HPが20%減る", 30},
        {"牛鈴のお守り", "ミス時の敵HP回復を防ぐ", 50},
        {"太鼓のバチ強化", "攻撃力アップ（永続）", 80},
        {"経験のお守り", "EXPアップ（永続）", 60},
        {"コインのお守り", "Cowコイン報酬アップ（永続）", 60},
    };
    constexpr int SHOP_COUNT = 5;

    std::string replace_all(std::string text, const std::string& from, const std::string& to) {
        size_t pos = 0;
        while ((pos = text.find(from, pos)) != std::string::npos) {
            text.replace(pos, from.size(), to);
            pos += to.size();
        }
        return text;
    }

} // namespace

const story_data::Node* StoryScreen::current_node() const {
    return story_data::chapter().find(story_data::save().node);
}

std::string StoryScreen::speaker_name(const std::string& speaker) const {
    if (speaker == "player") {
        return player_name;
    }
    return speaker;
}

void StoryScreen::on_screen_start() {
    Screen::on_screen_start();
    cowtaiko::unlock_init(cowtaiko::song_paths(*global_data.config, CowTaikoMode::Official));
    story_data::load_save();
    player_name = scores_manager.player_1_data.username;
    if (player_name.empty()) {
        player_name = "旅人";
    }
    state = State::Map;
    message.clear();
    if (global_data.story_battle.pending_result) {
        apply_battle_result();
    }
}

void StoryScreen::advance_to(int next_id) {
    story_data::SaveData& save = story_data::save();
    if (next_id < 0 || !story_data::chapter().find(next_id)) {
        save.chapter_cleared = true;
        state = State::Cleared;
    } else {
        save.node = next_id;
        state = State::Map;
    }
    story_data::store_save();
}

void StoryScreen::apply_battle_result() {
    const story_data::Node* node = current_node();
    story_data::SaveData& save = story_data::save();
    const bool won = global_data.story_battle.won;
    global_data.story_battle.pending_result = false;
    global_data.story_battle.active = false;
    if (!node) {
        return;
    }
    if (won) {
        save.lose_streak = 0;
        const int exp = node->exp_reward + save.exp_bonus * 10;
        const int coins = node->coin_reward + save.coin_bonus * 5;
        const int levels = story_data::add_exp(exp);
        cowtaiko::add_cow_coins(coins);
        message = "勝利！ EXP+" + std::to_string(exp) + "　Cowコイン+" + std::to_string(coins);
        if (levels > 0) {
            message += "　レベル" + std::to_string(save.level) + "になった！";
        }
        story_data::store_save();
        if (!node->win_lines.empty()) {
            state = State::Dialogue;
            line_index = 0;
            // win dialogue is stored on the battle node; flagged by message
            message = "WIN:" + message;
            return;
        }
        advance_to(node->next);
        return;
    }
    // defeat: level and coins are kept; only the streak grows
    ++save.lose_streak;
    if (save.lose_streak >= 100) {
        if (std::find(save.bad_ends.begin(), save.bad_ends.end(), 1) == save.bad_ends.end()) {
            save.bad_ends.push_back(1);
        }
        save.lose_streak = 99; // after viewing, retry from just before the 100th loss
        story_data::store_save();
        state = State::BadEnd;
        line_index = 0;
        message.clear();
        return;
    }
    message = "負けてしまった…もう一度挑戦しよう";
    story_data::store_save();
    state = State::Map;
}

std::optional<Screens> StoryScreen::start_battle(const story_data::Node& node) {
    const fs::path song = story_data::resolve_song(node, cowtaiko::library_paths(*global_data.config));
    if (song.empty()) {
        message = "曲が見つからない（cowtaiko/story.json の song を確認）";
        state = State::Map;
        return std::nullopt;
    }
    SessionData& session = global_data.session_data[static_cast<int>(global_data.player_num)];
    session.selected_song = song;
    session.selected_difficulty = node.difficulty;
    session.song_title = song.stem().string();
    session.song_subtitle = node.enemy;
    global_data.story_battle.active = true;
    global_data.story_battle.pending_result = false;
    global_data.story_battle.won = false;
    global_data.story_battle.node_id = node.id;
    global_data.story_battle.enemy = node.enemy;
    global_data.story_battle.boss = node.boss;
    int hp = node.enemy_hp;
    story_data::SaveData& save = story_data::save();
    if (save.milk > 0) {
        --save.milk;
        hp = hp * 4 / 5;
        story_data::store_save();
    }
    global_data.story_battle.enemy_hp_max = hp;
    return on_screen_end(Screens::STORY_GAME);
}

void StoryScreen::enter_node() {
    const story_data::Node* node = current_node();
    if (!node) {
        return;
    }
    message.clear();
    line_index = 0;
    choice = 0;
    shop_index = 0;
    switch (node->type) {
    case story_data::NodeType::Shop:
        state = State::Shop;
        break;
    case story_data::NodeType::Branch:
        state = State::Branch;
        break;
    case story_data::NodeType::Goal:
        state = State::Dialogue;
        break;
    case story_data::NodeType::Battle:
    case story_data::NodeType::Dialogue:
        state = State::Dialogue;
        break;
    }
}

std::optional<Screens> StoryScreen::update() {
    if (auto result = Screen::update()) {
        return result;
    }
    const story_data::Node* node = current_node();
    const bool confirm = menu_confirm_pressed();
    const bool left = menu_left_pressed();
    const bool right = menu_right_pressed();
    const bool back = check_key_pressed(global_data.config->keys.back_key);

    switch (state) {
    case State::Map:
        if (back) {
            return on_screen_end(Screens::ENTRY);
        }
        if (confirm && node) {
            audio.play_sound("don", VolumePreset::HITSOUND);
            if (story_data::save().chapter_cleared && node->type == story_data::NodeType::Goal) {
                state = State::Cleared;
            } else {
                enter_node();
            }
        }
        break;
    case State::Dialogue: {
        if (!node) {
            state = State::Map;
            break;
        }
        const bool win_dialogue = message.rfind("WIN:", 0) == 0;
        const auto& lines = win_dialogue ? node->win_lines : node->lines;
        if (confirm) {
            audio.play_sound("don", VolumePreset::HITSOUND);
            ++line_index;
            if (line_index >= lines.size()) {
                if (win_dialogue) {
                    message = message.substr(4);
                    advance_to(node->next);
                    if (state == State::Map) {
                        // keep the victory message visible on the map
                    }
                } else if (node->type == story_data::NodeType::Battle) {
                    return start_battle(*node);
                } else if (node->type == story_data::NodeType::Goal) {
                    story_data::save().chapter_cleared = true;
                    story_data::store_save();
                    state = State::Cleared;
                } else {
                    advance_to(node->next);
                }
            }
        }
        break;
    }
    case State::Shop:
        if (left) {
            shop_index = (shop_index + SHOP_COUNT) % (SHOP_COUNT + 1);
            audio.play_sound("kat", VolumePreset::HITSOUND);
        } else if (right) {
            shop_index = (shop_index + 1) % (SHOP_COUNT + 1);
            audio.play_sound("kat", VolumePreset::HITSOUND);
        } else if (confirm && node) {
            audio.play_sound("don", VolumePreset::HITSOUND);
            if (shop_index >= SHOP_COUNT) {
                advance_to(node->next);
            } else {
                const ShopItem& item = SHOP_ITEMS[shop_index];
                if (cowtaiko::cow_coins() < item.price) {
                    message = "Cowコインが足りないモー";
                } else {
                    cowtaiko::add_cow_coins(-item.price);
                    story_data::SaveData& save = story_data::save();
                    switch (shop_index) {
                    case 0: ++save.milk; break;
                    case 1: ++save.charm; break;
                    case 2: ++save.atk_bonus; break;
                    case 3: ++save.exp_bonus; break;
                    case 4: ++save.coin_bonus; break;
                    }
                    story_data::store_save();
                    message = std::string(item.name) + "を買った！";
                }
            }
        } else if (back) {
            state = State::Map;
        }
        break;
    case State::Branch:
        if (left || right) {
            choice = 1 - choice;
            audio.play_sound("kat", VolumePreset::HITSOUND);
        } else if (confirm && node) {
            audio.play_sound("don", VolumePreset::HITSOUND);
            advance_to(choice == 0 ? node->next_a : node->next_b);
        }
        break;
    case State::BadEnd:
        if (confirm) {
            audio.play_sound("don", VolumePreset::HITSOUND);
            ++line_index;
            if (line_index >= 12) {
                message = "バッドエンドその1 回収！";
                state = State::Map;
            }
        }
        break;
    case State::Cleared:
        if (confirm || back) {
            return on_screen_end(Screens::ENTRY);
        }
        break;
    }
    return std::nullopt;
}

void StoryScreen::draw_hud() {
    const story_data::SaveData& save = story_data::save();
    draw_panel(16, 14, 520, 64, Color(0, 0, 0, 150));
    draw_text(player_name + "　Lv" + std::to_string(save.level) + "　EXP " + std::to_string(save.exp) + "/" +
                  std::to_string(story_data::exp_for_next_level(save.level)),
              34, 22, 26, Color::WHITE);
    draw_text("Cowコイン " + std::to_string(cowtaiko::cow_coins()) + "　ミルク" + std::to_string(save.milk) +
                  "　お守り" + std::to_string(save.charm),
              34, 50, 22, Color(255, 230, 150, 255));
    if (!save.bad_ends.empty()) {
        std::string text = "バッドエンド回収:";
        for (const int number : save.bad_ends) {
            text += " その" + std::to_string(number);
        }
        draw_panel(880, 14, 384, 44, Color(0, 0, 0, 150));
        draw_text(text, 900, 22, 22, Color(220, 200, 255, 255));
    }
}

void StoryScreen::draw_map() {
    draw_image("story/map_bg", 0, 0, 1280, 720);
    draw_text(story_data::chapter().title, 0, 92, 40, Color::WHITE, true);
    const story_data::SaveData& save = story_data::save();
    for (const story_data::Node& node : story_data::chapter().nodes) {
        const float x = node.map_x * 1280.0f - 36;
        const float y = node.map_y * 720.0f - 36;
        const bool current = node.id == save.node;
        const bool done = node.id < save.node || save.chapter_cleared;
        std::string icon = "story/node_talk";
        switch (node.type) {
        case story_data::NodeType::Battle: icon = "story/node_battle"; break;
        case story_data::NodeType::Shop: icon = "story/node_shop"; break;
        case story_data::NodeType::Branch: icon = "story/node_branch"; break;
        case story_data::NodeType::Goal: icon = "story/node_goal"; break;
        case story_data::NodeType::Dialogue: break;
        }
        if (done && !current) {
            icon = "story/node_clear";
        }
        const float size = current ? 96.0f : 64.0f;
        draw_image(icon, x + (72 - size) / 2, y + (72 - size) / 2, size, size);
        if (current) {
            draw_image("story/calf", x - 48, y - 128, 120, 150);
            const float panel_x = std::clamp(x - 130.0f, 16.0f, 920.0f);
            draw_panel(panel_x, y + 78, 340, 46, Color(0, 0, 0, 170));
            draw_text(node.title, panel_x + 18, y + 86, 24, Color::WHITE);
        }
    }
    if (!message.empty() && message.rfind("WIN:", 0) != 0) {
        draw_panel(240, 640, 800, 52, Color(0, 0, 0, 170));
        draw_text(message, 0, 652, 26, Color(255, 240, 180, 255), true);
    } else {
        draw_text("ドンで進む　カッ（戻るキー）でエントリーへ", 0, 676, 24, Color::WHITE, true);
    }
    draw_hud();
}

void StoryScreen::draw_dialogue() {
    const story_data::Node* node = current_node();
    draw_image("story/map_bg", 0, 0, 1280, 720);
    if (!node) {
        return;
    }
    const bool win_dialogue = message.rfind("WIN:", 0) == 0;
    const auto& lines = win_dialogue ? node->win_lines : node->lines;
    if (line_index >= lines.size()) {
        return;
    }
    const story_data::DialogueLine& line = lines[line_index];
    std::string portrait = "story/calf";
    if (line.speaker == "モー村長") {
        portrait = "story/chief_cow";
    } else if (line.speaker == "ウシオ") {
        portrait = "story/ushio_cow";
    } else if (line.speaker == "村人") {
        portrait = "story/villager_cow";
    } else if (line.speaker == "グルモー将軍") {
        portrait = "story/enemy_boss";
    } else if (line.speaker == "ムート" || line.speaker == "兵士") {
        portrait = "story/enemy_cow";
    }
    if (line.speaker != "player" && line.speaker != "黒い影" && line.speaker != "ナレーション") {
        draw_image(portrait, 80, 140, 360, 450);
    }
    if (line.speaker == "黒い影") {
        draw_panel(430, 180, 420, 360, Color(10, 10, 18, 235));
        draw_text("？？？", 0, 320, 54, Color(160, 160, 190, 255), true);
    }
    draw_image("story/dialogue_frame", 90, 500, 1100, 190);
    draw_text(speaker_name(line.speaker), 140, 524, 30, Color(160, 90, 30, 255));
    const std::string text = replace_all(line.text, "主人公", player_name);
    draw_text(text, 140, 572, 36, Color(50, 40, 35, 255));
    draw_text("ドンで次へ", 1030, 648, 22, Color(120, 100, 80, 255));
    draw_hud();
}

void StoryScreen::draw_shop() {
    draw_image("story/map_bg", 0, 0, 1280, 720);
    draw_text("モー用品店", 0, 100, 44, Color::WHITE, true);
    draw_image("story/chief_cow", 70, 220, 300, 375);
    for (int i = 0; i <= SHOP_COUNT; ++i) {
        const float y = 190.0f + i * 74.0f;
        const bool selected = i == shop_index;
        draw_panel(430, y, 720, 62, selected ? Color(255, 190, 60, 235) : Color(255, 252, 240, 225));
        if (i < SHOP_COUNT) {
            draw_text(std::string(SHOP_ITEMS[i].name) + "　" + std::to_string(SHOP_ITEMS[i].price) + "コイン", 460,
                      y + 6, 28, Color(50, 40, 35, 255));
            draw_text(SHOP_ITEMS[i].desc, 460, y + 36, 20, Color(110, 90, 70, 255));
        } else {
            draw_text("店を出て先へ進む", 460, y + 14, 28, Color(50, 40, 35, 255));
        }
    }
    if (!message.empty()) {
        draw_text(message, 0, 652, 26, Color::WHITE, true);
    }
    draw_hud();
}

void StoryScreen::draw_branch() {
    const story_data::Node* node = current_node();
    draw_image("story/map_bg", 0, 0, 1280, 720);
    draw_image("story/calf", 540, 190, 200, 250);
    draw_text("どっちへ行く？", 0, 120, 42, Color::WHITE, true);
    if (node) {
        draw_panel(180, 500, 400, 80, choice == 0 ? Color(255, 190, 60, 235) : Color(255, 252, 240, 225));
        draw_text(node->choice_a, 210, 524, 30, Color(50, 40, 35, 255));
        draw_panel(700, 500, 400, 80, choice == 1 ? Color(255, 190, 60, 235) : Color(255, 252, 240, 225));
        draw_text(node->choice_b, 730, 524, 30, Color(50, 40, 35, 255));
    }
    draw_hud();
}

void StoryScreen::draw_bad_end() {
    static const story_data::DialogueLine LINES[] = {
        {"モコ", "大丈夫モー？　顔が青いモー"},
        {"player", "太鼓が……重い……"},
        {"モコ", "ぼくが代わりに叩くモー！"},
        {"兵士", "お疲れさま。音は、いただくモー"},
        {"モー村長", "番人は、よく働くねえ"},
        {"player", "音は……まだ戻らないんですか"},
        {"モー村長", "ああ。静かな村だよ"},
        {"モコ", "静かすぎて、眠くなるモー……"},
        {"ウシオ", "（小さく）モー……"},
        {"player", "いつか、また叩けるかな"},
        {"モコ", "ぼくが隣にいるモー"},
        {"ナレーション", "静かな牧場の番人は、音の戻る朝を待ち続けた。"},
    };
    draw_image("story/badend_bg", 0, 0, 1280, 720);
    draw_text("バッドエンドその1　静かな牧場の番人", 0, 80, 42, Color(230, 225, 255, 255), true);
    draw_image("story/calf", 90, 190, 300, 375);
    if (line_index < 12) {
        const auto& line = LINES[line_index];
        draw_image("story/dialogue_frame", 90, 500, 1100, 190);
        draw_text(speaker_name(line.speaker), 140, 524, 30, Color(160, 90, 30, 255));
        draw_text(line.text, 140, 572, 36, Color(50, 40, 35, 255));
    }
}

void StoryScreen::draw_cleared() {
    draw_image("story/map_bg", 0, 0, 1280, 720);
    draw_image("story/calf", 470, 170, 340, 425);
    draw_text("第1章クリア！", 0, 110, 56, Color::WHITE, true);
    draw_text("奪われた朝の音は、村に戻った。", 0, 190, 30, Color::WHITE, true);
    draw_text("ドンでエントリーへ戻る", 0, 620, 26, Color::WHITE, true);
    draw_hud();
}

void StoryScreen::draw() {
    clear_background(Color::BLACK);
    switch (state) {
    case State::Map: draw_map(); break;
    case State::Dialogue: draw_dialogue(); break;
    case State::Shop: draw_shop(); break;
    case State::Branch: draw_branch(); break;
    case State::BadEnd: draw_bad_end(); break;
    case State::Cleared: draw_cleared(); break;
    }
}

// ---- story battle ----

void StoryGameScreen::on_note(const Note& note, Judgments judgment) {
    if (ended || note.type < NoteType::DON || note.type > NoteType::KAT_L) {
        return;
    }
    if (judgment == Judgments::BAD) {
        // the enemy takes a little sound back, unless a cowbell charm is held
        if (story_data::save().charm <= 0) {
            enemy_hp = std::min(enemy_hp_max, enemy_hp + 4);
        }
        return;
    }
    const bool big = note.type == NoteType::DON_L || note.type == NoteType::KAT_L;
    enemy_hp = std::max(0, enemy_hp - story_data::note_damage(judgment == Judgments::GOOD, big));
}

void StoryGameScreen::initialize_chart(const fs::path& song) {
    GameScreen::initialize_chart(song);
    enemy_hp_max = std::max(1, global_data.story_battle.enemy_hp_max);
    enemy_hp = enemy_hp_max;
    rolls_seen = 0;
    ended = false;
    if (!players.empty()) {
        players[0]->on_note_judged = [this](const Note& note, Judgments judgment) { on_note(note, judgment); };
    }
}

void StoryGameScreen::on_screen_start() {
    GameScreen::on_screen_start();
    tex.load_folders("story", {"story"});
}

std::optional<Screens> StoryGameScreen::update() {
    auto next = GameScreen::update();
    if (!players.empty()) {
        const int rolls = players[0]->result().drumroll;
        if (rolls > rolls_seen && !ended) {
            enemy_hp = std::max(0, enemy_hp - (rolls - rolls_seen) * 2);
            rolls_seen = rolls;
        }
        if (!ended && clock.position() >= players[0]->end_time) {
            ended = true;
            global_data.story_battle.won = enemy_hp <= 0;
            global_data.story_battle.pending_result = true;
        }
    }
    return next;
}

void StoryGameScreen::draw() {
    GameScreen::draw();
    const float s = scale();
    const std::string enemy = global_data.story_battle.enemy;
    draw_image(global_data.story_battle.boss ? "story/enemy_boss" : "story/enemy_cow", 1020, 30, 220, 275);
    draw_panel(640, 18, 620, 92, Color(0, 0, 0, 160));
    draw_text(enemy + "　HP " + std::to_string(enemy_hp) + " / " + std::to_string(enemy_hp_max), 664, 26, 28,
              Color::WHITE);
    draw_image("story/hp_frame", 664, 62, 520, 40);
    const float ratio = enemy_hp_max > 0 ? static_cast<float>(enemy_hp) / enemy_hp_max : 0.0f;
    if (ratio > 0.0f) {
        draw_rectangle_rounded(Rect{674 * s, 68 * s, 500 * ratio * s, 28 * s}, 0.5f, 8, Color(235, 70, 80, 255));
    }
    draw_image("story/calf", 24, 505, 140, 175);
}
