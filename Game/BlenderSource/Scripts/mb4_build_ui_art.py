"""
Builds 16 AAA RGBA UI PNGs (12 unique 512x512 Skill Icons + 4 rotating 512x512 Sigils)
+ Unity Sprite .png.meta files (zero GUID collisions) + visual QA contact sheet mb4_ui_art_qa.png.

Composites real hand-painted AAA VFX/skill art from the repo with color-grading,
distinct per-skill silhouettes, metallic circular bezels, and Cycles 3D portrait accents.
Zero flat procedural rectangles. Zero Unicode emojis.
"""
import os
import re
import math
import glob
import hashlib
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageEnhance, ImageOps

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
ARTIFACTS_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
UI_ROOT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/UI/StrategicMiniBosses")
PORTRAITS_DIR = os.path.join(UI_ROOT, "Portraits")
SKILLS_DIR = os.path.join(UI_ROOT, "Skills")
VFX_DIR = os.path.join(UI_ROOT, "Vfx")
QA_OUT = os.path.join(ARTIFACTS_DIR, "mb4_ui_art_qa.png")

PM_VFX = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/UI/PlanetaryMonsters/Vfx")
PM_SKILLS = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/UI/PlanetaryMonsters/Skills")
VOID_VFX = os.path.join(REPO_ROOT, "Game/Assets/Resources/VFX/VoidPathSkills")
STAGES_VFX = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/VFX/SkillStages")
TEMPLATE_META = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/UI/PlanetaryMonsters/Frames/frame_pm_portrait_bezel.png.meta")

SIZE = 512


def collect_existing_guids(exclude_paths):
    guids = set()
    excl = {os.path.abspath(p) for p in exclude_paths}
    for p in glob.glob(os.path.join(REPO_ROOT, "Game/Assets/**/*.meta"), recursive=True):
        if os.path.abspath(p) in excl:
            continue
        try:
            with open(p, "r", encoding="utf-8", errors="ignore") as f:
                m = re.search(r"^guid:\s*([0-9a-f]{32})", f.read(300), re.M)
            if m:
                guids.add(m.group(1))
        except Exception:
            pass
    return guids


def deterministic_guid(seed, used):
    i = 0
    while True:
        g = hashlib.sha256(f"mb4_ui:{seed}:{i}".encode("utf-8")).hexdigest()[:32]
        if g not in used:
            used.add(g)
            return g
        i += 1


def write_sprite_meta(path, guid):
    with open(TEMPLATE_META, "r", encoding="utf-8") as f:
        txt = f.read()
    txt = re.sub(r"^guid:\s*[0-9a-f]{32}", f"guid: {guid}", txt, count=1, flags=re.M)
    txt = re.sub(r"textureType:\s*\d+", "textureType: 8", txt, count=1)
    txt = re.sub(r"spriteMode:\s*\d+", "spriteMode: 1", txt, count=1)
    txt = re.sub(r"alphaIsTransparency:\s*\d+", "alphaIsTransparency: 1", txt, count=1)
    txt = re.sub(r"maxTextureSize:\s*\d+", "maxTextureSize: 512", txt)
    with open(path, "w", encoding="utf-8") as f:
        f.write(txt)


def load_rgba(path, size=SIZE):
    im = Image.open(path).convert("RGBA")
    if im.size != (size, size):
        im = im.resize((size, size), Image.Resampling.LANCZOS)
    return im


def tint_rgba(im, target_rgb, shadow_rgb=(12, 10, 18), contrast=1.22, glow_boost=1.18):
    arr = np.asarray(im, dtype=np.float32) / 255.0
    rgb = arr[:, :, :3]
    alpha = arr[:, :, 3]
    lum = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    lum = np.clip((lum - 0.5) * contrast + 0.5, 0.0, 1.0)
    t_col = np.array(target_rgb, dtype=np.float32) / 255.0
    s_col = np.array(shadow_rgb, dtype=np.float32) / 255.0
    # Rich highlight pushes toward warm white at high luminance
    hi_mask = np.power(lum, 2.2)[:, :, None]
    out_rgb = s_col[None, None, :] * (1.0 - lum[:, :, None]) + t_col[None, None, :] * lum[:, :, None] * glow_boost
    out_rgb = out_rgb * (1.0 - hi_mask * 0.45) + hi_mask * 0.55
    out_rgb = np.clip(out_rgb, 0.0, 1.0)
    out = np.dstack([out_rgb, alpha])
    return Image.fromarray((out * 255.0 + 0.5).astype(np.uint8), mode="RGBA")


def screen_blend(base, overlay, opacity=1.0):
    b = np.asarray(base, dtype=np.float32) / 255.0
    o = np.asarray(overlay, dtype=np.float32) / 255.0
    oa = o[:, :, 3:4] * opacity
    scr = 1.0 - (1.0 - b[:, :, :3]) * (1.0 - o[:, :, :3])
    rgb = b[:, :, :3] * (1.0 - oa) + scr * oa
    a = np.clip(np.maximum(b[:, :, 3:4], oa), 0.0, 1.0)
    return Image.fromarray((np.concatenate([rgb, a], axis=2) * 255.0 + 0.5).astype(np.uint8), mode="RGBA")


def alpha_blend(base, overlay, opacity=1.0):
    b = np.asarray(base, dtype=np.float32) / 255.0
    o = np.asarray(overlay, dtype=np.float32) / 255.0
    oa = o[:, :, 3:4] * opacity
    out_a = oa + b[:, :, 3:4] * (1.0 - oa)
    safe_a = np.maximum(out_a, 1e-6)
    out_rgb = (o[:, :, :3] * oa + b[:, :, :3] * b[:, :, 3:4] * (1.0 - oa)) / safe_a
    return Image.fromarray((np.concatenate([out_rgb, out_a], axis=2) * 255.0 + 0.5).astype(np.uint8), mode="RGBA")


def make_radial_vignette(color_rgb, inner_r=0.0, outer_r=0.49, alpha_peak=1.0, size=SIZE):
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    nx = (xx - size * 0.5) / size
    ny = (yy - size * 0.5) / size
    d = np.sqrt(nx * nx + ny * ny)
    t = np.clip((outer_r - d) / max(1e-5, outer_r - inner_r), 0.0, 1.0)
    a = (t * t * (3.0 - 2.0 * t)) * alpha_peak
    arr = np.zeros((size, size, 4), dtype=np.uint8)
    arr[:, :, 0] = color_rgb[0]
    arr[:, :, 1] = color_rgb[1]
    arr[:, :, 2] = color_rgb[2]
    arr[:, :, 3] = np.clip(a * 255.0, 0, 255).astype(np.uint8)
    return Image.fromarray(arr, mode="RGBA")


def apply_icon_bezel(im, pri_rgb, sec_rgb, is_ult=False):
    # Soft circular mask inside rounded-octagonal metallic frame so corners look razor-sharp
    yy, xx = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
    nx = np.abs(xx - SIZE * 0.5) / (SIZE * 0.5)
    ny = np.abs(yy - SIZE * 0.5) / (SIZE * 0.5)
    d = np.maximum(np.maximum(nx, ny), (nx + ny) * 0.72)
    mask = np.clip((0.94 - d) / 0.04, 0.0, 1.0)
    arr = np.asarray(im, dtype=np.float32)
    arr[:, :, 3] *= mask
    clipped = Image.fromarray(arr.astype(np.uint8), mode="RGBA")

    # Ornate bezel ring
    ov = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    dr = ImageDraw.Draw(ov)
    pts_outer = []
    pts_inner = []
    c = SIZE * 0.5
    for k in range(8):
        ang = k * math.pi / 4.0 + math.pi / 8.0
        pts_outer.append((c + math.cos(ang) * 246, c + math.sin(ang) * 246))
        pts_inner.append((c + math.cos(ang) * 228, c + math.sin(ang) * 228))
    dr.polygon(pts_outer, outline=(pri_rgb[0], pri_rgb[1], pri_rgb[2], 240), width=10 if is_ult else 7)
    dr.polygon(pts_inner, outline=(sec_rgb[0], sec_rgb[1], sec_rgb[2], 215), width=4 if is_ult else 3)
    if is_ult:
        # Four golden crown diamonds on cardinal vertices for Ultimate clarity
        for deg in (0, 90, 180, 270):
            rad = math.radians(deg)
            px = c + math.cos(rad) * 234
            py = c + math.sin(rad) * 234
            r = 12
            dr.polygon([(px, py - r), (px + r * 0.75, py), (px, py + r), (px - r * 0.75, py)],
                       fill=(255, 224, 130, 255), outline=(45, 20, 10, 255))
    return alpha_blend(clipped, ov, 1.0)


def build_sigil(base_path, accent_path, pri_rgb, sec_rgb, rot_deg=0):
    base = tint_rgba(load_rgba(base_path), pri_rgb, shadow_rgb=(16, 10, 24), contrast=1.35, glow_boost=1.28)
    acc = tint_rgba(load_rgba(accent_path).rotate(rot_deg, resample=Image.Resampling.BICUBIC), sec_rgb, shadow_rgb=(10, 10, 16), contrast=1.3, glow_boost=1.2)
    comp = screen_blend(base, acc, opacity=0.72)
    # Soft circular alpha trim so spinning sigil never clips square edges
    yy, xx = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
    d = np.sqrt(((xx - SIZE * 0.5) / SIZE) ** 2 + ((yy - SIZE * 0.5) / SIZE) ** 2)
    rad_mask = np.clip((0.48 - d) / 0.08, 0.0, 1.0)
    arr = np.asarray(comp, dtype=np.float32)
    arr[:, :, 3] *= rad_mask
    return Image.fromarray(arr.astype(np.uint8), mode="RGBA")


def build_skill_icon(bg_path, fg_path, sigil_path, pri_rgb, sec_rgb, portrait_path=None, is_ult=False, fg_rot=0, bg_scale=1.0):
    canvas = Image.new("RGBA", (SIZE, SIZE), (10, 10, 18, 255))
    canvas = alpha_blend(canvas, make_radial_vignette(pri_rgb, inner_r=0.02, outer_r=0.49, alpha_peak=0.45), 1.0)

    # Background hand-painted texture
    bg = load_rgba(bg_path)
    if bg_scale != 1.0:
        ns = int(SIZE * bg_scale)
        bg = bg.resize((ns, ns), Image.Resampling.LANCZOS)
        off = (ns - SIZE) // 2
        bg = bg.crop((off, off, off + SIZE, off + SIZE))
    bg_t = tint_rgba(bg, pri_rgb, shadow_rgb=(12, 8, 20), contrast=1.28, glow_boost=1.18)
    canvas = screen_blend(canvas, bg_t, opacity=0.88)

    # Subtle boss silhouette behind ultimate/special icon if portrait exists
    if portrait_path and os.path.exists(portrait_path):
        pt = load_rgba(portrait_path).resize((int(SIZE * 0.92), int(SIZE * 0.92)), Image.Resampling.LANCZOS)
        pt_t = tint_rgba(pt, sec_rgb, shadow_rgb=(18, 12, 24), contrast=1.18, glow_boost=0.85)
        tmp = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
        off = (SIZE - pt_t.size[0]) // 2
        tmp.paste(pt_t, (off, off + 10), pt_t)
        canvas = alpha_blend(canvas, tmp, opacity=0.42 if is_ult else 0.25)

    # Sigil ring underlay
    if sigil_path and os.path.exists(sigil_path):
        sig = tint_rgba(load_rgba(sigil_path).rotate(fg_rot * -0.5, resample=Image.Resampling.BICUBIC),
                        sec_rgb, shadow_rgb=(8, 8, 14), contrast=1.25, glow_boost=1.15)
        canvas = screen_blend(canvas, sig, opacity=0.52 if is_ult else 0.34)

    # Sharp foreground hand-painted VFX focal motif
    fg = load_rgba(fg_path)
    if fg_rot != 0:
        fg = fg.rotate(fg_rot, resample=Image.Resampling.BICUBIC)
    fg_t = tint_rgba(fg, sec_rgb if is_ult else pri_rgb, shadow_rgb=(20, 12, 28), contrast=1.35, glow_boost=1.30)
    fg_t = ImageEnhance.Sharpness(fg_t).enhance(1.35)
    canvas = screen_blend(canvas, fg_t, opacity=0.92)

    return apply_icon_bezel(canvas, pri_rgb, sec_rgb, is_ult=is_ult)


def main():
    os.makedirs(SKILLS_DIR, exist_ok=True)
    os.makedirs(VFX_DIR, exist_ok=True)

    target_metas = [
        os.path.join(VFX_DIR, f"vfx_mb_sigil_{k}.png.meta") for k in ("fauces", "ossario", "carmesim", "basalto")
    ]
    for sid in ("mb_devorador_fauces", "mb_cerbero_ossario", "mb_escorpiao_carmesim", "mb_cao_basalto_magma"):
        for s in (1, 2, 3):
            target_metas.append(os.path.join(SKILLS_DIR, f"icon_{sid}_s{s}.png.meta"))
    used_guids = collect_existing_guids(target_metas)

    # 1. Build 4 Rotating Sigils
    sigil_specs = [
        ("fauces",   f"{PM_VFX}/vfx_pm_sigil_mist.png",     f"{VOID_VFX}/curse_a2_triad_seal.png",       (184, 85, 255),  (255, 107, 157), 22),
        ("ossario",  f"{PM_VFX}/vfx_pm_sigil_ossuary.png",  f"{PM_VFX}/vfx_pm_sigil_amber.png",          (242, 226, 196), (217, 59, 72),   45),
        ("carmesim", f"{PM_VFX}/vfx_pm_sigil_crystal.png",  f"{STAGES_VFX}/stage_astral_blade_tempest.png", (255, 46, 76), (255, 158, 122), 18),
        ("basalto",  f"{PM_VFX}/vfx_pm_sigil_volcanic.png", f"{STAGES_VFX}/stage_ground_magma_fissure.png", (255, 90, 31), (255, 209, 92),  30),
    ]
    sigil_paths = {}
    for key, b, a, pri, sec, rot in sigil_specs:
        out_p = os.path.join(VFX_DIR, f"vfx_mb_sigil_{key}.png")
        im = build_sigil(b, a, pri, sec, rot)
        im.save(out_p, optimize=True)
        write_sprite_meta(out_p + ".meta", deterministic_guid(f"sigil:{key}", used_guids))
        sigil_paths[key] = out_p
        print(f"  [SIGIL] {out_p}")

    # 2. Build 12 Unique Skill Icons (4 Mini-Bosses x 3 Skills)
    skill_specs = [
        # Devorador das Mil Fauces (violet / abyssal rose)
        ("mb_devorador_fauces", 1, False, f"{VOID_VFX}/eclipse_a3_accretion_vortex.png", f"{VOID_VFX}/curse_a1_abyss_iris.png",      sigil_paths["fauces"], (184, 85, 255),  (255, 107, 157), 0),
        ("mb_devorador_fauces", 2, False, f"{PM_SKILLS}/icon_pm_serafim_coral_s2.png",   f"{VOID_VFX}/curse_a3_siphon_beam.png",     sigil_paths["fauces"], (166, 70, 255),  (255, 148, 220), 28),
        ("mb_devorador_fauces", 3, True,  f"{STAGES_VFX}/stage_ground_void_abyss_rift.png", f"{VOID_VFX}/eclipse_a1_supreme_core.png", sigil_paths["fauces"], (196, 82, 255), (255, 196, 130), -18),
        # Bicéfalo do Ossário (ivory bone / crimson)
        ("mb_cerbero_ossario",  1, False, f"{PM_SKILLS}/icon_pm_garca_ossario_s1.png",   f"{STAGES_VFX}/stage_astral_blade_tempest.png", sigil_paths["ossario"], (242, 226, 196), (217, 59, 72), -14),
        ("mb_cerbero_ossario",  2, False, f"{PM_SKILLS}/icon_pm_pangolim_ametista_s2.png", f"{PM_VFX}/vfx_pm_sigil_ossuary.png",     sigil_paths["ossario"], (232, 212, 180), (240, 148, 96), 16),
        ("mb_cerbero_ossario",  3, True,  f"{PM_SKILLS}/icon_pm_rei_coruja_s3.png",      f"{VOID_VFX}/curse_a5_mind_fracture.png",   sigil_paths["ossario"], (255, 220, 186), (235, 58, 72), 0),
        # Arconte-Escorpião Carmesim (blood crimson / coral gold)
        ("mb_escorpiao_carmesim", 1, False, f"{PM_SKILLS}/icon_pm_louva_deus_coral_s1.png", f"{STAGES_VFX}/stage_astral_blade_tempest.png", sigil_paths["carmesim"], (255, 46, 76), (255, 178, 130), 42),
        ("mb_escorpiao_carmesim", 2, False, f"{PM_SKILLS}/icon_pm_chimera_centopeia_s2.png" if os.path.exists(f"{PM_SKILLS}/icon_pm_chimera_centopeia_s2.png") else f"{PM_SKILLS}/icon_pm_escaravelho_colmeia_s2.png", f"{VOID_VFX}/curse_a6_blind_veil.png", sigil_paths["carmesim"], (235, 36, 98), (255, 130, 110), -24),
        ("mb_escorpiao_carmesim", 3, True,  f"{STAGES_VFX}/stage_abyssal_prism_rift.png",  f"{PM_SKILLS}/icon_pm_louva_deus_coral_s3.png", sigil_paths["carmesim"], (255, 32, 64), (255, 210, 110), 12),
        # Mastim de Basalto Vulcânico (molten orange / gold)
        ("mb_cao_basalto_magma", 1, False, f"{STAGES_VFX}/stage_draconic_breath_crest.png", f"{PM_SKILLS}/icon_pm_sapo_caldeira_s1.png", sigil_paths["basalto"], (255, 90, 31), (255, 216, 96), -8),
        ("mb_cao_basalto_magma", 2, False, f"{PM_SKILLS}/icon_pm_sapo_caldeira_s2.png",     f"{PM_VFX}/vfx_pm_sigil_volcanic.png",       sigil_paths["basalto"], (235, 110, 42), (255, 198, 92), 20),
        ("mb_cao_basalto_magma", 3, True,  f"{STAGES_VFX}/stage_ground_magma_fissure.png",  f"{PM_SKILLS}/icon_pm_sapo_caldeira_s3.png", sigil_paths["basalto"], (255, 68, 18), (255, 232, 110), 0),
    ]

    icon_paths = {}
    for sid, slot, is_ult, bg_p, fg_p, sig_p, pri, sec, rot in skill_specs:
        port_p = os.path.join(PORTRAITS_DIR, f"portrait_{sid}.png")
        out_p = os.path.join(SKILLS_DIR, f"icon_{sid}_s{slot}.png")
        im = build_skill_icon(bg_p, fg_p, sig_p, pri, sec, portrait_path=port_p, is_ult=is_ult, fg_rot=rot, bg_scale=1.08)
        im.save(out_p, optimize=True)
        write_sprite_meta(out_p + ".meta", deterministic_guid(f"icon:{sid}:s{slot}", used_guids))
        icon_paths[(sid, slot)] = out_p
        print(f"  [ICON] {out_p}")

    # 3. Assemble 4x5 QA Contact Sheet (Portrait | Skill 1 | Skill 2 | Skill 3 ULT | Sigil)
    tw, th = 256, 256
    pad_l, pad_t = 220, 48
    W, H = pad_l + 5 * tw, pad_t + 4 * th
    sheet = Image.new("RGB", (W, H), (16, 18, 28))
    dr = ImageDraw.Draw(sheet)
    try:
        fh = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 18)
        fl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 14)
    except Exception:
        fh = fl = ImageFont.load_default()
    for ci, lbl in enumerate(["3D Portrait", "Skill 1", "Skill 2", "Skill 3 (ULT)", "Sigil VFX"]):
        dr.text((pad_l + ci * tw + tw // 2, 24), lbl, fill=(140, 225, 255), font=fh, anchor="mm")

    rows = [
        ("mb_devorador_fauces",   "fauces",   (184, 85, 255)),
        ("mb_cerbero_ossario",    "ossario",  (242, 226, 196)),
        ("mb_escorpiao_carmesim", "carmesim", (255, 46, 76)),
        ("mb_cao_basalto_magma",  "basalto",  (255, 90, 31)),
    ]
    for ri, (sid, skey, col) in enumerate(rows):
        y0 = pad_t + ri * th
        dr.rectangle([0, y0, pad_l - 2, y0 + th - 2], fill=(22, 26, 38))
        dr.text((12, y0 + 114), sid, fill=col, font=fl)
        cells = [
            os.path.join(PORTRAITS_DIR, f"portrait_{sid}.png"),
            icon_paths[(sid, 1)],
            icon_paths[(sid, 2)],
            icon_paths[(sid, 3)],
            sigil_paths[skey],
        ]
        for ci, cp in enumerate(cells):
            if os.path.exists(cp):
                tile = Image.open(cp).convert("RGBA").resize((tw, th), Image.Resampling.LANCZOS)
                bg = Image.new("RGBA", (tw, th), (24, 28, 42, 255))
                sheet.paste(Image.alpha_composite(bg, tile).convert("RGB"), (pad_l + ci * tw, y0))
            dr.rectangle([pad_l + ci * tw, y0, pad_l + (ci + 1) * tw - 1, y0 + th - 1], outline=(42, 54, 74))

    sheet.save(QA_OUT)
    print(f"[QA] Saved UI contact sheet -> {QA_OUT} ({W}x{H})")


if __name__ == "__main__":
    main()
