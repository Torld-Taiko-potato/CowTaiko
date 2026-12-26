#pragma once

#include <filesystem>
#include <functional>
#include <map>
#include <optional>
#include <string>
#include <vector>

namespace fs = std::filesystem;

// CowTaiko official-mode unlocks, Cow coins and titles.
//
// Definitions live in unlock.json: one in each official song folder, plus the
// bundled cowtaiko/unlock.json (sample / fallback). Player state is local only
// in cowtaiko-local/player-data.json (git-ignored, separate from scores.db).
// Format details: docs/cowtaiko-unlock.md.
//
// A chart with no definition is always playable. A chart with definitions is
// unlocked when ANY one of its conditions holds (OR):
//   clear     - the named song was cleared (official mode record)
//   fullcombo - the named song was full-comboed
//   dan       - the named dan course was passed
//   coin      - bought with Cow coins in song select (recorded permanently)
//   date      - today is inside the from/to period (temporary, event unlock)
// This header is free of gfx/config dependencies so the logic can be unit
// tested standalone (tools/cowtaiko_unlock_test.cpp). Drawing helpers are in
// cowtaiko_unlock_draw.h.

namespace cowtaiko {

    enum class UnlockConditionType {
        Clear,
        FullCombo,
        Dan,
        Coin,
        Date,
        Story,
    };

    struct UnlockCondition {
        UnlockConditionType type = UnlockConditionType::Clear;
        std::string song;       // clear / fullcombo target key ("*" = any song)
        int difficulty = -1;    // clear / fullcombo: minimum difficulty, -1 = any
        std::string dan;        // dan course title
        int price = 0;          // coin price
        std::string from;       // date period start, YYYY-MM-DD, empty = open
        std::string to;         // date period end, YYYY-MM-DD, empty = open
        int chapter = 0;       // story chapter that must be cleared
    };

    struct ChartUnlockDef {
        std::string song; // key matched against a song's candidate keys
        std::vector<UnlockCondition> conditions;
    };

    struct TitleDef {
        std::string id;
        std::string name;
        UnlockCondition condition;
    };

    struct PlayerUnlockData {
        int cow_coins = 0;
        std::vector<std::string> unlocked;                 // purchased chart keys
        std::map<std::string, int> cleared;                // song key -> max difficulty cleared
        std::map<std::string, int> full_combo;             // song key -> max difficulty full-comboed
        std::vector<std::string> dan_clears;               // dan course titles passed
        std::vector<int> story_clears;                     // story chapters cleared
        std::vector<std::string> titles;                   // earned title ids, in earning order
        std::string current_title;                         // title id shown in song select
    };

    // Coin awards for an official-mode play. Granted once per completed play
    // (main player only); replaying to farm coins is intended, so there is no
    // first-clear-only restriction. See docs/cowtaiko-unlock.md.
    inline constexpr int COIN_CLEAR = 10;
    inline constexpr int COIN_FULL_COMBO = 30;

    using UnlockLogFn = std::function<void(const std::string&)>;
    void unlock_set_log_fn(UnlockLogFn fn);

    // Loads definitions (official folders' unlock.json, then
    // cowtaiko/unlock.json) and player data. Safe to call repeatedly; song
    // select calls it on entry so hand-edited JSON takes effect.
    void unlock_init(const std::vector<fs::path>& official_paths);
    bool unlock_initialized();

    // Test hooks: point the module at fixture files instead of the defaults.
    void unlock_set_player_data_path(const fs::path& path);
    void unlock_load_definitions(const std::vector<fs::path>& unlock_json_files);
    void unlock_load_player_data();
    bool unlock_save_player_data();

    const PlayerUnlockData& unlock_player_data();
    // Tamper detection (cowtaiko_save_guard.h): true once a player-data
    // file with a bad "_checksum" was quarantined this session (sticky).
    // The edited values are not applied; tampered_player_data_snapshot()
    // keeps them readable for reference / final-boss staging, and
    // save_guard::tamper_record_for("player-data") has the raw JSON and
    // the .tampered quarantine path. nullptr when nothing was detected.
    bool player_data_tamper_detected();
    const PlayerUnlockData* tampered_player_data_snapshot();
    int cow_coins();
    // Adds (or spends, when negative) Cow coins and saves. Returns balance.
    int add_cow_coins(int delta);
    std::string current_title_name(); // "" when none earned / unknown id

    // Candidate keys identifying one song: path relative to its official root
    // (generic form), file name, parent folder name and title. Definitions and
    // clear records match on any of these, so authors can use whichever is
    // stable for their chart layout.
    std::vector<std::string> song_keys(const fs::path& song_path, const std::string& title,
                                       const std::vector<fs::path>& official_paths);

    // The definition applying to a song, if any.
    std::optional<ChartUnlockDef> unlock_def_for(const std::vector<std::string>& keys);
    bool condition_satisfied(const UnlockCondition& cond, const std::string& today);
    bool is_unlocked(const std::vector<std::string>& keys, const std::string& today);
    bool is_locked(const std::vector<std::string>& keys, const std::string& today);
    // Human-readable condition list for the lock pill / notifications.
    std::string describe_conditions(const ChartUnlockDef& def);
    std::string today_string(); // local date, YYYY-MM-DD

    enum class PurchaseResult {
        Purchased,
        NotForSale,     // no coin condition on this chart
        AlreadyUnlocked,
        NotEnoughCoins,
    };
    PurchaseResult purchase(const std::vector<std::string>& keys, const std::string& today);

    struct GrantInfo {
        int amount = 0; // coins granted by the play (0 = no clear)
        int balance = 0;
        std::vector<std::string> new_titles; // title names earned by the play
    };
    // Records an official-mode result: clear / full-combo keys, coin award and
    // any titles the new records earn. Saves player data.
    GrantInfo record_official_result(const std::vector<std::string>& keys, int difficulty, bool cleared,
                                     bool full_combo);
    // Records a dan pass (any mode) and returns newly earned title names.
    std::vector<std::string> record_dan_clear(const std::string& dan_title);
    // Records a story chapter clear (unlocks story-condition charts
    // and titles); returns newly earned title names.
    std::vector<std::string> record_story_clear(int chapter);
    // Earns every title whose condition now holds; returns the new names.
    std::vector<std::string> check_titles(const std::string& today);
    // The most recent grant, for the result screen. Consumed on read.
    std::optional<GrantInfo> take_last_grant();

} // namespace cowtaiko
