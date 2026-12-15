"""
Rebuild Avatar_M02 ("M02 · Boreal · Estrela Nórdica" — Nordic blond male) cleanly so it matches
portrait_M02.png instead of being a duplicate of Avatar_M03.

Pipeline:
  1. Loads Avatar_M05.fbx (canonical Master_Male_182 @ 1.82m, 78 bones, rigid hands, 7 Shrink_*
     shape keys, Col vertex colors, HeadHide UV2, wide-open eyes, straight nose, short side-parted hair).
  2. Renames mesh/material to AvatarBody_M02 / Mat_Avatar_M02 and applies subtle Nordic head
     refinements (sleeker crown, slightly narrower nose wings) strictly above Z > 1.56m across
     Basis + all Shrink_* shape keys, leaving neck/body/hands/armor fit 100% untouched.
  3. Bakes 2048x2048 float32 Object-Space Position and Normal maps in UV space via Cycles.
  4. Synthesizes Game/Assets/Resources/Models/Characters/Avatars/Textures/Avatar_M02_albedo.png:
       - Preserves black boxer shorts untouched.
       - Transfers body/head skin from M05 to fair Nordic skin (#E5C1A8, matched to portrait_M02.png)
         preserving pores, muscle shading, and anatomical detail, while removing baked cheek
         specular blowout and beard stubble.
       - Recolors all 3D hair regions (crown, top, sides, temples, nape, back) to natural, silky
         multi-tone Nordic golden-blond (albedo-calibrated luminance, zero black/camo streaks).
       - Projects portrait_M02.png (blue eyes, blond eyebrows, nose, lips, clean-shaven jaw,
         front hairline) onto the 3D face using pure 3D-continuous masks (zero UV seam steps!)
         and exact landmark-locked piecewise alignment.
       - Dilates UV margins 18px to prevent mipmap seam bleeding.
  5. Writes clean UV-matched Avatar_M02_normal.png (softening jaw stubble bump) and
     Avatar_M02_metallic_smoothness.png while preserving all Unity .meta GUIDs untouched.
  6. Exports Avatar_M02.fbx and renders 5 multi-angle verification previews.
"""

import math
import os
import shutil

import bpy
import numpy as np
from mathutils import Vector

REPO = "/home/antigravity/maykecorrea/PlanetExplorer"
AVATAR_DIR = os.path.join(REPO, "Game/Assets/Resources/Models/Characters/Avatars")
TEX_DIR = os.path.join(AVATAR_DIR, "Textures")
PORTRAIT_PATH = os.path.join(REPO, "Game/Assets/Resources/Textures/UI/Avatars/portrait_M02.png")

SRC_FBX = os.path.join(AVATAR_DIR, "Avatar_M05.fbx")
SRC_ALBEDO = os.path.join(TEX_DIR, "Avatar_M05_albedo.png")
SRC_NORMAL = os.path.join(TEX_DIR, "Avatar_M05_normal.png")
SRC_METALLIC = os.path.join(TEX_DIR, "Avatar_M05_metallic_smoothness.png")

DST_FBX = os.path.join(AVATAR_DIR, "Avatar_M02.fbx")
DST_ALBEDO = os.path.join(TEX_DIR, "Avatar_M02_albedo.png")
DST_NORMAL = os.path.join(TEX_DIR, "Avatar_M02_normal.png")
DST_METALLIC = os.path.join(TEX_DIR, "Avatar_M02_metallic_smoothness.png")

PREVIEW_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/431d561e-69b5-41a5-afd0-606b0e2cc322/scratch/m02_verify"
IDLE_MALE_FBX = os.path.join(REPO, "Game/Assets/Resources/Animations/Hero/Idle_Parado_Masculino.fbx")

# Face landmark constants measured from M05 ortho render & portrait_M02.png
M05_FACE_CX = -0.0127
M05_IPD_METERS = 0.07172
PORTRAIT_CX = 255.5
PORTRAIT_IPD_PX = 107.0

# Piecewise vertical anchors (world Z ascending -> portrait top-down Y descending)
Z_ANCHORS = np.array([1.5200, 1.5573, 1.5890, 1.6031, 1.6270, 1.6755, 1.7480, 1.8150], dtype=np.float32)
V_ANCHORS = np.array([472.0,  417.0,  361.0,  341.0,  303.0,  228.5,  116.0,   26.0], dtype=np.float32)


def smoothstep(edge0, edge1, x):
    t = np.clip((x - edge0) / (edge1 - edge0 + 1e-8), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def load_image_topdown(path, colorspace="sRGB"):
    img = bpy.data.images.load(path, check_existing=False)
    img.colorspace_settings.name = colorspace
    w, h = img.size
    arr = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    bpy.data.images.remove(img)
    return arr[::-1].copy(), w, h


def save_image_topdown(path, rgba_topdown, colorspace="sRGB"):
    h, w, c = rgba_topdown.shape
    bottomup = np.ascontiguousarray(rgba_topdown[::-1], dtype=np.float32)
    img = bpy.data.images.new("_tmp_save", width=w, height=h, alpha=(c == 4), float_buffer=False)
    img.colorspace_settings.name = colorspace
    img.pixels.foreach_set(bottomup.ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def bilinear_sample(img, u, v):
    h, w, c = img.shape
    u_c = np.clip(u, 0.0, w - 1.001)
    v_c = np.clip(v, 0.0, h - 1.001)
    x0 = np.floor(u_c).astype(np.int32)
    y0 = np.floor(v_c).astype(np.int32)
    x1 = np.minimum(x0 + 1, w - 1)
    y1 = np.minimum(y0 + 1, h - 1)
    fx = (u_c - x0)[..., None]
    fy = (v_c - y0)[..., None]
    c00 = img[y0, x0]
    c10 = img[y0, x1]
    c01 = img[y1, x0]
    c11 = img[y1, x1]
    return (c00 * (1.0 - fx) + c10 * fx) * (1.0 - fy) + (c01 * (1.0 - fx) + c11 * fx) * fy


def dilate_uv_gutters(rgb, valid_mask, iterations=18):
    out = rgb.copy()
    mask = valid_mask.copy()
    for _ in range(iterations):
        inv = ~mask
        if not np.any(inv):
            break
        acc = np.zeros_like(out)
        cnt = np.zeros(mask.shape, dtype=np.float32)
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            sm = np.roll(mask, (dy, dx), axis=(0, 1))
            sc = np.roll(out, (dy, dx), axis=(0, 1))
            acc += sc * sm[..., None]
            cnt += sm.astype(np.float32)
        fill = inv & (cnt > 0.5)
        if not np.any(fill):
            break
        out[fill] = acc[fill] / cnt[fill, None]
        mask[fill] = True
    return out


def apply_nordic_head_refinement(mesh_obj):
    """Subtle non-destructive Nordic head proportions strictly above Z > 1.56m across Basis + all ShapeKeys."""
    m = mesh_obj.data
    basis = m.shape_keys.key_blocks["Basis"] if m.shape_keys else None
    n = len(m.vertices)
    base_co = np.empty(n * 3, dtype=np.float32)
    if basis is not None:
        basis.data.foreach_get("co", base_co)
    else:
        m.vertices.foreach_get("co", base_co)
    base_co = base_co.reshape(n, 3)

    x = base_co[:, 0]
    y = base_co[:, 1]
    z = base_co[:, 2]
    dx_c = x - M05_FACE_CX

    delta = np.zeros_like(base_co)

    # 1. Slightly narrower Nordic nose wings
    w_nose = (
        np.exp(-0.5 * ((z - 1.638) / 0.016) ** 2)
        * np.exp(-0.5 * (dx_c / 0.022) ** 2)
        * smoothstep(-0.105, -0.130, y)
    )
    delta[:, 0] -= dx_c * 0.08 * w_nose

    # 2. Slightly sleeker crown hair height (~5mm lower on top)
    w_crown = smoothstep(1.765, 1.812, z)
    delta[:, 2] -= 0.0055 * w_crown

    new_base = (base_co + delta).ravel()
    m.vertices.foreach_set("co", new_base)
    if m.shape_keys:
        for kb in m.shape_keys.key_blocks:
            kco = np.empty(n * 3, dtype=np.float32)
            kb.data.foreach_get("co", kco)
            kco = kco.reshape(n, 3) + delta
            kb.data.foreach_set("co", kco.ravel())
    m.update()


def bake_uv_geometry_maps(mesh_obj, size=2048):
    """Bake Object-Space Position and Normal in UV space using Cycles EMIT bake (float32)."""
    scn = bpy.context.scene
    scn.render.engine = "CYCLES"
    scn.cycles.device = "CPU"
    scn.cycles.samples = 1
    scn.cycles.use_denoising = False
    scn.render.bake.margin = 0
    scn.render.bake.use_clear = True

    orig_mats = list(mesh_obj.data.materials)
    uv_idx = mesh_obj.data.uv_layers.find("UVMap")
    if uv_idx >= 0:
        mesh_obj.data.uv_layers.active_index = uv_idx

    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj

    def run_bake(mode):
        mat = bpy.data.materials.new(f"_Bake_{mode}")
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        em = nt.nodes.new("ShaderNodeEmission")
        geom = nt.nodes.new("ShaderNodeNewGeometry")

        if mode == "POS":
            vmath_add = nt.nodes.new("ShaderNodeVectorMath")
            vmath_add.operation = "ADD"
            vmath_add.inputs[1].default_value = (1.0, 1.0, 0.0)
            vmath_mul = nt.nodes.new("ShaderNodeVectorMath")
            vmath_mul.operation = "SCALE"
            vmath_mul.inputs["Scale"].default_value = 0.5
            nt.links.new(geom.outputs["Position"], vmath_add.inputs[0])
            nt.links.new(vmath_add.outputs["Vector"], vmath_mul.inputs[0])
            nt.links.new(vmath_mul.outputs["Vector"], em.inputs["Color"])
        elif mode == "NRM":
            vmath_add = nt.nodes.new("ShaderNodeVectorMath")
            vmath_add.operation = "ADD"
            vmath_add.inputs[1].default_value = (1.0, 1.0, 1.0)
            vmath_mul = nt.nodes.new("ShaderNodeVectorMath")
            vmath_mul.operation = "SCALE"
            vmath_mul.inputs["Scale"].default_value = 0.5
            nt.links.new(geom.outputs["Normal"], vmath_add.inputs[0])
            nt.links.new(vmath_add.outputs["Vector"], vmath_mul.inputs[0])
            nt.links.new(vmath_mul.outputs["Vector"], em.inputs["Color"])
        else:
            em.inputs["Color"].default_value = (1.0, 1.0, 1.0, 1.0)

        nt.links.new(em.outputs["Emission"], out.inputs["Surface"])

        img = bpy.data.images.new(f"_bake_{mode}", width=size, height=size, alpha=True, float_buffer=True)
        img.colorspace_settings.name = "Non-Color"
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        nt.nodes.active = tex

        mesh_obj.data.materials.clear()
        mesh_obj.data.materials.append(mat)
        bpy.ops.object.bake(type="EMIT")

        arr = np.array(img.pixels[:], dtype=np.float32).reshape(size, size, 4)[::-1].copy()
        bpy.data.images.remove(img)
        bpy.data.materials.remove(mat)
        return arr

    pos_enc = run_bake("POS")
    nrm_enc = run_bake("NRM")
    msk_enc = run_bake("MASK")

    mesh_obj.data.materials.clear()
    for om in orig_mats:
        mesh_obj.data.materials.append(om)

    valid = msk_enc[:, :, 0] > 0.5
    pos = np.empty((size, size, 3), dtype=np.float32)
    pos[:, :, 0] = pos_enc[:, :, 0] * 2.0 - 1.0
    pos[:, :, 1] = pos_enc[:, :, 1] * 2.0 - 1.0
    pos[:, :, 2] = pos_enc[:, :, 2] * 2.0

    nrm = nrm_enc[:, :, :3] * 2.0 - 1.0
    nlen = np.linalg.norm(nrm, axis=2, keepdims=True)
    nrm = np.where(nlen > 1e-5, nrm / np.maximum(nlen, 1e-5), np.array([0.0, 0.0, 1.0], dtype=np.float32))
    return pos, nrm, valid


def synthesize_m02_albedo_and_normal(pos, nrm, valid):
    src_rgba, w, h = load_image_topdown(SRC_ALBEDO, "sRGB")
    src = src_rgba[:, :, :3]
    por_rgba, pw, ph = load_image_topdown(PORTRAIT_PATH, "sRGB")
    por = por_rgba[:, :, :3]

    X = pos[:, :, 0]
    Y = pos[:, :, 1]
    Z = pos[:, :, 2]
    Ny = nrm[:, :, 1]
    Nz = nrm[:, :, 2]

    luma = 0.299 * src[:, :, 0] + 0.587 * src[:, :, 1] + 0.114 * src[:, :, 2]
    chroma = src.max(axis=2) - src.min(axis=2)
    dx_c = X - M05_FACE_CX

    # 1. Shorts mask (keep matte black boxer briefs untouched)
    shorts_region = valid & (Z > 0.72) & (Z < 1.09)
    shorts_dark = smoothstep(0.24, 0.14, luma) * smoothstep(0.12, 0.04, chroma)
    w_shorts = np.where(shorts_region, shorts_dark, 0.0).astype(np.float32)

    # 2. Pure 3D-continuous Hair Mask (NO 2D UV blur -> ZERO UV seam artifacts!)
    # Exclude inner facial zone (eyes, eyebrows, nostrils, mouth) from hair recolor
    in_front_features = (Y < -0.055) & (Z > 1.560) & (Z < 1.720) & (np.abs(dx_c) < 0.064)
    # Scalp/hairline envelope (covers top, sides, sideburns, temples, nape, back of head)
    head_hair_zone = valid & (
        (Z > 1.718)                                 # crown + top forehead hairline
        | ((Z > 1.630) & (~in_front_features))      # temples, sideburns, sides & back
        | ((Z > 1.560) & (Y > -0.012))              # back nape hairline
    )
    # Catch BOTH core black hair (luma < 0.18) AND dark-grey hairline transition fringe (luma up to 0.36)
    # while leaving warm skin (higher R-B warmth + brighter luma) completely untouched
    warmth_src = src[:, :, 0] - src[:, :, 2]
    hair_by_luma = smoothstep(0.36, 0.16, luma) * smoothstep(0.20, 0.07, warmth_src)
    # On top/back of scalp (Z > 1.74 or Y > 0.025 & Z > 1.59), even specular highlights on black hair are hair!
    solid_scalp = valid & (
        (Z > 1.752)
        | ((Y > 0.025) & (Z > 1.595) & (luma < 0.48) & (warmth_src < 0.16))
        | ((np.abs(dx_c) > 0.072) & (Z > 1.665) & (Y > -0.045) & (luma < 0.42) & (warmth_src < 0.16))
    )
    w_hair = np.where(head_hair_zone, hair_by_luma, 0.0).astype(np.float32)
    w_hair = np.where(solid_scalp, np.maximum(w_hair, smoothstep(0.45, 0.22, luma)), w_hair)
    w_hair = np.where(in_front_features, 0.0, w_hair)

    # 3. Skin tone transfer (M05 tan/olive -> fair warm Nordic skin #E5C1A8 matching portrait_M02)
    body_skin_sample = valid & (Z > 1.08) & (Z < 1.50) & (luma > 0.25) & (chroma > 0.08)
    m05_skin_mean = src[body_skin_sample].mean(axis=0)
    m05_skin_std = src[body_skin_sample].std(axis=0)

    por_forehead = por[155:200, 200:312].reshape(-1, 3)
    por_cheeks = np.concatenate([
        por[260:320, 165:215].reshape(-1, 3),
        por[260:320, 295:345].reshape(-1, 3),
    ], axis=0)
    por_neck = por[430:485, 195:315].reshape(-1, 3)
    target_skin_mean = (
        0.40 * por_forehead.mean(axis=0)
        + 0.35 * por_cheeks.mean(axis=0)
        + 0.25 * por_neck.mean(axis=0)
    ).astype(np.float32)
    target_skin_std = np.array([0.092, 0.086, 0.082], dtype=np.float32)

    print("M05 skin mean:", m05_skin_mean, "-> M02 target skin mean:", target_skin_mean)

    skin_scale = np.clip(target_skin_std / np.maximum(m05_skin_std, 1e-4), 0.72, 1.02)
    skin_transferred = (src - m05_skin_mean) * skin_scale + target_skin_mean
    ratio_lift = np.clip(target_skin_mean / np.maximum(m05_skin_mean, 0.05), 1.0, 1.58)
    skin_ratio = np.clip(src * ratio_lift, 0.0, 1.0)
    crevice_w = smoothstep(0.18, 0.42, luma)[..., None]
    skin_out = np.clip(skin_ratio * (1.0 - crevice_w) + skin_transferred * crevice_w, 0.0, 1.0)

    # Clean baked white specular blowout on M05's left cheek/temple/ear & forehead + clean jaw beard stubble!
    # Head/neck skin (everything above Z > 1.50 that isn't hair)
    head_skin_mask = valid & (Z > 1.495) & (w_hair < 0.35)
    # Cheek/jaw clean-shaven region (excludes eyes/mouth/nose center which portrait_M02 projects directly)
    side_face_zone = (
        head_skin_mask
        & (Z > 1.535)
        & (Z < 1.725)
        & (Y < 0.015)
        & ((np.abs(dx_c) > 0.042) | (Z < 1.585))
    )
    # 3a. Pull down baked white glare patches on M05's left cheek/temple/ear & side head
    skin_luma = 0.299 * skin_out[:, :, 0] + 0.587 * skin_out[:, :, 1] + 0.114 * skin_out[:, :, 2]
    skin_chroma = skin_out.max(axis=2) - skin_out.min(axis=2)
    target_luma = float(0.299 * target_skin_mean[0] + 0.587 * target_skin_mean[1] + 0.114 * target_skin_mean[2])
    macro_shade = np.clip(0.87 + 0.14 * smoothstep(1.54, 1.68, Z) + 0.08 * (-Ny), 0.78, 1.04)
    clean_cheek_rgb = np.clip(target_skin_mean * macro_shade[..., None], 0.0, 1.0)

    # Side-head / cheek / temple clean skin (eliminates M05's white temple glare + gray beard stubble!)
    side_head_skin = (
        smoothstep(1.525, 1.560, Z)
        * (1.0 - smoothstep(1.730, 1.765, Z))
        * smoothstep(0.025, -0.020, Y)
        * smoothstep(0.036, 0.058, np.abs(dx_c))
        * (1.0 - smoothstep(0.095, 0.115, np.abs(dx_c)))
        * (1.0 - w_hair)
    )
    glare_w = np.maximum(
        smoothstep(target_luma + 0.015, target_luma + 0.095, skin_luma),
        smoothstep(0.18, 0.09, skin_chroma) * smoothstep(0.45, 0.65, skin_luma),
    )
    w_deglare = np.where(head_skin_mask, np.clip(glare_w * 0.92, 0.0, 0.94), 0.0)[..., None]
    skin_out = skin_out * (1.0 - w_deglare) + clean_cheek_rgb * w_deglare

    # 3b. Clean-shaven Nordic jaw/cheeks: eliminate M05's gray beard stubble completely
    side_jaw_w = (
        smoothstep(1.530, 1.565, Z)
        * (1.0 - smoothstep(1.665, 1.705, Z))
        * smoothstep(0.015, -0.025, Y)
        * smoothstep(0.038, 0.062, np.abs(dx_c))
        * (1.0 - smoothstep(0.088, 0.105, np.abs(dx_c)))
        * (1.0 - w_hair)
    )
    jaw_warmth = skin_out[:, :, 0] - skin_out[:, :, 2]
    stubble_factor = np.clip(
        side_head_skin * (0.62 + 0.36 * smoothstep(0.22, 0.09, jaw_warmth)),
        0.0,
        0.95,
    )
    skin_out = skin_out * (1.0 - stubble_factor[..., None]) + clean_cheek_rgb * stubble_factor[..., None]

    # 4. Natural Silky Nordic Golden-Blond Hair (exact match to portrait_M02 natural ash/golden blond!)
    hair_core = w_hair > 0.5
    hair_luma_vals = luma[hair_core]
    p10 = float(np.percentile(hair_luma_vals, 10)) if len(hair_luma_vals) else 0.02
    p90 = float(np.percentile(hair_luma_vals, 90)) if len(hair_luma_vals) else 0.18
    t_raw = np.clip((luma - p10) / max(p90 - p10, 0.08), 0.0, 1.0)
    t_strand = 0.22 + 0.58 * np.power(t_raw, 0.65)
    crown_grad = 0.90 + 0.18 * smoothstep(1.60, 1.80, Z) + 0.05 * np.clip(Nz, 0.0, 1.0)
    t_hair = np.clip(t_strand * crown_grad, 0.0, 1.0)

    strand_wave = (
        0.5
        + 0.30 * np.sin((X * 260.0 + Y * 95.0) + 1.8 * np.sin(Z * 55.0))
        + 0.20 * np.sin((X * 480.0 - Z * 140.0) + 1.2 * np.cos(Y * 90.0))
    )
    t_hair = np.clip(t_hair * 0.86 + strand_wave * 0.14, 0.0, 1.0)

    # Rich natural Nordic golden-blond palette (directly aligned with portrait_M02.png!)
    c_root = np.array([0.37, 0.28, 0.18], dtype=np.float32)   # natural dark ash-blond root depth
    c_mid  = np.array([0.55, 0.44, 0.30], dtype=np.float32)   # true Nordic dirty/golden blond
    c_hi   = np.array([0.72, 0.61, 0.44], dtype=np.float32)   # sunlit warm blond highlight
    t_lo = np.clip(t_hair / 0.50, 0.0, 1.0)[..., None]
    t_hi = np.clip((t_hair - 0.50) / 0.50, 0.0, 1.0)[..., None]
    blond_hair = np.where(
        t_hair[..., None] < 0.50,
        c_root * (1.0 - t_lo) + c_mid * t_lo,
        c_mid * (1.0 - t_hi) + c_hi * t_hi,
    )

    # Combine body skin + blond hair + original black shorts
    base_rgb = skin_out * (1.0 - w_hair[..., None]) + blond_hair * w_hair[..., None]
    base_rgb = base_rgb * (1.0 - w_shorts[..., None]) + src * w_shorts[..., None]

    # 5. Pure 3D-Continuous Landmark-Locked Front-Face Projection from portrait_M02.png
    u_p = PORTRAIT_CX + (X - M05_FACE_CX) * (PORTRAIT_IPD_PX / M05_IPD_METERS)
    v_p = np.interp(Z, Z_ANCHORS, V_ANCHORS).astype(np.float32)
    proj_rgb = bilinear_sample(por, u_p, v_p)

    bg_gray = por[10:40, 10:40].mean(axis=(0, 1))
    por_bg_dist = np.abs(proj_rgb - bg_gray).max(axis=2)
    por_not_bg = smoothstep(0.05, 0.12, por_bg_dist)

    face_facing = smoothstep(0.24, 0.54, -Ny)
    face_horiz = 1.0 - smoothstep(0.050, 0.070, np.abs(dx_c))
    face_bot = smoothstep(1.535, 1.568, Z)
    face_top = 1.0 - smoothstep(1.755, 1.785, Z)
    face_front_y = smoothstep(-0.025, -0.068, Y)
    in_bounds = (u_p >= 2.0) & (u_p <= pw - 3.0) & (v_p >= 2.0) & (v_p <= ph - 3.0)

    w_face = np.where(
        valid & in_bounds,
        face_facing * face_horiz * face_bot * face_top * face_front_y * por_not_bg,
        0.0,
    ).astype(np.float32)

    # Full crisp portrait coverage across forehead, eyes, nose wings, mouth, and chin (zero M05 UV seam!)
    core_face_boost = (
        (1.0 - smoothstep(0.044, 0.062, np.abs(dx_c)))
        * smoothstep(1.555, 1.582, Z)
        * (1.0 - smoothstep(1.742, 1.768, Z))
        * smoothstep(-0.065, -0.095, Y)
        * por_not_bg
    )
    w_face = np.where(valid & in_bounds, np.maximum(w_face, core_face_boost), 0.0)
    # Keep solid hair above the hairline driven by the unified 3D golden-blond hair
    w_face = w_face * (1.0 - w_hair * smoothstep(1.720, 1.750, Z))
    w_face = np.clip(w_face, 0.0, 1.0)

    # Seam-free perimeter tone calibration
    proj_luma = 0.299 * proj_rgb[:, :, 0] + 0.587 * proj_rgb[:, :, 1] + 0.114 * proj_rgb[:, :, 2]
    ring = (w_face > 0.15) & (w_face < 0.70) & (w_hair < 0.15) & (proj_luma > 0.35)
    if np.count_nonzero(ring) > 200:
        ring_base = base_rgb[ring].mean(axis=0)
        ring_proj = proj_rgb[ring].mean(axis=0)
        delta_tone = np.clip(ring_proj - ring_base, -0.09, 0.09)
        skin_mask = (1.0 - w_hair) * (1.0 - w_shorts)
        base_rgb = np.clip(base_rgb + delta_tone * 0.80 * skin_mask[..., None], 0.0, 1.0)
        print("Seam alignment delta applied to body skin:", delta_tone * 0.80)

    final_rgb = base_rgb * (1.0 - w_face[..., None]) + proj_rgb * w_face[..., None]
    final_rgb = np.clip(final_rgb, 0.0, 1.0)
    final_rgb = dilate_uv_gutters(final_rgb, valid, iterations=18)

    out_rgba = np.ones((h, w, 4), dtype=np.float32)
    out_rgba[:, :, :3] = final_rgb

    # 6. Soften jaw/cheek beard-stubble bump in Avatar_M02_normal.png so M02 is smoothly clean-shaven!
    nrm_src_rgba, nw, nh = load_image_topdown(SRC_NORMAL, "Non-Color")
    flat_nrm = np.array([0.5, 0.5, 1.0], dtype=np.float32)
    jaw_bump_clean = np.clip(np.maximum(side_jaw_w, side_head_skin) * 0.90, 0.0, 0.90)[..., None]
    nrm_out = nrm_src_rgba.copy()
    nrm_out[:, :, :3] = nrm_src_rgba[:, :, :3] * (1.0 - jaw_bump_clean) + flat_nrm * jaw_bump_clean

    return out_rgba, nrm_out


def export_avatar_fbx(arm_obj, mesh_obj, out_path):
    bpy.context.scene.frame_set(1)
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.export_scene.fbx(
        filepath=out_path,
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        bake_space_transform=False,
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="AUTO",
        embed_textures=False,
        axis_forward="-Z",
        axis_up="Y",
    )


def render_verification_views():
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=DST_FBX)
    mesh_obj = [o for o in bpy.data.objects if o.type == "MESH"][0]
    arm_obj = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]

    mat = bpy.data.materials.new("Mat_M02_Verify")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    tex_alb = nt.nodes.new("ShaderNodeTexImage")
    tex_alb.image = bpy.data.images.load(DST_ALBEDO)
    nt.links.new(tex_alb.outputs["Color"], bsdf.inputs["Base Color"])

    tex_nrm = nt.nodes.new("ShaderNodeTexImage")
    tex_nrm.image = bpy.data.images.load(DST_NORMAL)
    tex_nrm.image.colorspace_settings.name = "Non-Color"
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nmap.inputs["Strength"].default_value = 0.7
    nt.links.new(tex_nrm.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = 0.58

    mesh_obj.data.materials.clear()
    mesh_obj.data.materials.append(mat)

    scn = bpy.context.scene
    scn.world = bpy.data.worlds.new("W")
    scn.world.use_nodes = True
    scn.world.node_tree.nodes["Background"].inputs[0].default_value = (0.14, 0.17, 0.22, 1.0)
    scn.world.node_tree.nodes["Background"].inputs[1].default_value = 0.9

    for name, loc, rot, energy in [
        ("Key",  (1.2, -2.0, 2.3), (55, 0, 28), 3.0),
        ("Fill", (-1.5, -1.6, 1.8), (65, 0, -40), 1.2),
        ("Rim",  (0.0, 2.0, 2.4), (125, 0, 0), 1.6),
    ]:
        ld = bpy.data.lights.new(name, type="SUN")
        ld.energy = energy
        ld.angle = math.radians(16.0)
        lo = bpy.data.objects.new(name, ld)
        bpy.context.collection.objects.link(lo)
        lo.location = Vector(loc)
        lo.rotation_euler = tuple(math.radians(a) for a in rot)

    cam_d = bpy.data.cameras.new("Cam")
    cam = bpy.data.objects.new("Cam", cam_d)
    bpy.context.collection.objects.link(cam)
    scn.camera = cam

    scn.render.engine = "CYCLES"
    scn.cycles.device = "CPU"
    scn.cycles.samples = 24
    scn.cycles.use_denoising = False

    views = [
        ("01_front_head", (0.0, -0.78, 1.66), (0.0, 0.0, 1.66), 85, 512, 512),
        ("02_3q_left",    (-0.55, -0.58, 1.67), (0.0, 0.0, 1.66), 85, 512, 512),
        ("03_3q_right",   (0.55, -0.58, 1.67), (0.0, 0.0, 1.66), 85, 512, 512),
        ("04_back_head",  (0.0, 0.78, 1.68), (0.0, 0.0, 1.66), 85, 512, 512),
    ]
    for vname, loc, tgt, lens, rx, ry in views:
        cam_d.lens = lens
        cam.location = Vector(loc)
        cam.rotation_euler = (Vector(tgt) - cam.location).to_track_quat("-Z", "Y").to_euler()
        scn.render.resolution_x = rx
        scn.render.resolution_y = ry
        scn.render.filepath = os.path.join(PREVIEW_DIR, f"{vname}.png")
        bpy.ops.render.render(write_still=True)

    if os.path.exists(IDLE_MALE_FBX):
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=IDLE_MALE_FBX)
        added = [o for o in bpy.data.objects if o not in before]
        anim_arm = next((o for o in added if o.type == "ARMATURE" and o.animation_data and o.animation_data.action), None)
        if anim_arm:
            if not arm_obj.animation_data:
                arm_obj.animation_data_create()
            arm_obj.animation_data.action = anim_arm.animation_data.action
            scn.frame_set(15)
        for o in added:
            bpy.data.objects.remove(o, do_unlink=True)

    cam_d.lens = 50
    cam.location = Vector((0.0, -2.65, 1.02))
    cam.rotation_euler = (Vector((0.0, 0.0, 0.96)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    scn.render.resolution_x = 512
    scn.render.resolution_y = 768
    scn.render.filepath = os.path.join(PREVIEW_DIR, "05_fullbody_idle.png")
    bpy.ops.render.render(write_still=True)
    print("VERIFY_RENDERS_OK:", PREVIEW_DIR)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SRC_FBX)

    arm_obj = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    mesh_obj = next(o for o in bpy.data.objects if o.type == "MESH")

    mesh_obj.name = "AvatarBody_M02"
    mesh_obj.data.name = "AvatarBody_M02"
    if len(mesh_obj.data.materials) > 0 and mesh_obj.data.materials[0] is not None:
        mesh_obj.data.materials[0].name = "Mat_Avatar_M02"
    else:
        m = bpy.data.materials.new("Mat_Avatar_M02")
        mesh_obj.data.materials.append(m)

    apply_nordic_head_refinement(mesh_obj)

    print("Baking 2048x2048 3D position & normal UV maps...")
    pos, nrm, valid = bake_uv_geometry_maps(mesh_obj, size=2048)

    print("Synthesizing 2048x2048 Nordic blond Avatar_M02_albedo.png & clean normal...")
    albedo_rgba, normal_rgba = synthesize_m02_albedo_and_normal(pos, nrm, valid)
    save_image_topdown(DST_ALBEDO, albedo_rgba, "sRGB")
    save_image_topdown(DST_NORMAL, normal_rgba, "Non-Color")
    shutil.copy2(SRC_METALLIC, DST_METALLIC)

    print("Exporting Avatar_M02.fbx...")
    export_avatar_fbx(arm_obj, mesh_obj, DST_FBX)

    print("Rendering 5 multi-angle verification views...")
    render_verification_views()
    print("REBUILD_M02_SUCCESS")


if __name__ == "__main__":
    main()
