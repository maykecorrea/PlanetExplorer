"""Re-rig and animate recipe for mount_solar_comet_steed.fbx.

Sleek legless solar comet-glider mount.
Eliminates the legacy 2Hz double-freq pogo bounce and off-axis Body drift.
Rig:
  Root -> Body -> {
      Neck -> Head,
      Flame_L_1 -> Flame_L_2,
      Flame_R_1 -> Flame_R_2,
      Tail_1 -> Tail_2 -> Tail_3 -> Tail_4
  }
"""
import os
import sys
import math
import json

import tempfile
_SCRIPTS_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if _SCRIPTS_DIR not in sys.path:
    sys.path.insert(0, _SCRIPTS_DIR)
_REPO_ROOT = os.path.dirname(os.path.dirname(_SCRIPTS_DIR))
import bpy
from mathutils import Vector, Euler, Quaternion
import mount_anat_common as C

MOUNT_ID = "mount_solar_comet_steed"
MAT_NAME = "Mat_mount_solar_comet_steed"
SRC_FBX = os.environ.get(
    "MOUNT_SRC_FBX",
    os.path.join(
        os.environ.get("MOUNT_CLEAN_SRC_DIR", os.path.join(tempfile.gettempdir(), "mounts_clean_src")),
        f"{MOUNT_ID}.fbx",
    ),
)
OUT_FBX = os.environ.get(
    "MOUNT_OUT_FBX",
    os.path.join(_REPO_ROOT, "Game", "Assets", "Resources", "Models", "Mounts", f"{MOUNT_ID}.fbx"),
)
QA_PNG = os.environ.get(
    "MOUNT_QA_PNG",
    os.path.join(
        os.environ.get("MOUNT_QA_DIR", os.path.join(tempfile.gettempdir(), "mounts_qa")),
        f"{MOUNT_ID}_qa.png",
    ),
)

# Exact centerline curve in Blender coordinates (-Y forward, +X left, +Z up)
def centerline_x(y):
    """Piecewise smooth centerline X(y) measured from mesh cross-sections."""
    pts = [
        (-1.80, -0.28),
        (-1.40, -0.27),
        (-1.00, -0.265),
        (-0.72, -0.19),
        (-0.40, -0.15),
        (-0.10, -0.09),
        ( 0.16, -0.02),
        ( 0.56,  0.13),
        ( 0.96,  0.30),
        ( 1.38,  0.54),
        ( 1.78,  0.73),
    ]
    if y <= pts[0][0]:
        return pts[0][1]
    if y >= pts[-1][0]:
        return pts[-1][1]
    for i in range(len(pts) - 1):
        y0, x0 = pts[i]
        y1, x1 = pts[i + 1]
        if y0 <= y <= y1:
            t = (y - y0) / (y1 - y0)
            return x0 + (x1 - x0) * t
    return -0.12

# Clean 12-bone armature matching spec; Body strictly horizontal along -Y (dx=0, dz=0).
BONE_SPECS = [
    ("Root",      None,       ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 0.90)),
    ("Body",      "Root",     (-0.12,  0.14, 1.02), (-0.12, -0.74, 1.02)),
    ("Neck",      "Body",     (-0.19, -0.72, 0.98), (-0.26, -1.12, 0.94)),
    ("Head",      "Neck",     (-0.26, -1.12, 0.94), (-0.28, -1.72, 0.72)),
    # Outer flank flame plumes (+X = anatomical Left, -X = anatomical Right)
    ("Flame_L_1", "Body",     ( 0.06, -1.02, 0.88), ( 0.21, -0.58, 0.84)),
    ("Flame_L_2", "Flame_L_1",( 0.21, -0.58, 0.84), ( 0.28, -0.10, 0.96)),
    ("Flame_R_1", "Body",     (-0.58, -1.02, 0.88), (-0.53, -0.58, 0.84)),
    ("Flame_R_2", "Flame_R_1",(-0.53, -0.58, 0.84), (-0.44, -0.10, 0.96)),
    # 4-segment fiery comet vortex tail following exact 3D spine centroid
    ("Tail_1",    "Body",     (-0.02,  0.16, 1.06), ( 0.13,  0.56, 1.15)),
    ("Tail_2",    "Tail_1",   ( 0.13,  0.56, 1.15), ( 0.30,  0.96, 1.06)),
    ("Tail_3",    "Tail_2",   ( 0.30,  0.96, 1.06), ( 0.54,  1.38, 1.04)),
    ("Tail_4",    "Tail_3",   ( 0.54,  1.38, 1.04), ( 0.73,  1.77, 1.30)),
]

BONE_SEGMENTS = {
    name: (Vector(head), Vector(tail))
    for name, _parent, head, tail in BONE_SPECS
}

def build_weights(obj, arm_obj):
    tail_names = ["Tail_1", "Tail_2", "Tail_3", "Tail_4"]
    # Cumulative arc-length parameterization along the tail spine for smooth Gaussian blending
    tail_pts = [BONE_SEGMENTS["Tail_1"][0]] + [BONE_SEGMENTS[n][1] for n in tail_names]
    seg_lens = [(tail_pts[i + 1] - tail_pts[i]).length for i in range(4)]
    total_tail_len = sum(seg_lens)
    seg_centers_s = []
    acc = 0.0
    for sl in seg_lens:
        seg_centers_s.append((acc + 0.5 * sl) / total_tail_len)
        acc += sl

    weights = []
    for v in obj.data.vertices:
        p = v.co
        cx = centerline_x(p.y)
        dx = p.x - cx

        # 1) Core spine partition: Head <-> Neck <-> Body <-> Tail_1..4
        w = {}
        # Front blend (Body -> Neck -> Head)
        # Keep saddle pommel crest (z > 1.34, y > -0.92) solidly on Body
        pommel_lock = C.smoothstep(1.26, 1.44, p.z) * C.smoothstep(-1.02, -0.82, p.y)
        w_neck_total = C.smoothstep(-0.62, -0.90, p.y) * (1.0 - 0.85 * pommel_lock)
        w_head_frac = C.smoothstep(-0.96, -1.26, p.y)

        # Rear blend (Body -> Tail_1..4)
        # Keep ornate saddle cantle backrest (z > 1.30, y < 0.28) solidly on Body
        cantle_lock = C.smoothstep(1.24, 1.44, p.z) * (1.0 - C.smoothstep(0.16, 0.34, p.y))
        w_tail_total = C.smoothstep(0.08, 0.32, p.y) * (1.0 - 0.90 * cantle_lock)

        # Ensure front and rear regions never fight each other
        w_body = max(0.0, 1.0 - w_neck_total - w_tail_total)
        w_neck = w_neck_total * (1.0 - w_head_frac)
        w_head = w_neck_total * w_head_frac

        if w_body > 1e-5:
            w["Body"] = w_body
        if w_neck > 1e-5:
            w["Neck"] = w_neck
        if w_head > 1e-5:
            w["Head"] = w_head

        if w_tail_total > 1e-5:
            # Project onto nearest point along 4-segment tail polyline
            best_d = 1e9
            best_s = 0.0
            acc_len = 0.0
            for i in range(4):
                d, t_seg = C.point_to_segment_dist(p, tail_pts[i], tail_pts[i + 1])
                if d < best_d:
                    best_d = d
                    best_s = (acc_len + t_seg * seg_lens[i]) / total_tail_len
                acc_len += seg_lens[i]
            # Smooth Gaussian kernel across Tail_1..4 (sigma ~ 0.16 gives rich overlap, zero kinks)
            sigma = 0.16
            t_raw = [math.exp(-0.5 * ((best_s - sc) / sigma) ** 2) for sc in seg_centers_s]
            # Anchor start softly onto Tail_1 so Body->Tail_1 seam is spotless
            start_bias = 1.0 - C.smoothstep(0.05, 0.25, best_s)
            t_raw[0] += 0.65 * start_bias
            tsum = sum(t_raw)
            for name, tw in zip(tail_names, t_raw):
                val = w_tail_total * (tw / tsum)
                if val > 1e-5:
                    w[name] = w.get(name, 0.0) + val

        # 2) Outer flank flame plumes (Flame_L_1/2 on +X, Flame_R_1/2 on -X)
        # Wide smooth blend zone outside central torso/saddle (0.23..0.52m) and below upper saddle rim (z < 1.30)
        side_mask = C.smoothstep(0.23, 0.52, abs(dx))
        y_mask = C.smoothstep(-1.24, -0.92, p.y) * (1.0 - C.smoothstep(-0.08, 0.20, p.y))
        z_mask = 1.0 - C.smoothstep(1.04, 1.30, p.z)
        # Softly attenuate right over the metallic saddle stirrup straps (y in [-0.60, -0.38], z > 0.62)
        stirrup_y = C.smoothstep(-0.66, -0.54, p.y) * (1.0 - C.smoothstep(-0.44, -0.32, p.y))
        stirrup_z = C.smoothstep(0.58, 0.72, p.z) * (1.0 - C.smoothstep(1.08, 1.22, p.z))
        stirrup_soft = 1.0 - 0.55 * stirrup_y * stirrup_z

        flame_w = side_mask * y_mask * z_mask * stirrup_soft * 0.80
        if flame_w > 1e-4:
            # Split smoothly between Flame_*_1 (forward cheek) and Flame_*_2 (trailing flank)
            f2_frac = C.smoothstep(-0.82, -0.34, p.y)
            f1_frac = 1.0 - f2_frac
            # Scale down existing weights cleanly and blend flame bones in
            keep = 1.0 - flame_w
            for k in list(w.keys()):
                w[k] *= keep
            if dx >= 0.0:
                w["Flame_L_1"] = w.get("Flame_L_1", 0.0) + flame_w * f1_frac
                w["Flame_L_2"] = w.get("Flame_L_2", 0.0) + flame_w * f2_frac
            else:
                w["Flame_R_1"] = w.get("Flame_R_1", 0.0) + flame_w * f1_frac
                w["Flame_R_2"] = w.get("Flame_R_2", 0.0) + flame_w * f2_frac

        weights.append(w)

    bone_names = [b[0] for b in BONE_SPECS]
    C.normalize_and_apply_weights(obj, arm_obj, bone_names, weights, "Body")


def make_world_converter(arm_obj):
    """Map desired world-space delta translation/rotation into exact bone-local pose values.

    Blender coordinates: -Y = forward (nose), +X = left, +Z = up.
    Right-hand rule around world +X: +pitch tilts nose (-Y) DOWN (-Z) and tail (+Y) UP (+Z).
    """
    rest_rot = {b.name: b.matrix_local.to_3x3().copy() for b in arm_obj.data.bones}
    rest_inv = {n: m.inverted() for n, m in rest_rot.items()}

    def conv(bone_name, world_loc_xyz=None, world_deg_xyz=(0.0, 0.0, 0.0)):
        rx, ry, rz = world_deg_xyz
        q_world = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), 'XYZ').to_quaternion()
        r_local = rest_inv[bone_name] @ q_world.to_matrix() @ rest_rot[bone_name]
        q_local = r_local.to_quaternion().normalized()
        loc_local = None
        if world_loc_xyz is not None:
            loc_local = rest_inv[bone_name] @ Vector(world_loc_xyz)
        return (loc_local, q_local)

    return conv


def build_pose_fn(conv, mode):
    """Build smooth 1-harmonic periodic pose function for Idle, Run, or Fly."""
    if mode == "Idle":
        # 60 frames = 2.0s => 0.5 Hz serene hovering breath
        dz_amp = 0.0105          # span = 0.021m <= 0.022m (and amp = 0.0105m <= 0.022m)
        pitch_mean, pitch_amp = 0.0, 0.35
        roll_amp = 0.65
        yaw_amp = 0.30
        neck_pitch_mean, neck_pitch_amp, neck_yaw_amp = 0.0, 0.70, 0.45
        head_pitch_mean, head_pitch_amp, head_yaw_amp = 0.0, 0.90, 0.60
        tail_bias = 0.0
        tail_yaw = (1.8, 2.8, 3.8, 5.0)
        tail_pit = (1.0, 1.6, 2.2, 3.0)
        tail_rol = (0.5, 0.9, 1.3, 1.8)
        tail_lag = 0.85
        flame_yaw = (0.9, 1.5)
        flame_pit = (0.6, 1.0)
        flame_rol = (0.5, 0.9)
        flame_lag = 0.85
    elif mode == "Run":
        # 30 frames = 1.0s => EXACT 1.0 Hz smooth sine glide (ZERO 2Hz pogo!)
        dz_amp = 0.014           # span = 0.028m <= 0.030m (and amp = 0.014m <= 0.030m)
        pitch_mean, pitch_amp = 0.4, 0.40   # gentle aerodynamic forward lean (keeps chin tip >= -0.025m)
        roll_amp = 1.20                     # +/- 1.2 deg
        yaw_amp = 0.35
        neck_pitch_mean, neck_pitch_amp, neck_yaw_amp = -0.4, 0.40, 0.50
        head_pitch_mean, head_pitch_amp, head_yaw_amp = -0.3, 0.45, 0.70
        tail_bias = 0.45         # slight slipstream lift at tail root
        tail_yaw = (2.8, 4.4, 6.2, 8.2)
        tail_pit = (1.5, 2.4, 3.5, 4.8)
        tail_rol = (0.8, 1.3, 1.9, 2.6)
        tail_lag = 0.85
        flame_yaw = (1.2, 2.2)
        flame_pit = (0.9, 1.5)
        flame_rol = (0.8, 1.3)
        flame_lag = 0.90
    elif mode == "Fly":
        # 40 frames = 1.333s => 0.75 Hz soaring comet glide
        dz_amp = 0.022           # span = 0.044m <= 0.048m (and amp = 0.022m <= 0.048m)
        pitch_mean, pitch_amp = -1.4, 0.60  # -1.4 deg +/- 0.6 deg noble soaring climb
        roll_amp = 1.80                     # +/- 1.8 deg
        yaw_amp = 0.50
        neck_pitch_mean, neck_pitch_amp, neck_yaw_amp = -0.6, 0.65, 0.75
        head_pitch_mean, head_pitch_amp, head_yaw_amp = -0.5, 0.80, 0.95
        tail_bias = -0.50        # trails softly down behind climbing prow
        tail_yaw = (3.6, 5.6, 7.8, 10.2)
        tail_pit = (2.0, 3.2, 4.6, 6.2)
        tail_rol = (1.0, 1.6, 2.4, 3.2)
        tail_lag = 0.90
        flame_yaw = (1.6, 2.8)
        flame_pit = (1.1, 1.8)
        flame_rol = (1.0, 1.6)
        flame_lag = 0.95
    else:
        raise ValueError(mode)

    def eval_pose(t):
        ph = 2.0 * math.pi * t
        p = {}

        # Pure vertical Z glide — zero X or Y off-axis drift!
        dz = dz_amp * math.sin(ph)
        body_pitch = pitch_mean + pitch_amp * math.sin(ph - 0.45)
        body_roll = roll_amp * math.sin(ph)
        body_yaw = yaw_amp * math.cos(ph)
        p["Body"] = conv("Body", (0.0, 0.0, dz), (body_pitch, body_roll, body_yaw))

        # Smooth counter-stabilized Neck -> Head
        p["Neck"] = conv(
            "Neck",
            None,
            (
                neck_pitch_mean + neck_pitch_amp * math.sin(ph - 0.70),
                -0.25 * body_roll,
                neck_yaw_amp * math.sin(ph - 0.35),
            ),
        )
        p["Head"] = conv(
            "Head",
            None,
            (
                head_pitch_mean + head_pitch_amp * math.sin(ph - 1.20),
                -0.20 * body_roll,
                head_yaw_amp * math.sin(ph - 0.90),
            ),
        )

        # Gentle symmetric trail ripple on Flame_L_1/2 (+X) and Flame_R_1/2 (-X)
        for side, sgn in (("L", 1.0), ("R", -1.0)):
            # Subtle left/right shimmer offset (0.15 rad) avoids robotic symmetry while staying balanced
            shimmer = 0.0 if side == "L" else 0.15
            for idx in (0, 1):
                lag = idx * flame_lag + shimmer
                p[f"Flame_{side}_{idx + 1}"] = conv(
                    f"Flame_{side}_{idx + 1}",
                    None,
                    (
                        flame_pit[idx] * math.sin(ph - 0.65 - lag),
                        sgn * flame_rol[idx] * math.sin(ph - 0.30 - lag),
                        sgn * flame_yaw[idx] * math.sin(ph - lag),
                    ),
                )

        # Fluid lagging S-wave along Tail_1 -> Tail_2 -> Tail_3 -> Tail_4
        for idx in range(4):
            lag = idx * tail_lag
            bias_i = tail_bias * (1.0 if idx < 2 else 0.35)
            p[f"Tail_{idx + 1}"] = conv(
                f"Tail_{idx + 1}",
                None,
                (
                    bias_i + tail_pit[idx] * math.sin(ph - 0.55 - lag),
                    tail_rol[idx] * math.sin(ph - 0.25 - lag),
                    tail_yaw[idx] * math.sin(ph - lag),
                ),
            )

        return p

    return eval_pose


def analyze_motion_metrics(arm_obj):
    """Verify exact world-space Body glide amplitude, pitch/roll, and Run 1Hz vs 2Hz spectrum."""
    report = {}
    body_b = arm_obj.data.bones["Body"]
    body_rest_rot = body_b.matrix_local.to_3x3()
    for aname, f0, f1 in C.CLIP_SPECS:
        act = bpy.data.actions[aname]
        arm_obj.animation_data.action = act
        xs, ys, zs = [], [], []
        pitches, rolls, yaws = [], [], []
        for f in range(f0, f1):  # exclude duplicate loop endpoint for DFT
            bpy.context.scene.frame_set(f)
            bpy.context.view_layer.update()
            pb = arm_obj.pose.bones["Body"]
            world_dpos = pb.matrix.translation - body_b.head_local
            xs.append(world_dpos.x)
            ys.append(world_dpos.y)
            zs.append(world_dpos.z)
            r_world = (pb.matrix.to_3x3() @ body_rest_rot.inverted()).to_euler('XYZ')
            pitches.append(math.degrees(r_world.x))
            rolls.append(math.degrees(r_world.y))
            yaws.append(math.degrees(r_world.z))
        # DFT harmonics on z(t)
        n = len(zs)
        harm = {}
        for k in (1, 2, 3):
            re = sum(zs[i] * math.cos(2 * math.pi * k * i / n) for i in range(n)) * 2.0 / n
            im = sum(zs[i] * math.sin(2 * math.pi * k * i / n) for i in range(n)) * 2.0 / n
            harm[f"h{k}_amp"] = round(math.hypot(re, im), 6)
        report[aname] = {
            "body_dx_max_abs": round(max(abs(v) for v in xs), 6),
            "body_dy_max_abs": round(max(abs(v) for v in ys), 6),
            "body_dz_amp": round(0.5 * (max(zs) - min(zs)), 5),
            "body_dz_span": round(max(zs) - min(zs), 5),
            "body_pitch_range": [round(min(pitches), 2), round(max(pitches), 2)],
            "body_roll_range": [round(min(rolls), 2), round(max(rolls), 2)],
            "body_yaw_range": [round(min(yaws), 2), round(max(yaws), 2)],
            "z_harmonics": harm,
        }
    return report


def render_qa_sheet(obj, arm_obj, out_png):
    """Render 6-tile QA sheet: 4 side profiles with bones + 1 top view + 1 front view."""
    from PIL import Image, ImageDraw
    orig_mat = obj.data.materials[0]
    C.apply_render_textures_for_qa(obj, MOUNT_ID)

    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.render.resolution_x = 560
    scene.render.resolution_y = 420
    scene.render.image_settings.file_format = 'PNG'
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'TEXTURE'
    scene.display.shading.background_type = 'VIEWPORT'
    scene.display.shading.background_color = (0.04, 0.04, 0.05)

    (x0, x1), (y0, y1), (z0, z1) = C.detect_mesh_bounds(obj)
    cx = 0.5 * (x0 + x1)
    cy = 0.5 * (y0 + y1)
    cz = 0.5 * (z0 + z1)
    span_y = max(1.0, y1 - y0)
    span_z = max(1.0, z1 - z0)
    ortho_side = max(span_y, span_z * (560.0 / 420.0)) * 1.15
    ortho_top = max(span_y * (420.0 / 560.0), (x1 - x0)) * 1.18
    ortho_top = 5.2
    ortho_front = 2.4

    cam_data = bpy.data.cameras.new("QACam")
    cam_data.type = 'ORTHO'
    cam_obj = bpy.data.objects.new("QACam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    panels = [
        ("Idle f1 SIDE +X (rig)",   "Idle",  1, "SIDE",  True),
        ("Run f8 SIDE +X (peak)",   "Run",   8, "SIDE",  True),
        ("Run f23 SIDE +X (trough)","Run",  23, "SIDE",  True),
        ("Fly f11 SIDE +X (soar)",  "Fly",  11, "SIDE",  True),
        ("Run f8 TOP +Z (S-wave)",  "Run",   8, "TOP",   True),
        ("Fly f11 FRONT -Y (flames)","Fly", 11, "FRONT", True),
    ]

    tiles = []
    for label, aname, frame, view, draw_bones in panels:
        arm_obj.animation_data.action = bpy.data.actions[aname]
        scene.frame_set(frame)
        bpy.context.view_layer.update()

        if view == "SIDE":
            ortho = ortho_side
            cam_data.ortho_scale = ortho
            cam_obj.location = (x1 + 8.0, cy, cz)
            cam_obj.rotation_euler = (Vector((0.0, cy, cz)) - cam_obj.location).to_track_quat('-Z', 'Y').to_euler()
        elif view == "TOP":
            ortho = ortho_top
            cam_data.ortho_scale = ortho
            cam_obj.location = (cx, cy, 8.0)
            cam_obj.rotation_euler = (0.0, 0.0, 0.0)
        else:
            ortho = ortho_front
            cam_data.ortho_scale = ortho
            cam_obj.location = (cx, -8.0, cz)
            cam_obj.rotation_euler = (Vector((cx, 0.0, cz)) - cam_obj.location).to_track_quat('-Z', 'Y').to_euler()

        tmp_p = os.path.join(tempfile.gettempdir(), f"_qa_tile_{MOUNT_ID}.png")
        scene.render.filepath = tmp_p
        bpy.ops.render.render(write_still=True)
        im = Image.open(tmp_p).convert("RGBA")
        if draw_bones:
            d = ImageDraw.Draw(im)
            w, h = im.size
            ww = ortho
            wh = ortho * (h / w)
            def proj(pt):
                if view == "SIDE":
                    return (w * 0.5 + (pt.y - cy) / ww * w, h * 0.5 - (pt.z - cz) / wh * h)
                elif view == "TOP":
                    return (w * 0.5 + (pt.x - cx) / ww * w, h * 0.5 - (pt.y - cy) / wh * h)
                else:
                    return (w * 0.5 + (pt.x - cx) / ww * w, h * 0.5 - (pt.z - cz) / wh * h)
            for pb in arm_obj.pose.bones:
                if pb.name == "Root":
                    continue
                p0 = proj(arm_obj.matrix_world @ pb.head)
                p1 = proj(arm_obj.matrix_world @ pb.tail)
                col = (255, 215, 70, 240)
                if "Flame_L" in pb.name:
                    col = (80, 235, 255, 240)
                elif "Flame_R" in pb.name:
                    col = (255, 130, 80, 240)
                elif "Tail" in pb.name:
                    col = (230, 120, 255, 240)
                elif pb.name in ("Neck", "Head"):
                    col = (120, 255, 140, 240)
                d.line([p0, p1], fill=col, width=3)
                d.ellipse([p0[0] - 4, p0[1] - 4, p0[0] + 4, p0[1] + 4], fill=(255, 255, 255, 255), outline=col)
                d.ellipse([p1[0] - 3, p1[1] - 3, p1[0] + 3, p1[1] + 3], fill=col)

        d = ImageDraw.Draw(im)
        d.rectangle([0, 0, im.size[0], 22], fill=(10, 10, 14, 215))
        d.text((8, 5), f"{MOUNT_ID} | {label}", fill=(245, 210, 130, 255))
        tiles.append(im)
        try:
            os.remove(tmp_p)
        except OSError:
            pass

    cols, rows = 2, 3
    sheet = Image.new("RGBA", (cols * 560, rows * 420), (8, 8, 10, 255))
    for i, t in enumerate(tiles):
        sheet.paste(t, ((i % cols) * 560, (i // cols) * 420))
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    sheet.save(out_png)

    obj.data.materials[0] = orig_mat
    bpy.data.objects.remove(cam_obj, do_unlink=True)
    bpy.data.cameras.remove(cam_data, do_unlink=True)


def main():
    obj = C.load_clean_mesh(SRC_FBX, MAT_NAME)
    arm_obj = C.build_armature("Armature", BONE_SPECS)
    build_weights(obj, arm_obj)

    conv = make_world_converter(arm_obj)
    for clip_name, f0, f1 in C.CLIP_SPECS:
        C.bake_action(arm_obj, clip_name, f0, f1, build_pose_fn(conv, clip_name))

    rig_stats = C.validate_exported_rig(obj, arm_obj)
    motion_stats = analyze_motion_metrics(arm_obj)
    print("RIG_STATS:", json.dumps(rig_stats))
    print("MOTION_STATS:", json.dumps(motion_stats, indent=2))

    # Hard quantitative guards matching brief #2246
    assert rig_stats["bones"] == 12, f"Expected 12 bones, got {rig_stats['bones']}"
    assert motion_stats["Idle"]["body_dz_span"] <= 0.022
    assert motion_stats["Run"]["body_dz_span"] <= 0.030
    assert motion_stats["Fly"]["body_dz_span"] <= 0.048
    assert motion_stats["Run"]["z_harmonics"]["h2_amp"] < 1e-4, "2Hz harmonic leaked into Run!"
    assert motion_stats["Idle"]["body_dx_max_abs"] < 1e-4
    assert motion_stats["Run"]["body_dx_max_abs"] < 1e-4
    assert motion_stats["Fly"]["body_dx_max_abs"] < 1e-4

    # Ensure clean externalized placeholder material with zero TEX_IMAGE nodes or image refs before export
    obj.data.materials.clear()
    for mat in list(bpy.data.materials):
        if mat.name != MAT_NAME:
            bpy.data.materials.remove(mat, do_unlink=True)
    clean_mat = bpy.data.materials.get(MAT_NAME) or bpy.data.materials.new(MAT_NAME)
    if clean_mat.use_nodes and clean_mat.node_tree is not None:
        for node in list(clean_mat.node_tree.nodes):
            if node.type == 'TEX_IMAGE':
                clean_mat.node_tree.nodes.remove(node)
        clean_mat.use_nodes = False
    obj.data.materials.append(clean_mat)
    for img in list(bpy.data.images):
        bpy.data.images.remove(img, do_unlink=True)
    assert [m.name for m in obj.data.materials] == [MAT_NAME], "Bad material list!"
    assert len(bpy.data.images) == 0, f"Expected 0 images before export, got {len(bpy.data.images)}"
    assert not (
        clean_mat.use_nodes
        and clean_mat.node_tree is not None
        and any(n.type == 'TEX_IMAGE' for n in clean_mat.node_tree.nodes)
    ), "TEX_IMAGE node remained before export!"

    # Reset action to Idle frame 1 and export FBX strictly before QA texture preview
    arm_obj.animation_data.action = bpy.data.actions["Idle"]
    bpy.context.scene.frame_set(1)
    C.export_mount_fbx(obj, arm_obj, OUT_FBX)
    print("EXPORTED:", OUT_FBX, "SIZE:", os.path.getsize(OUT_FBX))

    # Render QA sheet after FBX export so QA textures never contaminate exported FBX
    render_qa_sheet(obj, arm_obj, QA_PNG)
    print("QA_SHEET:", QA_PNG)


if __name__ == "__main__":
    main()
