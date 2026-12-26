#include "cowtaiko_story.h"

#include <optional>

#include "cowtaiko_save_guard.h"

#include <algorithm>
#include <cstdio>
#include <fstream>
#include <sstream>

#include <rapidjson/document.h>
#include <rapidjson/prettywriter.h>
#include <rapidjson/stringbuffer.h>

namespace cowtaiko::story {

    namespace {

        Chapter g_chapter;
        bool g_chapter_loaded = false;
        SaveData g_save;
        bool g_save_loaded = false;
        // Parsed values from a tampered save, kept for reference only
        // (final-boss staging); never applied to g_save. Sticky.
        std::optional<SaveData> g_tampered_save;

        std::string read_file(const fs::path& path) {
            std::ifstream in(path, std::ios::binary);
            if (!in) {
                return {};
            }
            std::ostringstream ss;
            ss << in.rdbuf();
            return ss.str();
        }

        // cowtaiko/ and cowtaiko-local/ sit next to the working directory in
        // the usual layout, but the exe also runs from build/bin: walk up.
        fs::path find_up(const fs::path& relative) {
            fs::path dir = fs::current_path();
            for (int i = 0; i < 4; ++i) {
                const fs::path candidate = dir / relative;
                std::error_code ec;
                if (fs::exists(candidate, ec)) {
                    return candidate;
                }
                if (!dir.has_parent_path() || dir.parent_path() == dir) {
                    break;
                }
                dir = dir.parent_path();
            }
            return relative;
        }

        fs::path save_path() {
            const fs::path found = find_up(fs::path("cowtaiko-local") / "story-save.json");
            if (found.is_absolute()) {
                return found;
            }
            // first save: put it beside the unlock player data when that exists
            const fs::path local = find_up("cowtaiko-local");
            if (local.is_absolute()) {
                return local / "story-save.json";
            }
            return found;
        }

        std::string json_string(const rapidjson::Value& obj, const char* key, const std::string& fallback = {}) {
            auto it = obj.FindMember(key);
            if (it != obj.MemberEnd() && it->value.IsString()) {
                return it->value.GetString();
            }
            return fallback;
        }

        int json_int(const rapidjson::Value& obj, const char* key, int fallback) {
            auto it = obj.FindMember(key);
            if (it != obj.MemberEnd() && it->value.IsInt()) {
                return it->value.GetInt();
            }
            return fallback;
        }

        float json_float(const rapidjson::Value& obj, const char* key, float fallback) {
            auto it = obj.FindMember(key);
            if (it != obj.MemberEnd() && it->value.IsNumber()) {
                return static_cast<float>(it->value.GetDouble());
            }
            return fallback;
        }

        bool json_bool(const rapidjson::Value& obj, const char* key, bool fallback) {
            auto it = obj.FindMember(key);
            if (it != obj.MemberEnd() && it->value.IsBool()) {
                return it->value.GetBool();
            }
            return fallback;
        }

        NodeType node_type(const std::string& name) {
            if (name == "battle") {
                return NodeType::Battle;
            }
            if (name == "shop") {
                return NodeType::Shop;
            }
            if (name == "branch") {
                return NodeType::Branch;
            }
            if (name == "goal") {
                return NodeType::Goal;
            }
            return NodeType::Dialogue;
        }

        bool parse_chapter(const std::string& text, Chapter& out) {
            rapidjson::Document doc;
            if (doc.Parse(text.c_str()).HasParseError() || !doc.IsObject()) {
                return false;
            }
            // {"chapters":[{chapter,title,nodes}, ...]} or the old
            // single-chapter {chapter,title,nodes} shape.
            std::vector<const rapidjson::Value*> chapter_docs;
            auto chapters_it = doc.FindMember("chapters");
            if (chapters_it != doc.MemberEnd() && chapters_it->value.IsArray()) {
                for (const auto& value : chapters_it->value.GetArray()) {
                    if (value.IsObject()) {
                        chapter_docs.push_back(&value);
                    }
                }
            } else {
                chapter_docs.push_back(&doc);
            }
            Chapter chapter;
            for (const rapidjson::Value* chapter_doc : chapter_docs) {
                auto nodes_it = chapter_doc->FindMember("nodes");
                if (nodes_it == chapter_doc->MemberEnd() || !nodes_it->value.IsArray()) {
                    continue;
                }
                const int number = json_int(*chapter_doc, "chapter", 1);
                const std::string title = json_string(*chapter_doc, "title", "第1章");
                if (chapter.titles.empty()) {
                    chapter.number = number;
                    chapter.title = title;
                }
                chapter.titles.push_back({number, title});
                for (const auto& value : nodes_it->value.GetArray()) {
                    if (!value.IsObject()) {
                        continue;
                    }
                    Node node;
                    node.chapter = number;
                    node.id = json_int(value, "id", static_cast<int>(chapter.nodes.size()));
                    node.type = node_type(json_string(value, "type", "dialogue"));
                    node.title = json_string(value, "title");
                    node.map_x = json_float(value, "mapX", 0.1f);
                    node.map_y = json_float(value, "mapY", 0.8f);
                    node.next = json_int(value, "next", -1);
                    node.next_alt = json_int(value, "nextAlt", -1);
                    node.enemy = json_string(value, "enemy");
                    node.boss = json_bool(value, "boss", false);
                    node.scripted_lose = json_bool(value, "scriptedLose", false);
                    node.enemy_hp = json_int(value, "enemyHp", 300);
                    node.song = json_string(value, "song");
                    node.difficulty = json_int(value, "difficulty", 1);
                    auto win_it2 = value.FindMember("winCondition");
                    if (win_it2 != value.MemberEnd() && win_it2->value.IsObject()) {
                        node.win_type = json_string(win_it2->value, "type", node.win_type);
                        node.win_max_miss = json_int(win_it2->value, "maxMiss", node.win_max_miss);
                        node.win_min_good = json_int(win_it2->value, "minGood", node.win_min_good);
                        node.win_max_ok = json_int(win_it2->value, "maxOk", node.win_max_ok);
                        node.win_min_roll = json_int(win_it2->value, "minRoll", node.win_min_roll);
                        node.win_label = json_string(win_it2->value, "label");
                    }
                    node.exp_reward = json_int(value, "exp", 30);
                    node.coin_reward = json_int(value, "coins", 10);
                    node.milk_reward = json_int(value, "milkReward", 0);
                    node.charm_reward = json_int(value, "charmReward", 0);
                    node.clear_chapter = json_int(value, "clearChapter", 0);
                    node.unlock_song = json_string(value, "unlockSong");
                    node.clear_text = json_string(value, "clearText");
                    node.choice_a = json_string(value, "choiceA");
                    node.choice_b = json_string(value, "choiceB");
                    node.next_a = json_int(value, "nextA", -1);
                    node.next_b = json_int(value, "nextB", -1);
                    auto win_it = value.FindMember("winLines");
                    if (win_it != value.MemberEnd() && win_it->value.IsArray()) {
                        for (const auto& line : win_it->value.GetArray()) {
                            if (line.IsObject()) {
                                node.win_lines.push_back(
                                    {json_string(line, "speaker", "モコ"), json_string(line, "text")});
                            }
                        }
                    }
                    auto lines_it = value.FindMember("lines");
                    if (lines_it != value.MemberEnd() && lines_it->value.IsArray()) {
                        for (const auto& line : lines_it->value.GetArray()) {
                            if (line.IsObject()) {
                                node.lines.push_back(
                                    {json_string(line, "speaker", "calf"), json_string(line, "text")});
                            }
                        }
                    }
                    chapter.nodes.push_back(std::move(node));
                }
            }
            if (chapter.nodes.empty()) {
                return false;
            }
            out = std::move(chapter);
            return true;
        }

        Chapter builtin_chapter() {
            Chapter chapter;
            chapter.number = 1;
            chapter.title = "第1章　奪われた朝の音";
            chapter.titles.push_back({1, chapter.title});
            {
                // Prologue tutorial battle: a scripted loss against the
                // black shadow, before chapter 1 proper.
                Node node;
                node.id = -1;
                node.type = NodeType::Battle;
                node.title = "プロローグ　音を奪う影";
                node.map_x = 0.04f; node.map_y = 0.62f; node.next = 0;
                node.enemy = "黒い影"; node.boss = true; node.scripted_lose = true;
                node.enemy_hp = 20000; node.difficulty = 3;
                node.song = "cowtaiko/story-songs/Zetsubo e no Toccata/Zetsubo e no Toccata.tja";
                node.win_type = "lose"; node.win_label = "？？？";
                node.exp_reward = 0; node.coin_reward = 0;
                node.lines = {{"ナレーション", "牛の国モーランド。音は、みんなの宝物だった"}, {"player", "あれれ？　太鼓の音が消えていくドン…！"}, {"黒い影", "音は、いただく"}, {"player", "待つドン！　音を返すドン！"}, {"ナレーション", "ドンとカッで演奏しよう。良・可で敵にダメージ！"}, {"ナレーション", "必殺技ゲージがたまると、大きなダメージだよ"}, {"黒い影", "では、演奏で勝負だ"}};
                node.win_lines = {{"player", "うう…音、全部持っていかれちゃったドン…"}, {"黒い影", "まだ、始まったばかりだ"}, {"モコ", "モー！　だいじょうぶモー！？"}, {"player", "きみはだれドン？"}, {"モコ", "ぼく、モコ。村の子牛だモー"}, {"モコ", "音を取り戻す旅、一緒に行こうモー！"}};
                chapter.nodes.push_back(std::move(node));
            }
            {
                Node node;
                node.id = 0;
                node.type = NodeType::Battle;
                node.title = "地点1 モー村はずれの牧草原";
                node.map_x = 0.08f; node.map_y = 0.86f; node.next = 1;
                node.enemy = "偵察兵ムート"; node.boss = false;
                node.enemy_hp = 100; node.difficulty = 2; node.song = "cowtaiko/story-songs/Natsumatsuri/Natsumatsuri Jitterin Jinn.tja";
                node.exp_reward = 30; node.coin_reward = 20;
                node.lines = {{"モコ", "モー！　だれかいるモー！"}, {"モコ", "ぼく、モコ。村の子牛だモー"}, {"player", "太鼓の音が聞こえないドンね…"}, {"モコ", "音、ぜんぶ消えちゃったモー"}, {"モコ", "村の鐘も、鳴らなくなったモー"}, {"player", "太鼓を叩けば、音は戻るドンかな？"}, {"モコ", "うん！　いっしょに行こうモー！"}, {"ムート", "へいへい、音ちょうだい"}};
                node.win_lines = {{"ムート", "うわー！　音が返ってきたモー！"}, {"モコ", "やった！　太鼓、すごいモー！"}, {"player", "よーし、村に行くドン！"}, {"モコ", "モー村はあっちモー！"}};
                chapter.nodes.push_back(std::move(node));
            }
            {
                Node node;
                node.id = 1;
                node.type = NodeType::Dialogue;
                node.title = "地点2 モー村広場";
                node.map_x = 0.26f; node.map_y = 0.74f; node.next = 2;
                node.lines = {{"モー村長", "あら、旅のお客さん"}, {"モー村長", "うちの村、音が消えてねえ"}, {"player", "音奪軍団のしわざドンか！？"}, {"モー村長", "鐘の音まで持って行かれたよ"}, {"ウシオ", "（小さく）モー……出ない……"}, {"モコ", "村長！　太鼓の人が来たモー！"}, {"モー村長", "その太鼓で、助けておくれ"}, {"player", "まかせるドン！　どんどん叩くドン！"}, {"モー村長", "店で準備もできるよ"}, {"モー村長", "Cowコインで買えるんだ"}, {"モコ", "ぼく、店の前で待ってるモー！"}};
                chapter.nodes.push_back(std::move(node));
            }
            {
                Node node;
                node.id = 2;
                node.type = NodeType::Shop;
                node.title = "モー用品店";
                node.map_x = 0.4f; node.map_y = 0.84f; node.next = 3;
                chapter.nodes.push_back(std::move(node));
            }
            {
                Node node;
                node.id = 3;
                node.type = NodeType::Dialogue;
                node.title = "地点2 モー村広場";
                node.map_x = 0.48f; node.map_y = 0.72f; node.next = 4;
                node.lines = {{"モー村長", "鐘は牛鈴の丘に運ばれたよ"}, {"player", "取り戻しに行くドン！"}, {"モコ", "ぼくも行くモー！"}};
                chapter.nodes.push_back(std::move(node));
            }
            {
                Node node;
                node.id = 4;
                node.type = NodeType::Battle;
                node.title = "地点3 牛鈴の丘";
                node.map_x = 0.6f; node.map_y = 0.6f; node.next = 5;
                node.enemy = "ムートと兵士たち"; node.boss = false;
                node.enemy_hp = 180; node.difficulty = 2; node.song = "cowtaiko/story-songs/Sotsu Omeshiki/Sotsu Omeshiki.tja";
                node.exp_reward = 60; node.coin_reward = 50;
                node.lines = {{"兵士", "この鐘、軍団の宝物庫へ！"}, {"モコ", "村の鐘だモー！　返してモー！"}, {"player", "音はみんなのものドン！"}, {"兵士", "返してほしければ、演奏で勝負！"}};
                node.win_lines = {{"兵士", "鐘の音が……戻ってきた！"}, {"モコ", "チン！　いい音モー！"}, {"player", "この音が村に戻るドンね！"}, {"兵士", "軍団には言わないでモー……"}, {"モコ", "店でお守り買おうモー！"}};
                chapter.nodes.push_back(std::move(node));
            }
            {
                Node node;
                node.id = 5;
                node.type = NodeType::Battle;
                node.title = "地点4 静まり返った森の入口";
                node.map_x = 0.72f; node.map_y = 0.7f; node.next = 6;
                node.enemy = "ムート（再戦）"; node.boss = false;
                node.enemy_hp = 250; node.difficulty = 2; node.song = "cowtaiko/story-songs/Minuet/Minuet.tja";
                node.exp_reward = 80; node.coin_reward = 70;
                node.lines = {{"モコ", "森、しーんとしてるモー……"}, {"player", "こわかったら、後ろにいるドン！"}, {"モコ", "やだ！　ぼくも戦うモー！"}, {"モコ", "おなかは、すいたモー"}, {"player", "勝ったら、たくさん食べるドン！"}, {"ムート", "また会ったね！　今度は負けないモー！"}};
                node.win_lines = {{"ムート", "音って、返されるとうれしいんだね……"}, {"モコ", "ほら！　森の音、戻ったモー！"}, {"player", "よーし、塔の前まで行くドン！"}, {"ムート", "将軍は塔の奥だモー。気をつけて！"}};
                chapter.nodes.push_back(std::move(node));
            }
            {
                Node node;
                node.id = 6;
                node.type = NodeType::Battle;
                node.title = "地点5 奪われた鐘の塔前";
                node.map_x = 0.84f; node.map_y = 0.56f; node.next = 7;
                node.enemy = "グルモー将軍"; node.boss = true;
                node.enemy_hp = 400; node.difficulty = 3; node.song = "cowtaiko/story-songs/HappySynthesizer/ハッピーシンセサイザ (Cover).tja";
                node.win_type = "good"; node.win_min_good = 100;
                node.exp_reward = 150; node.coin_reward = 150;
                node.lines = {{"モコ", "瓶の中、音がいっぱいモー！"}, {"player", "全部、村の音ドン！"}, {"グルモー将軍", "止まれ！　そこまでだ！"}, {"グルモー将軍", "静寂作戦は、もうすぐ完成だ！"}, {"player", "音を返すドン！　今すぐドン！"}, {"グルモー将軍", "演奏で勝てば、返してやる！"}, {"モコ", "主人公、がんばってモー！"}};
                node.win_lines = {{"グルモー将軍", "ぐぬぬ……こんな音だったとは……"}, {"グルモー将軍", "音は、返してやる。持って行け！"}, {"モコ", "やった！　村の音が戻るモー！"}, {"player", "ありがとうドン！　…でも、なんで奪ったドン？"}, {"グルモー将軍", "命令だ。黒い影様の命令だ"}, {"グルモー将軍", "詳しいことは、わからん"}, {"モコ", "黒い影……だれモー？"}, {"player", "次の場所で調べるドン！"}};
                chapter.nodes.push_back(std::move(node));
            }
            {
                Node node;
                node.id = 7;
                node.type = NodeType::Goal;
                node.title = "地点6 モー村広場";
                node.map_x = 0.94f; node.map_y = 0.78f; node.next = -1;
                node.lines = {{"モー村長", "鐘の音が戻ったよ！"}, {"ウシオ", "モー！　声が出るモー！"}, {"村人", "ありがとう！　旅のお客さん！"}, {"モコ", "村のみんな、うれしそうモー！"}, {"player", "やったドン！　よかったドン！"}, {"モー村長", "次の音は、森の奥だそうだよ"}, {"モー村長", "子牛たちの声が消えているんだ"}, {"player", "行くドン、モコ！"}, {"モコ", "うん！　次もいっしょモー！"}, {"黒い影", "任せて……か"}};
                chapter.nodes.push_back(std::move(node));
            }
            return chapter;
        }

    } // namespace

    const Node* Chapter::find(int id) const {
        for (const Node& node : nodes) {
            if (node.id == id) {
                return &node;
            }
        }
        return nullptr;
    }

    int Chapter::first_node() const {
        return nodes.empty() ? 0 : nodes.front().id;
    }

    std::string Chapter::title_for(int chapter_number) const {
        for (const auto& entry : titles) {
            if (entry.first == chapter_number) {
                return entry.second;
            }
        }
        return title;
    }

    bool is_chapter_cleared(int chapter_number) {
        const SaveData& data = save();
        return std::find(data.cleared_chapters.begin(), data.cleared_chapters.end(),
                         chapter_number) != data.cleared_chapters.end();
    }

    void mark_chapter_cleared(int chapter_number) {
        if (chapter_number > 0 && !is_chapter_cleared(chapter_number)) {
            g_save.cleared_chapters.push_back(chapter_number);
        }
    }

    const Chapter& chapter() {
        if (!g_chapter_loaded) {
            g_chapter_loaded = true;
            const fs::path file = find_up(fs::path("cowtaiko") / "story.json");
            const std::string text = read_file(file);
            if (text.empty() || !parse_chapter(text, g_chapter)) {
                g_chapter = builtin_chapter();
            }
        }
        return g_chapter;
    }

    SaveData& save() {
        if (!g_save_loaded) {
            load_save();
        }
        return g_save;
    }

    namespace {

        // Field extraction shared by load_save and the tamper snapshot.
        // Raw values as written; chapter/node fix-ups live in load_save.
        void parse_save_fields(const rapidjson::Document& doc, SaveData& out) {
            out = SaveData{};
            out.chapter = json_int(doc, "chapter", 1);
            out.node = json_int(doc, "node", chapter().first_node());
            out.level = std::max(1, json_int(doc, "level", 1));
            out.exp = std::max(0, json_int(doc, "exp", 0));
            out.atk_bonus = std::max(0, json_int(doc, "atkBonus", 0));
            out.exp_bonus = std::max(0, json_int(doc, "expBonus", 0));
            out.coin_bonus = std::max(0, json_int(doc, "coinBonus", 0));
            out.milk = std::max(0, json_int(doc, "milk", 0));
            out.charm = std::max(0, json_int(doc, "charm", 0));
            out.lose_streak = std::max(0, json_int(doc, "loseStreak", 0));
            out.chapter_cleared = json_bool(doc, "chapterCleared", false);
            out.final_reset = json_bool(doc, "finalReset", false);
            auto read_ints = [&](const char* key, std::vector<int>& values) {
                auto it = doc.FindMember(key);
                if (it != doc.MemberEnd() && it->value.IsArray()) {
                    for (const auto& value : it->value.GetArray()) {
                        if (value.IsInt()) {
                            values.push_back(value.GetInt());
                        }
                    }
                }
            };
            read_ints("badEnds", out.bad_ends);
            read_ints("specialEnds", out.special_ends);
            read_ints("clearedChapters", out.cleared_chapters);
            read_ints("visitedNodes", out.visited_nodes);
        }

    } // namespace

    bool load_save() {
        g_save_loaded = true;
        const fs::path path = save_path();
        const std::string text = read_file(path);
        if (text.empty()) {
            g_save = SaveData{};
            g_save.node = chapter().first_node();
            return false;
        }
        // Checksum gate (cowtaiko_save_guard.h): a legacy save without
        // "_checksum" is accepted and gains one on the next store_save;
        // a mismatched checksum is never applied -- the file is
        // quarantined to story-save.json.tampered and its values kept
        // only as a snapshot for reference / final-boss staging.
        if (save_guard::verify("story-save", text) == save_guard::VerifyResult::Tampered) {
            rapidjson::Document doc;
            if (!doc.Parse(text.c_str()).HasParseError() && doc.IsObject()) {
                SaveData snapshot;
                parse_save_fields(doc, snapshot);
                g_tampered_save = snapshot;
            }
            const auto& record = save_guard::record_tamper("story-save", path, text);
            std::fprintf(stderr,
                         "CowTaiko story: save checksum mismatch, quarantined to %s; starting fresh\n",
                         record.quarantine_path.string().c_str());
            g_save = SaveData{};
            g_save.node = chapter().first_node();
            return false;
        }
        rapidjson::Document doc;
        if (doc.Parse(text.c_str()).HasParseError() || !doc.IsObject()) {
            g_save = SaveData{};
            g_save.node = chapter().first_node();
            return false;
        }
        parse_save_fields(doc, g_save);
        if (!chapter().find(g_save.node)) {
            g_save.node = chapter().first_node();
        }
        // Saves from before chapter 2 existed: chapterCleared meant
        // chapter 1 done, sitting on its goal node. Record the clear
        // and step into the next chapter when there is one.
        if (g_save.chapter_cleared && g_save.cleared_chapters.empty()) {
            g_save.cleared_chapters.push_back(g_save.chapter);
        }
        if (const Node* node = chapter().find(g_save.node)) {
            g_save.chapter = node->chapter;
            if (node->type == NodeType::Goal && node->next >= 0 &&
                is_chapter_cleared(node->clear_chapter > 0 ? node->clear_chapter
                                                           : node->chapter)) {
                if (const Node* next = chapter().find(node->next)) {
                    g_save.node = next->id;
                    g_save.chapter = next->chapter;
                    g_save.chapter_cleared = false;
                }
            }
        }
        return true;
    }

    bool save_tamper_detected() {
        return save_guard::tamper_record_for("story-save") != nullptr;
    }

    const SaveData* tampered_save_snapshot() {
        return g_tampered_save ? &*g_tampered_save : nullptr;
    }

    bool store_save() {
        rapidjson::Document doc;
        doc.SetObject();
        auto& alloc = doc.GetAllocator();
        doc.AddMember("chapter", g_save.chapter, alloc);
        doc.AddMember("node", g_save.node, alloc);
        doc.AddMember("level", g_save.level, alloc);
        doc.AddMember("exp", g_save.exp, alloc);
        doc.AddMember("atkBonus", g_save.atk_bonus, alloc);
        doc.AddMember("expBonus", g_save.exp_bonus, alloc);
        doc.AddMember("coinBonus", g_save.coin_bonus, alloc);
        doc.AddMember("milk", g_save.milk, alloc);
        doc.AddMember("charm", g_save.charm, alloc);
        doc.AddMember("loseStreak", g_save.lose_streak, alloc);
        doc.AddMember("chapterCleared", g_save.chapter_cleared, alloc);
        doc.AddMember("finalReset", g_save.final_reset, alloc);
        rapidjson::Value bad(rapidjson::kArrayType);
        for (const int number : g_save.bad_ends) {
            bad.PushBack(number, alloc);
        }
        doc.AddMember("badEnds", bad, alloc);
        rapidjson::Value special(rapidjson::kArrayType);
        for (const int number : g_save.special_ends) {
            special.PushBack(number, alloc);
        }
        doc.AddMember("specialEnds", special, alloc);
        rapidjson::Value cleared(rapidjson::kArrayType);
        for (const int number : g_save.cleared_chapters) {
            cleared.PushBack(number, alloc);
        }
        doc.AddMember("clearedChapters", cleared, alloc);
        rapidjson::Value visited(rapidjson::kArrayType);
        for (const int id : g_save.visited_nodes) {
            visited.PushBack(id, alloc);
        }
        doc.AddMember("visitedNodes", visited, alloc);

        rapidjson::StringBuffer buffer;
        rapidjson::PrettyWriter<rapidjson::StringBuffer> writer(buffer);
        doc.Accept(writer);

        const fs::path path = save_path();
        std::error_code ec;
        if (path.has_parent_path()) {
            fs::create_directories(path.parent_path(), ec);
        }
        std::ofstream out(path, std::ios::binary | std::ios::trunc);
        if (!out) {
            std::fprintf(stderr, "CowTaiko story: cannot write save %s\n", path.string().c_str());
            return false;
        }
        const std::string signed_text = save_guard::sign("story-save", buffer.GetString());
        out << (signed_text.empty() ? buffer.GetString() : signed_text.c_str()) << "\n";
        return static_cast<bool>(out);
    }

    void reset_save() {
        const std::vector<int> bad_ends = g_save.bad_ends;
        const std::vector<int> special_ends = g_save.special_ends;
        g_save = SaveData{};
        g_save.node = chapter().first_node();
        g_save.bad_ends = bad_ends; // collected bad ends survive a restart
        g_save.special_ends = special_ends;
        store_save();
    }

    int exp_for_next_level(int level) {
        return 100 * std::max(1, level);
    }

    int add_exp(int amount) {
        int gained = 0;
        g_save.exp += std::max(0, amount);
        while (g_save.exp >= exp_for_next_level(g_save.level)) {
            g_save.exp -= exp_for_next_level(g_save.level);
            ++g_save.level;
            ++gained;
        }
        return gained;
    }

    int note_damage(bool good, bool big) {
        const int base = good ? 12 : 6;
        return base + (g_save.level - 1) * 2 + g_save.atk_bonus * 3 + (big ? 6 : 0);
    }

    fs::path resolve_song(const Node& node, const std::vector<fs::path>& library_roots) {
        std::error_code ec;
        if (!node.song.empty()) {
            const fs::path direct(node.song);
            if (fs::exists(direct, ec)) {
                return direct;
            }
            const fs::path beside = find_up(direct);
            if (beside.is_absolute() && fs::exists(beside, ec)) {
                return beside;
            }
        }
        std::vector<fs::path> charts;
        for (const fs::path& root : library_roots) {
            if (!fs::is_directory(root, ec)) {
                continue;
            }
            for (const auto& entry : fs::recursive_directory_iterator(root, ec)) {
                if (entry.is_regular_file(ec) && entry.path().extension() == ".tja") {
                    charts.push_back(entry.path());
                }
            }
        }
        std::sort(charts.begin(), charts.end());
        if (!node.song.empty()) {
            for (const fs::path& chart : charts) {
                if (chart.filename().string().find(node.song) != std::string::npos ||
                    chart.parent_path().filename().string().find(node.song) != std::string::npos) {
                    return chart;
                }
            }
        }
        if (charts.empty()) {
            return {};
        }
        // Deterministic auto-pick so each battle node gets a stable chart.
        const size_t index = static_cast<size_t>(std::abs(node.id * 7 + node.difficulty)) % charts.size();
        return charts[index];
    }

    int effective_win_min_good(const Node& node, int difficulty_multiplier) {
        return node.win_min_good < 0 ? -1
                                     : node.win_min_good * std::max(1, difficulty_multiplier);
    }

    int effective_win_max_miss(const Node& node, int difficulty_multiplier) {
        return node.win_max_miss < 0 ? -1
                                     : node.win_max_miss / std::max(1, difficulty_multiplier);
    }

    int effective_win_max_ok(const Node& node, int difficulty_multiplier) {
        return node.win_max_ok < 0 ? -1
                                   : node.win_max_ok / std::max(1, difficulty_multiplier);
    }

    int effective_win_min_roll(const Node& node, int difficulty_multiplier) {
        return node.win_min_roll < 0 ? -1
                                     : node.win_min_roll * std::max(1, difficulty_multiplier);
    }

    std::string win_condition_label(const Node& node, int difficulty_multiplier) {
        if (!node.win_label.empty() && difficulty_multiplier <= 1) {
            return node.win_label;
        }
        if (node.win_type == "lose" || node.scripted_lose) {
            return "？？？";
        }
        if (node.win_type == "good" && node.win_min_good >= 0) {
            return "良を" + std::to_string(effective_win_min_good(node, difficulty_multiplier)) + "個以上出して完奏！";
        }
        if (node.win_type == "hp_good" && node.win_min_good >= 0) {
            return "敵のHPを0にして、良を" + std::to_string(effective_win_min_good(node, difficulty_multiplier)) + "個以上出して完奏！";
        }
        if (node.win_type == "exam") {
            // Combined boss exam: every set limit must hold at song end
            // (maxOk / maxMiss / minRoll / minGood in story.json).
            std::string label;
            auto add = [&](const std::string& part) {
                if (!label.empty()) label += "・";
                label += part;
            };
            if (node.win_max_ok >= 0) add("可" + std::to_string(effective_win_max_ok(node, difficulty_multiplier)) + "以下");
            if (node.win_max_miss >= 0) add("不可" + std::to_string(effective_win_max_miss(node, difficulty_multiplier)) + "以下");
            if (node.win_min_roll >= 0) add("連打" + std::to_string(effective_win_min_roll(node, difficulty_multiplier)) + "打以上");
            if (node.win_min_good >= 0) add("良" + std::to_string(effective_win_min_good(node, difficulty_multiplier)) + "個以上");
            return label + "で完奏！";
        }
        if (node.win_type == "hp_miss" && node.win_max_miss >= 0) {
            return "敵のHPを0にして、不可" + std::to_string(effective_win_max_miss(node, difficulty_multiplier)) + "以下で完奏！";
        }
        return "敵のHPを0にして完奏！";
    }

} // namespace cowtaiko::story
