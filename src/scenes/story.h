#pragma once

#include <memory>
#include <optional>
#include <string>

#include "../libs/cowtaiko_story.h"
#include "../libs/screen.h"
#include "../objects/global/chara_3d.h"
#include "battle.h"

// Story mode chapter 1 prototype: map -> dialogue / shop / branch -> battle
// (enemy HP) -> next node. See docs/cowtaiko-story.md.
class StoryScreen : public Screen {
private:
    enum class State {
        Map,
        Dialogue,
        Shop,
        Branch,
        BadEnd,
        Cleared,
    };

    State state = State::Map;
    size_t line_index = 0;
    int choice = 0;
    int shop_index = 0;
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
    void draw_shop();
    void draw_branch();
    void draw_bad_end();
    void draw_cleared();
    void draw_hud();
    void draw_hero(float x, float y, float scale_mul, AnimIndex anim);

public:
    StoryScreen() : Screen("story") {}
    void on_screen_start() override;
    std::optional<Screens> update() override;
    void draw() override;
};

// One story battle: the enso_battle screen (BattleGameScreen) with the
// story enemy fielded as its boss. Win/lose is handed back through
// global_data.story_battle; the result screen is the story map itself.
class StoryGameScreen : public BattleGameScreen {
private:
    bool ended = false;

protected:
    Screens select_screen() const override { return Screens::STORY; }
    Screens result_screen() const override { return Screens::STORY; }
    Setup battle_setup() const override;
    bool records_battle() const override { return false; }
    void on_battle_note(const Note& note, Judgments judgment) override;

public:
    StoryGameScreen() : BattleGameScreen() {}
    void initialize_chart(const fs::path& song) override;
    void on_screen_start() override;
    std::optional<Screens> update() override;
    void draw() override;
};
