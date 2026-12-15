"""
Deterministic 2K PBR texture atlas generator for Fuyuki Japanese Vending Machines (自動販売機).
Generates 8 PNGs (Albedo, Emission, Normal, MetallicGloss for Cabinet and Drinks/Showcase)
into Assets/Art/Maps/Fuyuki/Textures/.
"""
import math
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_DIR = os.path.join(REPO_ROOT, "Assets", "Art", "Maps", "Fuyuki", "Textures")
os.makedirs(OUT_DIR, exist_ok=True)

SIZE = 2048


def load_font(candidates, size):
    for path in candidates:
        if os.path.exists(path):
            try:
                return ImageFont.truetype(path, size)
            except Exception:
                pass
    return ImageFont.load_default()


JP_BOLD = [r"C:\Windows\Fonts\YuGothB.ttc", r"C:\Windows\Fonts\msgothic.ttc"]
JP_MED = [r"C:\Windows\Fonts\YuGothM.ttc", r"C:\Windows\Fonts\YuGothR.ttc", r"C:\Windows\Fonts\msgothic.ttc"]
LATIN_IMPACT = [r"C:\Windows\Fonts\impact.ttf", r"C:\Windows\Fonts\arialbd.ttf"]
LATIN_BOLD = [r"C:\Windows\Fonts\bahnschrift.ttf", r"C:\Windows\Fonts\segoeuib.ttf", r"C:\Windows\Fonts\arialbd.ttf"]


def uv_to_px_rect(u0, v0, u1, v1, size=SIZE):
    """Convert Unity/Blender UV rect (v=0 bottom, v=1 top) to PIL (x0, y0, x1, y1) with y=0 top."""
    x0 = int(round(u0 * size))
    x1 = int(round(u1 * size))
    y0 = int(round((1.0 - v1) * size))
    y1 = int(round((1.0 - v0) * size))
    return (x0, y0, x1, y1)


def draw_centered_text(draw, box, text, font, fill, stroke_width=0, stroke_fill=None):
    x0, y0, x1, y1 = box
    bbox = draw.textbbox((0, 0), text, font=font, stroke_width=stroke_width)
    tw, th = bbox[2] - bbox[0], bbox[3] - bbox[1]
    tx = (x0 + x1) * 0.5 - tw * 0.5 - bbox[0]
    ty = (y0 + y1) * 0.5 - th * 0.5 - bbox[1]
    draw.text((tx, ty), text, font=font, fill=fill, stroke_width=stroke_width, stroke_fill=stroke_fill)


def fill_vertical_gradient(img, box, top_rgb, bot_rgb):
    x0, y0, x1, y1 = box
    h = max(1, y1 - y0)
    w = max(1, x1 - x0)
    t = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None, None]
    c0 = np.array(top_rgb, dtype=np.float32)[None, None, :]
    c1 = np.array(bot_rgb, dtype=np.float32)[None, None, :]
    grad = np.clip(c0 * (1.0 - t) + c1 * t, 0, 255).astype(np.uint8)
    grad = np.repeat(grad, w, axis=1)
    img.paste(Image.fromarray(grad, mode="RGB"), (x0, y0))


def fill_horizontal_gradient(img, box, left_rgb, right_rgb):
    x0, y0, x1, y1 = box
    h = max(1, y1 - y0)
    w = max(1, x1 - x0)
    t = np.linspace(0.0, 1.0, w, dtype=np.float32)[None, :, None]
    c0 = np.array(left_rgb, dtype=np.float32)[None, None, :]
    c1 = np.array(right_rgb, dtype=np.float32)[None, None, :]
    grad = np.clip(c0 * (1.0 - t) + c1 * t, 0, 255).astype(np.uint8)
    grad = np.repeat(grad, h, axis=0)
    img.paste(Image.fromarray(grad, mode="RGB"), (x0, y0))


def height_to_normal(height_img, strength=2.6):
    """Sobel heightmap (L) -> Unity tangent-space OpenGL normal map (RGB)."""
    arr = np.asarray(height_img, dtype=np.float32) / 255.0
    # Slight blur for smooth beveled normals
    p = np.pad(arr, 1, mode="edge")
    gx = (
        (p[:-2, 2:] + 2.0 * p[1:-1, 2:] + p[2:, 2:])
        - (p[:-2, :-2] + 2.0 * p[1:-1, :-2] + p[2:, :-2])
    ) * (strength * 0.25)
    gy = (
        (p[2:, :-2] + 2.0 * p[2:, 1:-1] + p[2:, 2:])
        - (p[:-2, :-2] + 2.0 * p[:-2, 1:-1] + p[:-2, 2:])
    ) * (strength * 0.25)
    # Unity normal map: +X right, +Y up (PIL y is down so +gy maps to +Y!)
    nx = -gx
    ny = gy
    nz = np.ones_like(nx)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz)
    nx *= inv_len
    ny *= inv_len
    nz *= inv_len
    rgb = np.stack([
        np.clip((nx * 0.5 + 0.5) * 255.0, 0, 255),
        np.clip((ny * 0.5 + 0.5) * 255.0, 0, 255),
        np.clip((nz * 0.5 + 0.5) * 255.0, 0, 255),
    ], axis=-1).astype(np.uint8)
    return Image.fromarray(rgb, mode="RGB")


def draw_7seg_digit(draw, x, y, w, h, digit, color, thickness=6):
    segs = {
        "0": "abcdef",
        "1": "bc",
        "2": "abdeg",
        "3": "abcdg",
        "4": "bcfg",
        "5": "acdfg",
        "6": "acdefg",
        "7": "abc",
        "8": "abcdefg",
        "9": "abcdfg",
    }.get(digit, "")
    t = thickness
    hm = y + h // 2
    if "a" in segs:
        draw.rounded_rectangle([x + t, y, x + w - t, y + t], radius=2, fill=color)
    if "d" in segs:
        draw.rounded_rectangle([x + t, y + h - t, x + w - t, y + h], radius=2, fill=color)
    if "g" in segs:
        draw.rounded_rectangle([x + t, hm - t // 2, x + w - t, hm + t // 2], radius=2, fill=color)
    if "f" in segs:
        draw.rounded_rectangle([x, y + t, x + t, hm - t // 2], radius=2, fill=color)
    if "b" in segs:
        draw.rounded_rectangle([x + w - t, y + t, x + w, hm - t // 2], radius=2, fill=color)
    if "e" in segs:
        draw.rounded_rectangle([x, hm + t // 2, x + t, y + h - t], radius=2, fill=color)
    if "c" in segs:
        draw.rounded_rectangle([x + w - t, hm + t // 2, x + w, y + h - t], radius=2, fill=color)


def generate_cabinet_atlas():
    albedo = Image.new("RGB", (SIZE, SIZE), (232, 235, 240))
    emiss = Image.new("RGB", (SIZE, SIZE), (0, 0, 0))
    height = Image.new("L", (SIZE, SIZE), 128)
    # Metallic (R) + Smoothness (A) packed RGBA for URP Lit _MetallicGlossMap
    metal = Image.new("L", (SIZE, SIZE), 18)
    smooth = Image.new("L", (SIZE, SIZE), 170)

    da = ImageDraw.Draw(albedo)
    de = ImageDraw.Draw(emiss)
    dh = ImageDraw.Draw(height)
    dm = ImageDraw.Draw(metal)
    ds = ImageDraw.Draw(smooth)

    # 5 authentic Japanese vending machine color themes in top half (v in 0.50..1.00)
    themes = [
        {
            "name": "White",
            "body_top": (244, 246, 250),
            "body_bot": (222, 227, 235),
            "accent": (24, 58, 128),
            "accent2": (205, 36, 44),
            "header_bg": (22, 54, 118),
            "header_bg2": (14, 34, 82),
            "header_title": "SUNTORY",
            "header_sub": "コーヒー・お茶・冷たい飲料",
            "title_col": (255, 255, 255),
            "sub_col": (210, 232, 255),
            "side_text": "DRINK",
            "side_jp": "自動販売機",
        },
        {
            "name": "Red",
            "body_top": (218, 28, 36),
            "body_bot": (172, 16, 24),
            "accent": (250, 250, 252),
            "accent2": (255, 212, 64),
            "header_bg": (228, 28, 36),
            "header_bg2": (178, 14, 22),
            "header_title": "FUYUKI COLA",
            "header_sub": "さわやか炭酸・冷たいお飲み物",
            "title_col": (255, 255, 255),
            "sub_col": (255, 238, 224),
            "side_text": "COLA",
            "side_jp": "スカッと爽やか",
        },
        {
            "name": "Blue",
            "body_top": (28, 102, 212),
            "body_bot": (18, 68, 168),
            "accent": (245, 250, 255),
            "accent2": (72, 212, 255),
            "header_bg": (22, 92, 204),
            "header_bg2": (12, 58, 148),
            "header_title": "AQUA ION",
            "header_sub": "スポーツ飲料・天然水",
            "title_col": (255, 255, 255),
            "sub_col": (188, 238, 255),
            "side_text": "AQUA",
            "side_jp": "イオンウォーター",
        },
        {
            "name": "Green",
            "body_top": (32, 134, 72),
            "body_bot": (20, 96, 52),
            "accent": (248, 244, 222),
            "accent2": (228, 184, 52),
            "header_bg": (28, 124, 62),
            "header_bg2": (16, 82, 42),
            "header_title": "冬木茶園",
            "header_sub": "香り豊かな緑茶・烏龍茶",
            "title_col": (255, 252, 228),
            "sub_col": (210, 248, 212),
            "side_text": "緑茶",
            "side_jp": "おいしいお茶",
        },
        {
            "name": "Yellow",
            "body_top": (242, 192, 24),
            "body_bot": (212, 152, 12),
            "accent": (255, 255, 255),
            "accent2": (24, 54, 112),
            "header_bg": (246, 196, 22),
            "header_bg2": (222, 154, 12),
            "header_title": "VITAMIN C+",
            "header_sub": "ビタミン炭酸・フルーツ飲料",
            "title_col": (22, 44, 96),
            "sub_col": (48, 56, 72),
            "side_text": "LEMON",
            "side_jp": "ビタミン補給",
        },
    ]

    f_hdr_en = load_font(LATIN_IMPACT, 54)
    f_hdr_jp = load_font(JP_BOLD, 56)
    f_hdr_sub = load_font(JP_BOLD, 24)
    f_side_big = load_font(LATIN_IMPACT, 48)
    f_side_jp_big = load_font(JP_BOLD, 52)
    f_side_sub = load_font(JP_BOLD, 24)
    f_tiny_jp = load_font(JP_MED, 16)

    for idx, th in enumerate(themes):
        # Full column strip (with bleed all the way to edges so mipmaps match theme color!)
        col_box = uv_to_px_rect(idx * 0.20, 0.50, (idx + 1) * 0.20, 1.00)
        fill_vertical_gradient(albedo, col_box, th["body_top"], th["body_bot"])
        # Realistic satin painted steel enamel (never blows out to harsh white)
        dm.rectangle(col_box, fill=28)
        ds.rectangle(col_box, fill=152)

        u0 = idx * 0.20 + 0.006
        u1 = (idx + 1) * 0.20 - 0.006

        # 1) Illuminated Top Header Sign (v: 0.88..0.99) — rendered at physical 0.81m x 0.15m aspect (5.4:1)
        # then downsampled cleanly into the UV rect so typography has ZERO horizontal stretch!
        hdr = uv_to_px_rect(u0, 0.88, u1, 0.99)
        hx0, hy0, hx1, hy1 = hdr
        hw_px, hh_px = hx1 - hx0, hy1 - hy0
        ph_w, ph_h = 1080, 200
        h_alb = Image.new("RGB", (ph_w, ph_h), th["header_bg"])
        h_em = Image.new("RGB", (ph_w, ph_h), tuple(int(c * 0.72) for c in th["header_bg"]))
        fill_vertical_gradient(h_alb, (0, 0, ph_w, ph_h), th["header_bg"], th["header_bg2"])
        fill_vertical_gradient(h_em, (0, 0, ph_w, ph_h), tuple(int(c * 0.78) for c in th["header_bg"]), tuple(int(c * 0.58) for c in th["header_bg2"]))
        hda = ImageDraw.Draw(h_alb)
        hde = ImageDraw.Draw(h_em)
        hda.rectangle([14, 10, ph_w - 14, 30], fill=tuple(min(255, c + 44) for c in th["header_bg"]))
        div_y = 126
        hda.rectangle([48, div_y, ph_w - 48, div_y + 7], fill=th["accent2"])
        hde.rectangle([48, div_y, ph_w - 48, div_y + 7], fill=th["accent2"])
        hda.rectangle([6, 6, ph_w - 6, ph_h - 6], outline=(245, 248, 255), width=7)
        hde.rectangle([6, 6, ph_w - 6, ph_h - 6], outline=(220, 232, 248), width=5)
        is_jp_title = any(ord(ch) > 127 for ch in th["header_title"])
        tfont = load_font(JP_BOLD if is_jp_title else LATIN_IMPACT, 86 if is_jp_title else 88)
        sfont_h = load_font(JP_BOLD, 36)
        draw_centered_text(hda, (36, 16, ph_w - 36, div_y - 4), th["header_title"], tfont, th["title_col"])
        draw_centered_text(hde, (36, 16, ph_w - 36, div_y - 4), th["header_title"], tfont, th["title_col"])
        draw_centered_text(hda, (36, div_y + 10, ph_w - 36, ph_h - 10), th["header_sub"], sfont_h, th["sub_col"])
        draw_centered_text(hde, (36, div_y + 10, ph_w - 36, ph_h - 10), th["header_sub"], sfont_h, th["sub_col"])
        albedo.paste(h_alb.resize((hw_px, hh_px), Image.Resampling.LANCZOS), (hx0, hy0))
        emiss.paste(h_em.resize((hw_px, hh_px), Image.Resampling.LANCZOS), (hx0, hy0))
        # Glossy acrylic cover on lightbox
        dm.rectangle(hdr, fill=8)
        ds.rectangle(hdr, fill=232)
        dh.rectangle([hx0 + 4, hy0 + 4, hx1 - 4, hy1 - 4], fill=138, outline=96, width=4)

        # 2) Side Panel Graphic (v: 0.66..0.87) — rendered at true physical 0.58m x 1.48m aspect (1:2.55)
        # then downsampled cleanly into the square UV tile so lettering & badges have ZERO vertical stretch!
        side = uv_to_px_rect(u0, 0.66, u1, 0.87)
        sx0, sy0, sx1, sy1 = side
        sw, sh = sx1 - sx0, sy1 - sy0
        phys_w, phys_h = 384, 960
        s_img = Image.new("RGB", (phys_w, phys_h), th["body_top"])
        fill_vertical_gradient(s_img, (0, 0, phys_w, phys_h), th["body_top"], th["body_bot"])
        sda = ImageDraw.Draw(s_img)
        n_seg = 32
        top_curve, bot_curve, rib_top, rib_bot = [], [], [], []
        for k in range(n_seg + 1):
            t = k / float(n_seg)
            px = t * phys_w
            wy = phys_h * (0.37 - 0.045 * math.sin(t * math.pi * 2.0 - 0.35))
            top_curve.append((px, wy))
            bot_curve.append((px, wy + phys_h * 0.12))
            rib_top.append((px, wy - phys_h * 0.022))
            rib_bot.append((px, wy + phys_h * 0.010))
        sda.polygon(top_curve + list(reversed(bot_curve)), fill=th["accent"])
        sda.polygon(rib_top + list(reversed(rib_bot)), fill=th["accent2"])

        is_jp_side = any(ord(ch) > 127 for ch in th["side_text"])
        sfont = load_font(JP_BOLD if is_jp_side else LATIN_IMPACT, 108 if is_jp_side else 112)
        text_col = (24, 48, 96) if th["name"] in ("White", "Yellow") else (255, 255, 255)
        draw_centered_text(sda, (16, 120, phys_w - 16, 300), th["side_text"], sfont, text_col)
        sub_col_side = (36, 54, 82) if th["name"] in ("White", "Yellow") else (242, 248, 255)
        draw_centered_text(sda, (16, 520, phys_w - 16, 600), th["side_jp"], load_font(JP_BOLD, 42), sub_col_side)

        eco_box = (36, 640, phys_w - 36, 704)
        sda.rounded_rectangle(eco_box, radius=10, fill=(246, 248, 250), outline=(42, 140, 74), width=3)
        draw_centered_text(sda, eco_box, "あきかんはリサイクルへ", load_font(JP_BOLD, 26), (24, 108, 52))

        for vy in range(748, phys_h - 46, 28):
            sda.rounded_rectangle([40, vy, phys_w - 40, vy + 12], radius=5, fill=(38, 42, 48))

        albedo.paste(s_img.resize((sw, sh), Image.Resampling.LANCZOS), (sx0, sy0))
        # Matching vents in height/smoothness maps
        vent_y0 = sy0 + int(sh * (748.0 / phys_h))
        vent_y1 = sy0 + int(sh * ((phys_h - 46.0) / phys_h))
        for vy in range(vent_y0, vent_y1, max(8, int(round(28.0 * sh / phys_h)))):
            dh.rounded_rectangle([sx0 + 36, vy, sx1 - 36, vy + 5], radius=2, fill=64)
            ds.rounded_rectangle([sx0 + 36, vy, sx1 - 36, vy + 5], radius=2, fill=70)
        dh.rectangle([sx0 + 8, sy0 + 8, sx1 - 8, sy1 - 8], outline=104, width=3)

        # 3) Lower Front Kickplate & Cabinet Enamel Trim (v: 0.51..0.65)
        low = uv_to_px_rect(u0, 0.51, u1, 0.65)
        lx0, ly0, lx1, ly1 = low
        lh = ly1 - ly0
        fill_vertical_gradient(albedo, low, th["body_top"], th["body_bot"])
        # Crisp accent stripe along upper band of kickplate
        da.rectangle([lx0, ly0 + int(lh * 0.08), lx1, ly0 + int(lh * 0.19)], fill=th["accent"])
        da.rectangle([lx0, ly0 + int(lh * 0.19), lx1, ly0 + int(lh * 0.25)], fill=th["accent2"])
        # Subtle door-panel recess seam line
        da.rectangle([lx0 + 8, ly0 + 6, lx1 - 8, ly1 - 6], outline=tuple(max(0, c - 36) for c in th["body_bot"]), width=3)
        dh.rectangle([lx0 + 8, ly0 + 6, lx1 - 8, ly1 - 6], outline=96, width=3)

    # =========================================================================
    # BOTTOM HALF (v: 0.00..0.50): SHARED HIGH-DETAIL HARDWARE
    # =========================================================================
    bot_all = uv_to_px_rect(0.0, 0.0, 1.0, 0.50)
    da.rectangle(bot_all, fill=(34, 38, 44))
    dm.rectangle(bot_all, fill=140)
    ds.rectangle(bot_all, fill=135)

    # --- Region A: Payment & Control Console (u: 0.01..0.34, v: 0.02..0.48) ---
    con = uv_to_px_rect(0.01, 0.02, 0.34, 0.48)
    cx0, cy0, cx1, cy1 = con
    cw, ch = cx1 - cx0, cy1 - cy0
    fill_vertical_gradient(albedo, con, (44, 49, 58), (28, 32, 38))
    dm.rectangle(con, fill=175)
    ds.rectangle(con, fill=165)
    # Brushed steel outer bezel
    da.rounded_rectangle([cx0 + 10, cy0 + 10, cx1 - 10, cy1 - 10], radius=16, outline=(165, 174, 186), width=8)
    dh.rounded_rectangle([cx0 + 10, cy0 + 10, cx1 - 10, cy1 - 10], radius=16, fill=142, outline=192, width=8)

    f_con_jp = load_font(JP_BOLD, 28)
    f_con_sm = load_font(JP_MED, 22)
    f_con_en = load_font(LATIN_BOLD, 30)

    # Top-left: Glowing 7-segment LED Digital Price Readout ("130")
    led_box = (cx0 + 36, cy0 + 44, cx0 + int(cw * 0.62), cy0 + 184)
    da.rounded_rectangle(led_box, radius=10, fill=(10, 16, 14), outline=(110, 118, 128), width=5)
    dh.rounded_rectangle(led_box, radius=10, fill=92, outline=160, width=4)
    ds.rounded_rectangle(led_box, radius=10, fill=235)
    dm.rounded_rectangle(led_box, fill=10)
    # Draw glowing "130" digits
    dx = led_box[0] + 44
    dy = led_box[1] + 24
    for dig in "130":
        draw_7seg_digit(da, dx, dy, 64, 92, dig, (64, 255, 138), thickness=10)
        draw_7seg_digit(de, dx, dy, 64, 92, dig, (64, 255, 138), thickness=10)
        dx += 86
    # Small red "販売中" / status LEDs beside display
    da.ellipse([cx0 + 48, cy0 + 202, cx0 + 68, cy0 + 222], fill=(40, 235, 92))
    de.ellipse([cx0 + 48, cy0 + 202, cx0 + 68, cy0 + 222], fill=(40, 235, 92))
    da.text((cx0 + 80, cy0 + 198), "おつり・販売中", font=f_con_sm, fill=(215, 224, 235))

    # Top-right: Metallic Coin Insertion Bezel (500/100/50/10 Yen)
    coin_cx = cx0 + int(cw * 0.80)
    coin_cy = cy0 + 132
    coin_r = 76
    da.ellipse([coin_cx - coin_r, coin_cy - coin_r, coin_cx + coin_r, coin_cy + coin_r], fill=(192, 200, 210), outline=(88, 94, 104), width=6)
    dh.ellipse([coin_cx - coin_r, coin_cy - coin_r, coin_cx + coin_r, coin_cy + coin_r], fill=198, outline=110, width=6)
    dm.ellipse([coin_cx - coin_r, coin_cy - coin_r, coin_cx + coin_r, coin_cy + coin_r], fill=230)
    ds.ellipse([coin_cx - coin_r, coin_cy - coin_r, coin_cx + coin_r, coin_cy + coin_r], fill=208)
    # Glowing green halo ring around coin slot
    da.ellipse([coin_cx - 56, coin_cy - 56, coin_cx + 56, coin_cy + 56], outline=(58, 226, 118), width=5)
    de.ellipse([coin_cx - 56, coin_cy - 56, coin_cx + 56, coin_cy + 56], outline=(58, 226, 118), width=5)
    # Vertical coin slit
    da.rounded_rectangle([coin_cx - 7, coin_cy - 38, coin_cx + 7, coin_cy + 38], radius=4, fill=(14, 16, 18))
    dh.rounded_rectangle([coin_cx - 7, coin_cy - 38, coin_cx + 7, coin_cy + 38], radius=4, fill=40)
    draw_centered_text(da, (coin_cx - 90, coin_cy + 84, coin_cx + 90, coin_cy + 122), "硬貨 10~500円", f_con_sm, (218, 226, 236))

    # Middle-left: 1000-Yen Bill Validator Module
    bill_box = (cx0 + 36, cy0 + 278, cx0 + int(cw * 0.62), cy0 + 506)
    da.rounded_rectangle(bill_box, radius=12, fill=(22, 25, 30), outline=(138, 146, 158), width=5)
    dh.rounded_rectangle(bill_box, radius=12, fill=162, outline=196, width=4)
    draw_centered_text(da, (bill_box[0], bill_box[1] + 12, bill_box[2], bill_box[1] + 64), "紙幣  1000円", f_con_jp, (240, 245, 252))
    # Glowing green directional arrows into bill slit
    for k in range(3):
        ay = bill_box[1] + 74 + k * 24
        axm = (bill_box[0] + bill_box[2]) // 2
        tri = [(axm - 44, ay), (axm + 44, ay), (axm, ay + 16)]
        da.polygon(tri, fill=(48, 236, 118))
        de.polygon(tri, fill=(48, 236, 118))
    # Horizontal bill slit
    slit = (bill_box[0] + 28, bill_box[3] - 48, bill_box[2] - 28, bill_box[3] - 24)
    da.rounded_rectangle(slit, radius=4, fill=(6, 8, 10), outline=(58, 212, 112), width=3)
    de.rounded_rectangle(slit, radius=4, outline=(58, 212, 112), width=3)
    dh.rounded_rectangle(slit, radius=4, fill=36)

    # Middle-right: Coin Return Lever (おつり・返却)
    lev_cx = coin_cx
    lev_cy = cy0 + 392
    da.rounded_rectangle([lev_cx - 58, lev_cy - 58, lev_cx + 58, lev_cy + 58], radius=16, fill=(176, 184, 194), outline=(72, 78, 86), width=5)
    dh.rounded_rectangle([lev_cx - 58, lev_cy - 58, lev_cx + 58, lev_cy + 58], radius=16, fill=186)
    dm.rounded_rectangle([lev_cx - 58, lev_cy - 58, lev_cx + 58, lev_cy + 58], radius=16, fill=220)
    da.rounded_rectangle([lev_cx - 18, lev_cy - 40, lev_cx + 18, lev_cy + 40], radius=8, fill=(224, 230, 238), outline=(92, 98, 108), width=3)
    dh.rounded_rectangle([lev_cx - 18, lev_cy - 40, lev_cx + 18, lev_cy + 40], radius=8, fill=232)
    draw_centered_text(da, (lev_cx - 90, lev_cy + 66, lev_cx + 90, lev_cy + 104), "返却レバー", f_con_sm, (218, 226, 236))

    # Bottom-left: Contactless IC Card Reader Pad (Suica / ICOCA style)
    ic_box = (cx0 + 36, cy0 + 556, cx0 + int(cw * 0.56), cy1 - 44)
    da.rounded_rectangle(ic_box, radius=18, fill=(26, 62, 118), outline=(104, 198, 255), width=6)
    de.rounded_rectangle(ic_box, radius=18, fill=(16, 48, 98), outline=(88, 196, 255), width=6)
    dh.rounded_rectangle(ic_box, radius=18, fill=158, outline=188, width=5)
    ds.rounded_rectangle(ic_box, radius=18, fill=225)
    dm.rounded_rectangle(ic_box, radius=18, fill=20)
    draw_centered_text(da, (ic_box[0], ic_box[1] + 24, ic_box[2], ic_box[1] + 108), "IC", load_font(LATIN_IMPACT, 72), (240, 252, 255))
    draw_centered_text(de, (ic_box[0], ic_box[1] + 24, ic_box[2], ic_box[1] + 108), "IC", load_font(LATIN_IMPACT, 72), (180, 236, 255))
    draw_centered_text(da, (ic_box[0], ic_box[1] + 116, ic_box[2], ic_box[1] + 178), "電子マネー対応", f_con_jp, (200, 238, 255))
    draw_centered_text(de, (ic_box[0], ic_box[1] + 116, ic_box[2], ic_box[1] + 178), "電子マネー対応", f_con_jp, (120, 212, 255))
    # Wireless wave arcs
    ic_mx = (ic_box[0] + ic_box[2]) // 2
    ic_my = ic_box[3] - 72
    for rr in (26, 46, 66):
        da.arc([ic_mx - rr, ic_my - rr, ic_mx + rr, ic_my + rr], start=220, end=320, fill=(140, 232, 255), width=6)
        de.arc([ic_mx - rr, ic_my - rr, ic_mx + rr, ic_my + rr], start=220, end=320, fill=(120, 224, 255), width=6)

    # Bottom-right: Recessed Coin Return Pocket Cup
    cup_box = (cx0 + int(cw * 0.62), cy0 + 572, cx1 - 32, cy1 - 44)
    da.rounded_rectangle(cup_box, radius=14, fill=(16, 18, 22), outline=(146, 154, 166), width=5)
    dh.rounded_rectangle(cup_box, radius=14, fill=48, outline=178, width=5)
    draw_centered_text(da, (cup_box[0], cup_box[1] + 24, cup_box[2], cup_box[1] + 84), "おつり", f_con_jp, (186, 196, 208))

    # --- Region B1: Pickup Chute Flap (u: 0.36..0.68, v: 0.24..0.48) ---
    flap = uv_to_px_rect(0.36, 0.24, 0.68, 0.48)
    fx0, fy0, fx1, fy1 = flap
    fill_vertical_gradient(albedo, flap, (78, 86, 98), (38, 43, 50))
    dm.rectangle(flap, fill=60)
    ds.rectangle(flap, fill=215)
    # Brushed steel frame & ribbed translucent smoked acrylic push door
    da.rectangle([fx0 + 8, fy0 + 8, fx1 - 8, fy1 - 8], outline=(186, 194, 204), width=10)
    dh.rectangle([fx0 + 8, fy0 + 8, fx1 - 8, fy1 - 8], fill=136, outline=192, width=10)
    for rx in range(fx0 + 28, fx1 - 28, 22):
        da.line([(rx, fy0 + 26), (rx, fy1 - 26)], fill=(60, 66, 76), width=3)
        dh.line([(rx, fy0 + 26), (rx, fy1 - 26)], fill=116, width=3)
    # Crisp white Japanese pickup label ("とりだし口 / PUSH" + crisp vector arrows)
    draw_centered_text(da, (fx0 + 30, fy0 + 74, fx1 - 30, fy0 + 182), "とりだし口", load_font(JP_BOLD, 64), (236, 242, 250))
    draw_centered_text(da, (fx0 + 30, fy0 + 196, fx1 - 30, fy0 + 258), "PUSH", load_font(LATIN_BOLD, 44), (206, 220, 236))
    fmx = (fx0 + fx1) // 2
    for offset in (-88, 0, 88):
        ax = fmx + offset
        ay = fy0 + 286
        da.polygon([(ax - 18, ay), (ax + 18, ay), (ax, ay + 24)], fill=(206, 220, 236))

    # --- Region B2: Dark Chute Cavity & Base Plinth / Feet (u: 0.36..0.68, v: 0.02..0.22) ---
    dark = uv_to_px_rect(0.36, 0.02, 0.68, 0.22)
    fill_vertical_gradient(albedo, dark, (28, 31, 36), (16, 18, 22))
    dm.rectangle(dark, fill=120)
    ds.rectangle(dark, fill=76)

    # --- Region C: Rear Galvanized Sheet-Metal Service Panel (u: 0.70..0.99, v: 0.02..0.48) ---
    rear = uv_to_px_rect(0.70, 0.02, 0.99, 0.48)
    rx0, ry0, rx1, ry1 = rear
    rw, rh = rx1 - rx0, ry1 - ry0
    fill_vertical_gradient(albedo, rear, (132, 138, 146), (104, 110, 118))
    dm.rectangle(rear, fill=185)
    ds.rectangle(rear, fill=128)
    # Stamped sheet-metal access door frame + bolts
    da.rectangle([rx0 + 24, ry0 + 24, rx1 - 24, ry1 - 24], outline=(78, 84, 92), width=6)
    dh.rectangle([rx0 + 24, ry0 + 24, rx1 - 24, ry1 - 24], outline=86, width=6)
    da.line([(rx0 + 24, ry0 + int(rh * 0.54)), (rx1 - 24, ry0 + int(rh * 0.54))], fill=(72, 78, 86), width=5)
    dh.line([(rx0 + 24, ry0 + int(rh * 0.54)), (rx1 - 24, ry0 + int(rh * 0.54))], fill=78, width=5)
    # Upper & lower cooling louver grilles
    for gy0, gy1 in ((ry0 + 72, ry0 + 260), (ry0 + int(rh * 0.60), ry1 - 110)):
        da.rectangle([rx0 + 54, gy0 - 10, rx1 - 54, gy1 + 10], fill=(92, 98, 106), outline=(66, 72, 78), width=4)
        for ly in range(gy0, gy1, 18):
            da.rectangle([rx0 + 70, ly, rx1 - 70, ly + 8], fill=(32, 36, 42))
            dh.rectangle([rx0 + 70, ly, rx1 - 70, ly + 8], fill=54)
            dh.rectangle([rx0 + 70, ly + 8, rx1 - 70, ly + 13], fill=170)
    # Spec nameplate & yellow high-voltage caution decal
    warn = (rx0 + 72, ry0 + 318, rx0 + 270, ry0 + 412)
    da.rectangle(warn, fill=(238, 200, 32), outline=(28, 28, 30), width=4)
    draw_centered_text(da, warn, "⚠ 高電圧注意", load_font(JP_BOLD, 26), (24, 24, 24))
    plate = (rx0 + 310, ry0 + 318, rx1 - 68, ry0 + 412)
    da.rectangle(plate, fill=(214, 220, 228), outline=(72, 78, 86), width=3)
    draw_centered_text(da, plate, "FUYUKI-JV30\n100V 50/60Hz", load_font(LATIN_BOLD, 20), (36, 42, 48))

    # Build normal map & RGBA MetallicGloss map
    normal = height_to_normal(height, strength=3.0)
    met_rgba = Image.merge("RGBA", (metal, metal, metal, smooth))

    albedo.save(os.path.join(OUT_DIR, "fuyuki_vending_cabinet_albedo.png"))
    emiss.save(os.path.join(OUT_DIR, "fuyuki_vending_cabinet_emission.png"))
    normal.save(os.path.join(OUT_DIR, "fuyuki_vending_cabinet_normal.png"))
    met_rgba.save(os.path.join(OUT_DIR, "fuyuki_vending_cabinet_metallic.png"))
    print("Saved fuyuki_vending_cabinet_* (2048x2048)")


def draw_drink_label(albedo, height, metal, smooth, box, spec):
    x0, y0, x1, y1 = box
    w, h = x1 - x0, y1 - y0
    da = ImageDraw.Draw(albedo)
    dh = ImageDraw.Draw(height)
    dm = ImageDraw.Draw(metal)
    ds = ImageDraw.Draw(smooth)

    fill_vertical_gradient(albedo, box, spec["bg1"], spec["bg2"])
    # Glossy printed label surface
    dm.rectangle(box, fill=spec.get("metallic", 35))
    ds.rectangle(box, fill=spec.get("smoothness", 205))

    # Decorative background band / wave / stripes (period-2 symmetric so BOTH front & back wrap cleanly!)
    style = spec["style"]
    if style == "wave":
        n_seg = 36
        wt, wb = [], []
        for k in range(n_seg + 1):
            t = k / float(n_seg)
            px = x0 + t * w
            wy = y0 + h * (0.50 + 0.07 * math.sin(t * math.pi * 4.0))
            wt.append((px, wy - h * 0.10))
            wb.append((px, wy + h * 0.10))
        da.polygon(wt + list(reversed(wb)), fill=spec["acc"])
    elif style == "band":
        da.rectangle([x0, y0 + int(h * 0.16), x1, y0 + int(h * 0.84)], fill=spec["acc"])
        da.rectangle([x0, y0 + int(h * 0.12), x1, y0 + int(h * 0.16)], fill=spec["acc2"])
        da.rectangle([x0, y0 + int(h * 0.84), x1, y0 + int(h * 0.88)], fill=spec["acc2"])
    elif style == "diag":
        for half in (0, 1):
            hx0 = x0 + half * (w // 2)
            hx1 = hx0 + (w // 2)
            da.polygon([(hx0, y0 + int(h * 0.62)), (hx1, y0 + int(h * 0.28)), (hx1, y0 + int(h * 0.56)), (hx0, y0 + int(h * 0.86))], fill=spec["acc"])
            da.polygon([(hx0, y0 + int(h * 0.54)), (hx1, y0 + int(h * 0.20)), (hx1, y0 + int(h * 0.28)), (hx0, y0 + int(h * 0.62))], fill=spec["acc2"])
    elif style == "circles":
        da.rectangle([x0, y0 + int(h * 0.26), x1, y0 + int(h * 0.64)], fill=spec["acc2"])
        for half in (0, 1):
            hx0 = x0 + half * (w // 2)
            hw = w // 2
            for cx_f, cy_f, rr in ((0.16, 0.18, 22), (0.84, 0.18, 18), (0.14, 0.78, 16), (0.86, 0.80, 20)):
                cx, cy = hx0 + int(hw * cx_f), y0 + int(h * cy_f)
                da.ellipse([cx - rr, cy - rr, cx + rr, cy + rr], fill=spec["acc"])
    elif style == "goldring":
        da.rectangle([x0, y0 + int(h * 0.08), x1, y0 + int(h * 0.15)], fill=spec["acc"])
        da.rectangle([x0, y0 + int(h * 0.85), x1, y0 + int(h * 0.92)], fill=spec["acc"])
        for half in (0, 1):
            cx = x0 + half * (w // 2) + (w // 4)
            cy = (y0 + y1) // 2
            da.ellipse([cx - 86, cy - 86, cx + 86, cy + 86], outline=spec["acc"], width=8, fill=spec["acc2"])

    # Repeat main title twice horizontally around the 360-deg wrap so front face ALWAYS shows bold logo!
    is_jp = any(ord(ch) > 127 for ch in spec["title"])
    tfont = load_font(JP_BOLD if is_jp else LATIN_IMPACT, 58 if is_jp else 60)
    sfont = load_font(JP_BOLD, 26)
    for half in (0, 1):
        hx0 = x0 + half * (w // 2)
        hx1 = hx0 + (w // 2)
        draw_centered_text(da, (hx0 + 8, y0 + int(h * 0.20), hx1 - 8, y0 + int(h * 0.62)), spec["title"], tfont, spec["tcol"], stroke_width=4, stroke_fill=spec["scol"])
        draw_centered_text(da, (hx0 + 8, y0 + int(h * 0.66), hx1 - 8, y0 + int(h * 0.88)), spec["sub"], sfont, spec["subcol"], stroke_width=3, stroke_fill=spec["scol"])

    # Subtle top/bottom label rim seam in height map
    dh.line([(x0, y0 + 6), (x1, y0 + 6)], fill=152, width=4)
    dh.line([(x0, y1 - 6), (x1, y1 - 6)], fill=152, width=4)


def generate_drinks_atlas():
    albedo = Image.new("RGB", (SIZE, SIZE), (242, 246, 252))
    emiss = Image.new("RGB", (SIZE, SIZE), (0, 0, 0))
    height = Image.new("L", (SIZE, SIZE), 128)
    metal = Image.new("L", (SIZE, SIZE), 24)
    smooth = Image.new("L", (SIZE, SIZE), 205)

    da = ImageDraw.Draw(albedo)
    de = ImageDraw.Draw(emiss)
    dh = ImageDraw.Draw(height)
    dm = ImageDraw.Draw(metal)
    ds = ImageDraw.Draw(smooth)

    # =========================================================================
    # TOP HALF (v: 0.50..1.00): 12 VIBRANT JAPANESE DRINK LABELS (4 cols x 3 rows)
    # =========================================================================
    drinks = [
        # Row 0 (top, v: 0.833..1.000)
        {"title": "COLA", "sub": "炭酸飲料", "bg1": (218, 22, 32), "bg2": (152, 10, 18), "acc": (252, 252, 255), "acc2": (255, 210, 56), "tcol": (255, 255, 255), "scol": (110, 8, 12), "subcol": (255, 232, 220), "style": "wave", "metallic": 110},
        {"title": "緑茶", "sub": "冬木一番茶", "bg1": (44, 152, 68), "bg2": (24, 104, 44), "acc": (246, 242, 214), "acc2": (216, 178, 54), "tcol": (22, 92, 40), "scol": (255, 252, 235), "subcol": (34, 88, 42), "style": "band", "metallic": 20},
        {"title": "AQUA", "sub": "イオン水", "bg1": (24, 112, 226), "bg2": (14, 72, 178), "acc": (244, 250, 255), "acc2": (92, 218, 255), "tcol": (255, 255, 255), "scol": (12, 48, 128), "subcol": (216, 244, 255), "style": "wave", "metallic": 25},
        {"title": "ORANGE", "sub": "果汁100%", "bg1": (252, 134, 18), "bg2": (224, 86, 10), "acc": (255, 218, 64), "acc2": (255, 248, 226), "tcol": (224, 72, 8), "scol": (255, 255, 255), "subcol": (255, 244, 210), "style": "circles", "metallic": 40},
        # Row 1 (mid, v: 0.667..0.833)
        {"title": "LEMON", "sub": "ビタミンC", "bg1": (250, 212, 24), "bg2": (228, 166, 12), "acc": (255, 255, 255), "acc2": (68, 186, 56), "tcol": (32, 118, 36), "scol": (255, 255, 255), "subcol": (56, 72, 24), "style": "diag", "metallic": 60},
        {"title": "MELON", "sub": "クリームソーダ", "bg1": (36, 204, 106), "bg2": (16, 148, 72), "acc": (236, 255, 230), "acc2": (255, 252, 228), "tcol": (16, 122, 56), "scol": (255, 255, 255), "subcol": (240, 255, 236), "style": "circles", "metallic": 100},
        {"title": "もも", "sub": "白桃ネクター", "bg1": (252, 168, 192), "bg2": (236, 112, 148), "acc": (255, 246, 250), "acc2": (255, 206, 222), "tcol": (196, 36, 86), "scol": (255, 255, 255), "subcol": (148, 28, 64), "style": "band", "metallic": 30},
        {"title": "天然水", "sub": "アルプス湧水", "bg1": (196, 236, 255), "bg2": (118, 198, 246), "acc": (255, 255, 255), "acc2": (44, 136, 224), "tcol": (18, 86, 178), "scol": (255, 255, 255), "subcol": (24, 72, 138), "style": "wave", "metallic": 15, "smoothness": 236},
        # Row 2 (bot, v: 0.500..0.667)
        {"title": "BLACK", "sub": "無糖珈琲", "bg1": (36, 32, 34), "bg2": (18, 16, 18), "acc": (222, 178, 74), "acc2": (52, 42, 36), "tcol": (248, 214, 118), "scol": (14, 12, 12), "subcol": (224, 212, 188), "style": "goldring", "metallic": 160, "smoothness": 195},
        {"title": "COFFEE", "sub": "カフェオレ", "bg1": (132, 76, 40), "bg2": (84, 44, 22), "acc": (246, 228, 196), "acc2": (218, 162, 86), "tcol": (78, 38, 16), "scol": (255, 244, 224), "subcol": (246, 224, 188), "style": "wave", "metallic": 140},
        {"title": "紅茶", "sub": "ミルクティー", "bg1": (166, 36, 56), "bg2": (112, 20, 36), "acc": (250, 238, 214), "acc2": (222, 178, 72), "tcol": (138, 24, 42), "scol": (255, 248, 232), "subcol": (110, 34, 40), "style": "band", "metallic": 35},
        {"title": "SPARK", "sub": "エナジー炭酸", "bg1": (24, 34, 78), "bg2": (12, 18, 46), "acc": (255, 214, 32), "acc2": (52, 210, 255), "tcol": (255, 234, 78), "scol": (14, 20, 52), "subcol": (186, 240, 255), "style": "diag", "metallic": 175, "smoothness": 218},
    ]

    for i, sp in enumerate(drinks):
        col = i % 4
        row = i // 4
        u0, u1 = col * 0.25, (col + 1) * 0.25
        v1 = 1.0 - row * (0.50 / 3.0)
        v0 = 1.0 - (row + 1) * (0.50 / 3.0)
        box = uv_to_px_rect(u0, v0, u1, v1)
        draw_drink_label(albedo, height, metal, smooth, box, sp)
        # Soft backlight glow through translucent drink labels so bottles never look black at night!
        lbl_crop = albedo.crop(box)
        lbl_em = Image.fromarray(np.clip(np.asarray(lbl_crop, dtype=np.float32) * 0.34, 0, 255).astype(np.uint8))
        emiss.paste(lbl_em, (box[0], box[1]))

    # =========================================================================
    # BOTTOM-LEFT (u: 0.00..0.50, v: 0.00..0.50): ILLUMINATED SHOWCASE BACKWALL
    # =========================================================================
    bw = uv_to_px_rect(0.0, 0.0, 0.50, 0.50)
    bx0, by0, bx1, by1 = bw
    bw_w, bw_h = bx1 - bx0, by1 - by0
    fill_vertical_gradient(albedo, bw, (248, 252, 255), (218, 230, 245))
    fill_vertical_gradient(emiss, bw, (245, 250, 255), (195, 212, 236))
    dm.rectangle(bw, fill=10)
    ds.rectangle(bw, fill=215)

    # 3 shelf lighting gradient bands (bright white fluorescent bar at top of each shelf, subtle shadow behind bottles)
    for row in range(3):
        ry0 = by0 + int(bw_h * (row / 3.0))
        ry1 = by0 + int(bw_h * ((row + 1) / 3.0))
        rh = ry1 - ry0
        # Bright LED diffuser strip right under shelf ceiling
        da.rectangle([bx0 + 18, ry0 + 6, bx1 - 18, ry0 + int(rh * 0.14)], fill=(255, 255, 255))
        de.rectangle([bx0 + 18, ry0 + 6, bx1 - 18, ry0 + int(rh * 0.14)], fill=(255, 255, 255))
        # Subtle shelf divider line & cool shadow band at bottom of each shelf bay
        da.rectangle([bx0, ry1 - int(rh * 0.12), bx1, ry1], fill=(198, 212, 228))
        de.rectangle([bx0, ry1 - int(rh * 0.12), bx1, ry1], fill=(142, 162, 188))
        da.line([(bx0, ry1 - 2), (bx1, ry1 - 2)], fill=(150, 166, 184), width=4)

    # Subtle Japanese "おすすめ!" & "NEW!" POP stickers in showcase backwall
    pop1 = (bx0 + 48, by0 + 42, bx0 + 236, by0 + 108)
    da.rounded_rectangle(pop1, radius=12, fill=(242, 48, 56), outline=(255, 242, 180), width=4)
    de.rounded_rectangle(pop1, radius=12, fill=(224, 42, 48))
    draw_centered_text(da, pop1, "おすすめ!", load_font(JP_BOLD, 34), (255, 255, 255))
    draw_centered_text(de, pop1, "おすすめ!", load_font(JP_BOLD, 34), (255, 255, 255))

    pop2 = (bx1 - 236, by0 + int(bw_h * 0.36), bx1 - 48, by0 + int(bw_h * 0.36) + 64)
    da.rounded_rectangle(pop2, radius=12, fill=(24, 152, 236), outline=(255, 255, 255), width=4)
    de.rounded_rectangle(pop2, radius=12, fill=(24, 144, 224))
    draw_centered_text(da, pop2, "NEW!", load_font(LATIN_IMPACT, 38), (255, 255, 255))
    draw_centered_text(de, pop2, "NEW!", load_font(LATIN_IMPACT, 38), (255, 255, 255))

    # =========================================================================
    # BOTTOM-RIGHT TOP (u: 0.50..1.00, v: 0.25..0.50): 3 PRICE & BUTTON STRIPS
    # =========================================================================
    strips_spec = [
        # (hot_flags for 6 cols, prices, soldout_col)
        ([False, False, False, False, False, False], ["¥150", "¥140", "¥150", "¥140", "¥140", "¥130"], -1),
        ([False, False, False, False, False, False], ["¥130", "¥130", "¥130", "¥130", "¥120", "¥130"], 4),
        ([True, True, True, False, False, False],    ["¥130", "¥130", "¥140", "¥130", "¥140", "¥150"], -1),
    ]
    f_temp = load_font(JP_BOLD, 22)
    f_price = load_font(LATIN_BOLD, 24)
    f_sold = load_font(JP_BOLD, 16)

    for s_idx, (hots, prices, sold_col) in enumerate(strips_spec):
        sv1 = 0.50 - s_idx * (0.25 / 3.0)
        sv0 = 0.50 - (s_idx + 1) * (0.25 / 3.0)
        sbox = uv_to_px_rect(0.50, sv0, 1.00, sv1)
        sx0, sy0, sx1, sy1 = sbox
        sw, sh = sx1 - sx0, sy1 - sy0
        da.rectangle(sbox, fill=(232, 236, 242))
        de.rectangle(sbox, fill=(46, 52, 62))
        dm.rectangle(sbox, fill=35)
        ds.rectangle(sbox, fill=190)

        col_w = sw / 6.0
        for c in range(6):
            cx0_c = int(sx0 + c * col_w)
            cx1_c = int(sx0 + (c + 1) * col_w)
            hot = hots[c]
            # Cold (blue つめたい) or Hot (red あったか〜い) top indicator bar
            bar_col = (228, 38, 36) if hot else (22, 128, 236)
            bar_em = (242, 48, 38) if hot else (28, 152, 255)
            bar_box = (cx0_c + 4, sy0 + 8, cx1_c - 4, sy0 + int(sh * 0.42))
            da.rounded_rectangle(bar_box, radius=6, fill=bar_col)
            de.rounded_rectangle(bar_box, radius=6, fill=bar_em)
            draw_centered_text(da, bar_box, "あったか〜い" if hot else "つめたい", f_temp, (255, 255, 255))
            draw_centered_text(de, bar_box, "あったか〜い" if hot else "つめたい", f_temp, (255, 255, 255))

            # Price tag + glowing push-button indicator in lower half
            pbox = (cx0_c + 6, sy0 + int(sh * 0.48), cx0_c + int(col_w * 0.46), sy1 - 10)
            da.rounded_rectangle(pbox, radius=5, fill=(250, 252, 255), outline=(146, 154, 166), width=2)
            draw_centered_text(da, pbox, prices[c], f_price, (24, 30, 42))

            btn_box = (cx0_c + int(col_w * 0.50), sy0 + int(sh * 0.48), cx1_c - 8, sy1 - 10)
            if c == sold_col:
                da.rounded_rectangle(btn_box, radius=8, fill=(196, 36, 42), outline=(92, 24, 28), width=3)
                de.rounded_rectangle(btn_box, radius=8, fill=(235, 36, 42))
                draw_centered_text(da, btn_box, "うりきれ", f_sold, (255, 240, 240))
                draw_centered_text(de, btn_box, "うりきれ", f_sold, (255, 240, 240))
            else:
                da.rounded_rectangle(btn_box, radius=8, fill=(242, 248, 255), outline=(112, 128, 146), width=3)
                de.rounded_rectangle(btn_box, radius=8, fill=(132, 224, 255))
                # Glowing center LED dot on button
                bmx = (btn_box[0] + btn_box[2]) // 2
                bmy = (btn_box[1] + btn_box[3]) // 2
                da.ellipse([bmx - 12, bmy - 7, bmx + 12, bmy + 7], fill=(48, 232, 118))
                de.ellipse([bmx - 12, bmy - 7, bmx + 12, bmy + 7], fill=(56, 255, 136))
            dh.rounded_rectangle(btn_box, radius=8, fill=192, outline=96, width=3)

    # =========================================================================
    # BOTTOM-RIGHT BOTTOM (u: 0.50..1.00, v: 0.00..0.25): CAPS, CAN TOPS, CHROME
    # =========================================================================
    # Row of 8 screw-cap / bottle-shoulder swatches (v: 0.125..0.25, u: 0.50..1.00)
    cap_colors = [
        (220, 28, 36),   # 0 red cap (cola)
        (32, 138, 62),   # 1 green cap (tea)
        (22, 108, 222),  # 2 blue cap (aqua)
        (246, 132, 18),  # 3 orange cap
        (244, 206, 28),  # 4 yellow cap
        (244, 152, 182), # 5 pink cap
        (248, 250, 252), # 6 white cap / milk / water
        (222, 180, 62),  # 7 gold cap / coffee / energy
    ]
    for i, col in enumerate(cap_colors):
        cu0 = 0.50 + i * (0.50 / 8.0)
        cu1 = 0.50 + (i + 1) * (0.50 / 8.0)
        cbox = uv_to_px_rect(cu0, 0.125, cu1, 0.25)
        da.rectangle(cbox, fill=col)
        # Subtle glow so caps stay readable at night inside showcase
        de.rectangle(cbox, fill=tuple(int(c * 0.28) for c in col))
        dm.rectangle(cbox, fill=15)
        ds.rectangle(cbox, fill=215)

    # Left-bottom (u: 0.50..0.75, v: 0.00..0.125): Brushed aluminum can top / pull-tab & showcase chrome trim
    can_top = uv_to_px_rect(0.50, 0.00, 0.75, 0.125)
    fill_horizontal_gradient(albedo, can_top, (206, 214, 224), (172, 180, 192))
    de.rectangle(can_top, fill=(36, 40, 46))
    dm.rectangle(can_top, fill=235)
    ds.rectangle(can_top, fill=208)
    # Subtle circular rim & pull-tab detail in center
    tcx = (can_top[0] + can_top[2]) // 2
    tcy = (can_top[1] + can_top[3]) // 2
    da.ellipse([tcx - 95, tcy - 95, tcx + 95, tcy + 95], outline=(128, 134, 144), width=8)
    dh.ellipse([tcx - 95, tcy - 95, tcx + 95, tcy + 95], outline=188, width=8)
    da.rounded_rectangle([tcx - 18, tcy - 54, tcx + 18, tcy + 44], radius=14, fill=(146, 152, 162), outline=(92, 98, 108), width=4)
    dh.rounded_rectangle([tcx - 18, tcy - 54, tcx + 18, tcy + 44], radius=14, fill=176)

    # Right-bottom (u: 0.75..1.00, v: 0.00..0.125): Glossy white shelf deck & clear PET bottle shoulder tint
    shelf_box = uv_to_px_rect(0.75, 0.00, 0.875, 0.125)
    da.rectangle(shelf_box, fill=(236, 240, 246))
    de.rectangle(shelf_box, fill=(92, 102, 118))
    dm.rectangle(shelf_box, fill=30)
    ds.rectangle(shelf_box, fill=215)

    pet_box = uv_to_px_rect(0.875, 0.00, 1.00, 0.125)
    fill_vertical_gradient(albedo, pet_box, (236, 248, 255), (206, 232, 248))
    de.rectangle(pet_box, fill=(72, 86, 104))
    dm.rectangle(pet_box, fill=10)
    ds.rectangle(pet_box, fill=244)

    normal = height_to_normal(height, strength=2.4)
    met_rgba = Image.merge("RGBA", (metal, metal, metal, smooth))

    albedo.save(os.path.join(OUT_DIR, "fuyuki_vending_drinks_albedo.png"))
    emiss.save(os.path.join(OUT_DIR, "fuyuki_vending_drinks_emission.png"))
    normal.save(os.path.join(OUT_DIR, "fuyuki_vending_drinks_normal.png"))
    met_rgba.save(os.path.join(OUT_DIR, "fuyuki_vending_drinks_metallic.png"))
    print("Saved fuyuki_vending_drinks_* (2048x2048)")


if __name__ == "__main__":
    generate_cabinet_atlas()
    generate_drinks_atlas()
