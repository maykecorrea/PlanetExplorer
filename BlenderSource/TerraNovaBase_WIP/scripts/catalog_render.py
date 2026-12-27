"""
Catalog preview renderer for TerraNovaBase_WIP (fixed missing-shader magenta issue).

Improvements over the legacy script:
- Resolves repo paths dynamically relative to this script (no hardcoded /var/tmp/tnb_work).
- Loads Áurea-Nexo PBR manifests (city_base, orbital_macro, assets) and binds real
  albedo / normal / emissive textures onto Principled BSDF materials before rendering.
- Unlinks any broken/missing TEX_IMAGE nodes and assigns cohesive PBR fallback colors
  so zero magenta missing-shader pixels can appear.
- Supports CYCLES CPU (use_denoising=False, AgX/Filmic) for true material/emissive renders.

Usage:
  blender --background --python BlenderSource/TerraNovaBase_WIP/scripts/catalog_render.py
Optional env vars:
  CATALOG_FILTER=AureaNexo         -> comma-separated substrings of relative paths under Game/Assets
  CATALOG_FORCE=1                  -> overwrite existing PNGs
  CATALOG_RES=320                  -> square resolution (default 320 for AureaNexo, 256 otherwise)
  CATALOG_SAMPLES=12               -> Cycles CPU samples (default 12)
  CATALOG_ENGINE=CYCLES|WORKBENCH  -> default CYCLES for AureaNexo assets
  CATALOG_ONLY_KEY=city_base,orbital_macro -> render only files matching any substring
"""

import json
import os
import bpy
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
WIP_DIR = os.path.abspath(os.path.join(SCRIPT_DIR, ".."))
REPO_ROOT = os.path.abspath(os.path.join(WIP_DIR, "..", ".."))
ASSETS_DIR = os.path.join(REPO_ROOT, "Game", "Assets")
RESOURCES_DIR = os.path.join(ASSETS_DIR, "Resources")
OUT_DIR = os.path.join(WIP_DIR, "catalogo_renders")
INFO_JSON = os.path.join(WIP_DIR, "cat_info.json")


def resolve_resource_image(rel_path):
    """Resolve a Unity Resources-relative texture path (without extension) to a real file."""
    if not rel_path:
        return None
    clean = rel_path.replace("\\", "/").lstrip("/")
    for prefix in ("Assets/Resources/", "Resources/"):
        if clean.startswith(prefix):
            clean = clean[len(prefix):]
    base = os.path.join(RESOURCES_DIR, clean)
    candidates = [base] + [base + ext for ext in (".png", ".jpg", ".jpeg", ".tga", ".webp")]
    for c in candidates:
        if os.path.isfile(c):
            return c
    return None


def load_aurea_manifests():
    """Return (by_mat_name, by_asset_name) from the three Áurea-Nexo PBR manifests."""
    by_mat = {}
    by_asset = {}
    manifest_paths = [
        "Textures/AureaNexo/aurea_nexo_city_base_materials.json",
        "Textures/AureaNexo/aurea_nexo_orbital_macro_materials.json",
        "Textures/AureaNexo/aurea_nexo_assets_materials.json",
    ]
    for mp in manifest_paths:
        full = os.path.join(RESOURCES_DIR, mp)
        if not os.path.isfile(full):
            continue
        try:
            doc = json.load(open(full, "r", encoding="utf-8"))
        except Exception:
            continue
        for it in doc.get("items", []) or []:
            if not isinstance(it, dict):
                continue
            mn = it.get("materialName") or it.get("name") or ""
            orig = it.get("originalName") or ""
            an = it.get("assetName") or ""
            if mn and mn not in by_mat:
                by_mat[mn] = it
            if orig and orig not in by_mat and not an:
                by_mat[orig] = it
            if an:
                by_asset.setdefault(an, []).append(it)
    return by_mat, by_asset


def infer_aurea_fallback_style(mat_name):
    """Cohesive Áurea-Nexo PBR fallback (never magenta) when a slot has no texture yet."""
    n = (mat_name or "").lower()
    if "crystal" in n or "cyan" in n or "energy" in n or "beacon" in n or "glow" in n:
        return (0.14, 0.78, 0.96, 1.0), 0.12, 0.18, (0.12, 0.85, 1.0), 1.8
    if "glass" in n or "stained" in n or "dome" in n or "prism" in n:
        return (0.32, 0.20, 0.62, 1.0), 0.25, 0.16, (0.42, 0.26, 0.88), 0.9
    if "gold" in n or "brass" in n or "trim" in n or "filigree" in n:
        return (0.82, 0.64, 0.28, 1.0), 0.88, 0.28, (0.0, 0.0, 0.0), 0.0
    if "dock" in n or "metal" in n or "steel" in n or "iron" in n:
        return (0.28, 0.31, 0.37, 1.0), 0.72, 0.42, (0.0, 0.0, 0.0), 0.0
    if "flora" in n or "plant" in n or "leaf" in n:
        return (0.18, 0.52, 0.32, 1.0), 0.0, 0.55, (0.0, 0.0, 0.0), 0.0
    if "obsidian" in n or "floor" in n:
        return (0.11, 0.13, 0.20, 1.0), 0.32, 0.28, (0.0, 0.0, 0.0), 0.0
    return (0.19, 0.22, 0.30, 1.0), 0.14, 0.58, (0.0, 0.0, 0.0), 0.0


def set_image_colorspace(img, colorspace):
    try:
        img.colorspace_settings.name = colorspace
    except Exception:
        pass


def rebuild_material_nodes(mat, entry, is_aurea):
    """Apply resolved PBR textures or clean non-magenta fallback onto mat's node tree."""
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (400, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (80, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    if entry:
        albedo_fp = resolve_resource_image(entry.get("albedo", ""))
        normal_fp = resolve_resource_image(entry.get("normal", ""))
        em_fp = resolve_resource_image(entry.get("emissive", ""))
        raw_c = entry.get("baseColor") or [0.85, 0.85, 0.88, 1.0]
        base_col = (float(raw_c[0]), float(raw_c[1]), float(raw_c[2]), float(raw_c[3]) if len(raw_c) > 3 else 1.0)
        metallic = float(entry.get("metallic", 0.15))
        smooth = float(entry.get("smoothness", 0.45))
        rough = max(0.08, min(0.95, 1.0 - smooth))
        em_str = float(entry.get("emissionStrength", 0.0))
        raw_em = entry.get("emissionColor") or [0.0, 0.0, 0.0]
        em_col = (float(raw_em[0]), float(raw_em[1]), float(raw_em[2]), 1.0)

        if albedo_fp:
            img = bpy.data.images.load(albedo_fp, check_existing=True)
            set_image_colorspace(img, "sRGB")
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = img
            tex.location = (-360, 220)
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        else:
            if is_aurea:
                fb_col, fb_m, fb_r, fb_ec, fb_es = infer_aurea_fallback_style(mat.name)
                if em_str > 0.02:
                    bsdf.inputs["Base Color"].default_value = (max(base_col[0], fb_col[0]), max(base_col[1], fb_col[1]), max(base_col[2], fb_col[2]), 1.0)
                else:
                    bsdf.inputs["Base Color"].default_value = fb_col if sum(base_col[:3]) > 2.1 else base_col
                    metallic = max(metallic, fb_m) if "gold" in mat.name.lower() else metallic
                    rough = min(rough, fb_r) if "gold" in mat.name.lower() else rough
                if em_str <= 0.02 and fb_es > 0.0:
                    em_col = (fb_ec[0], fb_ec[1], fb_ec[2], 1.0)
                    em_str = fb_es
            else:
                bsdf.inputs["Base Color"].default_value = base_col

        bsdf.inputs["Metallic"].default_value = max(0.0, min(1.0, metallic))
        bsdf.inputs["Roughness"].default_value = rough

        if normal_fp:
            nimg = bpy.data.images.load(normal_fp, check_existing=True)
            set_image_colorspace(nimg, "Non-Color")
            ntex = nt.nodes.new("ShaderNodeTexImage")
            ntex.image = nimg
            ntex.location = (-520, -180)
            nmap = nt.nodes.new("ShaderNodeNormalMap")
            nmap.inputs["Strength"].default_value = 0.85
            nmap.location = (-220, -180)
            nt.links.new(ntex.outputs["Color"], nmap.inputs["Color"])
            nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

        if em_str > 0.02:
            if em_fp:
                eimg = bpy.data.images.load(em_fp, check_existing=True)
                set_image_colorspace(eimg, "sRGB")
                etex = nt.nodes.new("ShaderNodeTexImage")
                etex.image = eimg
                etex.location = (-360, -440)
                nt.links.new(etex.outputs["Color"], bsdf.inputs["Emission Color"])
            else:
                bsdf.inputs["Emission Color"].default_value = em_col
            bsdf.inputs["Emission Strength"].default_value = min(2.4, em_str)
    else:
        fb_col, fb_m, fb_r, fb_ec, fb_es = infer_aurea_fallback_style(mat.name) if is_aurea else ((0.42, 0.46, 0.52, 1.0), 0.1, 0.55, (0.0, 0.0, 0.0), 0.0)
        bsdf.inputs["Base Color"].default_value = fb_col
        bsdf.inputs["Metallic"].default_value = fb_m
        bsdf.inputs["Roughness"].default_value = fb_r
        if fb_es > 0.0:
            bsdf.inputs["Emission Color"].default_value = (fb_ec[0], fb_ec[1], fb_ec[2], 1.0)
            bsdf.inputs["Emission Strength"].default_value = fb_es


def bind_materials_for_model(meshes, asset_name, is_aurea, by_mat, by_asset):
    entries = by_asset.get(asset_name, [])
    entry_by_mat = {}
    for e in entries:
        if e.get("materialName"):
            entry_by_mat[e["materialName"]] = e
        if e.get("originalName"):
            entry_by_mat[e["originalName"]] = e

    # Pre-assign master AureaNexo materials if the city base/macro FBX has matching slot names
    for o in meshes:
        for idx, slot in enumerate(o.material_slots):
            mat = slot.material
            if mat is None:
                continue
            clean = mat.name.split(".")[0].strip()
            entry = None
            if is_aurea:
                entry = entry_by_mat.get(mat.name) or entry_by_mat.get(clean)
                if entry is None:
                    entry = by_mat.get(mat.name) or by_mat.get(clean)
                if entry is None and entries:
                    entry = entries[idx] if idx < len(entries) else entries[0]
            rebuild_material_nodes(mat, entry, is_aurea)


def ensure_clean_studio_lights(sc, center, size):
    w = bpy.data.worlds.new("CatalogWorld")
    sc.world = w
    w.use_nodes = True
    bg = w.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.09, 0.11, 0.17, 1.0)
        bg.inputs["Strength"].default_value = 1.15

    def add_sun(name, rot_euler, energy, color):
        ld = bpy.data.lights.new(name, type="SUN")
        ld.energy = energy
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        sc.collection.objects.link(lo)
        lo.rotation_euler = rot_euler

    add_sun("KeySun", (0.85, 0.15, 0.65), 3.4, (1.0, 0.96, 0.88))
    add_sun("FillSun", (1.1, -0.2, -2.1), 1.4, (0.62, 0.78, 1.0))
    add_sun("RimSun", (0.55, 0.0, 2.7), 1.1, (0.55, 0.88, 1.0))


def collect_target_files():
    only_raw = os.environ.get("CATALOG_ONLY_KEY", "").strip()
    only_keys = [k.strip().lower() for k in only_raw.split(",") if k.strip()]
    filt_raw = os.environ.get("CATALOG_FILTER", "AureaNexo").strip()
    filters = [k.strip().lower() for k in filt_raw.split(",") if k.strip()]

    files = []
    for dp, _, fns in os.walk(os.path.join(ASSETS_DIR, "Resources", "Models")):
        for fn in sorted(fns):
            if not fn.lower().endswith(".fbx"):
                continue
            full = os.path.join(dp, fn)
            rel = os.path.relpath(full, ASSETS_DIR).replace("\\", "/")
            rl = rel.lower()
            if filters and not any(fl in rl for fl in filters):
                continue
            if only_keys and not any(ok in rl for ok in only_keys):
                continue
            files.append(rel)
    return sorted(files)


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    force = os.environ.get("CATALOG_FORCE", "0") == "1"
    res = int(os.environ.get("CATALOG_RES", "320"))
    samples = int(os.environ.get("CATALOG_SAMPLES", "12"))
    engine_pref = os.environ.get("CATALOG_ENGINE", "CYCLES").upper()

    by_mat, by_asset = load_aurea_manifests()
    out = {}
    if os.path.isfile(INFO_JSON):
        try:
            out = json.load(open(INFO_JSON, "r", encoding="utf-8"))
        except Exception:
            out = {}

    files = collect_target_files()
    print(f"[CATALOG] Rendering {len(files)} models (engine={engine_pref}, res={res}, samples={samples}, force={force})")

    for rel in files:
        key = rel.replace("/", "__").rsplit(".", 1)[0]
        png = os.path.join(OUT_DIR, key + ".png")
        if os.path.isfile(png) and not force:
            continue

        fp = os.path.join(ASSETS_DIR, rel)
        asset_name = os.path.splitext(os.path.basename(rel))[0]
        is_aurea = "aureanexo" in rel.lower()

        bpy.ops.wm.read_factory_settings(use_empty=True)
        try:
            bpy.ops.import_scene.fbx(filepath=fp)
        except Exception as e:
            out[rel] = {"err": str(e)}
            continue

        ms = [o for o in bpy.data.objects if o.type == "MESH"]
        if not ms:
            out[rel] = {"err": "nomesh"}
            continue

        # Bind manifest PBR materials & strip broken missing texture nodes BEFORE rendering
        bind_materials_for_model(ms, asset_name, is_aurea, by_mat, by_asset)

        pts = [o.matrix_world @ Vector(c) for o in ms for c in o.bound_box]
        mn = Vector([min(p[i] for p in pts) for i in range(3)])
        mx = Vector([max(p[i] for p in pts) for i in range(3)])
        c = (mn + mx) / 2.0
        d = mx - mn
        size = max(max(d), 0.1)

        tex = set()
        mats = set()
        for o in ms:
            for s in o.material_slots:
                m = s.material
                if not m:
                    continue
                mats.add(m.name)
                if m.use_nodes:
                    for n in m.node_tree.nodes:
                        if n.type == "TEX_IMAGE" and n.image:
                            p = bpy.path.abspath(n.image.filepath)
                            if n.image.packed_file or os.path.exists(p):
                                tex.add(n.image.name)

        out[rel] = {
            "dims": [round(v, 2) for v in d],
            "meshes": len(ms),
            "verts": sum(len(o.data.vertices) for o in ms),
            "mats": len(mats),
            "tex": len(tex),
            "meshnames": [o.name for o in ms][:40],
        }

        sc = bpy.context.scene
        if engine_pref == "WORKBENCH":
            sc.render.engine = "BLENDER_WORKBENCH"
            sc.display.shading.light = "STUDIO"
            sc.display.shading.color_type = "MATERIAL"
            sc.display.shading.show_cavity = True
            sc.display.render_aa = "8"
            w = bpy.data.worlds.new("w")
            sc.world = w
            w.color = (0.14, 0.16, 0.22)
        else:
            sc.render.engine = "CYCLES"
            sc.cycles.device = "CPU"
            sc.cycles.samples = samples
            sc.cycles.use_denoising = False
            sc.cycles.max_bounces = 4
            sc.cycles.diffuse_bounces = 2
            sc.cycles.glossy_bounces = 2
            sc.cycles.sample_clamp_direct = 6.0
            sc.cycles.sample_clamp_indirect = 2.5
            try:
                sc.view_settings.view_transform = "AgX"
            except Exception:
                sc.view_settings.view_transform = "Filmic"
            sc.view_settings.look = "None"
            sc.view_settings.exposure = 0.2
            ensure_clean_studio_lights(sc, c, size)

        sc.render.resolution_x = res
        sc.render.resolution_y = res
        sc.render.resolution_percentage = 100
        sc.render.image_settings.file_format = "PNG"

        cam = bpy.data.objects.new("c", bpy.data.cameras.new("c"))
        sc.collection.objects.link(cam)
        sc.camera = cam
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = size * 1.25
        cam.data.clip_end = size * 20 + 200
        cam.data.clip_start = max(0.01, size * 0.001)
        dv = Vector((1.0, -1.2, 0.78)).normalized() * size * 4.0
        cam.location = c + dv
        cam.rotation_euler = (-dv).to_track_quat("-Z", "Y").to_euler()

        sc.render.filepath = png
        bpy.ops.render.render(write_still=True)
        print(f"  [OK] {os.path.basename(png)} (mats={len(mats)}, tex={len(tex)})")

    with open(INFO_JSON, "w", encoding="utf-8") as f:
        json.dump(out, f, indent=1)
    print(f"[CATALOG] Updated {INFO_JSON}")


if __name__ == "__main__":
    main()
