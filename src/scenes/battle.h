#pragma once

#include <deque>
#include <optional>
#include <random>

#include "../objects/game/battle_overlay.h"
#include "../objects/result/battle_result_board.h"
#include "../objects/song_select/battle_select_info.h"
#include "../objects/song_select/skill_picker.h"
#include "../objects/song_select/story_script.h"
#include "../objects/song_select/subdiff_picker.h"
#include "game.h"
#include "result.h"
#include "song_select.h"

class BattleSongSelectScreen : public SongSelectScreen {
    std::optional<BattleSelectInfo> info;
    std::optional<SkillPicker> skills;
    SubdiffPicker picker;
    std::unique_ptr<StoryScript> story;

protected:
    Screens get_game_screen_target() override { return Screens::BATTLE_GAME; }
    bool hides_dan() override { return true; }
    bool allows_second_player_join() override { return false; }
    void draw_overlays() override;
    bool popup_open() override {
        return SongSelectScreen::popup_open() || (skills && skills->is_shown(get_current_ms())) ||
               picker.hovered_course(state, *player) >= 0;
    }
    fs::path bgm_override() override {
        const fs::path bgm = "Sounds/battle_select/bgm.ogg";
        return fs::exists(resolve_skin_path(bgm)) ? bgm : fs::path{};
    }
    void handle_input_selecting() override;
    void select_song(SongBox* song) override;
    std::optional<Screens> on_download_failed() override;

public:
    void on_screen_start() override;
    Screens on_screen_end(Screens next_screen) override;
    std::optional<Screens> update() override;
    void draw() override;
};

class BattleGameScreen : public GameScreen {
protected:
    // How one battle is fielded. The enso_battle mode fills this from the
    // network status; other modes (story) override battle_setup() to call
    // this screen up with their own enemy/HP/attack.
    struct Setup {
        int stage = 1;
        bool boss = false; // true only for boss battles (story normal enemies: false)
        int boss_hp = 0; // enemy HP (story: normal enemy and boss alike)
        int boss_hp_max = 0;
        int attack = 30;
        bool orbs = false;
        int best_power = -1;
        int moves = 1;
        bool hacchake = false;
        std::vector<int> skill_slots;
        // story mode: overlay draws this story enemy / Moko instead of
        // the enso_battle boss / partner ("enemy_cow" / "enemy_boss")
        std::string story_enemy;
        // story mode: chapter/scene background texture key
        // ("story/dialogue_bg_ch3" etc.); empty keeps enso stage art
        std::string story_background;
        int skill_damage = 0; // 0 = attack * BATTLE_SKILL_ATTACKS (enso)
        bool score_battle = false; // story final boss: score battle, no enemy HP / damage
        bool end_roll = false; // story end roll: bottom lane, no characters / HP / skills
    };
    virtual Setup battle_setup() const;
    // false: local battle only -- no status fetch, no result submission
    virtual bool records_battle() const { return true; }
    virtual void on_battle_note(const Note&, Judgments) {}
    // Drawn under the overlay front layer (end banner etc.), so HUD
    // text is covered by the closing curtain like everything else.
    virtual void draw_battle_hud() {}
    // Drawn over the overlay back layer, under the lanes (end roll
    // backgrounds + credits live here).
    virtual void draw_battle_back() {}
    void heal_boss(int amount);
    int boss_hp_value() const { return boss_hp; }
    int battle_power_value() const { return total_damage / 10; }
    int boss_hp_max_value() const { return boss_hp_max; }

private:
    std::optional<BattleOverlay> overlay;
    std::mt19937 rng{std::random_device{}()};

    int attack = 0;
    int difficulty = 0;
    int stage = 0;
    bool boss = false;
    int boss_hp = 0;
    int boss_hp_max = 0;
    bool orbs = false;
    int best_power = -1;
    int moves = 1;
    bool hacchake = false;
    std::deque<int> field;
    int enemy_hp = 0;
    int total_damage = 0;
    int skill_notes = 0;
    int skills_fired = 0;
    int rolls_seen = 0;
    double story_damage_carry = 0; // fractional story damage remainder
    int chests = 0;
    int orb_chests = 0;
    int kills = 0;
    std::optional<double> skill_lands_ms;
    std::vector<int> skill_slots;
    std::string story_enemy;
    std::string story_background;
    int skill_damage = 0;
    bool score_battle = false;
    bool end_roll = false;
    bool ended = false;
    bool gogo = false;

    bool overlay_active() const { return overlay && overlay->loaded(); }
    void start_battle();
    void announce_battle();
    void apply_overlay_layout();
    void on_note(const Note& note, Judgments judgment);
    void deal(int damage, bool skill = false);
    void pop_next();
    void update_battle();
    void submit_song();

protected:
    Screens select_screen() const override { return Screens::BATTLE_SELECT; }
    Screens result_screen() const override { return Screens::BATTLE_RESULT; }
    Modifiers get_player_modifiers(PlayerNum pn) override;

public:
    void initialize_chart(const fs::path& song) override;
    void on_screen_start() override;
    Screens on_screen_end(Screens next_screen) override;
    std::optional<Screens> update() override;
    void draw() override;
};

class BattleResultScreen : public ResultScreen {
    std::optional<BattleResultBoard> board;
    bool board_started = false;
    double opened_ms = 0;

protected:
    bool owns_back_key() const override { return board.has_value(); }
    Screens select_screen() const override { return Screens::BATTLE_SELECT; }
    bool run_failed() const override { return false; }
    double reveal_end_ms() override { return board ? 0.0 : ResultScreen::reveal_end_ms(); }
    void handle_input(double current_ms) override {
        if (!board) {
            ResultScreen::handle_input(current_ms);
        }
    }

public:
    void on_screen_start() override;
    Screens on_screen_end(Screens next_screen) override;
    std::optional<Screens> update() override;
    void draw() override;
};
