# CowTaiko ストーリーモード

第1章「奪われた朝の音」の試作。シナリオ原稿は
`docs/cowtaiko-story-scenario.md`（Manus原稿のコピー）が正本。

## 流れ

エントリーの「ストーリー」ボード（1Pのみ）から入る。
マップ（地点1〜6）→会話→演奏バトル（敵HP）→勝利後会話→次の地点。
地点2の後にモー用品店（Cowコインで購入）。

- 主人公名はプレイヤー名を流用し、セリフ中の「主人公」に差し込む。
  主人公の絵はスキン内の既存素材どんちゃん（Chara3D、プレイヤーの
  色・顔設定を反映）を使う。**公開前に自前素材へ差し替える前提。**
  アニメーション割り当て: マップ=DON_NORMAL、会話（主人公）=
  DON_NORMAL、会話（聞き役）=DON_NORM_LOOP、黒い影の場面=
  DON_MISS_NORMAL、勝利後会話=DON_RESULT_CLEAR_LOOP、店=
  DON_GENERAL1P_ITEM_LOOP、分岐=DON_SELECT_LOOP、バッドエンド=
  DON_RESULT_FAILURE_LOOP、章クリア=DON_RESULT_FULL_LOOP。
  バトル中はenso_battleのステージキャラとして表示される。
- 相棒は子牛モコ。敵は音奪軍団（ムート、グルモー将軍）。
- バトル: 元々の演奏バトル（enso_battle）の演奏画面を呼び出す。
  ストーリーの敵をenso側のボスとして出し、敵表示・HPゲージ・
  ヒット演出はenso_battleの作りに合わせる。攻撃力はレベルと
  バチ強化から換算し、不可で敵HPが少し回復（牛鈴のお守り1個ごとに
  1/5の確率で回復を無効化）。必殺技・宝箱・オンライン送信は無し。
  曲終了時に敵HPが0なら勝利。
- ストーリー画面の文字は白縁取り（明るい文字は白の外縁＋濃色の内縁）。
- 勝利でEXPとCowコイン。レベルアップでダメージ増。
  Cowコインは解禁モジュールの player-data.json と共通。
- 敗北してもレベル・コインは減らない。連敗数をセーブに記録し、
  第1章で100連敗するとバッドエンドその1「静かな牧場の番人」へ分岐。
  回収フラグ（badEnds）を残し、見終わると連敗数99でマップに戻る。
  バッドエンドは番号付けし、今後回収リストとして増やす前提。
- 分岐は原稿通り第2章に置くため、第1章には無い（分岐ノードの仕組み自体は実装済み）。

## 設定（伏線）

ラスボスは別の世界線の主人公自身。お互いに相手が敵だと思っていた構図。
第1章ではグルモー将軍の「黒い影様の命令だ」と、最後の黒い影の
「任せて……か」だけを伏線として置く。詳細は原稿の「ラスボスへの伏線」。

## データ

- 章データ: `cowtaiko/story.json`。バトルごとの `song` に専用曲の
  .tja パス（またはファイル名・フォルダ名の一部）を書くと差し替え可能。
  空欄の場合はライブラリから決定的に仮割り当てする。
  ファイルが無い/壊れている場合は内蔵の第1章データを使う。
- セーブ: `cowtaiko-local/story-save.json`
  （進行ノード、レベル、EXP、アイテム、連敗数、バッドエンド回収）。
- 店アイテム: 温かいミルク（次バトル敵HP-20%）、牛鈴のお守り。価格は第1章報酬（20/50/70/150）に合わせ 10/100/50/40/40 コイン
  （ミス時の敵HP回復を1個ごとに1/5の確率で無効化）、太鼓のバチ強化、経験のお守り、コインのお守り。

## 素材

ストーリー用素材は自前生成。配置先はスキンの `Graphics/story/` で、
差し替え可能。マップ背景、モコ、村人牛、敵牛、グルモー将軍、会話枠、
地点アイコン、バッドエンド背景。バトル画面の敵・HPゲージは
enso_battle側の素材を使う。

## 効果音

スキン内の既存SEを流用し、`story_se_*` 名で明示ロードする。
**公開前に自前素材へ差し替える前提**（BGM・どんちゃん素材と同じ扱い）。
割り当て:

- 会話送り: ドンのみ
- 選択移動（店・分岐）: `global/timer_blip.ogg`（＋カッ）
- 決定: `dan_select/confirm_box.ogg`（＋ドン）。マップ決定時は
  `campaign/kinotake_se_popup.ogg` も重ねる
- キャンセル／戻る: `song_select/cancel.ogg`
- 黒い影のセリフ登場: `song_select/battle_story/se_boss_title.ogg`
- 店を開く: `reward_shop/se_shopopen.ogg`
- 店購入: `reward_shop/se_casher.ogg`＋`se_get.ogg`＋`se_medalfall.ogg`
- コイン不足: `entry/bncoin_notenough.ogg`
- 勝利: `battle_result/jingle_win.ogg`（ボスは `jingle_boss.ogg`）＋
  `reward_shop/se_medalfall.ogg`
- レベルアップ: `battle_result/se_lvup.ogg`＋`vo_lvup.ogg`
- 敗北: `dan_result/atmos_fail.ogg`
- バッドエンド突入: `game_over/jingle.ogg`
- 章クリア: `battle_result/se_complete.ogg`＋`result/crown.ogg`
- バトル開始: 通常敵は `campaign/kinotake_se_tsuzumi.ogg`＋
  開始ボイス `song_select/voice_start_song_1p.ogg`（始まるドン！）、
  ステージクリア時は `battle_result/vo_stage_don.ogg`（次のステージに進めるよ！）、
  ボスは `song_select/battle_story/se_boss_title.ogg`＋
  `song_select/voice_battle_begin.ogg`
- ノーツ速度は通常演奏のモディファイア設定をそのまま使う
  （enso_battle側のsubdiffは持ち込まない）
- ダメージ計算はストーリー専用に差し替え（良2／可1、大音符+2、
  レベル・バチ強化ボーナス加算、連打1、必殺技20+ボーナス×5）。
  enso_battleの攻撃力スケール（Lv1=30）では敵が約13打で溶けたため
  プレイヤーを弱体化した。敵HPはstory.jsonの値そのまま、
  表示ダメージ＝HP減少量。不可時の敵HP回復は+1
- バトル中: ヒット／スキル／ボス演出のSEはenso_battle側
  （`game/enso_battle/`）がそのまま鳴る。ストーリー側は不足分だけ
  足す。大音符の良で `se_boss_knock.ogg`（150ms間引き）、不可で
  `se_boss_shake.ogg`（300ms間引き）、敵HP半分で `se_boss_knock.ogg`、
  4分の1で `se_boss_land.ogg`。

## バトル曲と倒せる条件（第1章）

セリフパートが終わると、曲名・難易度・倒せる条件を書いたパネルを出し、
ドンで演奏スタートする（戻るキーでマップへ）。条件はバトルごとに
`cowtaiko/story.json` の `winCondition` で設定する:

- `{"type":"hp"}` … 敵HPを0にすれば倒せる（通常敵）
- `{"type":"good","minGood":100}` … 良の数100以上で倒せる（ボス）
- `{"type":"hp_good","minGood":N}` / `{"type":"hp_miss","maxMiss":N}` も可。
  `label` を書くとパネル表示文を上書きできる。

第1章の割り当て（この順）: 地点1ムート=夏祭り（松）、
牛鈴の丘=そつおめしき（松）、森の入口ムート再戦=メヌエット（松）、
グルモー将軍=Xa（鬼、良100以上）。曲ファイルは本家譜面フォルダから
`cowtaiko/story-songs/` へコピーしたローカル配置で、git管理外
（公式曲をコミットしない）。元フォルダは変更していない。

エントリーの「ストーリー」ボード左側の説明文は、他のモードと同じく
スキン `text_config.json` の `entry_story_desc`（＋`entry_story`）で出す。
スキン再取得で上書きされる点に注意（バックアップは cowtaiko-local）。
- バトル画面下のキャラは、女の子（アミティエ）の代わりにモコ、
  enso側ボスの代わりにストーリーの敵（ムート／グルモー将軍）を出す
  （スキン `Scripts/game/enso_battle.lua` の story 分岐。スキン再取得で
  上書きされる点に注意、バックアップは cowtaiko-local）。
  必殺技ゲージは残し、発動で敵に必殺技ダメージが入る。
  ボスライフと連打表示が被らないよう、ストーリーでは連打表示を下げ、
  敵名・HP・条件表示はボスゲージの右に置く。
  演奏終了後のフルコンボボイス等（enso側ボイス・通常演奏の終了演出）は
  ストーリーでは流さない（通常演奏側には影響なし）。
- 第1章の前にプロローグ（チュートリアル負けイベント戦、黒い影戦、
  夏祭り松を流用）を追加。`scriptedLose` で必ず負け、報酬・連敗なしで
  敗北後会話から第1章へ進む。パネルの倒せる条件は「？？？」表示。
- プロローグ曲は絶望へのトッカータ（表＝おに）、第1章ボス曲は
  ハッピーシンセサイザ (Cover)（おに、良100以上条件）。
  ボス曲は第1章クリアで通常選曲（創作譜面）でも解禁される
  （unlock.json の story 条件、docs/cowtaiko-unlock.md）。
- イースターエッグ: プレイヤー名が「と～るど！」だと、ストーリーバトルの敵HPと条件（良の必要数）が2倍になる（不可上限は半分）。
- 第1章クリア画面で「演奏ゲームで遊べる楽曲が増えたドン！」と曲名（ハッピーシンセサイザ (Cover)）を出し、通常演奏での解禁を告知する。
