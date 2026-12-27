#!/usr/bin/env python3
"""
Builds the 5 AAA UI PNG assets + Sprite .png.meta files + QA contact sheet
for the promoted Strategic Mini-Boss: General Hidra-Dragão de 3 Cabeças
(khardun_general_dragao_tres_cabecas).

Outputs (512x512 RGBA PNG + deterministic .png.meta):
  1. Game/Assets/Resources/Textures/UI/StrategicMiniBosses/Portraits/portrait_khardun_general_dragao_tres_cabecas.png
  2. Game/Assets/Resources/Textures/UI/StrategicMiniBosses/Skills/icon_khardun_general_dragao_tres_cabecas_s1.png
  3. Game/Assets/Resources/Textures/UI/StrategicMiniBosses/Skills/icon_khardun_general_dragao_tres_cabecas_s2.png
  4. Game/Assets/Resources/Textures/UI/StrategicMiniBosses/Skills/icon_khardun_general_dragao_tres_cabecas_s3.png
  5. Game/Assets/Resources/Textures/UI/StrategicMiniBosses/Vfx/vfx_mb_sigil_hidra_forja.png

QA Contact Sheet:
  <artifacts_dir>/hydra_miniboss_ui_art_qa.png
"""
import hashlib
import math
import os
import re
from pathlib import Path

from PIL import Image, ImageDraw, ImageEnhance, ImageFilter

REPO = Path("/home/antigravity/maykecorrea/PlanetExplorer")
ASSETS = REPO / "Game" / "Assets"
UI_ROOT = ASSETS / "Resources" / "Textures" / "UI" / "StrategicMiniBosses"
ARTIFACTS = Path("/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636")

META_TEMPLATE = UI_ROOT / "Portraits" / "portrait_mb_cao_basalto_magma.png.meta"

# Source art inputs
RAW_PORTRAIT = Path("/tmp/hydra_mb_raw_portrait_full.png")
RAW_PORTRAIT_FALLBACK = Path("/tmp/hydra_mb_raw_portrait.png")
RAW_S1 = ARTIFACTS / "hydra_s1_raw_1798349038010.jpg"
RAW_S2 = ARTIFACTS / "hydra_s2_raw_1798349038661.jpg"
RAW_S3 = ARTIFACTS / "hydra_s3_raw_1798349036242.jpg"
RAW_SIGIL = ARTIFACTS / "hydra_sigil_raw_1798349037157.jpg"

SPECIES_ID = "khardun_general_dragao_tres_cabecas"
OUT_PORTRAIT = UI_ROOT / "Portraits" / f"portrait_{SPECIES_ID}.png"
OUT_S1 = UI_ROOT / "Skills" / f"icon_{SPECIES_ID}_s1.png"
OUT_S2 = UI_ROOT / "Skills" / f"icon_{SPECIES_ID}_s2.png"
OUT_S3 = UI_ROOT / "Skills" / f"icon_{SPECIES_ID}_s3.png"
OUT_SIGIL = UI_ROOT / "Vfx" / "vfx_mb_sigil_hidra_forja.png"
OUT_QA = ARTIFACTS / "hydra_miniboss_ui_art_qa.png"

SIZE = 512


def collect_existing_guids(exclude_paths):
    guids = set()
    excl = {str(p.resolve()) for p in exclude_paths}
    for root, _, files in os.walk(ASSETS):
        for f in files:
            if not f.endswith(".meta"):
                continue
            p = Path(root) / f
            if str(p.resolve()) in excl:
                continue
            try:
                txt = p.read_text(encoding="utf-8", errors="ignore")
                m = re.search(r"^guid:\s*([0-9a-f]{32})", txt, re.M)
                if m:
                    guids.add(m.group(1))
            except OSError:
                pass
    return guids


def deterministic_guid(key: str, used: set) -> str:
    salt = 0
    while True:
        seed = f"mb_hydra_3c:{key}" if salt == 0 else f"mb_hydra_3c:{key}:{salt}"
        g = hashlib.md5(seed.encode("utf-8")).hexdigest()
        if g not in used:
            used.add(g)
            return g
        salt += 1


def write_sprite_meta(png_path: Path, key: str, used_guids: set):
    meta_path = Path(str(png_path) + ".meta")
    tpl = META_TEMPLATE.read_text(encoding="utf-8")
    # Preserve existing GUID if regenerating
    existing_guid = None
    if meta_path.exists():
        m = re.search(r"^guid:\s*([0-9a-f]{32})", meta_path.read_text(encoding="utf-8", errors="ignore"), re.M)
        if m:
            existing_guid = m.group(1)
    guid = existing_guid if existing_guid and existing_guid not in used_guids else deterministic_guid(key, used_guids)
    used_guids.add(guid)
    out = re.sub(r"^guid:\s*[0-9a-f]{32}", f"guid: {guid}", tpl, count=1, flags=re.M)
    # Ensure maxTextureSize is 512 for crisp UI sprites
    out = re.sub(r"(maxTextureSize:\s*)\d+", r"\g<1>512", out)
    meta_path.write_text(out, encoding="utf-8")
    return guid


def octagon_points(cx, cy, radius):
    pts = []
    for i in range(8):
        ang = math.radians(22.5 + i * 45.0)
        pts.append((cx + math.cos(ang) * radius, cy + math.sin(ang) * radius))
    return pts


def build_octagon_icon(src_path: Path, out_path: Path, outer_color, inner_color, is_ultimate=False):
    art = Image.open(src_path).convert("RGBA")
    art = art.resize((SIZE, SIZE), Image.Resampling.LANCZOS)
    art = ImageEnhance.Contrast(art).enhance(1.08)
    art = ImageEnhance.Color(art).enhance(1.10)
    art = ImageEnhance.Sharpness(art).enhance(1.12)

    cx = cy = SIZE / 2.0
    # Slight soft shadow behind octagon
    canvas = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    shadow = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    sdraw = ImageDraw.Draw(shadow)
    sdraw.polygon(octagon_points(cx, cy, 240), fill=(0, 0, 0, 175))
    shadow = shadow.filter(ImageFilter.GaussianBlur(10))
    canvas.alpha_composite(shadow)

    # Outer fiery glow for Ultimate
    if is_ultimate:
        glow = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
        gdraw = ImageDraw.Draw(glow)
        gdraw.polygon(octagon_points(cx, cy, 244), outline=(255, 165, 35, 220), width=16)
        glow = glow.filter(ImageFilter.GaussianBlur(10))
        canvas.alpha_composite(glow)

    # Clipped artwork inside octagon
    mask = Image.new("L", (SIZE, SIZE), 0)
    ImageDraw.Draw(mask).polygon(octagon_points(cx, cy, 231), fill=255)
    # Dark obsidian base fill inside mask
    base_plate = Image.new("RGBA", (SIZE, SIZE), (18, 12, 10, 255))
    base_plate.alpha_composite(art)
    # Subtle vignette for high readability
    vig = Image.new("L", (SIZE, SIZE), 0)
    vdraw = ImageDraw.Draw(vig)
    for r in range(240, 140, -5):
        a = int(110 * ((r - 140) / 100.0) ** 1.6)
        vdraw.ellipse((cx - r, cy - r, cx + r, cy + r), outline=a, width=6)
    dark_ov = Image.new("RGBA", (SIZE, SIZE), (14, 6, 4, 255))
    base_plate = Image.composite(dark_ov, base_plate, vig.filter(ImageFilter.GaussianBlur(6)))

    canvas.paste(base_plate, (0, 0), mask)

    # Crisp double octagonal metallic bezel matching existing StrategicMiniBosses family
    bdraw = ImageDraw.Draw(canvas)
    bdraw.polygon(octagon_points(cx, cy, 236), outline=(28, 14, 8, 255), width=12)
    bdraw.polygon(octagon_points(cx, cy, 232), outline=outer_color, width=9)
    bdraw.polygon(octagon_points(cx, cy, 222), outline=inner_color, width=3)

    # Four cardinal diamond gems (extra sovereign crest on Ultimate)
    d_size = 17 if is_ultimate else 13
    dist = 232
    for dx, dy in ((0, -dist), (dist, 0), (0, dist), (-dist, 0)):
        px, py = cx + dx, cy + dy
        diamond = [(px, py - d_size), (px + d_size, py), (px, py + d_size), (px - d_size, py)]
        bdraw.polygon(diamond, fill=inner_color, outline=(42, 16, 6, 255))
        if is_ultimate:
            s = d_size * 0.45
            bdraw.polygon([(px, py - s), (px + s, py), (px, py + s), (px - s, py)], fill=(255, 248, 210, 255))

    if is_ultimate:
        # Subtle diagonal corner gold crown ticks on the 4 chamfered edges
        for deg in (45, 135, 225, 315):
            ang = math.radians(deg)
            px = cx + math.cos(ang) * 214
            py = cy + math.sin(ang) * 214
            bdraw.ellipse((px - 5, py - 5, px + 5, py + 5), fill=(255, 230, 140, 255), outline=(120, 42, 10, 255))

    canvas.save(out_path, "PNG")


def build_portrait(out_path: Path):
    src = RAW_PORTRAIT if RAW_PORTRAIT.exists() else RAW_PORTRAIT_FALLBACK
    bust = Image.open(src).convert("RGBA")
    # Crop tightly around visible alpha bbox so monster fills frame majestically
    bbox = bust.getbbox()
    if bbox:
        bust = bust.crop(bbox)

    # Scale to fit comfortably inside a 428px circle/octagon with breathing room
    target_box = 442
    w, h = bust.size
    sc = min(target_box / w, target_box / h)
    nw, nh = int(round(w * sc)), int(round(h * sc))
    bust = bust.resize((nw, nh), Image.Resampling.LANCZOS)
    bust = ImageEnhance.Contrast(bust).enhance(1.10)
    bust = ImageEnhance.Color(bust).enhance(1.16)
    bust = ImageEnhance.Sharpness(bust).enhance(1.15)

    cx = cy = SIZE / 2.0
    canvas = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))

    # Warm molten-bronze rim glow silhouette behind the 3D bust for figure-ground pop
    b_alpha = bust.split()[3]
    glow_layer = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    px = int(round((SIZE - nw) / 2.0))
    py = int(round((SIZE - nh) / 2.0)) + 8
    amber = Image.new("RGBA", (nw, nh), (255, 118, 28, 195))
    glow_layer.paste(amber, (px, py), b_alpha)
    glow_layer = glow_layer.filter(ImageFilter.GaussianBlur(14))

    # Composite translucent dark volcanic medallion backdrop behind the 3D model
    bg = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    bg_draw = ImageDraw.Draw(bg)
    bg_draw.polygon(octagon_points(cx, cy, 238), fill=(26, 13, 8, 235))
    # Radial ember bloom inside medallion
    bloom = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    bl_draw = ImageDraw.Draw(bloom)
    bl_draw.ellipse((cx - 170, cy - 120, cx + 170, cy + 200), fill=(190, 68, 14, 115))
    bloom = bloom.filter(ImageFilter.GaussianBlur(42))
    mask = Image.new("L", (SIZE, SIZE), 0)
    ImageDraw.Draw(mask).polygon(octagon_points(cx, cy, 234), fill=255)
    bg = Image.composite(Image.alpha_composite(bg, bloom), Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0)), mask)

    canvas.alpha_composite(bg)
    canvas.alpha_composite(glow_layer)
    # Clip bust lightly so corners don't escape medallion
    bust_full = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    bust_full.paste(bust, (px, py), bust)
    # Keep top horns overflowing slightly for dramatic AAA depth, clip lower edge cleanly
    lower_mask = Image.new("L", (SIZE, SIZE), 255)
    lm_draw = ImageDraw.Draw(lower_mask)
    poly_ext = octagon_points(cx, cy, 234)
    med_mask = Image.new("L", (SIZE, SIZE), 0)
    ImageDraw.Draw(med_mask).polygon(poly_ext, fill=255)
    # Allow upper half to pop up to 16px outside bezel
    top_pop = Image.new("L", (SIZE, SIZE), 0)
    ImageDraw.Draw(top_pop).rectangle((0, 0, SIZE, int(cy)), fill=255)
    comb_mask = Image.composite(Image.new("L", (SIZE, SIZE), 255), med_mask, top_pop)

    # Ornate bronze bezel BEFORE popping top horns over it
    bdraw = ImageDraw.Draw(canvas)
    bdraw.polygon(octagon_points(cx, cy, 240), outline=(26, 12, 6, 255), width=12)
    bdraw.polygon(octagon_points(cx, cy, 236), outline=(255, 118, 28, 255), width=8)
    bdraw.polygon(octagon_points(cx, cy, 226), outline=(255, 214, 112, 255), width=3)

    canvas.paste(bust_full, (0, 0), Image.composite(bust_full.split()[3], Image.new("L", (SIZE, SIZE), 0), comb_mask))

    # Re-stamp cardinal diamond gems on top
    for dx, dy in ((0, -236), (236, 0), (0, 236), (-236, 0)):
        gx, gy = cx + dx, cy + dy
        d = 14
        bdraw.polygon([(gx, gy - d), (gx + d, gy), (gx, gy + d), (gx - d, gy)],
                      fill=(255, 218, 120, 255), outline=(45, 16, 6, 255))

    canvas.save(out_path, "PNG")


def build_sigil(src_path: Path, out_path: Path):
    rgb = Image.open(src_path).convert("RGB").resize((SIZE, SIZE), Image.Resampling.LANCZOS)
    rgb = ImageEnhance.Contrast(rgb).enhance(1.12)
    rgb = ImageEnhance.Color(rgb).enhance(1.16)
    pix = rgb.load()
    out = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    opix = out.load()

    cx = cy = (SIZE - 1) / 2.0
    max_r = SIZE * 0.485
    for y in range(SIZE):
        for x in range(SIZE):
            r, g, b = pix[x, y]
            # Perceptual brightness + saturation to extract bronze/ember decal cleanly from #000000
            lum = 0.299 * r + 0.587 * g + 0.114 * b
            mx = max(r, g, b)
            val = max(lum, mx * 0.85)
            # Circular vignette cutoff
            d = math.hypot(x - cx, y - cy) / max_r
            if d >= 1.0:
                radial = 0.0
            elif d > 0.90:
                radial = (1.0 - d) / 0.10
            else:
                radial = 1.0
            # Remove near-black background cleanly
            if val <= 16.0:
                a = 0.0
            else:
                a = min(1.0, ((val - 16.0) / 115.0) ** 0.78)
            alpha = int(round(max(0.0, min(1.0, a * radial)) * 255.0))
            if alpha == 0:
                opix[x, y] = (0, 0, 0, 0)
            else:
                # Slight color un-premultiply boost so transparent floor sigil glows richly in Unity
                boost = min(1.45, 1.0 / max(0.45, (alpha / 255.0) ** 0.45))
                rr = min(255, int(r * boost))
                gg = min(255, int(g * boost))
                bb = min(255, int(b * boost))
                opix[x, y] = (rr, gg, bb, alpha)

    out.save(out_path, "PNG")


def make_checker(w, h, cell=16):
    im = Image.new("RGBA", (w, h), (38, 42, 50, 255))
    d = ImageDraw.Draw(im)
    for y in range(0, h, cell):
        for x in range(0, w, cell):
            if ((x // cell) + (y // cell)) % 2 == 0:
                d.rectangle((x, y, x + cell - 1, y + cell - 1), fill=(58, 63, 74, 255))
    return im


def build_qa_sheet(out_qa: Path):
    items = [
        ("PORTRAIT\n(3D + Bronze Bezel)", OUT_PORTRAIT),
        ("S1: Sopro Triplo\nda Forja", OUT_S1),
        ("S2: Egide das\nEngrenagens", OUT_S2),
        ("S3: Cataclismo\n(ULTIMATE)", OUT_S3),
        ("VFX SIGIL\n(Alpha Decal)", OUT_SIGIL),
    ]
    tile = 280
    pad = 20
    header_h = 62
    cols = len(items)
    rows = 2  # Row 0: dark obsidian bg, Row 1: transparency checkerboard
    W = cols * (tile + pad) + pad
    H = header_h + rows * (tile + 46) + pad
    sheet = Image.new("RGBA", (W, H), (14, 15, 20, 255))
    d = ImageDraw.Draw(sheet)
    d.text((pad, 18), "GENERAL HIDRA-DRAGAO DE 3 CABECAS — MINI-BOSS UI ART QA (5 ASSETS, 512x512 RGBA)",
           fill=(255, 209, 102, 255))
    d.text((pad, 38), "Row 1: Dark Obsidian Backdrop  |  Row 2: Alpha Checkerboard Transparency Check",
           fill=(195, 198, 210, 255))

    for i, (label, path) in enumerate(items):
        img = Image.open(path).convert("RGBA").resize((tile, tile), Image.Resampling.LANCZOS)
        x = pad + i * (tile + pad)

        # Row 0: Dark bg
        y0 = header_h
        dark = Image.new("RGBA", (tile, tile), (16, 18, 24, 255))
        dark.alpha_composite(img)
        sheet.paste(dark, (x, y0))
        d.rectangle((x, y0, x + tile, y0 + tile), outline=(92, 62, 34, 255), width=2)
        d.text((x + 6, y0 + tile + 6), label, fill=(242, 232, 212, 255))

        # Row 1: Checkerboard alpha check
        y1 = header_h + tile + 46
        chk = make_checker(tile, tile, 16)
        chk.alpha_composite(img)
        sheet.paste(chk, (x, y1))
        d.rectangle((x, y1, x + tile, y1 + tile), outline=(120, 92, 52, 255), width=2)
        d.text((x + 6, y1 + tile + 6), path.name[:34], fill=(168, 178, 194, 255))

    sheet.convert("RGB").save(out_qa, "PNG")


def main():
    for p in (OUT_PORTRAIT, OUT_S1, OUT_S2, OUT_S3, OUT_SIGIL):
        p.parent.mkdir(parents=True, exist_ok=True)

    build_portrait(OUT_PORTRAIT)
    build_octagon_icon(RAW_S1, OUT_S1, outer_color=(255, 107, 26, 255), inner_color=(255, 209, 102, 255), is_ultimate=False)
    build_octagon_icon(RAW_S2, OUT_S2, outer_color=(245, 158, 11, 255), inner_color=(255, 230, 128, 255), is_ultimate=False)
    build_octagon_icon(RAW_S3, OUT_S3, outer_color=(255, 42, 31, 255), inner_color=(255, 198, 56, 255), is_ultimate=True)
    build_sigil(RAW_SIGIL, OUT_SIGIL)

    targets = [OUT_PORTRAIT, OUT_S1, OUT_S2, OUT_S3, OUT_SIGIL]
    used_guids = collect_existing_guids([Path(str(p) + ".meta") for p in targets])
    for key, p in zip(("portrait", "s1", "s2", "s3", "sigil"), targets):
        g = write_sprite_meta(p, key, used_guids)
        sz = p.stat().st_size / 1024.0
        print(f"[OK] {p.relative_to(REPO)} ({sz:.1f} KB) guid={g}")

    build_qa_sheet(OUT_QA)
    print(f"[QA] {OUT_QA} ({OUT_QA.stat().st_size / 1024.0:.1f} KB)")


if __name__ == "__main__":
    main()
