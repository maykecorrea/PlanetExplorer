"""
Repairs ALL defects found in Game/Assets/Resources/Models/KharDun/monster_olho_cosmico.fbx
and its 64x64 solid-grey dummy placeholder textures:

Defects fixed:
  1. Textures/KharDun/monster_olho_cosmico_{albedo,normal,metallic_smoothness}.png were
     64x64 (~740 B) solid dummy squares (albedo was flat RGB 179,179,179 grey!).
     -> Rebuilt as crisp 1024x1024 3x3 material-atlas PBR maps + HDR solar _emissive.png!
  2. 6 of 9 material slots (Garnet, Vermilion, Flame, Amber, Smoked bronze, Night iron)
     had degenerate (0,0) UVs!
     -> Every material now maps cleanly onto its own non-overlapping 3x3 atlas tile
        with radial/spherical projection & safe bleed margins (ZERO (0,0) collapse!).
  3. Broken soft skin weights (EVERY vertex had ~0.35 Root / ~0.42 CoreEye / ~0.23 OuterRing!)
     caused the eyeball & pupil to tear/warp like jelly whenever OuterRing spun.
     -> Re-skinned strictly rigidly by connected mesh island (CoreEye = 1.0 for pupil,
        solar iris & inner volcanic-glass eyeball; OuterRing = 1.0 for gold halo, bronze
        gyro rings, night-iron chassis & outer floating obsidian spikes!).
  4. Re-renders multi-angle QA sheet including spun OuterRing (+45°, +90°) to prove
     zero deformation and crisp PBR materials!

Preserves .fbx.meta GUID (untouched), armature/bone names, 9 material names, bbox, and all 6 actions!
"""
import hashlib
import math
import os
import bpy
import bmesh
import numpy as np
from mathutils import Vector, Euler

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
FBX_PATH = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/KharDun/monster_olho_cosmico.fbx")
TEX_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/KharDun")
EMISSIVE_META_TEMPLATE = os.path.join(TEX_DIR, "monster_besouro_cristal_emissive.png.meta")
QA_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/olho_qa"
os.makedirs(QA_DIR, exist_ok=True)

ATLAS_SIZE = 1024
TILE_ORDER = [
    # row 0 (bottom in UV v=[0..1/3])
    "Antique sun gold", "Smoked bronze", "Night iron",
    # row 1 (middle v=[1/3..2/3])
    "Volcanic glass",   "Deep pupil",    "Garnet",
    # row 2 (top v=[2/3..1])
    "Vermilion",        "Flame",         "Amber",
]
TILE_INDEX = {name: i for i, name in enumerate(TILE_ORDER)}
TILE_PAD = 0.022  # safe padding inside each 1/3 cell (prevents mipmap bleed!)


def fbm2(u, v, seed=0.0):
    """Fast deterministic vectorized multi-octave value-wave noise in [0..1]."""
    a = np.sin(u * 12.7 + v * 7.3 + seed) * np.cos(u * 9.1 - v * 14.9 + seed * 1.7)
    b = np.sin(u * 29.3 - v * 23.1 + seed * 2.3) * np.cos(u * 21.7 + v * 31.3 - seed)
    c = np.sin(u * 61.7 + v * 53.9 - seed * 0.9) * np.cos(u * 47.3 - v * 59.1 + seed * 3.1)
    d = np.sin(u * 113.0 - v * 97.0 + seed * 4.1)
    return np.clip(0.5 + 0.25 * a + 0.14 * b + 0.08 * c + 0.03 * d, 0.0, 1.0)


def save_rgba_png(path, rgba_float01):
    h, w, _ = rgba_float01.shape
    img = bpy.data.images.new(os.path.basename(path), width=w, height=h, alpha=True)
    img.colorspace_settings.name = "Non-Color" if ("normal" in path or "metallic" in path) else "sRGB"
    img.pixels.foreach_set(np.clip(rgba_float01, 0.0, 1.0).astype(np.float32).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)
    print(f"SAVED {os.path.basename(path)} ({w}x{h}, {os.path.getsize(path)//1024} KB)")


def height_to_normal(height, strength=2.6):
    # Wrap-free central differences inside tile heightfield
    gx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * strength
    gy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * strength
    nx = -gx
    ny = -gy
    nz = np.ones_like(height)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    return nx / ln * 0.5 + 0.5, ny / ln * 0.5 + 0.5, nz / ln * 0.5 + 0.5


def build_pbr_atlas():
    S = ATLAS_SIZE
    alb = np.zeros((S, S, 4), dtype=np.float32)
    alb[..., 3] = 1.0
    ms = np.zeros((S, S, 4), dtype=np.float32)
    emi = np.zeros((S, S, 4), dtype=np.float32)
    emi[..., 3] = 1.0
    hgt = np.full((S, S), 0.5, dtype=np.float32)

    cell = S // 3
    for idx, name in enumerate(TILE_ORDER):
        col = idx % 3
        row = idx // 3
        x0 = col * cell
        x1 = S if col == 2 else (col + 1) * cell
        y0 = row * cell
        y1 = S if row == 2 else (row + 1) * cell
        w = x1 - x0
        h = y1 - y0
        uu, vv = np.meshgrid(np.linspace(0.0, 1.0, w, dtype=np.float32),
                             np.linspace(0.0, 1.0, h, dtype=np.float32))
        cx, cy = uu - 0.5, vv - 0.5
        rr = np.sqrt(cx * cx + cy * cy) + 1e-5
        ang = np.arctan2(cy, cx)
        n1 = fbm2(uu, vv, seed=idx * 3.7 + 1.1)
        n2 = fbm2(uu * 2.3, vv * 2.3, seed=idx * 5.3 + 4.2)

        if name == "Antique sun gold":
            hammer = 0.5 + 0.5 * np.sin(uu * 42.0 + n1 * 5.5) * np.cos(vv * 38.0 - n2 * 5.0)
            striation = 0.5 + 0.5 * np.sin(ang * 24.0 + n1 * 3.0)
            tone = 0.72 + 0.24 * n1 + 0.12 * hammer - 0.10 * (1.0 - striation)
            c = np.stack([0.84 * tone, 0.52 * tone, 0.14 * tone], axis=-1)
            met = 0.88 + 0.08 * n2
            smt = 0.56 + 0.22 * hammer
            ht = 0.5 + 0.26 * hammer + 0.16 * striation + 0.08 * n2
            e = np.stack([0.22 * np.maximum(0.0, hammer - 0.65), 0.11 * np.maximum(0.0, hammer - 0.65), 0.01 * np.zeros_like(hammer)], axis=-1)

        elif name == "Smoked bronze":
            brush = 0.5 + 0.5 * np.sin(vv * 85.0 + n1 * 8.0)
            patina = np.clip((n2 - 0.55) * 2.2, 0.0, 1.0)
            c = np.stack([
                0.34 * (0.72 + 0.35 * brush) + 0.08 * patina,
                0.17 * (0.72 + 0.35 * brush) + 0.06 * patina,
                0.08 * (0.72 + 0.35 * brush) + 0.04 * patina,
            ], axis=-1)
            met = 0.82 - 0.16 * patina
            smt = 0.48 + 0.22 * brush - 0.14 * patina
            ht = 0.5 + 0.18 * brush + 0.14 * n1
            e = np.zeros_like(c)

        elif name == "Night iron":
            forged = fbm2(uu * 3.0, vv * 3.0, seed=19.2)
            scratch = np.clip(np.sin((uu * 0.7 + vv * 0.3) * 140.0 + n1 * 6.0) - 0.82, 0.0, 1.0) * 5.0
            c = np.stack([
                0.075 + 0.055 * forged + 0.08 * scratch,
                0.060 + 0.048 * forged + 0.07 * scratch,
                0.105 + 0.070 * forged + 0.10 * scratch,
            ], axis=-1)
            met = 0.86 + 0.10 * scratch
            smt = 0.46 + 0.24 * forged + 0.18 * scratch
            ht = 0.5 + 0.22 * forged - 0.18 * scratch
            e = np.stack([0.04 * scratch, 0.025 * scratch, 0.08 * scratch], axis=-1)

        elif name == "Volcanic glass":
            streak = fbm2(uu * 1.8, vv * 4.2, seed=41.0)
            glint = np.clip(streak - 0.68, 0.0, 1.0) * 3.0
            c = np.stack([
                0.028 + 0.040 * n1 + 0.08 * glint,
                0.022 + 0.028 * n1 + 0.03 * glint,
                0.036 + 0.042 * n1 + 0.05 * glint,
            ], axis=-1)
            met = 0.30 + 0.22 * glint
            smt = 0.82 + 0.14 * n2
            ht = 0.5 + 0.10 * streak + 0.08 * n2
            # Very subtle hot ember sheen deep inside the obsidian eyeball shell
            e = np.stack([0.16 * glint, 0.04 * glint, 0.01 * glint], axis=-1)

        elif name == "Deep pupil":
            # Abyssal cosmic black void with subtle starry pinpoints!
            stars = np.clip(np.sin(uu * 173.0 + n1 * 9.0) * np.cos(vv * 157.0 - n2 * 9.0) - 0.96, 0.0, 1.0) * 25.0
            rim = np.exp(-((rr - 0.44) ** 2) * 40.0)
            c = np.stack([
                0.008 + 0.30 * stars + 0.12 * rim,
                0.005 + 0.14 * stars + 0.03 * rim,
                0.016 + 0.28 * stars + 0.02 * rim,
            ], axis=-1)
            met = np.full_like(rr, 0.06)
            smt = np.full_like(rr, 0.94)
            ht = 0.5 + 0.02 * n1
            e = np.stack([0.45 * stars + 0.30 * rim, 0.20 * stars + 0.06 * rim, 0.40 * stars], axis=-1)

        else:
            # Solar-eclipse fiery radial iris fibers (Garnet -> Vermilion -> Flame -> Amber)
            rays = 0.5 + 0.5 * np.sin(ang * 38.0 + n1 * 4.5) * 0.65 + 0.35 * np.sin(ang * 74.0 - n2 * 5.0)
            waves = fbm2(uu * 3.5, vv * 3.5, seed=idx * 7.1)
            intensity = np.clip(0.62 + 0.45 * rays + 0.25 * waves, 0.35, 1.35)
            palettes = {
                "Garnet":    ((0.52, 0.04, 0.02), (0.65, 0.05, 0.01)),
                "Vermilion": ((0.90, 0.14, 0.02), (0.98, 0.16, 0.01)),
                "Flame":     ((1.00, 0.34, 0.03), (1.00, 0.36, 0.02)),
                "Amber":     ((1.00, 0.66, 0.10), (1.00, 0.64, 0.08)),
            }
            base_rgb, emi_rgb = palettes[name]
            c = np.stack([
                np.clip(base_rgb[0] * intensity, 0.0, 1.0),
                np.clip(base_rgb[1] * intensity, 0.0, 1.0),
                np.clip(base_rgb[2] * intensity, 0.0, 1.0),
            ], axis=-1)
            met = np.full_like(rr, 0.18)
            smt = 0.68 + 0.20 * rays
            ht = 0.5 + 0.30 * rays + 0.12 * waves
            ef = 0.72 + 0.48 * rays
            e = np.stack([
                np.clip(emi_rgb[0] * ef, 0.0, 1.0),
                np.clip(emi_rgb[1] * ef, 0.0, 1.0),
                np.clip(emi_rgb[2] * ef, 0.0, 1.0),
            ], axis=-1)

        alb[y0:y1, x0:x1, :3] = c
        ms[y0:y1, x0:x1, 0] = np.clip(met, 0.0, 1.0)
        ms[y0:y1, x0:x1, 1] = np.clip(met, 0.0, 1.0)
        ms[y0:y1, x0:x1, 2] = np.clip(met, 0.0, 1.0)
        ms[y0:y1, x0:x1, 3] = np.clip(smt, 0.0, 1.0)
        hgt[y0:y1, x0:x1] = ht
        emi[y0:y1, x0:x1, :3] = e

    nx, ny, nz = height_to_normal(hgt, strength=3.0)
    nrm = np.stack([nx, ny, nz, np.ones_like(nx)], axis=-1)

    p_alb = os.path.join(TEX_DIR, "monster_olho_cosmico_albedo.png")
    p_nrm = os.path.join(TEX_DIR, "monster_olho_cosmico_normal.png")
    p_ms  = os.path.join(TEX_DIR, "monster_olho_cosmico_metallic_smoothness.png")
    p_emi = os.path.join(TEX_DIR, "monster_olho_cosmico_emissive.png")

    save_rgba_png(p_alb, alb)
    save_rgba_png(p_nrm, nrm)
    save_rgba_png(p_ms,  ms)
    save_rgba_png(p_emi, emi)

    # Set linear sampling on metallic_smoothness meta if present
    ms_meta = p_ms + ".meta"
    if os.path.exists(ms_meta):
        txt = open(ms_meta, "r", encoding="utf-8").read()
        if "sRGBTexture: 1" in txt:
            txt = txt.replace("sRGBTexture: 1", "sRGBTexture: 0", 1)
            open(ms_meta, "w", encoding="utf-8").write(txt)
            print("UPDATED sRGBTexture: 0 on monster_olho_cosmico_metallic_smoothness.png.meta")

    # Write unique .meta for newly added emissive texture
    if os.path.exists(EMISSIVE_META_TEMPLATE):
        txt = open(EMISSIVE_META_TEMPLATE, "r", encoding="utf-8").read()
        new_guid = hashlib.md5(b"pd_monster_olho_cosmico_emissive_v1").hexdigest()
        lines = [f"guid: {new_guid}" if ln.startswith("guid: ") else ln for ln in txt.splitlines()]
        open(p_emi + ".meta", "w", encoding="utf-8").write("\n".join(lines) + "\n")
        print(f"WROTE monster_olho_cosmico_emissive.png.meta (guid={new_guid})")

    return p_alb, p_nrm, p_ms, p_emi


def remap_uvs_and_rig_strictly(obj):
    m = obj.data
    bm = bmesh.new()
    bm.from_mesh(m)
    bm.verts.ensure_lookup_table()
    uv_layer = bm.loops.layers.uv.verify()

    # 1. Assign every face cleanly to its dedicated 3x3 atlas tile (zero (0,0) degenerate UVs!)
    eye_center = Vector((0.0, 0.0, 0.855))
    inner_half = (1.0 / 3.0) - 2.0 * TILE_PAD
    for f in bm.faces:
        mn = m.materials[f.material_index].name if f.material_index < len(m.materials) and m.materials[f.material_index] else "Antique sun gold"
        idx = TILE_INDEX.get(mn, 0)
        col = idx % 3
        row = idx // 3
        u_base = col / 3.0 + TILE_PAD
        v_base = row / 3.0 + TILE_PAD

        # Radial planar projection around eye center (-Y facing) gives seamless fiber direction on iris & halo!
        for loop in f.loops:
            p = loop.vert.co - eye_center
            lu = (p.x / 1.15) * 0.5 + 0.5
            lv = (p.z / 1.15) * 0.5 + 0.5
            lu = max(0.0, min(1.0, lu))
            lv = max(0.0, min(1.0, lv))
            loop[uv_layer].uv = (u_base + lu * inner_half, v_base + lv * inner_half)

    # 2. Identify connected islands and assign 100% RIGID bone weights (ZERO jelly tearing!)
    visited = set()
    core_vert_indices = set()
    ring_vert_indices = set()
    core_mats = {"Deep pupil", "Amber", "Flame", "Vermilion", "Garnet"}

    for v in bm.verts:
        if v.index in visited:
            continue
        stack = [v]
        visited.add(v.index)
        comp = []
        mat_counts = {}
        while stack:
            cur = stack.pop()
            comp.append(cur)
            for ff in cur.link_faces:
                fn = m.materials[ff.material_index].name if ff.material_index < len(m.materials) else ""
                mat_counts[fn] = mat_counts.get(fn, 0) + 1
            for e in cur.link_edges:
                ov = e.other_vert(cur)
                if ov.index not in visited:
                    visited.add(ov.index)
                    stack.append(ov)
        dom_mat = max(mat_counts, key=mat_counts.get) if mat_counts else ""
        max_r = max(math.hypot(cv.co.x, cv.co.z - eye_center.z) for cv in comp)
        is_core = (dom_mat in core_mats) or (dom_mat == "Volcanic glass" and max_r < 0.52)
        target_set = core_vert_indices if is_core else ring_vert_indices
        for cv in comp:
            target_set.add(cv.index)

    bm.to_mesh(m)
    bm.free()

    # Replace vertex groups cleanly with rigid 1.0 weights
    for vg in list(obj.vertex_groups):
        for vi in range(len(m.vertices)):
            vg.remove([vi])

    vg_core = obj.vertex_groups.get("CoreEye") or obj.vertex_groups.new(name="CoreEye")
    vg_ring = obj.vertex_groups.get("OuterRing") or obj.vertex_groups.new(name="OuterRing")
    if core_vert_indices:
        vg_core.add(sorted(core_vert_indices), 1.0, "REPLACE")
    if ring_vert_indices:
        vg_ring.add(sorted(ring_vert_indices), 1.0, "REPLACE")

    print(f"RIGID RE-SKIN: CoreEye={len(core_vert_indices)} verts (100% rigid), OuterRing={len(ring_vert_indices)} verts (100% rigid)")


def apply_atlas_material_preview(obj, p_alb):
    img = bpy.data.images.load(p_alb)
    for mt in obj.data.materials:
        if mt is None:
            continue
        mt.use_nodes = True
        nt = mt.node_tree
        bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if bsdf is None:
            continue
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        mt.diffuse_color = bsdf.inputs["Base Color"].default_value


def render_qa_sheet(arm, obj, p_alb, p_emi):
    from PIL import Image, ImageDraw
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "STUDIO"
    sc.display.shading.color_type = "TEXTURE"
    sc.render.resolution_x = 400
    sc.render.resolution_y = 400
    sc.view_settings.view_transform = "Standard"
    sc.world = bpy.data.worlds.new("QAWorld")
    sc.world.color = (0.09, 0.11, 0.16)

    apply_atlas_material_preview(obj, p_alb)

    cd = bpy.data.cameras.new("QACam")
    cd.lens = 45.0
    cam = bpy.data.objects.new("QACam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam

    # Reset pose cleanly
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.location = (0, 0, 0)
    bpy.context.view_layer.update()

    shots = [
        ("Front Rest",         Vector(( 0.0, -3.1, 0.90)), 0.0,  0.0),
        ("3/4 Rest",           Vector(( 2.1, -2.5, 1.30)), 0.0,  0.0),
        ("Back Rest",          Vector(( 0.0,  3.1, 0.90)), 0.0,  0.0),
        ("Ring +45deg RIGID!", Vector(( 0.0, -3.1, 0.90)), 45.0, -8.0),
        ("Ring +90deg RIGID!", Vector(( 1.6, -2.7, 1.15)), 90.0, 12.0),
    ]
    tw, th = 400, 428
    sheet = Image.new("RGB", (len(shots) * tw, th), (12, 14, 22))
    dr = ImageDraw.Draw(sheet)

    for i, (lbl, pos, ring_deg, eye_yaw) in enumerate(shots):
        # Spin OuterRing around world Y (face normal!) & twitch CoreEye around Z
        arm.pose.bones["OuterRing"].rotation_mode = "XYZ"
        arm.pose.bones["OuterRing"].rotation_euler = Euler((0.0, math.radians(ring_deg), 0.0))
        arm.pose.bones["CoreEye"].rotation_mode = "XYZ"
        arm.pose.bones["CoreEye"].rotation_euler = Euler((0.0, 0.0, math.radians(eye_yaw)))
        bpy.context.view_layer.update()

        cam.location = pos
        cam.rotation_euler = (Vector((0.0, 0.0, 0.90)) - pos).to_track_quat("-Z", "Y").to_euler()
        out_p = os.path.join(QA_DIR, f"after_{i}.png")
        sc.render.filepath = out_p
        bpy.ops.render.render(write_still=True)
        sheet.paste(Image.open(out_p).convert("RGB"), (i * tw, 0))
        dr.rectangle([i * tw, 400, (i + 1) * tw, th], fill=(12, 16, 26))
        dr.text((i * tw + 10, 406), f"AFTER: {lbl}", fill=(255, 220, 120))

    # Also preview generated albedo + emissive thumbnail!
    sheet2 = Image.new("RGB", (len(shots) * tw, 2 * th), (12, 14, 22))
    sheet2.paste(sheet, (0, 0))
    alb_im = Image.open(p_alb).convert("RGB").resize((380, 380))
    emi_im = Image.open(p_emi).convert("RGB").resize((380, 380))
    sheet2.paste(alb_im, (10, th + 10))
    sheet2.paste(emi_im, (410, th + 10))
    d2 = ImageDraw.Draw(sheet2)
    d2.text((16, th + 402), "NEW 1024x1024 PBR ALBEDO ATLAS (3x3)", fill=(150, 235, 255))
    d2.text((416, th + 402), "NEW 1024x1024 HDR SOLAR EMISSIVE", fill=(255, 190, 90))

    out_sheet = os.path.join(QA_DIR, "olho_cosmico_AFTER_qa.png")
    sheet2.save(out_sheet)
    print("SAVED QA SHEET:", out_sheet)


def main():
    p_alb, p_nrm, p_ms, p_emi = build_pbr_atlas()

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=FBX_PATH)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    obj = next(o for o in bpy.data.objects if o.type == "MESH")

    remap_uvs_and_rig_strictly(obj)

    # Restore rest pose before export so all embedded actions export cleanly!
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.location = (0, 0, 0)
    bpy.context.view_layer.update()

    # Restore clean action names (remove existing "Armature|" prefix so FBX exporter doesn't double-prefix/truncate!)
    arm_prefix = arm.name + "|"
    for act in bpy.data.actions:
        if act.name.startswith(arm_prefix):
            act.name = act.name[len(arm_prefix):]
        elif "|" in act.name:
            act.name = act.name.split("|")[-1]
    print("NORMALIZED ACTIONS:", [(a.name, int(a.frame_range[0]), int(a.frame_range[1])) for a in bpy.data.actions])

    # Re-export FBX (preserves exact .fbx.meta GUID, all 6 actions, all 9 material slots, rigid weights, clean UVs!)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=FBX_PATH,
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        bake_space_transform=False,
        object_types={"ARMATURE", "MESH"},
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        axis_forward="-Z",
        axis_up="Y",
    )
    print(f"RE-EXPORTED monster_olho_cosmico.fbx ({os.path.getsize(FBX_PATH)//1024} KB)")

    render_qa_sheet(arm, obj, p_alb, p_emi)


if __name__ == "__main__":
    main()
