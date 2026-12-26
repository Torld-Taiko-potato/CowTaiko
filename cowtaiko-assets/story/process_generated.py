#!/usr/bin/env python3
"""CowTaiko story assets v2: generated art -> game PNGs.

Source images (see PROMPTS.md) are generated on a flat magenta background
(character sheet) / as full backgrounds, then processed here:
- chroma-key magenta, split the 3x2 sheet, trim, pad to 576x720 portraits
- backgrounds resized to 1600x900
- dialogue frame / HP bar / map node icons drawn glossy in PyTaikoGreen
  colours (vivid green, orange, red; thick dark outline + white rim)
Outputs PNGs next to this script. Copy them to the skin folder afterwards:
  build/bin/Skins/PyTaikoGreen/Graphics/story/story/
"""
import json
import os
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
GEN = os.path.join(HERE, "..", "..", "gen")
SHEET = os.path.join(GEN, "media-generation-character-sprite-sheet-exactly-0-c0944b3f-e2b1-4289-a9ad-ff5f9a22d8c0.webp")
MAP_BG = os.path.join(GEN, "media-generation-wide-16-9-game-background-illu-0-d302a53f-9016-4891-a7ab-9d3ef59d35c5.webp")
BADEND_BG = os.path.join(GEN, "media-generation-wide-16-9-game-background-illu-0-e386e227-b449-42e3-9877-3288a7945235.webp")

NAMES = [["calf", "chief_cow", "ushio_cow"],
         ["villager_cow", "enemy_cow", "enemy_boss"]]


def chroma_key(img):
    img = img.convert("RGBA")
    px = img.load()
    w, h = img.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            # magenta-ness: high R+B, low G
            m = min(r, b) - g
            if m > 90:
                px[x, y] = (r, g, b, 0)
            elif m > 30:
                alpha = int(255 * (1 - (m - 30) / 60))
                # despill: pull R/B down toward G
                px[x, y] = (min(r, g + 40), g, min(b, g + 40), alpha)
    return img


def portraits():
    sheet = chroma_key(Image.open(SHEET))
    sheet_out = Image.new("RGBA", (576 * 3, 720 * 2), (0, 0, 0, 0))
    W, H = sheet.size
    for row in range(2):
        for col in range(3):
            cell = sheet.crop((W * col // 3, H * row // 2,
                               W * (col + 1) // 3, H * (row + 1) // 2))
            bbox = cell.getchannel("A").getbbox()
            char = cell.crop(bbox)
            # soft drop shadow from alpha
            canvas = Image.new("RGBA", (576, 720), (0, 0, 0, 0))
            scale = min(540 / char.width, 690 / char.height)
            char = char.resize((int(char.width * scale), int(char.height * scale)),
                               Image.LANCZOS)
            shadow = Image.new("RGBA", char.size, (0, 0, 0, 0))
            shadow.putalpha(char.getchannel("A").point(lambda v: v * 90 // 255))
            shadow = shadow.filter(ImageFilter.GaussianBlur(10))
            x = (576 - char.width) // 2
            y = 720 - char.height - 9
            canvas.alpha_composite(shadow, (x + 8, y + 10))
            canvas.alpha_composite(char, (x, y))
            sheet_out.alpha_composite(canvas, (col * 576, row * 720))
            print(NAMES[row][col], canvas.size)
    sheet_out.save(os.path.join(HERE, "characters.png"), optimize=True)
    print("characters.png", sheet_out.size)


def backgrounds():
    for src, name in [(MAP_BG, "map_bg"), (BADEND_BG, "badend_bg")]:
        im = Image.open(src).convert("RGB").resize((1600, 900), Image.LANCZOS)
        im.save(os.path.join(HERE, name + ".png"))
        print(name, im.size)


def rounded(draw, box, radius, **kw):
    draw.rounded_rectangle(box, radius=radius, **kw)


def dialogue_frame():
    S = 2
    im = Image.new("RGBA", (1100 * S, 190 * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    # white rim -> dark outline -> cream body -> green/orange inner lines
    rounded(d, (2 * S, 2 * S, 1098 * S, 188 * S), 34 * S, fill=(255, 255, 255, 255))
    rounded(d, (8 * S, 8 * S, 1092 * S, 182 * S), 30 * S, fill=(92, 52, 20, 255))
    rounded(d, (16 * S, 16 * S, 1084 * S, 174 * S), 24 * S, fill=(255, 250, 232, 255))
    rounded(d, (26 * S, 26 * S, 1074 * S, 164 * S), 18 * S,
            outline=(245, 150, 30, 255), width=4 * S)
    # glossy top highlight
    hl = Image.new("RGBA", im.size, (0, 0, 0, 0))
    hd = ImageDraw.Draw(hl)
    rounded(hd, (30 * S, 20 * S, 1070 * S, 70 * S), 22 * S, fill=(255, 255, 255, 90))
    im.alpha_composite(hl.filter(ImageFilter.GaussianBlur(6 * S)))
    im.resize((1100, 190), Image.LANCZOS).save(os.path.join(HERE, "dialogue_frame.png"))
    print("dialogue_frame")


def hp_bar():
    S = 2
    frame = Image.new("RGBA", (520 * S, 54 * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(frame)
    rounded(d, (2 * S, 2 * S, 518 * S, 52 * S), 26 * S, fill=(255, 255, 255, 255))
    rounded(d, (7 * S, 7 * S, 513 * S, 47 * S), 21 * S, fill=(60, 36, 16, 255))
    rounded(d, (13 * S, 13 * S, 507 * S, 41 * S), 15 * S, fill=(40, 40, 48, 255))
    frame.resize((520, 54), Image.LANCZOS).save(os.path.join(HERE, "hp_frame.png"))

    fill = Image.new("RGBA", (500 * S, 36 * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(fill)
    for x in range(500 * S):
        t = x / (500 * S)
        col = (int(90 + 140 * t), int(220 - 60 * t), 60, 255)  # green -> yellow-green
        d.line([(x, 0), (x, 36 * S)], fill=col)
    mask = Image.new("L", fill.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, 500 * S - 1, 36 * S - 1),
                                           radius=18 * S, fill=255)
    fill.putalpha(mask)
    hl = Image.new("RGBA", fill.size, (0, 0, 0, 0))
    ImageDraw.Draw(hl).rounded_rectangle((6 * S, 3 * S, 494 * S, 15 * S),
                                         radius=7 * S, fill=(255, 255, 255, 130))
    fill.alpha_composite(hl.filter(ImageFilter.GaussianBlur(3 * S)))
    fill.resize((500, 36), Image.LANCZOS).save(os.path.join(HERE, "hp_fill.png"))
    print("hp_frame/hp_fill")


def node_icon(name, base, draw_glyph):
    S = 4
    im = Image.new("RGBA", (96 * S, 96 * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.ellipse((2 * S, 2 * S, 94 * S, 94 * S), fill=(255, 255, 255, 255))
    d.ellipse((7 * S, 7 * S, 89 * S, 89 * S), fill=(92, 52, 20, 255))
    d.ellipse((12 * S, 12 * S, 84 * S, 84 * S), fill=base + (255,))
    hl = Image.new("RGBA", im.size, (0, 0, 0, 0))
    ImageDraw.Draw(hl).ellipse((22 * S, 16 * S, 62 * S, 42 * S),
                               fill=(255, 255, 255, 110))
    im.alpha_composite(hl.filter(ImageFilter.GaussianBlur(4 * S)))
    draw_glyph(ImageDraw.Draw(im), S)
    icon = im.resize((96, 96), Image.LANCZOS)
    idx = NODE_ORDER.index(name)
    nodes_sheet.alpha_composite(icon, (idx * 96, 0))
    print(name)


NODE_ORDER = ["node_talk", "node_battle", "node_shop",
              "node_clear", "node_goal", "node_branch"]
nodes_sheet = Image.new("RGBA", (96 * 6, 96), (0, 0, 0, 0))


def glyphs():
    W = (255, 255, 255, 255)
    def bang(d, S):
        d.rounded_rectangle((43 * S, 26 * S, 53 * S, 58 * S), radius=5 * S, fill=W)
        d.ellipse((42 * S, 64 * S, 54 * S, 76 * S), fill=W)
    def cross(d, S):
        d.line([(34 * S, 34 * S), (62 * S, 62 * S)], fill=W, width=11 * S)
        d.line([(62 * S, 34 * S), (34 * S, 62 * S)], fill=W, width=11 * S)
    def coin(d, S):
        d.ellipse((30 * S, 30 * S, 66 * S, 66 * S), fill=(255, 214, 64, 255),
                  outline=(180, 110, 0, 255), width=4 * S)
        d.ellipse((39 * S, 39 * S, 57 * S, 57 * S), outline=(180, 110, 0, 255), width=4 * S)
    def check(d, S):
        d.line([(30 * S, 50 * S), (44 * S, 64 * S), (68 * S, 34 * S)],
               fill=W, width=12 * S, joint="curve")
    def diamond(d, S):
        d.polygon([(48 * S, 24 * S), (70 * S, 48 * S), (48 * S, 72 * S), (26 * S, 48 * S)],
                  fill=W)
    def branch(d, S):
        d.line([(48 * S, 72 * S), (48 * S, 48 * S)], fill=W, width=10 * S)
        d.line([(48 * S, 48 * S), (32 * S, 30 * S)], fill=W, width=10 * S)
        d.line([(48 * S, 48 * S), (64 * S, 30 * S)], fill=W, width=10 * S)
        d.ellipse((24 * S, 20 * S, 40 * S, 36 * S), fill=W)
        d.ellipse((56 * S, 20 * S, 72 * S, 36 * S), fill=W)
    node_icon("node_talk", (50, 140, 240), bang)
    node_icon("node_battle", (232, 48, 48), cross)
    node_icon("node_shop", (245, 150, 30), coin)
    node_icon("node_clear", (70, 190, 80), check)
    node_icon("node_goal", (150, 80, 220), diamond)
    node_icon("node_branch", (240, 110, 170), branch)
    nodes_sheet.save(os.path.join(HERE, "nodes.png"), optimize=True)
    print("nodes.png", nodes_sheet.size)


def texture_json():
    """Skin format: one texture.json per subset folder. Characters and node
    icons are sprite sheets (shared "file" + per-key "crop"), the rest are
    individual PNGs, matching PyTaikoGreen's other screens."""
    data = {}
    for row in range(2):
        for col in range(3):
            data[NAMES[row][col]] = {
                "x": 0, "y": 0, "file": "characters.png",
                "crop": [[col * 576, row * 720, 576, 720]],
            }
    for i, name in enumerate(NODE_ORDER):
        data[name] = {"x": 0, "y": 0, "file": "nodes.png",
                      "crop": [[i * 96, 0, 96, 96]]}
    for name in ["map_bg", "badend_bg", "dialogue_frame", "hp_frame", "hp_fill"]:
        data[name] = {"x": 0, "y": 0}
    with open(os.path.join(HERE, "texture.json"), "w") as f:
        json.dump(dict(sorted(data.items())), f, indent=2)
    print("texture.json", len(data), "keys")


if __name__ == "__main__":
    portraits()
    backgrounds()
    dialogue_frame()
    hp_bar()
    glyphs()
    texture_json()

