// Standalone checks for the CowTaiko unlock / coin / title logic.
// Build (MSYS2 MINGW64, from the repo root):
//   c++ -std=c++23 -I .cmake-deps/rapidjson-src/include
//       tools/cowtaiko_unlock_test.cpp src/libs/cowtaiko_unlock.cpp
//       -o /tmp/cowtaiko_unlock_test
#include <cstdio>
#include <filesystem>
#include <fstream>
#include <string>
#include <vector>

#include "../src/libs/cowtaiko_unlock.h"

namespace fs = std::filesystem;
using namespace cowtaiko;

static int failures = 0;

static void check(bool ok, const char* what) {
    std::printf("%s %s\n", ok ? "ok  " : "FAIL", what);
    if (!ok) {
        failures++;
    }
}

int main() {
    const fs::path dir = fs::temp_directory_path() / "cowtaiko-unlock-test";
    fs::remove_all(dir);
    fs::create_directories(dir / "official" / "genre" / "target");
    const fs::path unlock_json = dir / "official" / "unlock.json";
    {
        std::ofstream out(unlock_json);
        out << R"({
          "charts": [
            {"song": "locked-clear.tja", "conditions": [{"type": "clear", "song": "target.tja"}]},
            {"song": "locked-fc.tja", "conditions": [{"type": "fullcombo", "song": "target.tja", "difficulty": 3}]},
            {"song": "locked-dan.tja", "conditions": [{"type": "dan", "dan": "五段"}]},
            {"song": "locked-coin.tja", "conditions": [{"type": "coin", "price": 25}]},
            {"song": "locked-date.tja", "conditions": [{"type": "date", "from": "2026-12-24", "to": "2027-01-03"}]},
            {"song": "locked-or.tja", "conditions": [{"type": "coin", "price": 999},
                                                     {"type": "clear", "song": "*"}]}
          ],
          "titles": [
            {"id": "first_clear", "name": "はじめの一歩", "condition": {"type": "clear", "song": "*"}},
            {"id": "dan5", "name": "五段合格", "condition": {"type": "dan", "dan": "五段"}}
          ]
        })";
    }
    unlock_set_log_fn([](const std::string& line) { std::printf("  log: %s\n", line.c_str()); });
    unlock_set_player_data_path(dir / "player-data.json");
    unlock_load_definitions({unlock_json});
    unlock_load_player_data();

    const std::string today = "2026-12-26";
    auto keys = [](const char* name) { return std::vector<std::string>{name}; };

    check(is_unlocked(keys("no-def.tja"), today), "chart without definition is playable");
    check(is_locked(keys("locked-clear.tja"), today), "clear condition locks before clear");
    check(is_locked(keys("locked-fc.tja"), today), "fullcombo condition locks before FC");
    check(is_locked(keys("locked-dan.tja"), today), "dan condition locks before pass");
    check(is_locked(keys("locked-coin.tja"), today), "coin condition locks before purchase");
    check(is_unlocked(keys("locked-date.tja"), today), "date condition unlocks inside period");
    check(is_locked(keys("locked-date.tja"), "2027-01-04"), "date condition locks after period");
    check(is_locked(keys("locked-date.tja"), "2026-12-23"), "date condition locks before period");

    // song_keys: relative path / file name / folder / title all match
    const auto target_keys = song_keys(dir / "official" / "genre" / "target" / "target.tja", "Target Song",
                                       {dir / "official"});
    check(target_keys.size() == 4, "song_keys yields relpath, filename, folder, title");

    // failed play: no coins, no record
    GrantInfo grant = record_official_result(target_keys, 3, false, false);
    check(grant.amount == 0 && cow_coins() == 0, "failed play grants no coins");
    check(is_locked(keys("locked-clear.tja"), today), "failed play does not satisfy clear");

    // clear (not FC) on oni: +10, clear condition satisfied, FC not, title earned
    grant = record_official_result(target_keys, 3, true, false);
    check(grant.amount == COIN_CLEAR && cow_coins() == 10, "clear grants 10 coins");
    check(is_unlocked(keys("locked-clear.tja"), today), "clear condition satisfied after clear");
    check(is_locked(keys("locked-fc.tja"), today), "fullcombo condition still locked after plain clear");
    check(grant.new_titles.size() == 1 && current_title_name() == "はじめの一歩", "first-clear title earned");
    check(is_unlocked(keys("locked-or.tja"), today), "OR conditions: clear side unlocks");

    // purchase with insufficient coins, then farm a full combo (+30) and buy
    check(purchase(keys("locked-coin.tja"), today) == PurchaseResult::NotEnoughCoins,
          "purchase refused when balance is short");
    grant = record_official_result(target_keys, 3, true, true);
    check(grant.amount == COIN_FULL_COMBO && cow_coins() == 40, "full combo grants 30 coins");
    check(is_unlocked(keys("locked-fc.tja"), today), "fullcombo condition satisfied after FC on oni");
    check(purchase(keys("locked-coin.tja"), today) == PurchaseResult::Purchased, "purchase succeeds");
    check(cow_coins() == 15, "purchase deducts the price");
    check(is_unlocked(keys("locked-coin.tja"), today), "purchased chart is unlocked");
    check(purchase(keys("locked-coin.tja"), today) == PurchaseResult::AlreadyUnlocked,
          "re-purchase is a no-op");
    check(purchase(keys("locked-dan.tja"), today) == PurchaseResult::NotForSale,
          "non-coin chart is not for sale");

    // dan pass unlocks and earns its title
    const auto dan_titles = record_dan_clear("五段");
    check(is_unlocked(keys("locked-dan.tja"), today), "dan condition satisfied after pass");
    check(dan_titles.size() == 1 && current_title_name() == "五段合格", "dan title earned and shown");

    // persistence round-trip
    unlock_load_player_data();
    check(cow_coins() == 15, "coins survive save/load");
    check(is_unlocked(keys("locked-coin.tja"), today), "purchase survives save/load");
    check(is_unlocked(keys("locked-clear.tja"), today), "clear record survives save/load");
    check(is_unlocked(keys("locked-dan.tja"), today), "dan record survives save/load");
    check(current_title_name() == "五段合格", "current title survives save/load");

    std::printf(failures == 0 ? "ALL PASS\n" : "%d FAILURES\n", failures);
    return failures == 0 ? 0 : 1;
}
