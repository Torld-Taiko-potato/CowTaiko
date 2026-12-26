#pragma once

#include <filesystem>
#include <string>
#include <utility>
#include <vector>

namespace fs = std::filesystem;

// CowTaiko story mode (chapter 1 prototype).
//
// Chapter data lives in cowtaiko/story.json (song assignment per battle node,
// replaceable without rebuilding); when the file is missing or invalid the
// built-in chapter 1 below is used. Player progress is local only in
// cowtaiko-local/story-save.json. Cow coins themselves stay in the unlock
// module's player-data.json; this module only tracks story progress, level,
// items, the consecutive-loss count and collected bad ends.
//
// Design notes (docs/cowtaiko-story.md): the final boss is the player from
// another timeline; each side believes the other is the enemy. Chapter 1
// only foreshadows that. Bad ends are numbered for a collection list;
// bad end No.1 is losing 100 battles in a row in chapter 1.

namespace cowtaiko::story {

    enum class NodeType {
        Dialogue,
        Battle,
        Shop,
        Branch,
        Goal,
    };

    struct DialogueLine {
        std::string speaker; // "player" / "calf" / "villager" / "enemy" / free text
        std::string text;
    };

    struct Node {
        int id = 0;
        int chapter = 1;
        NodeType type = NodeType::Dialogue;
        std::string title;
        float map_x = 0.0f; // 0..1 across the map background
        float map_y = 0.0f;
        int next = -1; // next node id, -1 = chapter end
        // dialogue
        std::vector<DialogueLine> lines;
        std::vector<DialogueLine> win_lines; // battle: shown after victory
        // battle
        std::string enemy;
        bool boss = false;
        int enemy_hp = 300;
        std::string song; // .tja path, or a title/file-name fragment to search, or "" = auto-pick
        int difficulty = 1;
        // Win condition, set per battle in story.json "winCondition":
        //   {"type":"hp"}                       enemy HP reaches 0
        //   {"type":"hp_miss","maxMiss":20}     HP 0 and misses <= maxMiss
        //   {"type":"good","minGood":100}       GOOD count >= minGood (boss)
        // "label" overrides the panel text. Normal enemies default to
        // "hp"; bosses are given a separate condition in the data.
        std::string win_type = "hp";
        int win_max_miss = -1;
        int win_min_good = -1; // "good" / "hp_good" / "exam": GOOD judgments needed
        int win_max_ok = -1;   // "exam": OK judgments allowed
        int win_min_roll = -1; // "exam": drumroll hits needed
        std::string win_label;
        bool scripted_lose = false; // prologue: scripted loss, unless its hidden HP is drained (special ending)
        int exp_reward = 30;
        int coin_reward = 10;
        // branch: two choices, each jumps to a node id
        std::string choice_a;
        std::string choice_b;
        int next_a = -1;
        int next_b = -1;
        // branch routes that converge: when `next` was already visited,
        // advance goes to next_alt instead (chapter 2: warehouse / spring
        // in either order, then onward).
        int next_alt = -1;
        int milk_reward = 0;  // battle win: warm milk stock gained
        int charm_reward = 0; // battle win: cowbell charm stock gained
        // goal node: chapter cleared here, song unlocked in normal play
        int clear_chapter = 0;
        std::string unlock_song;
        std::string clear_text;
    };

    // All chapters' nodes in one list (ids unique across chapters);
    // each node carries its chapter number for the map / titles.
    struct Chapter {
        int number = 1;
        std::string title;
        std::vector<std::pair<int, std::string>> titles; // chapter -> title
        std::vector<Node> nodes;
        const Node* find(int id) const;
        int first_node() const;
        std::string title_for(int chapter_number) const;
    };

    struct SaveData {
        int chapter = 1;
        int node = 0; // current node id
        int level = 1;
        int exp = 0;
        int atk_bonus = 0;   // shop: permanent attack up count
        int exp_bonus = 0;   // shop: exp charm count
        int coin_bonus = 0;  // shop: coin charm count
        int milk = 0;        // shop: warm milk stock (next battle enemy HP -20%)
        int charm = 0;       // shop: cowbell charm stock (each has a 1-in-5 chance to negate enemy heal on miss)
        int lose_streak = 0; // consecutive battle losses; 100 = bad end No.1
        std::vector<int> bad_ends; // collected bad-end numbers
        std::vector<int> special_ends; // collected special-ending numbers
        bool chapter_cleared = false; // latest chapter cleared
        std::vector<int> cleared_chapters;
        std::vector<int> visited_nodes; // for converging branch routes
        bool final_reset = false; // final boss stage 2: fake data reset; picking the prologue advances to stage 3
    };

    // Loads cowtaiko/story.json when present, otherwise the built-in chapter.
    const Chapter& chapter();
    SaveData& save();
    bool load_save();
    bool store_save();
    // Tamper detection (cowtaiko_save_guard.h): true once a story save
    // with a bad "_checksum" was quarantined this session (sticky).
    // The edited values are not applied; tampered_save_snapshot() keeps
    // them readable for reference / final-boss staging, and
    // save_guard::tamper_record_for("story-save") has the raw JSON and
    // the .tampered quarantine path. nullptr when nothing was detected.
    bool save_tamper_detected();
    const SaveData* tampered_save_snapshot();
    void reset_save();
    bool is_chapter_cleared(int chapter_number);
    void mark_chapter_cleared(int chapter_number);

    int exp_for_next_level(int level);
    // Adds exp, returns how many levels were gained.
    int add_exp(int amount);
    // Damage one judged note deals at the current level/items.
    int note_damage(bool good, bool big);

    // Resolves a battle node's song to a .tja path: an existing path is used
    // as-is, a fragment is searched in the library folders, "" auto-picks a
    // deterministic chart. Returns empty when nothing playable was found.
    fs::path resolve_song(const Node& node, const std::vector<fs::path>& library_roots);

    // Effective win thresholds under a difficulty multiplier (easter
    // egg x2): GOOD needed scales up, the miss allowance scales down.
    int effective_win_min_good(const Node& node, int difficulty_multiplier);
    int effective_win_max_miss(const Node& node, int difficulty_multiplier);
    int effective_win_max_ok(const Node& node, int difficulty_multiplier);
    int effective_win_min_roll(const Node& node, int difficulty_multiplier);
    // Panel text for a battle node's win condition (win_label wins at x1).
    std::string win_condition_label(const Node& node, int difficulty_multiplier = 1);

} // namespace cowtaiko::story
