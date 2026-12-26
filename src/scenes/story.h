#pragma once

#include <memory>
#include <optional>
#include <random>
#include <string>

#include "../libs/cowtaiko_story.h"
#include "../libs/screen.h"
#include "../objects/game/ai_match.h"
#include "../objects/global/chara_3d.h"
#include "battle.h"

// Story mode chapter 1 prototype: map -> dialogue / shop / branch -> battle
// (enemy HP) -> next node. See docs/cowtaiko-story.md.
class StoryScreen : public Screen {
private:
    enum class State {
        Map,
        Dialogue,
        BattleIntro,
        Shop,
        Branch,
        BadEnd,
        SpecialEnd,
        Cleared,
    };

    State state = State::Map;

    // Scene transitions fade out to black, swap the scene at the darkest
    // point, then fade back in (user request).
    enum class FadePhase { None, Out, In };
    enum class Pending { None, EnterNode, Advance, Battle, ToBattleIntro, ToMap, ToCleared, ExitEntry };
    FadePhase fade_phase = FadePhase::None;
    Pending pending = Pending::None;
    int pending_next = -1;
    double fade_start_ms = 0;
    std::string current_bgm;
    void request_transition(Pending action, int next_id = -1);
    std::optional<Screens> run_pending();
    void update_bgm();
    void stop_bgm();
    size_t line_index = 0;
    // Map stage selection (left/right kat): cursor over unlocked nodes,
    // separate from save.node progress so cleared stages can be revisited
    // without rewinding progress.
    // Node ids can be negative (the prologue is -1), so the "none"
    // sentinel must be a value no node uses.
    static constexpr int NO_NODE = -1000000;
    int selected_node = NO_NODE;
    int active_node = NO_NODE; // node currently entered
    bool replaying = false;
    int choice = 0;
    int cleared_node = NO_NODE; // goal node shown on the cleared screen
    int shop_index = 0;
    bool auto_start_end_roll = false; // final boss stage 3 win -> end roll battle at once
    std::string message;
    std::string player_name;
    // The protagonist is Don-chan from the skin's existing Chara3D assets
    // (temporary: replace before publishing, see docs/cowtaiko-story.md).
    std::unique_ptr<Chara3D> hero;
    AnimIndex hero_anim = AnimIndex::DON_NORMAL;

    const cowtaiko::story::Node* current_node() const;
    void enter_node();
    void advance_to(int next_id);
    void apply_battle_result();
    std::optional<Screens> start_battle(const cowtaiko::story::Node& node);
    std::string speaker_name(const std::string& speaker) const;

    void draw_map();
    void draw_dialogue();
    void draw_battle_intro();
    // Cached for the battle-intro panel (parsed from the .tja once).
    std::string intro_song_title;
    int intro_song_level = -1;
    void draw_shop();
    void draw_branch();
    void draw_bad_end();
    void draw_special_end();
    void draw_cleared();
    void draw_hud();
    void draw_hero(float x, float y, float scale_mul, AnimIndex anim, bool mirror = false);

public:
    StoryScreen() : Screen("story") {}
    void on_screen_start() override;
    std::optional<Screens> update() override;
    void draw() override;
};

// One story battle: the enso_battle screen (BattleGameScreen) with the
// story enemy fielded as a single enemy (boss only on boss nodes).
// The final boss is a 2P score battle: player on the top lane, the
// AI shadow (autoplay + AIBrain, as in AI battle) on the bottom lane,
// decided by score instead of enemy HP. Win/lose is handed back
// through global_data.story_battle; the result screen is the map.
class StoryGameScreen : public BattleGameScreen {
private:
    bool ended = false;
    bool clock_held = false; // chart clock held until the transition fade finishes
    int good_count = 0;
    int ok_count = 0;
    int miss_count = 0;
    int prev_boss_hp = -1;
    double last_hit_se_ms = 0;
    double last_miss_se_ms = 0;
    // Final boss score battle: second chart parser + AI brain for the
    // shadow on the bottom lane.
    std::optional<SongParser> parser_2p;
    AIBrain ai_brain;
    std::mt19937 ai_rng{std::random_device{}()};
    bool score_battle() const { return global_data.story_battle.score_battle; }
    bool end_roll() const { return global_data.story_battle.end_roll; }

protected:
    Screens select_screen() const override { return Screens::STORY; }
    Screens result_screen() const override { return Screens::STORY; }
    Setup battle_setup() const override;
    Modifiers get_player_modifiers(PlayerNum pn) override;
    bool records_battle() const override { return false; }
    void on_battle_note(const Note& note, Judgments judgment) override;
    void draw_battle_hud() override;
    void draw_battle_back() override;
    void draw_players() override;
    void create_players() override;
    void release_chart_resources() override { parser_2p.reset(); }

public:
    StoryGameScreen() : BattleGameScreen() {}
    void initialize_chart(const fs::path& song) override;
    void on_screen_start() override;
    std::optional<Screens> update() override;
};
