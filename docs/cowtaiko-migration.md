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
