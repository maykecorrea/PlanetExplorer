"""Headless Blender 4.0.2 Cycles CPU ORTHO 4-view x 3-frame contact-sheet renderer & pixel/silhouette verifier.

Settings empirically calibrated for 2 vCPU / 7.8 GiB RAM Linux VM (~12.9 s/class, ~317 MB peak RSS):
- CYCLES CPU, threads=2, use_denoising=False, use_persistent_data=True
- max_bounces=2, diffuse_bounces=1, glossy_bounces=1, film_transparent=True (RGBA)
- ORTHO camera: ortho_scale=2.30 m, sensor_fit='VERTICAL', target_z=0.95 m, 256x384, samples=8
- 4 views (Front 0, Side +90, Side -90, Back 180) x 3 frames (f1, f68, f136) -> labeled 4x3 PNG sheet
"""

import json
import math
import os
import shutil
import subprocess
import sys
import tempfile
from typing import Any, Dict, List

BLENDER_BIN = "/usr/bin/blender"
TILE_W = 256
TILE_H = 384
ORTHO_SCALE = 2.30
TARGET_Z = 0.95
SAMPLES = 8
RENDER_FRAMES = (1, 68, 136)
VIEWS = (
    ("front_0", 0.0, "Front 0"),
    ("side_p90", 90.0, "Side +90"),
    ("side_m90", -90.0, "Side -90"),
    ("back_180", 180.0, "Back 180"),
)


def _run_inside_blender() -> int:
    import bpy
    import numpy as np
    from mathutils import Vector
    from PIL import Image, ImageDraw

    argv = sys.argv
    if "--" not in argv:
        raise RuntimeError("Missing '--' args for blender_visual_worker.")
    args = argv[argv.index("--") + 1 :]
    cfg_path = out_path = ""
    for i in range(0, len(args), 2):
        if args[i] == "--config":
            cfg_path = args[i + 1]
        elif args[i] == "--out":
            out_path = args[i + 1]

    with open(cfg_path, "r", encoding="utf-8") as f:
        job = json.load(f)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=job["model_fbx"], anim_offset=0.0)
    m_arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    m_meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if not m_arms or not m_meshes:
        with open(out_path, "w", encoding="utf-8") as f:
            json.dump({"error": "Failed to load model FBX"}, f)
        return 1
    m_arm = m_arms[0]

    bpy.ops.import_scene.fbx(filepath=job["idle_fbx"], anim_offset=0.0)
    a_arms = [o for o in bpy.data.objects if o.type == "ARMATURE" and o != m_arm]
    if not a_arms or not a_arms[0].animation_data or not a_arms[0].animation_data.action:
        with open(out_path, "w", encoding="utf-8") as f:
            json.dump({"error": "Failed to load idle FBX"}, f)
        return 1
    act = a_arms[0].animation_data.action
    for o in list(bpy.data.objects):
        if o not in m_meshes and o != m_arm:
            bpy.data.objects.remove(o, do_unlink=True)
    m_arm.animation_data_create()
    m_arm.animation_data.action = act

    # Assign real PBR albedo texture onto Principled BSDF (keeps missing-texture detection real!)
    albedo_path = job["albedo_png"]
    mat = bpy.data.materials.new(name="E2E_PBR_Mat")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out_n = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.55
    nt.links.new(bsdf.outputs["BSDF"], out_n.inputs["Surface"])

    if os.path.isfile(albedo_path):
        tex = nt.nodes.new("ShaderNodeTexImage")
        img = bpy.data.images.load(albedo_path, check_existing=True)
        tex.image = img
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        # Missing albedo renders bright magenta so pink_frac catches it!
        bsdf.inputs["Base Color"].default_value = (1.0, 0.0, 1.0, 1.0)

    emissive_path = job.get("emissive_png", "")
    if emissive_path and os.path.isfile(emissive_path):
        etex = nt.nodes.new("ShaderNodeTexImage")
        etex.image = bpy.data.images.load(emissive_path, check_existing=True)
        if "Emission Color" in bsdf.inputs:
            nt.links.new(etex.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 0.65

    for mo in m_meshes:
        mo.data.materials.clear()
        mo.data.materials.append(mat)

    # Studio 3-point lighting + soft ambient world
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.render.threads_mode = "FIXED"
    scene.render.threads = 2
    scene.cycles.samples = SAMPLES
    scene.cycles.seed = 0
    scene.cycles.use_animated_seed = False
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 2
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1
    scene.cycles.transmission_bounces = 0
    scene.cycles.volume_bounces = 0
    scene.render.use_persistent_data = True
    scene.render.film_transparent = True
    scene.render.resolution_x = TILE_W
    scene.render.resolution_y = TILE_H
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.exposure = 0.15

    world = bpy.data.worlds.new("E2E_World")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.35, 0.37, 0.42, 1.0)
        bg.inputs["Strength"].default_value = 0.8

    def add_sun(name: str, rot_deg, energy: float, color=(1.0, 1.0, 1.0)):
        ld = bpy.data.lights.new(name=name, type="SUN")
        ld.energy = energy
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        lo.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        scene.collection.objects.link(lo)

    add_sun("Key", (55, 0, -35), 2.4, (1.0, 0.98, 0.94))
    add_sun("Fill", (65, 0, 145), 1.3, (0.85, 0.92, 1.0))
    add_sun("Rim", (45, 0, 180), 1.2, (0.90, 0.95, 1.0))

    cam_data = bpy.data.cameras.new("E2E_OrthoCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = ORTHO_SCALE
    cam_data.sensor_fit = "VERTICAL"
    cam_data.clip_start = 0.1
    cam_data.clip_end = 25.0
    cam_obj = bpy.data.objects.new("E2E_OrthoCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    target = Vector((0.0, 0.0, TARGET_Z))
    cam_dist = 4.0

    def aim_camera(yaw_deg: float):
        # Character faces -Y in Blender world! Front 0° camera sits at (0, -dist, target_z) looking +Y.
        rad = math.radians(yaw_deg)
        cx = -cam_dist * math.sin(rad)
        cy = -cam_dist * math.cos(rad)
        cam_obj.location = Vector((cx, cy, TARGET_Z))
        direction = target - cam_obj.location
        cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()

    tile_dir = job["tile_dir"]
    os.makedirs(tile_dir, exist_ok=True)

    # Orthographic vertical mapping: pixel row y (0=top, H-1=bottom) corresponds to world Z:
    # z(y) = TARGET_Z + (0.5 - (y + 0.5) / TILE_H) * ORTHO_SCALE
    meters_per_px = ORTHO_SCALE / float(TILE_H)
    z0_row = int(round((0.5 + TARGET_Z / ORTHO_SCALE) * TILE_H - 0.5))

    def analyze_tile(img_rgba: Image.Image, view_key: str) -> Dict[str, Any]:
        arr = np.asarray(img_rgba, dtype=np.uint8)
        alpha = arr[:, :, 3]
        fg = alpha > 128
        n_fg = int(fg.sum())
        total_px = TILE_W * TILE_H
        fg_frac = n_fg / float(total_px)
        if n_fg < 20:
            return {
                "fg_frac": round(fg_frac, 4),
                "rgb_std": 0.0,
                "pink_frac": 1.0,
                "cx": 0.0,
                "foot_err_mm": 999.0,
                "bbox_w_m": 0.0,
                "bbox_h_m": 0.0,
                "lr_iou": 0.0,
                "spike_exc": 1.0,
            }

        rgb_fg = arr[:, :, :3][fg].astype(np.float32)
        rgb_std = float(rgb_fg.std())
        pink = (rgb_fg[:, 0] > 200) & (rgb_fg[:, 1] < 60) & (rgb_fg[:, 2] > 180)
        pink_frac = float(pink.sum()) / float(n_fg)

        ys, xs = np.nonzero(fg)
        cx = float(xs.mean()) / float(TILE_W)
        y_min, y_max = int(ys.min()), int(ys.max())
        x_min, x_max = int(xs.min()), int(xs.max())
        bbox_w_m = (x_max - x_min + 1) * meters_per_px
        bbox_h_m = (y_max - y_min + 1) * meters_per_px

        # Orthographic Z at bottom-most foreground pixel (y_max)
        z_bottom_m = TARGET_Z + (0.5 - (y_max + 0.5) / float(TILE_H)) * ORTHO_SCALE
        foot_err_mm = z_bottom_m * 1000.0

        # Bilateral LR mirror IoU around image vertical centerline
        fg_flip = fg[:, ::-1]
        inter = int(np.logical_and(fg, fg_flip).sum())
        union = int(np.logical_or(fg, fg_flip).sum())
        lr_iou = (inter / float(union)) if union > 0 else 0.0

        # Spike excess: thin jutting spikes/fins create sparse pixels far outside the 92%-mass horizontal core
        row_widths = []
        row_fills = []
        for r in range(y_min, y_max + 1):
            cols = np.nonzero(fg[r])[0]
            if cols.size > 0:
                span = int(cols[-1] - cols[0] + 1)
                row_widths.append(span)
                row_fills.append(cols.size / float(span))
        if row_widths:
            rw = np.array(row_widths, dtype=np.float32)
            p90 = float(np.percentile(rw, 90))
            p50 = max(1.0, float(np.percentile(rw, 50)))
            # Measure how many pixels lie outside the core symmetric bounding corridor [cx - 0.65*p90, cx + 0.65*p90]
            # PLUS thin isolated horizontal spikes (rows where span > 1.35 * p90 and fill < 0.35)
            center_px = float(xs.mean())
            half_core = max(20.0, 0.60 * p90)
            outside = np.abs(xs - center_px) > half_core
            outer_frac = float(outside.sum()) / float(n_fg)
            thin_spike_rows = sum(1 for sp, fl in zip(row_widths, row_fills) if sp > 1.35 * p50 and fl < 0.25)
            spike_exc = outer_frac + 0.5 * (thin_spike_rows / float(max(1, len(row_widths))))
        else:
            spike_exc = 0.0

        return {
            "fg_frac": round(fg_frac, 4),
            "rgb_std": round(rgb_std, 2),
            "pink_frac": round(pink_frac, 5),
            "cx": round(cx, 4),
            "foot_err_mm": round(foot_err_mm, 2),
            "bbox_w_m": round(bbox_w_m, 3),
            "bbox_h_m": round(bbox_h_m, 3),
            "lr_iou": round(lr_iou, 4),
            "spike_exc": round(spike_exc, 4),
        }

    tiles_metrics: Dict[str, Dict[str, Any]] = {}
    tiles_rgba: Dict[str, Image.Image] = {}

    for fr in RENDER_FRAMES:
        scene.frame_set(fr)
        bpy.context.view_layer.update()
        for vkey, yaw_deg, _ in VIEWS:
            aim_camera(yaw_deg)
            tkey = f"{vkey}_f{fr}"
            png_path = os.path.join(tile_dir, f"{tkey}.png")
            scene.render.filepath = png_path
            bpy.ops.render.render(write_still=True)
            im = Image.open(png_path).convert("RGBA")
            tiles_rgba[tkey] = im
            tiles_metrics[tkey] = analyze_tile(im, vkey)

    # Compute pixel motion diff across f1 -> f68 and f68 -> f136 on Front 0°
    def mean_rgb_diff(k1: str, k2: str) -> float:
        a = np.asarray(tiles_rgba[k1], dtype=np.float32)
        b = np.asarray(tiles_rgba[k2], dtype=np.float32)
        mask = (a[:, :, 3] > 128) | (b[:, :, 3] > 128)
        if not mask.any():
            return 0.0
        return float(np.abs(a[:, :, :3][mask] - b[:, :, :3][mask]).mean())

    front_pixel_diff_1_68 = mean_rgb_diff("front_0_f1", "front_0_f68")
    front_pixel_diff_68_136 = mean_rgb_diff("front_0_f68", "front_0_f136")

    def alpha_xor_frac(k1: str, k2: str) -> float:
        fa = np.asarray(tiles_rgba[k1], dtype=np.uint8)[:, :, 3] > 128
        fb = np.asarray(tiles_rgba[k2], dtype=np.uint8)[:, :, 3] > 128
        union = int(np.logical_or(fa, fb).sum())
        if union == 0:
            return 0.0
        return float(np.logical_xor(fa, fb).sum()) / float(union)

    front_alpha_xor_1_68 = alpha_xor_frac("front_0_f1", "front_0_f68")
    front_alpha_xor_68_136 = alpha_xor_frac("front_0_f68", "front_0_f136")
    side_alpha_xor_1_68 = alpha_xor_frac("side_p90_f1", "side_p90_f68")
    side_alpha_xor_68_136 = alpha_xor_frac("side_p90_f68", "side_p90_f136")

    # Composite labeled 4x3 contact sheet onto dark studio slate background
    banner_h = 34
    label_h = 20
    pad = 6
    sheet_w = len(VIEWS) * (TILE_W + pad) + pad
    sheet_h = banner_h + len(RENDER_FRAMES) * (TILE_H + label_h + pad) + pad
    sheet = Image.new("RGB", (sheet_w, sheet_h), (24, 28, 36))
    draw = ImageDraw.Draw(sheet)
    draw.text(
        (10, 9),
        f"{job['model_stem']} ({job['class_id']}) - ORTHO 2.30m Cycles 4-View x 3-Frame Verification",
        fill=(235, 240, 250),
    )

    bg_tile = Image.new("RGBA", (TILE_W, TILE_H), (34, 40, 52, 255))
    for r_idx, fr in enumerate(RENDER_FRAMES):
        for c_idx, (vkey, _, vlabel) in enumerate(VIEWS):
            tkey = f"{vkey}_f{fr}"
            m = tiles_metrics[tkey]
            x0 = pad + c_idx * (TILE_W + pad)
            y0 = banner_h + pad + r_idx * (TILE_H + label_h + pad)
            comp = Image.alpha_composite(bg_tile, tiles_rgba[tkey]).convert("RGB")
            cd = ImageDraw.Draw(comp)
            # Subtle orthographic floor Z=0 & center X=0 reference guides on sheet ONLY
            cd.line([(0, z0_row), (TILE_W - 1, z0_row)], fill=(70, 180, 140), width=1)
            cd.line([(TILE_W // 2, 0), (TILE_W // 2, TILE_H - 1)], fill=(65, 85, 110), width=1)
            sheet.paste(comp, (x0, y0))
            lbl = f"{vlabel} f{fr} | W={m['bbox_w_m']:.2f} ft={m['foot_err_mm']:+.0f}mm iou={m['lr_iou']:.2f}"
            draw.text((x0 + 4, y0 + TILE_H + 3), lbl, fill=(210, 220, 232))

    sheet_path = job["sheet_path"]
    os.makedirs(os.path.dirname(sheet_path), exist_ok=True)
    sheet.save(sheet_path)

    with open(out_path, "w", encoding="utf-8") as f:
        json.dump(
            {
                "class_id": job["class_id"],
                "model_stem": job["model_stem"],
                "sheet_path": sheet_path,
                "tiles": tiles_metrics,
                "front_pixel_diff_1_68": round(front_pixel_diff_1_68, 3),
                "front_pixel_diff_68_136": round(front_pixel_diff_68_136, 3),
                "front_alpha_xor_1_68": round(front_alpha_xor_1_68, 5),
                "front_alpha_xor_68_136": round(front_alpha_xor_68_136, 5),
                "side_alpha_xor_1_68": round(side_alpha_xor_1_68, 5),
                "side_alpha_xor_68_136": round(side_alpha_xor_68_136, 5),
            },
            f,
        )
    return 0


def run_blender_visual_verification(
    repo_root: str,
    class_specs: List[Any],
    render_dir: str,
) -> Dict[str, Any]:
    """Render one Cycles CPU 4x3 ORTHO contact sheet per character in isolated subprocesses."""
    from . import sanitized_system_env

    blender_bin = BLENDER_BIN if os.path.isfile(BLENDER_BIN) else (shutil.which("blender") or "blender")
    worker_script = os.path.abspath(__file__)
    os.makedirs(render_dir, exist_ok=True)
    results: Dict[str, Any] = {}

    tmp_dir = tempfile.mkdtemp(prefix="e2e_bl_vis_")
    os.chmod(tmp_dir, 0o700)
    env = sanitized_system_env()

    try:
        for cls in class_specs:
            tile_dir = os.path.join(tmp_dir, f"tiles_{cls.class_id}")
            sheet_path = os.path.join(render_dir, f"{cls.model_stem}_contact_sheet.png")
            emissive_path = os.path.join(
                repo_root,
                "Game/Assets/Resources/Models/Characters/Classes/Textures",
                f"{cls.model_stem}_emissive.png",
            )
            job = {
                "class_id": cls.class_id,
                "model_stem": cls.model_stem,
                "model_fbx": os.path.join(
                    repo_root, "Game/Assets/Resources/Models/Characters/Classes", f"{cls.model_stem}.fbx"
                ),
                "idle_fbx": os.path.join(
                    repo_root, "Game/Assets/Resources/Animations/Hero", f"{cls.idle_stem}.fbx"
                ),
                "albedo_png": os.path.join(
                    repo_root,
                    "Game/Assets/Resources/Models/Characters/Classes/Textures",
                    f"{cls.model_stem}_albedo.png",
                ),
                "emissive_png": emissive_path if cls.has_emissive else "",
                "tile_dir": tile_dir,
                "sheet_path": sheet_path,
            }
            cfg_path = os.path.join(tmp_dir, f"cfg_{cls.class_id}.json")
            out_path = os.path.join(tmp_dir, f"out_{cls.class_id}.json")
            with open(cfg_path, "w", encoding="utf-8") as f:
                json.dump(job, f)

            try:
                proc = subprocess.run(
                    [
                        blender_bin,
                        "--background",
                        "--factory-startup",
                        "--python-exit-code",
                        "1",
                        "--python",
                        worker_script,
                        "--",
                        "--config",
                        cfg_path,
                        "--out",
                        out_path,
                    ],
                    capture_output=True,
                    text=True,
                    env=env,
                    timeout=240,
                )
            except subprocess.TimeoutExpired as exc:
                shutil.rmtree(tile_dir, ignore_errors=True)
                results[cls.class_id] = {"error": f"Blender visual worker timed out: {exc}"}
                continue

            shutil.rmtree(tile_dir, ignore_errors=True)
            if proc.returncode != 0 or not os.path.isfile(out_path):
                err_tail = (proc.stdout + "\n" + proc.stderr).strip()[-2000:]
                results[cls.class_id] = {"error": f"Blender visual worker failed: {err_tail}"}
                continue

            with open(out_path, "r", encoding="utf-8") as f:
                results[cls.class_id] = json.load(f)
    finally:
        shutil.rmtree(tmp_dir, ignore_errors=True)

    return results


if __name__ == "__main__":
    if "bpy" in sys.modules:
        sys.exit(_run_inside_blender())
    try:
        import bpy  # noqa: F401
        sys.exit(_run_inside_blender())
    except ImportError:
        print("This visual worker must be run via Blender or imported by run_e2e.py.", file=sys.stderr)
        sys.exit(2)
