#pragma once

#include <optional>
#include <string>

#include "../libs/cowtaiko_story.h"
#include "../libs/screen.h"
#include "game.h"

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

public:
    StoryScreen() : Screen("story") {}
    void on_screen_start() override;
    std::optional<Screens> update() override;
    void draw() override;
};

// One story battle: the normal game screen plus an enemy with HP that
// judged notes damage. Win/lose is handed back through
// global_data.story_battle; the result screen is the story map itself.
class StoryGameScreen : public GameScreen {
private:
    int enemy_hp = 0;
    int enemy_hp_max = 1;
    int rolls_seen = 0;
    bool ended = false;

    void on_note(const Note& note, Judgments judgment);

protected:
    Screens select_screen() const override { return Screens::STORY; }
    Screens result_screen() const override { return Screens::STORY; }

public:
    StoryGameScreen() : GameScreen("game") {}
    void initialize_chart(const fs::path& song) override;
    void on_screen_start() override;
    std::optional<Screens> update() override;
    void draw() override;
};
