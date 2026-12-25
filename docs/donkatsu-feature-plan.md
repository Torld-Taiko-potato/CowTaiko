# DonkatsuBeat feature plan

Reference: TaikoOne (read-only reference; no code or assets copied).

## TaikoOne features missing in TJAP3
- Dan-i dojo (3-song exam, per-goal gauges, title records)
- Entry / card system, coin / free-play
- Song select: time limit, random pick, difficulty pick, song search
- Favorites and recently played lists
- Drag-and-drop chart import (.tja/.osu/.osz/zip/folder)
- osu!taiko chart support
- Training mode (pause, seek by measure, speed change, jump points)
- Play skip, per-song offset adjustment
- AI battle, online battle (up to 4 players, rotation mode)
- 3D Don-chan customization, name plates

## Implemented
- Favorites / recent-played foundation (`CSongLists`, text storage, max 10 recent).
  UI wiring in song select is the next step.

## Next priorities
1. Song-select UI for favorites/recent + F4 toggle
2. Song search
3. Dan-i dojo (dan.json reader)
4. Training mode
5. Drag-and-drop import

## Implemented (2026-12-25 night)
- Dan-i dojo foundation (`Common/CDan.cs`): dan.json reader matching the
  creative dan set format (title/danIndex/danSongs/conditionGauge/conditions),
  song path resolution, red/gold condition judge (Miss/Bad lower-is-better).
- Song search foundation (`Common/CSongSearch.cs`): title substring filter.
- Build: Release/x86 success.

## Still pending
- Song-select UI wiring: favorites/recent display, F4 toggle, search input,
  record-played on result. (Foundation classes ready; UI stage untouched yet
  to avoid breaking the legacy select screen blind.)
- Dan-i play flow: 3-song continuous play + result judgement screen.

## Implemented (2026-12-25 night, part 2)
- Update check disabled: Program.cs no longer calls UpdateChecker
  (no more "TJAPlayer3 v5.2.10 available" dialog on startup).
- Song-select wiring: F4 toggles favorite for the selected chart
  (Shift+F4 keeps the old 2P auto toggle). Overlay at top-left shows
  FAV:ON/OFF, RECENT count, FAVS count (ASCII console font).
  Lists stored under <exe dir>\DonkatsuBeat\Favorites.txt / Recent.txt.
- Recently played recorded on result screen activation.
- Song search UI: F8 toggles search mode, type A-Z/0-9/space,
  Backspace deletes, Enter (or F8 again) jumps to first title match
  (recursive over BOX children, via CSongSearch + t曲へジャンプ).
- Build: Release/x86 success (BUILD_EXIT=0), exe updated 21:38 JST.
- Screen check pending user (SSH has no display): overlay position,
  F4/F8 behavior, search jump across BOXes, recent recording.

## Implemented (2026-12-25 night, part 3)
- Sound fix: Test\Config.ini SoundDeviceType 2 (WASAPI, failed with
  BASS_ERROR_FORMAT then fell back to silent Realtek ASIO) -> 0 (ACM/DirectSound).
  Audible check pending user.
- Player-entry screen replaces title menu visuals (drawn in code, no assets):
  wooden plaques (演奏ゲーム/AIバトル演奏/オンラインバトル/演奏バトル/特訓モード/ゲーム設定),
  selected plaque yellow + larger with vertical description, rim/arrow move,
  face/Enter decide, 60s timer circle, 1P plate (七段 Alis-Torld), free-play.
  演奏ゲーム -> song select, ゲーム設定 -> config, others show まだ実装してないよ.
- Dan session foundation: CDanSession (Start/RecordResult/FinalJudge,
  NextSongPath) + result-stage hook recording Great/Good/Miss/Roll/Score/gauge.
  Auto-advance to next dan song and dan select UI still pending.
  Judgement mapping (Great=Perfect count etc.) unverified on screen.
- Build: once at the end (user asked not to build every time).

## Implemented (2026-12-25 night, part 4: cabinet mode)
- Reference: YataiDON switches cabinets at the skin-package level
  (separate Nijiiro skin defines entry / song-select / game / result
  presentation, engine unchanged). DonkatsuBeat mirrors that split with
  one preset switch; all visuals drawn in code, no assets copied.
- `CabinetMode` in Config.ini (0 = Color, 1 = Nijiiro; also accepts
  Color/Nijiiro strings). F9 toggles live on entry and song select;
  persisted on exit via the normal Config.ini write.
- New `Common/CCabinet.cs`: mode state + palette + motion parameters.
- Entry differences: Color = sunset festival, wooden plaques, menu
  stops at both ends. Nijiiro = bright sky + rainbow arc, white boards
  with rainbow stripe, selected board pops bigger, menu wraps around.
  Mode label shown top-right (色筐体/ニジイロ [F9]).
- Song-select differences: overlay shows CABINET:COLOR/NIJIIRO [F9];
  Nijiiro scrolls genre background faster (16ms vs 30ms) and plays
  entry animation quicker (2ms vs 3ms). F9 applies scroll speed at once.
- Not built here (user builds with F5 in VS). Screen check pending user.
- Still pending: config-screen item for CabinetMode, game/result
  presentation differences, dan play flow.

## Implemented (2026-12-25 night, part 5: demo + entry don/ka)
- Startup flow: startup -> attract demo -> player entry -> song select.
  Demo lives inside the title stage (no new stage) so the background
  song-enumeration trigger (title right after startup) stays intact.
- Demo: shuffled song cards (genre + title, 5 per page, 6s per page,
  loops), blinking "ドン！とたたいてスタート", cabinet palette / F9
  toggle works on demo too. Don / ka / Enter -> entry. Esc exits.
  Returning from config / song select goes straight to entry (no demo).
- Entry don/ka fixed: previously only legacy drum pads (SD/LT/RD/LC/CY)
  were checked, which are not the user's Config keys. Now ka left/right
  = LeftBlue/RightBlue (R/E, I/O) moves, don = LeftRed/RightRed (F/D,
  J/K) decides, same pads as song select; arrows/Enter and legacy pads
  kept as fallback.
- Entry idle 60s (timer circle) returns to the demo; moving or deciding
  resets the timer.
- Edited files written back with CRLF line endings.
- Not built here (user builds with F5 in VS). Screen check pending user:
  demo layout, don/ka on entry, idle return to demo.

## Implemented (2026-12-25 night, part 6: hide chip debug overlay)
- Cause: nearest-chip search in CStage演奏画面共通.cs printed
  past/future/nearest CChip.ToString() at (0,0)/(0,20)/(0,40) under
  #if DEBUG only, so it showed in VS F5 (Debug) builds regardless of
  ShowDebugStatus=0.
- Fix: both sites now also require
  TJAPlayer3.ConfigIni.b演奏情報を表示する (ShowDebugStatus, default 0).
  Set ShowDebugStatus=1 in Config.ini (or Debug Info in config) to
  bring it back. No build here (user F5); screen check pending user.

## Implemented (2026-12-25 night, part 7: JSON demo songs)
- Reference: TaikoOne demo music-intro plays shuffled known songs from
  DEMOSTART (3 songs, 5s each, main card + 4 "others"), read-only
  reference, no code/assets copied. DonkatsuBeat implements its own
  version driven by an explicit JSON list instead of the whole library.
- Demo songs come only from <exe dir>\DonkatsuBeat\demo-songs.json
  (new Common/CDemoSongs.cs). Format: {"secondsPerSong":12,"songs":[...]}
  or a bare array; entries are .tja paths (absolute, relative to the
  JSON folder, or a folder containing a .tja), objects with
  path/title/genre/audio/demoStart overrides, or title-only entries
  matched against the enumerated song list. Title/genre/WAVE/DEMOSTART
  are read from the .tja header.
- No JSON / empty / disabled / broken JSON -> demo shows no song cards
  and plays no preview (background + start prompt only). Deleting the
  JSON silences the demo. This is by user request.
- With songs: shuffled order, main card + up to 4 next-song cards,
  preview plays from DEMOSTART (SongPreview group, loop) and advances
  every secondsPerSong (default 12, clamped 3-60); reshuffles on wrap
  without repeating the last song first. Preview stops on entry,
  stage deactivation, and resource release.
- Sample demo-songs.json placed in Test\DonkatsuBeat\ with 8 creative
  charts (Habit, アンダーワールドウタウタイ, 夜に駆ける, 転生林檎,
  DESTRUCTION 3,2,1, Glitch 0x2972, ういびーむ, vs.VIGVANGS), all with
  audio + DEMOSTART verified present on disk.
- Not built here (user builds with F5 in VS). Screen/audio check
  pending user: card layout, preview audibility and DEMOSTART seek,
  song advance timing, silent demo after deleting the JSON.

## Implemented (2026-12-25 night, part 8: song/difficulty select + demo folders)
- Reference: YataiDON song select flow (genre boards, horizontal song
  boards with the centre board open, difficulty cards with course
  names, back/modifier cursor positions, song counter, remaining
  time, control guide) - layout/flow only, no code or assets copied;
  all visuals drawn in code.
- Song select is now: genre board (top) -> horizontal song cards
  (centre card open with genre, title, subtitle, course chips with
  star levels, favourite mark; neighbours wrap around) -> don opens
  difficulty cards (もどる / かんたん / ふつう / むずかしい / おに /
  裏おに, star level per course, missing courses greyed and skipped)
  -> don starts through the legacy start path. Ka left/right moves,
  Esc returns from difficulty to songs. BOX/BACKBOX/RANDOM nodes keep
  their legacy decide behaviour (random starts immediately).
- Remaining time (90s, resets on move/decide) and song counter are
  shown; the timer is display-only (free play, no forced exit).
- Cabinet differences: Color = wooden boards, slower swing slide-in,
  difficulty cursor stops at both ends. Nijiiro = white boards with
  rainbow stripe + rainbow arc, bigger centre card, faster snap
  slide-in, difficulty cursor wraps, selected card pops higher.
  F9 toggles live as before; F4 favourite / F8 search unchanged
  (F8 disabled while difficulty cards are open).
- The legacy list remains underneath as the selection engine
  (BOX entry, presound preview, sorting); if overlay drawing fails
  it logs and the legacy screen stays usable.
- Demo songs: folder specification is now the main form.
  "folders": [...] (or a single "folder": "...", or a folder path /
  {"folder": ...} inside "songs") expands every .tja under the
  folder recursively; the demo plays them shuffled. Per-song entries
  still work and are de-duplicated against folder expansion.
  No JSON / no folders or songs / empty folder = silent demo, as
  before. Sample demo-songs.json now points at the creative-charts
  folder (創作譜面（ワイ）) instead of listing 8 songs.
- Not built here (user builds with F5 in VS). Screen check pending
  user: card layout, difficulty flow, cabinet differences, demo
  folder scan time and random playback.

## Implemented (2026-12-25 night, part 9: song modes + dan select + official unlock foundation)
- Song modes: Creative / ESE / CowTaiko official. F10 cycles in entry
  and song select; Config SongMode + ModePathCreative/ESE/Official and
  ModeDanPathCreative/ESE/Official. Switching rewrites TJAPath to the
  mode folder and re-enumerates (song select refreshes on completion;
  if enumeration is still running, the new path applies next time).
  Defaults: creative/ESE/dan folders on F:, official =
  <exe dir>\CowTaikoOfficial\ (manual placement for now;
  OfficialChartsUrl records the taiko-charts repo, fetching is not
  implemented yet). ESE charts are only read from the folder the user
  fetched themselves; nothing is downloaded or redistributed.
- Dan-i dojo: F11 in song select opens the dan list for the current
  mode (dan.json under the mode dan folder, sorted by danIndex).
  Ka/arrows move, don/Enter decides, Esc backs out. Deciding starts
  a CDanSession and jumps to the first dan song in the current list
  (by file name); don then starts it through the normal difficulty
  flow. After each result the session records and returning to song
  select jumps to the next dan song; after the last song the
  red/gold/fail result is shown and recorded. If a dan song is not
  in the current list, a message is shown and the session aborts.
  ESE/official dan folders are read the same way when present.
- Official unlock foundation: per-chart conditions in JSON
  (<official folder>\unlock.json {"charts":[...]} or chart.json
  sidecars) with types clear / fullcombo / dan / coin / date.
  Player state is local only (<exe dir>\DonkatsuBeat\player-data.json:
  cowCoins, unlocked/cleared/full-combo songs, dan clears, titles).
  Official-mode clears record clear/full-combo and grant Cow coins
  (10 clear / 30 full combo, gauge >= 80); dan passes record titles.
  Purchase/lock display in song select is not wired yet.
- Not built here (user builds with F5 in VS). Screen check pending:
  F10 re-enumeration, F11 dan list and 3-song flow, mode persistence.

## Implemented (2026-12-25 night, part 10: .cowpack encrypted official packs)
- Canonical checkout moved to C:\Users\yoshi\source\repos\CowTaiko
  (user's clone). DonkatsuBeat's unpushed mode/dan/unlock commit
  (505cace) was fetched into it locally (fast-forward, no push);
  Test\Config.ini and Test\DonkatsuBeat\ were copied over.
  DonkatsuBeat folder is kept as-is, no longer canonical.
- .cowpack format v1 (Common/CCowPack.cs): magic COWP0001,
  salt|iv|HMAC-SHA256|AES-256-CBC ciphertext of a ZIP containing
  the chart files + cowpack-manifest.json ({version, createdUtc,
  songs:[{id,tja}]}). Encrypt-then-MAC; keys PBKDF2-derived from an
  embedded passphrase + per-pack salt. Decryption is in memory
  only; plaintext .tja/audio are never written to disk.
- KEY MANAGEMENT WARNING: the passphrase is embedded in the exe
  (lightly XOR-obfuscated). Anyone who analyses the binary can
  extract it and decrypt packs. This is casual-copy prevention /
  obfuscation, NOT DRM. Protecting valuable content would need a
  server issuing per-user keys and unlock state server-side.
- Pack tool: TJAPlayer3.exe --cowpack-create <folder> <out.cowpack>
  packs a folder recursively (skips .cowpack / player-data.json);
  --cowpack-list <pack> lists songs. Both run without starting
  the game. Put the resulting .cowpack under the official folder
  (Test\CowTaikoOfficial\ by default) next to unlock.json.
- Game side: song enumeration scans *.cowpack in each searched
  folder and adds SCORE nodes addressed by cowpack: virtual paths
  (cowpack:<pack path>|<entry>). CDTX reads chart text from the
  pack in memory; BGM/WAVE audio is created from decrypted bytes
  (CSound管理 byte[] overload; DirectSound ogg/mp3 images are
  decoded to WAV PCM in memory via BASS no-sound device, WASAPI/
  ASIO decode via BASS directly). Song-select preview does the
  same. Loudness metadata is skipped for pack songs.
- Known limits: BGIMAGE/BGMOVIE/PREIMAGE inside packs are not
  loaded yet; dan.json inside packs is not read (dan folders stay
  loose); switching sound device mid-session with pack sounds
  loaded may fail to rebuild on DirectSound (ogg image vs WAV);
  unlock purchase/lock display still not wired (part 9).
- Not built here (user builds with F5 in VS). Screen check
  pending: pack enumeration in official mode, preview, gameplay
  audio on DirectSound, --cowpack-create/list dialogs.

## Implemented (2026-12-25 night, part 11: ESE periodic sync)
- Fetching ESE stays manual: the user fetches with ESEManager.
  CowTaiko never downloads official charts/audio and redistributes
  nothing. Sync only reflects the already-fetched folder
  (ModePathESE, default F:\\...\\songs\\本家譜面\\).
- Common/CEseSync.cs: scans the source (metadata only), diffs
  against DonkatsuBeat\\ese-sync-state.tsv (new/updated/deleted,
  counts + total size), and reflects into the ESE view folder
  (<exe dir>\\ESE\\ by default). The view is not a copy (~10GB):
  each genre folder is a directory junction to the source genre,
  plus a copied root box.def. Excluded top-level entries
  (EseSyncExclude, default "08 Live Festival*;10 Taiko
  Tower*;category.def") get no junction, so removed folders stay
  out even if ESEManager recreates them. Stale junctions are
  removed; real files/folders in the view are never deleted.
- box.def: existing genre box.def files are preserved as-is
  (Japanese #TITLE/#GENRE/#EXPLANATION form). Only a missing one
  is created in that form (UTF-8 BOM, genre name map, up to 4
  representative titles from .tja TITLE headers).
- ESE mode (F10) reads the ESE\\ view when it exists and falls
  back to ModePathESE otherwise (CMode.EseViewPathOrSource).
- Triggers: startup check on a background thread, throttled by
  EseSyncIntervalHours (default 24, 0 = every startup;
  EseSyncEnabled=0 disables), and manual
  TJAPlayer3.exe --ese-sync [--quiet] [--dry-run]
  [--source <path>] [--dest <path>]. Log with counts/size and up
  to 50 new song paths: DonkatsuBeat\\ese-sync.log.
- Task Scheduler is NOT registered automatically. To run it
  daily, the user can register e.g.:
    schtasks /Create /TN "CowTaiko ESE Sync" /SC DAILY /ST 04:00 /TR "\"C:\\Users\\yoshi\\source\\repos\\CowTaiko\\Test\\TJAPlayer3.exe\" --ese-sync --quiet"
  (adjust the exe path to the built location; delete with
  schtasks /Delete /TN "CowTaiko ESE Sync" /F).
- Not built here (user builds with F5 in VS). CEseSync logic was
  exercised standalone against the real ESE folder into a temp
  view (junctions/diff/log) before commit. Screen check pending:
  startup sync, ESE mode reading the view, --ese-sync dialog.

## Implemented (2026-12-25 night, part 12: Nijiiro vertical select + measured look)
- Cabinet correction: Color cabinet song select is horizontal
  (existing song cards, unchanged); Nijiiro cabinet song select
  is a vertical scrolling list (centre row selected, neighbours
  above/below, ka moves, don opens difficulty cards, Up/Down
  arrows move in Nijiiro). Genre board, song counter, star-level
  chips, favourite mark and remaining time kept. F4/F8/F9/F10/F11
  work in both cabinets.
- Nijiiro look reverse-measured from TaikoOne skin images
  (read-only: dimensions and dominant colours only, no image
  files copied; all drawing is code). Base 1920x1080 scaled to
  1280x720: song bars 934x133 genre-coloured (pops teal, kids
  yellow, anime pink, vocaloid silver, game purple, variety
  green, classic gold, namco orange), selected row yellow;
  entry mode bars 1000x180 red with yellow start bar 1168x208,
  sky-blue background; difficulty cards 200x360 with measured
  course colours. Entry in Nijiiro is horizontal bars stacked
  vertically; Color entry keeps wooden plaques.
- Game-screen surroundings: lane/notes are skin-texture driven
  in TJAP3, so no overlay was added there; Nijiiro palette is
  applied to entry/demo/select/difficulty. Screen check pending
  (user builds with F5 in VS).

## Implemented (2026-12-25 night, part 13: temporary TaikoOne Nijiiro images)
- The user relayed the TaikoOne author's permission to use
  TaikoOne skin images TEMPORARILY, on the understanding that
  they will be replaced with original CowTaiko assets later.
  TaikoOne itself is never modified or pushed; images were
  copied read-only from its Lumen folder. Only plain PNG files
  were copied; encrypted .tbtex assets were not decrypted.
- Copied into Test\System\NijiiroTemp\ (provenance:
  TaikoOne\Lumen\... -> CowTaiko name):
  - 04.Result\Nijiiro\background\bg_sky_clear.png -> entry_bg_sky.png
  - 04.Result\Nijiiro\background\bg_fuji_clear.png -> entry_bg_fuji.png
  - 04.Result\Nijiiro\background\bg_header.png -> entry_header.png
  - 04.Result\Nijiiro\background\bg_cloud_clear_1.png -> entry_cloud.png
  - 04.Result\Nijiiro\background\footer_1p.png -> entry_footer.png (copied, not wired yet)
  - 0.Songs\SongsType\Honke\Bg.png -> select_bg.png
  - 0.Songs\SongsType\Honke\Don.png -> select_don.png
  - 0.Songs\SongsType\Honke\Katsu.png -> select_katsu.png
  - ExternalSkins\Nijiiro-SimpleStyle\5_Background\Normal\Down\0\bg_nomal_a_02_00.png -> game_bg_down.png (copied, not wired yet)
  - ExternalSkins\Nijiiro-SimpleStyle\5_Background\Normal\Down\0\bg_nomal_a_02_01.png -> game_bg_down2.png (copied, not wired yet)
  - ExternalSkins\Nijiiro-SimpleStyle\5_Background\Normal\Up\0\donbg_a_06_1p_00.png -> game_donbg_1p.png (copied, not wired yet)
- Common/CNijiiroTempImages.cs loads them from
  <exe dir>\System\NijiiroTemp\ with caching; a missing image
  falls back to the previous code-drawn look. Wired into the
  Nijiiro entry/demo background (sky/fuji/header/cloud) and
  the Nijiiro song-select/difficulty background (select_bg +
  header + don/katsu corners). Menu bars, song rows and
  difficulty cards stay code-drawn with text on top. Color
  cabinet is unchanged. Game-screen images are copied ready
  but not wired (lane/notes are skin-texture driven; wiring
  them must not affect the Color cabinet).
- TODO before any public release: replace every file in
  Test\System\NijiiroTemp\ with original CowTaiko assets and
  delete this temporary set.
- Not built here (user builds with F5 in VS). Screen check
  pending: entry/demo/select/difficulty image backgrounds.

## Implemented (2026-12-25 night, part 14: dead-sim Nijiiro images)
- The user relayed permission to copy from the scrapped
  predecessor simulator at
  C:\Users\yoshi\Downloads\20261221-0033_66eb1d340602d4ebde6c81e0d8627f37
  ("these may be copied"). That folder was read-only for us
  (not modified). Only plain PNG files were copied; encrypted
  .tbtex (2207 files) and other encrypted/model formats were
  NOT decrypted or copied. TaikoOne was not touched.
- Plain PNGs in the dead sim exist only under
  Lumen\04.Result\Nijiiro\ (77) and
  Lumen\ExternalSkins\Nijiiro-SimpleStyle\5_Background\ (23);
  entry/select/difficulty/game lane art is .tbtex-only there,
  so select_bg/select_don/select_katsu remain from the part 13
  temporary TaikoOne set (still replace before public release).
- Copied 21 files into Test\System\NijiiroTemp\ (all SHA256
  verified against source; entry/game files replaced the
  part 13 copies with identical dead-sim copies):
  - 04.Result\Nijiiro\background\bg_sky_clear.png -> entry_bg_sky.png
  - 04.Result\Nijiiro\background\bg_fuji_clear.png -> entry_bg_fuji.png
  - 04.Result\Nijiiro\background\bg_header.png -> entry_header.png
  - 04.Result\Nijiiro\background\bg_cloud_clear_1.png -> entry_cloud.png
  - 04.Result\Nijiiro\background\footer_1p.png -> entry_footer.png
  - 04.Result\Nijiiro\background\background_1p.png -> result_bg_1p.png
  - 04.Result\Nijiiro\background\bg_cloud_clear_0.png -> result_cloud_0.png
  - 04.Result\Nijiiro\background\bg_cloud_clear_2.png -> result_cloud_2.png
  - 04.Result\Nijiiro\bottom\chara_0\0.png -> result_chara_0.png
  - 04.Result\Nijiiro\bottom\chara_0\1.png -> result_chara_1.png (copied, not wired yet)
  - 04.Result\Nijiiro\crown\crown_clear.png -> result_crown_clear.png (copied, not wired yet)
  - 04.Result\Nijiiro\crown\crown_fc.png -> result_crown_fc.png (copied, not wired yet)
  - 04.Result\Nijiiro\crown\crown_dfc.png -> result_crown_dfc.png (copied, not wired yet)
  - 04.Result\Nijiiro\score\difficulty.png -> result_difficulty.png (copied, not wired yet)
  - ExternalSkins\...\Down\0\bg_nomal_a_02_00.png -> game_bg_down.png (copied, not wired yet)
  - ExternalSkins\...\Down\0\bg_nomal_a_02_01.png -> game_bg_down2.png (copied, not wired yet)
  - ExternalSkins\...\Down\0\bg_fever_a_03_00.png -> game_bg_fever.png (copied, not wired yet)
  - ExternalSkins\...\Up\0\donbg_a_06_1p_00.png -> game_donbg_1p.png (copied, not wired yet)
  - ExternalSkins\...\Up\0\donbg_a_06_1p_01.png -> game_donbg_1p_01.png (copied, not wired yet)
  - ExternalSkins\...\Up\0\donbg_a_06_1p_02.png -> game_donbg_1p_02.png (copied, not wired yet)
  - ExternalSkins\...\Up\0\donbg_a_06_1p_03.png -> game_donbg_1p_03.png (copied, not wired yet)
- Wiring: entry/demo background now also draws entry_footer;
  new CNijiiroTempImages.TryDrawResultBackground (result_bg_1p
  cover + clouds + header + footer + result_chara_0) is used by
  the result stage in Nijiiro mode instead of the skin
  Result_Background/Result_Header textures (lazy CTexture from
  a 1280x720 bitmap, fallback to skin textures on failure).
  Color cabinet is unchanged. Game-screen images remain copied
  but unwired (lane/notes are skin-texture driven).
- Not built here (user builds with F5 in VS). Screen check
  pending: Nijiiro entry footer, result background overlap
  with panels/nameplate.
