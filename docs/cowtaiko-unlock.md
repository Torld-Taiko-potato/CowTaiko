# CowTaiko 解禁・Cowコイン・称号

公式モード（F6で切替）の譜面解禁、Cowコイン、称号の仕様。
実装は `src/libs/cowtaiko_unlock.h/.cpp`（判定ロジック）と
`src/libs/cowtaiko_unlock_draw.h/.cpp`（選曲・リザルト画面の表示）。
スキンは触らず、モード表示と同じコード側オーバーレイで描く。

## 定義ファイル unlock.json

次の順に読み、同じ曲／称号idの定義は後のファイルが上書きする。

1. 公式フォルダ（config.toml の `official_path`）直下の `unlock.json`
2. `cowtaiko/unlock.json`（同梱サンプル。実曲名に差し替えて使う）

公式譜面リポジトリ（taiko-charts）側で配る場合は、譜面と一緒に
公式フォルダ直下へ `unlock.json` を置く想定。

```json
{
  "charts": [
    { "song": "genre/song/song.tja",
      "conditions": [{ "type": "clear", "song": "target.tja" }] },
    { "song": "song2.tja",
      "conditions": [{ "type": "fullcombo", "song": "target.tja", "difficulty": 3 }] },
    { "song": "song3.tja",
      "conditions": [{ "type": "dan", "dan": "五段" }] },
    { "song": "song4.tja",
      "conditions": [{ "type": "coin", "price": 100 }] },
    { "song": "song5.tja",
      "conditions": [{ "type": "date", "from": "2026-12-24", "to": "2027-01-03" }] }
  ],
  "titles": [
    { "id": "first_clear", "name": "はじめの一歩",
      "condition": { "type": "clear", "song": "*" } }
  ]
}
```

- 定義の無い曲は常に遊べる。定義のある曲は、条件の**どれか1つ**を
  満たせば解禁（OR）。`conditions` の代わりに単体の `condition` も可。
- 曲の指定（`song`）は次のどれでも一致する: 公式フォルダからの相対パス
  （`genre/song/song.tja` 形式）、ファイル名、親フォルダ名、曲名
  （`title` キーでも指定可）。クリア記録も同じキー群で保存するので、
  条件側の対象曲指定も同じ書き方が使える。
- 条件タイプ:
  - `clear`: 対象曲をクリア（公式モードでの記録のみ）。`song: "*"` は
    どれか1曲。`difficulty`（0=かんたん〜3=おに、4=おに裏）を付けると
    その難易度以上でのクリアが必要。
  - `fullcombo`: 対象曲をフルコンボ（不可0）。`difficulty` 同上。
  - `dan`: 段位名（`dan`）に合格。モードを問わず合格を記録するので、
    創作段位の合格を条件にもできる。
  - `coin`: `price` Cowコインで購入。選曲画面でロック曲にカーソルを
    合わせて **F7** で購入し、恒久解禁として記録される。
  - `date`: `from`〜`to`（YYYY-MM-DD、どちらか省略可）の期間中だけ
    遊べる期間限定解禁。期間を過ぎると再びロックされる（記録は残らない）。
  - `story`: ストーリーの第`chapter`章をクリア。公式モード以外
    （創作譜面の通常選曲）でもこの条件の曲だけはロックされる。
    例: ハッピーシンセサイザ (Cover) は第1章クリアで解禁。
- 称号（`titles`）は `id` / `name` / 単体 `condition`。`coin` 条件は
  称号には使えない。条件を満たすと自動で取得し、最新取得の称号が
  公式モード選曲画面の左上（モード表示の下）にコイン所持数と並んで出る。
  既存のネームプレート称号（scores.db の PlayerData.title）は上書きしない。

## プレイヤーデータ

`cowtaiko-local/player-data.json` にローカル保存する（git管理外フォルダ。
scores.db / config.toml とは別ファイルで競合しない）。書き込みは
一時ファイル経由の rename で、保存途中のクラッシュで壊れない。

```json
{
  "version": 1,
  "cowCoins": 0,
  "unlocked": ["購入で解禁した曲キー"],
  "cleared": { "曲キー": 最高クリア難易度 },
  "fullCombo": { "曲キー": 最高フルコン難易度 },
  "danClears": ["合格した段位名"],
  "titles": ["取得した称号id（取得順）"],
  "currentTitle": "表示中の称号id"
}
```

## Cowコインの付与

公式モードで曲をクリアすると **10**、フルコンボで **30** 付与する
（リザルト画面に「Cowコイン +○○（所持 △△）」を表示）。
未クリアは0。創作／ESEモードでは付与もクリア記録もしない。

二重付与の検討結果: 付与は `GameScreen::save_score` 内で、メイン
プレイヤーの分だけ・1プレイにつき1回だけ行う（`end_song` の
`score_saved` ガード、オートプレイ／リプレイ／ポーズ使用時は対象外）。
同じ曲を繰り返し遊んでコインを稼ぐのは購入解禁の想定ループなので、
初回クリア限定にはしていない。

## 選曲画面の挙動（公式モードのみ）

- ロック曲にカーソルを合わせると画面下部に
  「ロック中: 条件…」を表示する。左上にコイン所持数と称号。
- ロック曲でドン（決定）を押しても難易度選択に入らず、条件を通知する。
  タッチ決定・タイムアウト自動選択でも開始できない
  （タイムアウトはロック曲を避けて別の曲へ移る）。
- コイン条件の曲は F7 で購入。残高不足・購入不可は通知する。

## 単体確認

`tools/cowtaiko_unlock_test.cpp` が判定ロジックだけを検証する
（clear / fullcombo / dan / coin / date、購入、コイン付与額、称号取得、
保存・再読込）。MSYS2 MINGW64 で:

```sh
c++ -std=c++23 -I .cmake-deps/rapidjson-src/include \
    tools/cowtaiko_unlock_test.cpp src/libs/cowtaiko_unlock.cpp \
    -o /tmp/cowtaiko_unlock_test && /tmp/cowtaiko_unlock_test
```
