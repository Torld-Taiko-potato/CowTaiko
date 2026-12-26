#include "cowpack.h"
#include "cowtaiko_save_guard.h"
#include "cowtaiko_unlock.h"

#include <algorithm>
#include <cstdio>
#include <ctime>
#include <fstream>
#include <sstream>

#include <rapidjson/document.h>
#include <rapidjson/prettywriter.h>
#include <rapidjson/stringbuffer.h>

namespace cowtaiko {

    namespace {

        std::vector<ChartUnlockDef> g_chart_defs;
        std::vector<TitleDef> g_title_defs;
        PlayerUnlockData g_player;
        // Parsed values from a tampered player-data.json, kept for
        // reference only (final-boss staging); never applied. Sticky.
        std::optional<PlayerUnlockData> g_tampered_player;
        fs::path g_player_data_path = fs::path("cowtaiko-local") / "player-data.json";
        bool g_initialized = false;
        std::optional<GrantInfo> g_last_grant;
        UnlockLogFn g_log_fn;

        void log_line(const std::string& line) {
            if (g_log_fn) {
                g_log_fn(line);
            } else {
                std::fprintf(stderr, "%s\n", line.c_str());
            }
        }

        std::string read_file(const fs::path& path) {
            std::ifstream in(path, std::ios::binary);
            if (!in) {
                return {};
            }
            std::ostringstream ss;
            ss << in.rdbuf();
            return ss.str();
        }

        std::string json_string(const rapidjson::Value& obj, const char* key) {
            auto it = obj.FindMember(key);
            if (it != obj.MemberEnd() && it->value.IsString()) {
                return it->value.GetString();
            }
            return {};
        }

        int json_int(const rapidjson::Value& obj, const char* key, int fallback) {
            auto it = obj.FindMember(key);
            if (it != obj.MemberEnd() && it->value.IsInt()) {
                return it->value.GetInt();
            }
            return fallback;
        }

        std::optional<UnlockCondition> parse_condition(const rapidjson::Value& value, const fs::path& source) {
            if (!value.IsObject()) {
                return std::nullopt;
            }
            const std::string type = json_string(value, "type");
            UnlockCondition cond;
            if (type == "clear") {
                cond.type = UnlockConditionType::Clear;
            } else if (type == "fullcombo") {
                cond.type = UnlockConditionType::FullCombo;
            } else if (type == "dan") {
                cond.type = UnlockConditionType::Dan;
            } else if (type == "coin") {
                cond.type = UnlockConditionType::Coin;
            } else if (type == "date") {
                cond.type = UnlockConditionType::Date;
            } else if (type == "story") {
                cond.type = UnlockConditionType::Story;
            } else {
                log_line("CowTaiko unlock: unknown condition type '" + type + "' in " + source.string() +
                         ", ignoring");
                return std::nullopt;
            }
            cond.song = json_string(value, "song");
            cond.difficulty = json_int(value, "difficulty", -1);
            cond.dan = json_string(value, "dan");
            cond.price = json_int(value, "price", 0);
            cond.from = json_string(value, "from");
            cond.to = json_string(value, "to");
            cond.chapter = json_int(value, "chapter", 0);
            return cond;
        }

        void load_definitions_file(const fs::path& path) {
            const std::string text = read_file(path);
            if (text.empty()) {
                return;
            }
            rapidjson::Document doc;
            doc.Parse(text.c_str());
            if (doc.HasParseError() || !doc.IsObject()) {
                log_line("CowTaiko unlock: could not parse " + path.string() + ", ignoring");
                return;
            }
            if (auto it = doc.FindMember("charts"); it != doc.MemberEnd() && it->value.IsArray()) {
                for (const auto& entry : it->value.GetArray()) {
                    if (!entry.IsObject()) {
                        continue;
                    }
                    ChartUnlockDef def;
                    def.song = json_string(entry, "song");
                    if (def.song.empty()) {
                        def.song = json_string(entry, "title");
                    }
                    if (auto conds = entry.FindMember("conditions");
                        conds != entry.MemberEnd() && conds->value.IsArray()) {
                        for (const auto& c : conds->value.GetArray()) {
                            if (auto cond = parse_condition(c, path)) {
                                def.conditions.push_back(*cond);
                            }
                        }
                    } else if (auto cond = entry.FindMember("condition"); cond != entry.MemberEnd()) {
                        if (auto parsed = parse_condition(cond->value, path)) {
                            def.conditions.push_back(*parsed);
                        }
                    }
                    if (def.song.empty() || def.conditions.empty()) {
                        log_line("CowTaiko unlock: chart entry without song/conditions in " + path.string() +
                                 ", ignoring");
                        continue;
                    }
                    // A later file redefining the same song replaces the earlier one,
                    // so cowtaiko/unlock.json can override an official folder's entry.
                    std::erase_if(g_chart_defs, [&](const ChartUnlockDef& d) { return d.song == def.song; });
                    g_chart_defs.push_back(std::move(def));
                }
            }
            if (auto it = doc.FindMember("titles"); it != doc.MemberEnd() && it->value.IsArray()) {
                for (const auto& entry : it->value.GetArray()) {
                    if (!entry.IsObject()) {
                        continue;
                    }
                    TitleDef def;
                    def.id = json_string(entry, "id");
                    def.name = json_string(entry, "name");
                    auto cond = entry.FindMember("condition");
                    if (def.id.empty() || def.name.empty() || cond == entry.MemberEnd()) {
                        log_line("CowTaiko unlock: title entry without id/name/condition in " + path.string() +
                                 ", ignoring");
                        continue;
                    }
                    auto parsed = parse_condition(cond->value, path);
                    if (!parsed) {
                        continue;
                    }
                    if (parsed->type == UnlockConditionType::Coin) {
                        log_line("CowTaiko unlock: title '" + def.id +
                                 "' uses a coin condition, which titles cannot; ignoring");
                        continue;
                    }
                    def.condition = *parsed;
                    std::erase_if(g_title_defs, [&](const TitleDef& d) { return d.id == def.id; });
                    g_title_defs.push_back(std::move(def));
                }
            }
        }

        bool record_matches(const std::map<std::string, int>& records, const UnlockCondition& cond) {
            if (cond.song == "*") {
                if (cond.difficulty < 0) {
                    return !records.empty();
                }
                return std::ranges::any_of(records, [&](const auto& kv) { return kv.second >= cond.difficulty; });
            }
            auto it = records.find(cond.song);
            return it != records.end() && (cond.difficulty < 0 || it->second >= cond.difficulty);
        }

        const char* difficulty_name(int difficulty) {
            switch (difficulty) {
            case 0:
                return "かんたん";
            case 1:
                return "ふつう";
            case 2:
                return "むずかしい";
            case 3:
                return "おに";
            case 4:
                return "おに裏";
            default:
                return "";
            }
        }

        std::string describe_condition(const UnlockCondition& cond) {
            switch (cond.type) {
            case UnlockConditionType::Clear:
            case UnlockConditionType::FullCombo: {
                const bool fc = cond.type == UnlockConditionType::FullCombo;
                std::string text = cond.song == "*" ? "どれか1曲" : "「" + cond.song + "」";
                if (cond.difficulty >= 0) {
                    text += std::string("（") + difficulty_name(cond.difficulty) + "以上）";
                }
                text += fc ? "をフルコンボ" : "をクリア";
                return text;
            }
            case UnlockConditionType::Dan:
                return "段位「" + cond.dan + "」に合格";
            case UnlockConditionType::Coin:
                return std::to_string(cond.price) + " Cowコインで購入 [F7]";
            case UnlockConditionType::Story:
                return "ストーリー第" + std::to_string(cond.chapter) + "章をクリア";
            case UnlockConditionType::Date: {
                std::string text = "期間限定";
                if (!cond.from.empty() || !cond.to.empty()) {
                    text += "（" + (cond.from.empty() ? std::string("〜") : cond.from) + "〜" +
                            (cond.to.empty() ? std::string("") : cond.to) + "）";
                }
                return text;
            }
            }
            return {};
        }

    } // namespace

    void unlock_set_log_fn(UnlockLogFn fn) {
        g_log_fn = std::move(fn);
    }

    void unlock_set_player_data_path(const fs::path& path) {
        g_player_data_path = path;
    }

    void unlock_load_definitions(const std::vector<fs::path>& unlock_json_files) {
        g_chart_defs.clear();
        g_title_defs.clear();
        for (const fs::path& file : unlock_json_files) {
            load_definitions_file(file);
        }
        log_line("CowTaiko unlock: " + std::to_string(g_chart_defs.size()) + " chart definitions, " +
                 std::to_string(g_title_defs.size()) + " title definitions");
    }

    namespace {

        // Field extraction shared by unlock_load_player_data and the
        // tamper snapshot. Raw values as written.
        void parse_player_fields(const rapidjson::Document& doc, PlayerUnlockData& out) {
            out = PlayerUnlockData{};
            out.cow_coins = std::max(0, json_int(doc, "cowCoins", 0));
            auto read_strings = [&](const char* key, std::vector<std::string>& values) {
                auto it = doc.FindMember(key);
                if (it != doc.MemberEnd() && it->value.IsArray()) {
                    for (const auto& v : it->value.GetArray()) {
                        if (v.IsString()) {
                            values.emplace_back(v.GetString());
                        }
                    }
                }
            };
            auto read_records = [&](const char* key, std::map<std::string, int>& values) {
                auto it = doc.FindMember(key);
                if (it != doc.MemberEnd() && it->value.IsObject()) {
                    for (const auto& member : it->value.GetObject()) {
                        if (member.value.IsInt()) {
                            values[member.name.GetString()] = member.value.GetInt();
                        }
                    }
                }
            };
            read_strings("unlocked", out.unlocked);
            read_records("cleared", out.cleared);
            read_records("fullCombo", out.full_combo);
            read_strings("danClears", out.dan_clears);
            {
                auto it = doc.FindMember("storyClears");
                if (it != doc.MemberEnd() && it->value.IsArray()) {
                    for (const auto& v : it->value.GetArray()) {
                        if (v.IsInt()) out.story_clears.push_back(v.GetInt());
                    }
                }
            }
            read_strings("titles", out.titles);
            out.current_title = json_string(doc, "currentTitle");
        }

    } // namespace

    void unlock_load_player_data() {
        g_player = PlayerUnlockData{};
        const std::string text = read_file(g_player_data_path);
        if (text.empty()) {
            return;
        }
        // Checksum gate (cowtaiko_save_guard.h): a legacy file without
        // "_checksum" is accepted and gains one on the next save; a
        // mismatched checksum is never applied -- the file is
        // quarantined to player-data.json.tampered and its values kept
        // only as a snapshot for reference / final-boss staging. The
        // flag/snapshot are sticky across later clean loads.
        if (save_guard::verify("player-data", text) == save_guard::VerifyResult::Tampered) {
            rapidjson::Document doc;
            if (!doc.Parse(text.c_str()).HasParseError() && doc.IsObject()) {
                PlayerUnlockData snapshot;
                parse_player_fields(doc, snapshot);
                g_tampered_player = snapshot;
            }
            const auto& record = save_guard::record_tamper("player-data", g_player_data_path, text);
            log_line("CowTaiko unlock: player data checksum mismatch, quarantined to " +
                     record.quarantine_path.string() + "; starting from empty player data");
            return;
        }
        rapidjson::Document doc;
        doc.Parse(text.c_str());
        if (doc.HasParseError() || !doc.IsObject()) {
            log_line("CowTaiko unlock: could not parse " + g_player_data_path.string() +
                     ", starting from empty player data (file left untouched until next save)");
            return;
        }
        parse_player_fields(doc, g_player);
    }

    bool player_data_tamper_detected() {
        return save_guard::tamper_record_for("player-data") != nullptr;
    }

    const PlayerUnlockData* tampered_player_data_snapshot() {
        return g_tampered_player ? &*g_tampered_player : nullptr;
    }

    bool unlock_save_player_data() {
        rapidjson::Document doc(rapidjson::kObjectType);
        auto& alloc = doc.GetAllocator();
        auto add_strings = [&](const char* key, const std::vector<std::string>& values) {
            rapidjson::Value array(rapidjson::kArrayType);
            for (const std::string& v : values) {
                array.PushBack(rapidjson::Value(v.c_str(), alloc), alloc);
            }
            doc.AddMember(rapidjson::Value(key, alloc), array, alloc);
        };
        auto add_records = [&](const char* key, const std::map<std::string, int>& values) {
            rapidjson::Value object(rapidjson::kObjectType);
            for (const auto& [k, v] : values) {
                object.AddMember(rapidjson::Value(k.c_str(), alloc), rapidjson::Value(v), alloc);
            }
            doc.AddMember(rapidjson::Value(key, alloc), object, alloc);
        };
        doc.AddMember("version", 1, alloc);
        doc.AddMember("cowCoins", g_player.cow_coins, alloc);
        add_strings("unlocked", g_player.unlocked);
        add_records("cleared", g_player.cleared);
        add_records("fullCombo", g_player.full_combo);
        add_strings("danClears", g_player.dan_clears);
        {
            rapidjson::Value array(rapidjson::kArrayType);
            for (const int chapter : g_player.story_clears) {
                array.PushBack(rapidjson::Value(chapter), alloc);
            }
            doc.AddMember("storyClears", array, alloc);
        }
        add_strings("titles", g_player.titles);
        doc.AddMember("currentTitle", rapidjson::Value(g_player.current_title.c_str(), alloc), alloc);

        rapidjson::StringBuffer buffer;
        rapidjson::PrettyWriter<rapidjson::StringBuffer> writer(buffer);
        doc.Accept(writer);

        std::error_code ec;
        if (g_player_data_path.has_parent_path()) {
            fs::create_directories(g_player_data_path.parent_path(), ec);
        }
        // Write-then-rename so a crash mid-save cannot truncate the only copy.
        const fs::path tmp = g_player_data_path.string() + ".tmp";
        {
            std::ofstream out(tmp, std::ios::binary | std::ios::trunc);
            if (!out) {
                log_line("CowTaiko unlock: could not write " + tmp.string());
                return false;
            }
            const std::string signed_text = save_guard::sign("player-data", buffer.GetString());
            out << (signed_text.empty() ? buffer.GetString() : signed_text.c_str()) << "\n";
        }
        fs::rename(tmp, g_player_data_path, ec);
        if (ec) {
            // rename over an existing file can fail on some filesystems; fall back.
            fs::remove(g_player_data_path, ec);
            ec.clear();
            fs::rename(tmp, g_player_data_path, ec);
        }
        if (ec) {
            log_line("CowTaiko unlock: could not save " + g_player_data_path.string() + ": " + ec.message());
            return false;
        }
        return true;
    }

    void unlock_init(const std::vector<fs::path>& official_paths) {
        std::vector<fs::path> files;
        for (const fs::path& root : official_paths) {
            if (!root.empty()) {
                files.push_back(root / "unlock.json");
            }
        }
        files.push_back(fs::path("cowtaiko") / "unlock.json");
        unlock_load_definitions(files);
        unlock_load_player_data();
        g_initialized = true;
        log_line("CowTaiko unlock: player data loaded (Cow coins " + std::to_string(g_player.cow_coins) +
                 ", titles " + std::to_string(g_player.titles.size()) + ") from " + g_player_data_path.string());
    }

    bool unlock_initialized() {
        return g_initialized;
    }

    const PlayerUnlockData& unlock_player_data() {
        return g_player;
    }

    int cow_coins() {
        return g_player.cow_coins;
    }

    int add_cow_coins(int delta) {
        g_player.cow_coins = std::max(0, g_player.cow_coins + delta);
        unlock_save_player_data();
        return g_player.cow_coins;
    }

    std::string current_title_name() {
        for (const TitleDef& def : g_title_defs) {
            if (def.id == g_player.current_title) {
                return def.name;
            }
        }
        return {};
    }

    std::vector<std::string> song_keys(const fs::path& song_path, const std::string& title,
                                       const std::vector<fs::path>& official_paths) {
        std::vector<std::string> keys;
        auto add = [&](std::string key) {
            if (!key.empty() && !std::ranges::contains(keys, key)) {
                keys.push_back(std::move(key));
            }
        };
        const fs::path normalized = song_path.lexically_normal();
        for (const fs::path& root : official_paths) {
            if (root.empty()) {
                continue;
            }
            std::error_code ec;
            const fs::path rel = fs::relative(normalized, root.lexically_normal(), ec);
            if (!ec && !rel.empty() && *rel.begin() != "..") {
                add(rel.generic_string());
            }
        }
        add(normalized.filename().generic_string());
        add(normalized.parent_path().filename().generic_string());
        // .cowpack charts: also match on the entry inside the pack
        // ("song folder/song.tja"), its folder, and the pack file name, so
        // unlock.json can name a packed chart the same ways as a loose one.
        if (const auto virtual_path = cowpack::parse_virtual_path(song_path)) {
            add(virtual_path->entry);
            const size_t slash = virtual_path->entry.rfind('/');
            if (slash != std::string::npos) {
                add(virtual_path->entry.substr(0, slash));
                const size_t parent_slash = virtual_path->entry.rfind('/', slash - 1);
                add(virtual_path->entry.substr(parent_slash == std::string::npos ? 0 : parent_slash + 1,
                                               slash - (parent_slash == std::string::npos ? 0 : parent_slash + 1)));
            }
            add(virtual_path->pack.filename().generic_string());
            add(virtual_path->pack.stem().generic_string());
        }
        add(title);
        return keys;
    }

    std::optional<ChartUnlockDef> unlock_def_for(const std::vector<std::string>& keys) {
        for (const ChartUnlockDef& def : g_chart_defs) {
            if (std::ranges::contains(keys, def.song)) {
                return def;
            }
        }
        return std::nullopt;
    }

    bool condition_satisfied(const UnlockCondition& cond, const std::string& today) {
        switch (cond.type) {
        case UnlockConditionType::Clear:
            return record_matches(g_player.cleared, cond);
        case UnlockConditionType::FullCombo:
            return record_matches(g_player.full_combo, cond);
        case UnlockConditionType::Dan:
            return std::ranges::contains(g_player.dan_clears, cond.dan);
        case UnlockConditionType::Coin:
            return false; // satisfied only by purchase, which records the chart key
        case UnlockConditionType::Date:
            return (cond.from.empty() || today >= cond.from) && (cond.to.empty() || today <= cond.to);
        case UnlockConditionType::Story:
            return std::ranges::contains(g_player.story_clears, cond.chapter);
        }
        return false;
    }

    bool is_unlocked(const std::vector<std::string>& keys, const std::string& today) {
        const auto def = unlock_def_for(keys);
        if (!def) {
            return true;
        }
        if (std::ranges::contains(g_player.unlocked, def->song)) {
            return true;
        }
        return std::ranges::any_of(def->conditions,
                                   [&](const UnlockCondition& cond) { return condition_satisfied(cond, today); });
    }

    bool is_locked(const std::vector<std::string>& keys, const std::string& today) {
        return !is_unlocked(keys, today);
    }

    std::string describe_conditions(const ChartUnlockDef& def) {
        std::string text;
        for (const UnlockCondition& cond : def.conditions) {
            if (!text.empty()) {
                text += " / ";
            }
            text += describe_condition(cond);
        }
        return text;
    }

    std::string today_string() {
        const std::time_t now = std::time(nullptr);
        std::tm local{};
#ifdef _WIN32
        localtime_s(&local, &now);
#else
        localtime_r(&now, &local);
#endif
        char buffer[16];
        std::strftime(buffer, sizeof(buffer), "%Y-%m-%d", &local);
        return buffer;
    }

    PurchaseResult purchase(const std::vector<std::string>& keys, const std::string& today) {
        const auto def = unlock_def_for(keys);
        if (!def || is_unlocked(keys, today)) {
            return PurchaseResult::AlreadyUnlocked;
        }
        const auto coin = std::ranges::find_if(
            def->conditions, [](const UnlockCondition& cond) { return cond.type == UnlockConditionType::Coin; });
        if (coin == def->conditions.end()) {
            return PurchaseResult::NotForSale;
        }
        if (g_player.cow_coins < coin->price) {
            return PurchaseResult::NotEnoughCoins;
        }
        g_player.cow_coins -= coin->price;
        g_player.unlocked.push_back(def->song);
        unlock_save_player_data();
        log_line("CowTaiko unlock: purchased '" + def->song + "' for " + std::to_string(coin->price) +
                 " Cow coins (balance " + std::to_string(g_player.cow_coins) + ")");
        return PurchaseResult::Purchased;
    }

    std::vector<std::string> check_titles(const std::string& today) {
        std::vector<std::string> earned;
        for (const TitleDef& def : g_title_defs) {
            if (std::ranges::contains(g_player.titles, def.id)) {
                continue;
            }
            if (condition_satisfied(def.condition, today)) {
                g_player.titles.push_back(def.id);
                g_player.current_title = def.id; // newest title is the one shown
                earned.push_back(def.name);
                log_line("CowTaiko unlock: title earned '" + def.name + "' (" + def.id + ")");
            }
        }
        if (!earned.empty()) {
            unlock_save_player_data();
        }
        return earned;
    }

    GrantInfo record_official_result(const std::vector<std::string>& keys, int difficulty, bool cleared,
                                     bool full_combo) {
        GrantInfo grant;
        grant.balance = g_player.cow_coins;
        if (cleared) {
            for (const std::string& key : keys) {
                int& best = g_player.cleared[key];
                best = std::max(best, difficulty);
                if (full_combo) {
                    int& fc_best = g_player.full_combo[key];
                    fc_best = std::max(fc_best, difficulty);
                }
            }
            grant.amount = full_combo ? COIN_FULL_COMBO : COIN_CLEAR;
            g_player.cow_coins += grant.amount;
            grant.balance = g_player.cow_coins;
        }
        unlock_save_player_data();
        grant.new_titles = check_titles(today_string());
        g_last_grant = grant;
        log_line("CowTaiko unlock: official result recorded (cleared=" + std::string(cleared ? "yes" : "no") +
                 ", full combo=" + std::string(full_combo ? "yes" : "no") + ", coins +" +
                 std::to_string(grant.amount) + ", balance " + std::to_string(grant.balance) + ")");
        return grant;
    }

    std::vector<std::string> record_dan_clear(const std::string& dan_title) {
        if (!dan_title.empty() && !std::ranges::contains(g_player.dan_clears, dan_title)) {
            g_player.dan_clears.push_back(dan_title);
            unlock_save_player_data();
            log_line("CowTaiko unlock: dan clear recorded '" + dan_title + "'");
        }
        return check_titles(today_string());
    }

    std::vector<std::string> record_story_clear(int chapter) {
        if (chapter > 0 && !std::ranges::contains(g_player.story_clears, chapter)) {
            g_player.story_clears.push_back(chapter);
            unlock_save_player_data();
            log_line("CowTaiko unlock: story chapter " + std::to_string(chapter) + " clear recorded");
        }
        return check_titles(today_string());
    }

    std::optional<GrantInfo> take_last_grant() {
        std::optional<GrantInfo> grant = g_last_grant;
        g_last_grant.reset();
        return grant;
    }

} // namespace cowtaiko
