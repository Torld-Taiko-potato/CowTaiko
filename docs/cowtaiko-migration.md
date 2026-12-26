# CowTaiko 移行メモ（YataiDONベース）

2026-12-25、CowTaikoの土台をTJAPlayer3ベースからYataiDONベースへ移した。
ユーザーの明示承認（「ええで。なんならTaikoCow上書きしてくれ」）による。

## 由来とライセンス

- 上流: YataiDON https://github.com/Yonokid/YataiDON （取り込み時点 b3b4d0d0）
- ライセンス: GNU General Public License v3.0（GPL-3.0）。`LICENSE` を参照。
- **改変して配布する場合は、GPL-3.0に基づき対応するソースコードの公開が必要。**
  CowTaikoのリポジトリは現在非公開だが、バイナリ等を配布する前に公開方法を決めること。
- git履歴はCowTaiko側（origin: Torld-Taiko-potato/CowTaiko）を維持している。
  上流の追跡用に remote `upstream`（Yonokid/YataiDON）を追加した。

## 引き継いだもの

- `docs/donkatsu-feature-plan.md` … 旧TJAP3版の機能計画（part 14まで）
- `docs/legacy-tjap3/` … 旧docs（index / skinning / song-list-files / song-ratings-favorites）
- `cowtaiko/demo-songs.json` … デモ画面の曲指定（旧 Test/DonkatsuBeat/ から）
- `cowtaiko/unlock.json` … 公式譜面の解禁条件サンプル（旧 Test/CowTaikoOfficial/ から）
- `cowtaiko-assets/NijiiroTemp/` … ニジイロ風の一時画像。
  select_bg / select_don / select_katsu はTaikoOne由来の一時利用で、**公開前に全差し替え必須**。
  その他は没シミュ由来（許可あり）。
- `cowtaiko-local/Config.ini` … 旧TJAP3版の設定（個人パスを含むためgit管理外）。
  キー割り当て・モード別パス等の参照用。
- 置き換え前の退避: `C:\Users\yoshi\source\repos\CowTaiko-backup-before-yataidon-20261225`
  （docs・Config.ini・demo-songs.json・unlock.json・NijiiroTemp、SHA256SUMS.txt付き）

## 移行計画

YataiDONに既にあるものは、設定・スキンでCowTaiko寄りにする:

- 横／縦の選曲レイアウト切替（色筐体=横、ニジイロ=縦の割り当て）
- 段位道場（Dan Dojo）
- 曲検索
- お気に入り／最近あそんだ曲
- 譜面分岐、練習モード
- スキン＋Lua

無いものは新規追加する:

- デモ画面（demo-songs.json指定、無指定なら流さない）
- プレイヤーエントリー（木札メニュー／ニジイロ風バー）
- モード切替（創作譜面／ESE／CowTaiko公式、段位も）
- 公式譜面の解禁・Cowコイン・称号（unlock.json、ローカル保存）
- 暗号化パック `.cowpack`（メモリ上復号、平文をディスクに書かない）
- ESE定期同期（取得は本人がESEManager、CowTaikoは同期・整理のみ。
  本家曲の自動ダウンロード・再配布はしない）

## ビルド環境（2026-12-25確認）

- このPCには MSYS2 / MinGW64 / cmake / ninja / g++ が入っていないため、最小ビルドは未実施。
- YataiDONのWindowsビルドは MSYS2/MinGW64 が公式案内（MSVCは非対応）。
  手順: https://github.com/Yonokid/YataiDON/wiki/Building-Windows-MSYS2
- 導入するなら: MSYS2を入れる（例 `winget install MSYS2.MSYS2`）→
  上記wikiの手順でMinGW64ツールチェーンと依存を入れる → `build_release.sh` 等でビルド。
  大きなインストールになるため、導入はユーザーの判断待ち。

## 絶対条件（継続）

- TaikoOneは絶対にpushしない。読み取り専用。
- pushはユーザーが行う。

## 初回セットアップ画面とスキン（2026-12-25）

- スキンは PyTaikoGreen（土台）と YataiDONNijiiro（親が PyTaikoGreen）の2種だけ。
  初回画面の選択肢もこの2種に絞った。
- どちらか使用可能なスキンが `Skins/` に入っていれば初回画面は出ない
  （config の skin が空・未導入なら PyTaikoGreen にフォールバック）。
  スキンが無いときだけ初回画面が出て、この2種をダウンロードできる。
- 既定の言語は日本語（ja）。Online mode / Fetch songs online は既定のまま
  （online_play = false、曲マニフェスト未追加）。
- このPCでは PyTaikoGreen 導入済みに加え、既存の `F:\Yataidon\Skins\YataiDONNijiiro`
  をローカルコピーして両方入れた状態にした（ダウンロードなし）。
  有効スキンは PyTaikoGreen、ニジイロは設定から切り替え可能。
- Skin auto-update is disabled by default (`skin_updater = false`): no startup/title check and no 'Updating skin' overlay. Set `skin_updater = true` in config.toml to opt in manually.
- Startup only checks that PyTaikoGreen and YataiDONNijiiro are installed (`src/libs/file/skin_catalog.h`); missing skins are downloaded in the background (or via onboarding when no usable skin exists), installed skins are not update-checked. Song-select song-number drawing is null-guarded for skins without a `song_num` text entry (PyTaikoGreen).
- Default 1P key layout: don F/D (left) + J/K (right), kat R/E (left) + I/O (right) (`config.toml` `[keys_1p]`, defaults in `src/libs/file/config.cpp`). Confirm is don, kat moves left/right in menus, back is Escape (`back_key`). Changeable in the in-game settings keybind entries or by editing `config.toml`.

## Song modes: creative / ESE / official (2026-12-26)

- Song select browses one mode at a time. **F6** in song select cycles
  creative -> ESE -> official; the current mode is shown as a pill at the
  top-left of song select and dan select, and the choice is saved to
  `config.toml` (`[paths] song_mode`) so it survives restarts.
- Per-mode folders live in `[paths]`: `creative_path`, `ese_path`,
  `official_path` for songs and `creative_dan_path`, `ese_dan_path`,
  `official_dan_path` for dan dojo. An empty song list falls back to
  `tja_path`; missing folders are skipped with a log line. The bundled
  `Songs` root (collections / tutorial) is appended in every mode.
- ESE folders are **local reference only**: charts the user fetched
  themselves (e.g. with ESEManager) are browsed as-is. CowTaiko never
  downloads or redistributes them; `online_songs` manifests remain a
  `tja_path` feature and are not applied to mode folders.
- Dan dojo follows the mode: the active mode's dan folders appear as one
  段位道場 box in song select (unless the skin hides dan there) and are
  what the entry-menu dan dojo scans. TaikoNauts-style `dan.json`
  (`danSongs` / `conditions` / `conditionGauge`, charts beside the json)
  is read in addition to the YataiDON `charts` / `exams` form.
- The song library indexes every mode's song and dan folders at startup,
  so search and dan title lookup keep working right after a switch.
- On this PC `config.toml` points creative at the TaikoNauts creative
  folder, ESE at the local 本家譜面 folder, official at
  `CowTaikoOfficial/` (git-ignored), and creative dan at
  `2027前半創作段位`. ESE/official dan folders are unset/empty for now.

## Skin re-download (2026-12-26)

- Both required skins were re-fetched from scratch at the user's request
  ("the skins may be generally broken, re-download them"). The previous
  installs were moved aside first, not deleted:
  `cowtaiko-local/skin-backup-20261226-0159/` (PyTaikoGreen 12,341 files /
  635,760,054 bytes; YataiDONNijiiro 6,789 files / 667,306,316 bytes).
- Fetch method mirrors `Updater::download()` / `update_skin()`
  (`src/libs/network/updater.cpp`): manifest
  `{repo}/raw/branch/main/checksums.sha256`, files from
  `{repo}/media/branch/main/` then `{repo}/raw/branch/main/`, 16 parallel,
  per-file SHA-256 verified against the manifest. Repos are the ones in
  `src/libs/file/skin_catalog.h`
  (`https://ese.tjadataba.se/Yonokid/PyTaikoGreen`,
  `https://ese.tjadataba.se/Yonokid/YataiDONNijiiro`).
  Script, manifests, download/verify logs and `summary.json` are in
  `cowtaiko-local/skin-redownload-20261226/`.
- Result, verified complete (independent re-hash against the manifests:
  0 missing, 0 extra, 0 mismatches for both):
  PyTaikoGreen 12,483/12,483 files, 1,003,173,854 bytes;
  YataiDONNijiiro 6,788/6,788 files, 666,551,437 bytes; 0 failures.
- What was actually wrong: the old PyTaikoGreen was an incomplete install,
  missing exactly 142 manifest files (Videos 72, Sounds 69, and
  `text_config.json` 1) with no hash mismatches in what was present.
  The missing `text_config.json` is why `song_num` / `free_play` /
  `entry_wait_pill` were absent and `free_play` errors filled the log, and
  the missing Videos folder caused the `op_videos` / `attract_videos`
  warnings. The old YataiDONNijiiro was already complete against the
  manifest (only extra file: its own `checksums.sha256`, which the updater
  skips, so the fresh install has none).
- After the re-download: PyTaikoGreen `text_config.json` (222 keys) defines
  `song_num`, `free_play` and `entry_wait_pill`; YataiDONNijiiro
  `text_config.json` (137 keys) defines `song_num`, `free_play` and
  `song_num_max`, and gets `entry_wait_pill` from its parent PyTaikoGreen
  (`screen.parent`). `song_num_max` is not in PyTaikoGreen and nothing in
  its scripts or in `src/` references it. The `song_num` null guard in
  song select stays as a safety net.
- Verification: `cmake --build build` (MSYS2 MINGW64, Ninja) = no work to
  do, exit 0 (no code changed). Launched the game in the user session with
  each skin in turn: both reached TITLE with no `free_play` / skin-config
  key errors and no video-folder warnings in `latest.log`. GUI appearance
  was not visually checked. Test instances were stopped afterwards, config
  restored to skin `PyTaikoGreen`, language `ja`, `skin_updater = false`,
  `song_mode = 'creative'`, and the temporary scheduled task was deleted.
  The backup folder above is retained.

## Official unlocks / Cow coins / titles (2026-12-26)

- Implemented per the 2026-12-25 decisions. Spec: `docs/cowtaiko-unlock.md`.
  Logic in `src/libs/cowtaiko_unlock.h/.cpp` (gfx/config-free, unit-testable),
  overlay drawing in `src/libs/cowtaiko_unlock_draw.h/.cpp` (same code-side
  pill style as the mode overlay; skins untouched).
- Definitions: `unlock.json` in each official folder, then
  `cowtaiko/unlock.json` (sample with all five condition types; later file
  overrides the same song/title). Conditions are OR: `clear` / `fullcombo`
  (optional minimum `difficulty`, `"*"` = any song), `dan` (course title,
  passes recorded in any mode), `coin` (price, bought with **F7** in song
  select), `date` (from/to period, temporary). A chart with no definition
  is always playable. Song keys match on official-root-relative path, file
  name, parent folder name, or title.
- Player state: `cowtaiko-local/player-data.json` (git-ignored; separate
  from scores.db/config.toml): cowCoins, unlocked, cleared/fullCombo
  (key -> max difficulty), danClears, titles, currentTitle. Saved via
  write-then-rename.
- Coins: official-mode clear +10, full combo +30, recorded in
  `GameScreen::save_score` for the main player only, once per completed
  play (autoplay/replay/pause excluded). Farming by replay is intended, so
  no first-clear-only rule. Result screen shows the grant pill.
- Song select (official mode): coin balance + current title pill under the
  mode pill; locked song shows a "ロック中: 条件" pill, don does not enter
  difficulty select (touch and timeout picks are guarded too, timeout hops
  to another song), F7 purchases. Dan passes are recorded in
  `DanResultScreen::apply_reward`. Titles auto-earn when their condition
  holds; the newest is shown in song select. The scores.db nameplate title
  (PlayerData.title) is not overwritten. Sample titles in
  `cowtaiko/unlock.json` （はじめの一歩 / フルコンボデビュー / おにクリア）
  are live definitions, names provisional.
- Verification: `tools/cowtaiko_unlock_test.cpp` standalone checks (all five
  condition types, purchase, coin amounts, titles, save/load round-trip)
  pass 29/29 with MSYS2 MINGW64 c++ (log:
  `cowtaiko-local/unlock-test.log`). Full build `cmake --build build`
  succeeded (132 steps, BUILD_EXIT=0; new exe copied to repo root).
  Launched in the user session with a temporary locked test chart in
  CowTaikoOfficial (coin 100) and song_mode=official: reached song select,
  log shows "CowTaiko unlock: 6 chart definitions, 3 title definitions" and
  player-data load, screenshot confirms the official-mode and
  "Cowコイン 0" pills. The lock pill / don-block / F7 purchase were not
  visually confirmed (SendKeys focus was flaky; the cursor never moved onto
  the locked chart) — logic is unit-tested, GUI check remains for the user.
  Test chart, official unlock.json, config changes (song_mode, guest_mode)
  and the scheduled task were all reverted/deleted afterwards; no
  player-data.json was created. Entry screen Lua errors
  (Entry:wait_chara_pos) appeared during the launch test; entry code was
  not touched by this change.

## Green-only skin (2026-12-26)

- CowTaiko's only skin is PyTaikoGreen (`kCowTaikoSkin` in
  `src/libs/file/skin_catalog.h`). YataiDONNijiiro is no longer offered
  in onboarding or settings and is not downloaded; startup pins
  `paths.skin` to PyTaikoGreen. Nijiiro skin files are not deleted.
- The dan dojo entry is the song-select dojo box (ESE has no dan paths,
  so no box there); the entry mode list never shows a dan board. Dan
  plate drawing prefers danMiniPlatePath art for Green's wide banner,
  with the tall plate only as fallback.

## Judgement at internal 60 fps (2026-12-26)

- Judgement times are quantized down to a 1000/60 ms grid counted from
  the song start (`Timing::quantize_ms` in `src/libs/judge.h`, applied
  in `JudgeCore::check_note` / `begin_frame` / `end_frame`). Rendering
  and audio timing are unchanged, and the AC judgement windows
  (good 25.025 / ok 75.075 / bad 108.442, easy 41.708 / 108.442 /
  125.125) are unchanged.
