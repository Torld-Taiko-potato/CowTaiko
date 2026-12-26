# ストーリー素材 v2（生成プロンプト）

PyTaikoGreen に合わせ、鮮やかな色・太い縁取り・白フチ・光沢セル塗りの
ちびキャラで作り直した。公式キャラクターの模倣はしていないオリジナル。

生成元は `gen/` の webp 3点。変換は `process_generated.py`。

## キャラクターシート（3列×2段、マゼンタ背景でクロマキー）

> Character sprite sheet, exactly 3 columns by 2 rows grid, six separate
> original chibi cow characters, each centered in its own cell with generous
> empty space around it, full body standing pose facing viewer, on a
> completely flat solid pure magenta background (#FF00FF) with no shadows,
> no ground, no text, no labels, no grid lines. Japanese arcade rhythm-game
> mascot art style matching a bright green arcade cabinet skin: vivid
> saturated colors, very thick dark brown-black outlines, an additional
> thick white sticker outline around each character, glossy cel shading with
> strong highlights, round chibi proportions, big shiny eyes, cheerful.
> Characters: top-left baby calf companion with golden cowbell (モコ);
> top-center elderly grandmother cow village chief, gray bun, glasses, green
> kimono apron, cane (モー村長); top-right young cow villager, orange
> bandana, teal happi coat (ウシオ); bottom-left cow villager, straw hat,
> milk bottle (村人); bottom-center goofy cow soldier scout, navy uniform,
> empty glass bottle (ムート); bottom-right big cow general boss, navy
> military uniform, gold epaulettes, arms crossed (グルモー将軍).

出力: calf / chief_cow / ushio_cow / villager_cow / enemy_cow / enemy_boss
（各 576x720 透過PNG）

## マップ背景 map_bg（1600x900）

> Wide 16:9 game background, Japanese arcade rhythm-game style matching a
> bright green arcade cabinet skin: vivid saturated colors, thick clean
> outlines, glossy cel shading. Cheerful cow country: rolling bright green
> pasture hills, winding tan dirt path in lower half, puffy trees, small
> village with red roofs and bell tower left, hill with big golden cowbell
> monument center, forest edge right, blue sky, puffy clouds, warm sun,
> tiny flowers. No characters, no text, no UI. Upper third mostly sky.

## バッドエンド背景 badend_bg（1600x900）

> Wide 16:9 game background, same style at night: deep blue starry sky,
> crescent moon, quiet dark-green pasture, sleeping village with warm lit
> windows left, wooden fence, hay bales, tree silhouettes, fireflies,
> silent bell tower in distance. Melancholic but cute. No characters/text.

## UI素材

dialogue_frame / hp_frame / hp_fill / node_* は process_generated.py で
グリーンの色味（緑・橙・赤、太い茶縁＋白フチ、光沢ハイライト）で描画。

## 配置形式（スキン準拠）

`Graphics/story/story/` に texture.json＋PNG。キャラ6人は
`characters.png`（3列×2段、各576x720）スプライトシート、ノードアイコンは
`nodes.png`（6列、各96x96）シートで、texture.json の各キーに
`"file"` 共有＋`"crop": [[x,y,w,h]]` を指定。背景・会話枠・HPバーは
他画面と同じく個別PNG。


## 黒い影 enemy_shadow（576x720、個別PNG）
プロローグの敵。真っ黒いどんちゃん型シルエット＋白く光る目と口、白フチ。
マゼンタ背景で生成しクロマキー＋白フチ加工。texture.json に enemy_shadow 追加。

## 第2章背景（1600x900、個別PNG）

章・場面ごとに切り替える。第1章の牧草原と差別化し、第2章は
サイレンス林（霧・青緑）と子牛保育園、ノイズ子爵の庭（紫の夕方）。

- `map_bg_ch2`: 霧のサイレンス林＋赤屋根の子牛保育園＋音の泉＋
  紫の薔薇の庭を結ぶ土の道のマップ背景。キャラ・文字なし。
- `dialogue_bg_ch2_forest`: 霧の林の空き地、下1/3は平らな草地、
  枝に音の瓶。キャラ・文字なし。
- `dialogue_bg_ch2_nursery`: 子牛保育園の庭、赤屋根小屋・柵・
  ベビーベッド・ミルク瓶・ガーランド、下1/3は平らな草地。
- `dialogue_bg_ch2_garden`: ノイズ子爵の薔薇の庭、紫の夕空・
  鉄門・光る音の瓶・噴水、下1/3は平らな石畳。

生成プロンプトは上記の内容で、画風指定は map_bg と同じ
（PyTaikoGreen寄せ、鮮やかな色・太い縁取り・光沢セル塗り）。
texture.json に4キー追加。
