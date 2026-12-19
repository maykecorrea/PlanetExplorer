import bpy
import math
import mathutils
import os
from PIL import Image

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
SCRATCH_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/drive_monster"
ARTIFACT_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"

GLB_PATH = os.path.join(SCRATCH_DIR, "extracted", "base_basic_pbr.glb")
EMISSIVE_SRC = os.path.join(SCRATCH_DIR, "extracted", "texture_emissive.png")

OUT_FBX = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/KharDun/monster_besouro_cristal.fbx")
OUT_TEX_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/KharDun")
OUT_ALBEDO = os.path.join(OUT_TEX_DIR, "monster_besouro_cristal_albedo.png")
OUT_NORMAL = os.path.join(OUT_TEX_DIR, "monster_besouro_cristal_normal.png")
OUT_MS = os.path.join(OUT_TEX_DIR, "monster_besouro_cristal_metallic_smoothness.png")
OUT_EMISSIVE = os.path.join(OUT_TEX_DIR, "monster_besouro_cristal_emissive.png")
OUT_PORTRAIT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/UI/Bestiary/monster_besouro_cristal.png")
OUT_QA_SHEET = os.path.join(ARTIFACT_DIR, "crystal_beetle_aaa_rig_qa.png")


def extract_and_pack_textures():
    """Extracts 4K/2K packed glTF textures and generates Unity URP PBR maps (2K)."""
    os.makedirs(OUT_TEX_DIR, exist_ok=True)
    os.makedirs(os.path.dirname(OUT_PORTRAIT), exist_ok=True)

    tmp_diff = os.path.join(SCRATCH_DIR, "_tmp_diffuse.png")
    tmp_norm = os.path.join(SCRATCH_DIR, "_tmp_normal.png")
    tmp_mr = os.path.join(SCRATCH_DIR, "_tmp_mr.png")

    for im in bpy.data.images:
        nm = im.name.lower()
        if "diffuse" in nm or "albedo" in nm or "base" in nm:
            im.filepath_raw = tmp_diff
            im.file_format = "PNG"
            im.save()
        elif "normal" in nm:
            im.filepath_raw = tmp_norm
            im.file_format = "PNG"
            im.save()
        elif "metallic" in nm or "roughness" in nm:
            im.filepath_raw = tmp_mr
            im.file_format = "PNG"
            im.save()

    # 1) Albedo 2K
    im_diff = Image.open(tmp_diff).convert("RGBA").resize((2048, 2048), Image.LANCZOS)
    im_diff.save(OUT_ALBEDO, "PNG", optimize=True)
    print(f"[TEX] Saved Albedo: {OUT_ALBEDO} ({os.path.getsize(OUT_ALBEDO)//1024} KB)")

    # 2) Normal 2K
    im_norm = Image.open(tmp_norm).convert("RGB").resize((2048, 2048), Image.LANCZOS)
    im_norm.save(OUT_NORMAL, "PNG", optimize=True)
    print(f"[TEX] Saved Normal: {OUT_NORMAL} ({os.path.getsize(OUT_NORMAL)//1024} KB)")

    # 3) Unity URP _MetallicGlossMap (R=Metallic from glTF B, A=Smoothness=1-Roughness from glTF G)
    im_mr = Image.open(tmp_mr).convert("RGB").resize((2048, 2048), Image.LANCZOS)
    r_ch, g_ch, b_ch = im_mr.split()
    # Metallic = B, Smoothness = 255 - G (clamped gently so chitin/crystal reads glossy AAA without plastic look)
    smooth = g_ch.point(lambda v: max(0, min(255, int((255 - v) * 0.92))))
    metal = b_ch
    im_ms = Image.merge("RGBA", (metal, metal, metal, smooth))
    im_ms.save(OUT_MS, "PNG", optimize=True)
    print(f"[TEX] Saved MetallicSmoothness: {OUT_MS} ({os.path.getsize(OUT_MS)//1024} KB)")

    # 4) Emissive 2K (glowing violet-amethyst crystal cluster)
    im_em = Image.open(EMISSIVE_SRC).convert("RGB").resize((2048, 2048), Image.LANCZOS)
    im_em.save(OUT_EMISSIVE, "PNG", optimize=True)
    print(f"[TEX] Saved Emissive: {OUT_EMISSIVE} ({os.path.getsize(OUT_EMISSIVE)//1024} KB)")


def dist_point_to_segment(p, a, b):
    ab = b - a
    len_sq = ab.length_squared
    if len_sq < 1e-8:
        return (p - a).length
    t = max(0.0, min(1.0, (p - a).dot(ab) / len_sq))
    proj = a + ab * t
    return (p - proj).length


def build_rig_and_weights(mesh_obj):
    """Builds a 16-bone hexapod beetle Armature (identical bone names to monster_escaravelho_general)
    fitted anatomically to the Crystal Beetle geometry with clean spatial vertex weights."""
    # Compute actual mesh world bounds
    bb = [mesh_obj.matrix_world @ mathutils.Vector(c) for c in mesh_obj.bound_box]
    min_x = min(v.x for v in bb); max_x = max(v.x for v in bb)
    min_y = min(v.y for v in bb); max_y = max(v.y for v in bb)
    min_z = min(v.z for v in bb); max_z = max(v.z for v in bb)
    sx = (max_x - min_x) * 0.5
    sy = (max_y - min_y) * 0.5
    sz = max_z - min_z
    print(f"[RIG] Mesh bounds X=[{min_x:.3f},{max_x:.3f}] Y=[{min_y:.3f},{max_y:.3f}] Z=[{min_z:.3f},{max_z:.3f}]")

    arm_data = bpy.data.armatures.new("Armature")
    arm_obj = bpy.data.objects.new("Armature", arm_data)
    bpy.context.scene.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    # Anatomical bone coordinates in meters matching our Crystal Beetle facing -Y (Z up)
    bone_defs = [
        ("Root",      None,       (0.0,       0.0,       0.0),         (0.0,       0.0,       sz * 0.42)),
        ("Body",      "Root",     (0.0,       sy * 0.04, sz * 0.42),   (0.0,      -sy * 0.32, sz * 0.46)),
        ("Head",      "Body",     (0.0,      -sy * 0.34, sz * 0.42),   (0.0,      -sy * 0.88, sz * 0.58)),
        ("Abdomen",   "Body",     (0.0,       sy * 0.14, sz * 0.48),   (0.0,       sy * 0.86, sz * 0.40)),
        # Left legs (-X)
        ("Leg_FL_Up", "Body",     (-sx * 0.38, -sy * 0.34, sz * 0.38), (-sx * 0.72, -sy * 0.54, sz * 0.38)),
        ("Leg_FL_Lo", "Leg_FL_Up",(-sx * 0.72, -sy * 0.54, sz * 0.38), (-sx * 0.90, -sy * 0.82, sz * 0.04)),
        ("Leg_ML_Up", "Body",     (-sx * 0.42,  sy * 0.04, sz * 0.36), (-sx * 0.78,  sy * 0.08, sz * 0.34)),
        ("Leg_ML_Lo", "Leg_ML_Up",(-sx * 0.78,  sy * 0.08, sz * 0.34), (-sx * 0.92,  sy * 0.22, sz * 0.04)),
        ("Leg_BL_Up", "Body",     (-sx * 0.38,  sy * 0.38, sz * 0.36), (-sx * 0.74,  sy * 0.58, sz * 0.34)),
        ("Leg_BL_Lo", "Leg_BL_Up",(-sx * 0.74,  sy * 0.58, sz * 0.34), (-sx * 0.88,  sy * 0.84, sz * 0.04)),
        # Right legs (+X)
        ("Leg_FR_Up", "Body",     ( sx * 0.38, -sy * 0.34, sz * 0.38), ( sx * 0.72, -sy * 0.54, sz * 0.38)),
        ("Leg_FR_Lo", "Leg_FR_Up",( sx * 0.72, -sy * 0.54, sz * 0.38), ( sx * 0.90, -sy * 0.82, sz * 0.04)),
        ("Leg_MR_Up", "Body",     ( sx * 0.42,  sy * 0.04, sz * 0.36), ( sx * 0.78,  sy * 0.08, sz * 0.34)),
        ("Leg_MR_Lo", "Leg_MR_Up",( sx * 0.78,  sy * 0.08, sz * 0.34), ( sx * 0.92,  sy * 0.22, sz * 0.04)),
        ("Leg_BR_Up", "Body",     ( sx * 0.38,  sy * 0.38, sz * 0.36), ( sx * 0.74,  sy * 0.58, sz * 0.34)),
        ("Leg_BR_Lo", "Leg_BR_Up",( sx * 0.74,  sy * 0.58, sz * 0.34), ( sx * 0.88,  sy * 0.84, sz * 0.04)),
    ]

    eb_map = {}
    bone_segs = {}
    for name, parent_name, h, t in bone_defs:
        eb = arm_data.edit_bones.new(name)
        eb.head = mathutils.Vector(h)
        eb.tail = mathutils.Vector(t)
        if parent_name:
            eb.parent = eb_map[parent_name]
            eb.use_connect = name.endswith("_Lo")
        eb_map[name] = eb
        bone_segs[name] = (mathutils.Vector(h), mathutils.Vector(t))

    bpy.ops.object.mode_set(mode="OBJECT")

    # Parent mesh to Armature with Armature modifier
    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm_obj

    # Create vertex groups
    vg_map = {}
    for name, _, _, _ in bone_defs:
        vg_map[name] = mesh_obj.vertex_groups.new(name=name)

    leg_names = [
        "Leg_FL_Up", "Leg_FL_Lo", "Leg_ML_Up", "Leg_ML_Lo", "Leg_BL_Up", "Leg_BL_Lo",
        "Leg_FR_Up", "Leg_FR_Lo", "Leg_MR_Up", "Leg_MR_Lo", "Leg_BR_Up", "Leg_BR_Lo",
    ]
    core_names = ["Body", "Head", "Abdomen"]

    # Clean anatomical vertex weighting:
    # - Central carapace/crystal/horn stays rigid & crisp across Head/Body/Abdomen (zero stretched crystals!)
    # - Outer lower legs cleanly bind to the nearest leg Up/Lo segments!
    for v in mesh_obj.data.vertices:
        p = v.co
        ax = abs(p.x)
        # Determine if vertex is in the outer leg zone vs main beetle body/carapace
        is_leg_zone = (ax > sx * 0.52 and p.z < sz * 0.44) or (p.z < sz * 0.24 and ax > sx * 0.34)
        # Front horn, crystal cluster, head, mandibles & flaring antennae stay strictly on Head (never pulled by front legs!)
        if p.y < -sy * 0.44 and p.z > sz * 0.20 and ax < sx * 0.58:
            is_leg_zone = False
        if p.y < -sy * 0.54 and ax < sx * 0.56 and p.z > sz * 0.16:
            is_leg_zone = False

        if is_leg_zone:
            # Find nearest leg pair (Left if x<0, Right if x>=0)
            side = "L" if p.x < 0.0 else "R"
            cands = [n for n in leg_names if n[5] == side]
            scored = []
            for bn in cands:
                a, b = bone_segs[bn]
                d = dist_point_to_segment(p, a, b)
                scored.append((d, bn))
            scored.sort(key=lambda it: it[0])
            d0, b0 = scored[0]
            d1, b1 = scored[1]
            # Blend smoothly between upper and lower leg bone at the knee
            w0 = 1.0 / (d0 + 0.02) ** 2.5
            w1 = 1.0 / (d1 + 0.02) ** 2.5
            # Slight body root blend very close to the carapace hip socket
            hip_blend = max(0.0, min(0.35, (sx * 0.58 - ax) / (sx * 0.22))) if p.z > sz * 0.26 else 0.0
            tot = w0 + w1
            w0 = (w0 / tot) * (1.0 - hip_blend)
            w1 = (w1 / tot) * (1.0 - hip_blend)
            vg_map[b0].add([v.index], w0, "REPLACE")
            if w1 > 0.02:
                vg_map[b1].add([v.index], w1, "REPLACE")
            if hip_blend > 0.02:
                vg_map["Body"].add([v.index], hip_blend, "REPLACE")
        else:
            # Smooth longitudinal split: Head (front + crystal horn), Body (pronotum/thorax), Abdomen (elytra)
            y_norm = p.y / max(1e-4, sy)  # -1 = front tip, +1 = rear tip
            if y_norm <= -0.36:
                vg_map["Head"].add([v.index], 1.0, "REPLACE")
            elif y_norm < -0.14:
                t = (y_norm - (-0.36)) / 0.22
                vg_map["Head"].add([v.index], 1.0 - t, "REPLACE")
                vg_map["Body"].add([v.index], t, "REPLACE")
            elif y_norm <= 0.14:
                vg_map["Body"].add([v.index], 1.0, "REPLACE")
            elif y_norm < 0.34:
                t = (y_norm - 0.14) / 0.20
                vg_map["Body"].add([v.index], 1.0 - t, "REPLACE")
                vg_map["Abdomen"].add([v.index], t, "REPLACE")
            else:
                vg_map["Abdomen"].add([v.index], 1.0, "REPLACE")

    return arm_obj


def set_pose_rot(arm_obj, bone_name, rx_deg, ry_deg, rz_deg, frame):
    pb = arm_obj.pose.bones[bone_name]
    pb.rotation_mode = "XYZ"
    pb.rotation_euler = (math.radians(rx_deg), math.radians(ry_deg), math.radians(rz_deg))
    pb.keyframe_insert(data_path="rotation_euler", frame=frame)


def set_pose_loc(arm_obj, bone_name, dx, dy, dz, frame):
    pb = arm_obj.pose.bones[bone_name]
    pb.location = (dx, dy, dz)
    pb.keyframe_insert(data_path="location", frame=frame)


def reset_pose(arm_obj):
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.location = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)


def author_animations(arm_obj):
    """Authors 5 clean AAA hexapod animations (idle, walk, attack, hit, death)
    matching KharDunCrabClipRules timing & clip names."""
    bpy.context.scene.render.fps = 24
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="POSE")

    if not arm_obj.animation_data:
        arm_obj.animation_data_create()

    def start_action(name):
        act = bpy.data.actions.new(name=name)
        arm_obj.animation_data.action = act
        reset_pose(arm_obj)
        return act

    def finish_action(act, start_f, end_f):
        act.frame_range = (start_f, end_f)
        for fc in act.fcurves:
            for kp in fc.keyframe_points:
                kp.interpolation = "BEZIER"
        track = arm_obj.animation_data.nla_tracks.new()
        track.name = act.name
        strip = track.strips.new(act.name, int(start_f), act)
        strip.frame_end = end_f
        arm_obj.animation_data.action = None

    all_legs = [
        ("FL", -1.0, 0.0), ("MR", 1.0, 0.0), ("BL", -1.0, 0.0),   # Tripod A
        ("FR",  1.0, 0.5), ("ML",-1.0, 0.5), ("BR",  1.0, 0.5),   # Tripod B
    ]

    # 1) IDLE (0..60f, seamless 2.5s crystal-breathing guard stance)
    act = start_action("idle")
    for f in range(0, 61, 6):
        ph = (f / 60.0) * 2.0 * math.pi
        s = math.sin(ph)
        c = math.cos(ph)
        set_pose_loc(arm_obj, "Body", 0.0, 0.0, 0.025 * s, f)
        set_pose_rot(arm_obj, "Body", 1.8 * s, 1.4 * c, 0.0, f)
        set_pose_rot(arm_obj, "Head", 4.5 * s + 2.0, 0.0, 2.2 * c, f)
        set_pose_rot(arm_obj, "Abdomen", -2.2 * s, 0.0, 0.0, f)
        for tag, sgn, _ in all_legs:
            set_pose_rot(arm_obj, f"Leg_{tag}_Up", 0.0, 0.0, -sgn * 3.0 * s, f)
            set_pose_rot(arm_obj, f"Leg_{tag}_Lo", 0.0, 0.0, sgn * 3.5 * s, f)
    finish_action(act, 0, 60)

    # 2) WALK (0..24f, seamless 1.0s alternating tripod insectoid march)
    act = start_action("walk")
    for f in range(0, 25, 3):
        ph = (f / 24.0) * 2.0 * math.pi
        bob = abs(math.sin(ph)) * 0.045
        sway = math.sin(ph) * 4.0
        set_pose_loc(arm_obj, "Body", 0.0, 0.0, bob, f)
        set_pose_rot(arm_obj, "Body", 2.0 * math.cos(ph), sway, math.sin(ph) * 2.5, f)
        set_pose_rot(arm_obj, "Head", -3.0 * math.cos(ph), 0.0, -sway * 0.6, f)
        set_pose_rot(arm_obj, "Abdomen", -2.5 * math.sin(ph), 0.0, sway * 0.4, f)
        for tag, sgn, phase_off in all_legs:
            lp = ph + phase_off * 2.0 * math.pi
            swing = math.sin(lp)        # forward/back sweep
            lift = max(0.0, math.cos(lp))  # leg lift during swing phase
            set_pose_rot(arm_obj, f"Leg_{tag}_Up", 16.0 * swing, -sgn * 14.0 * lift, sgn * 10.0 * swing, f)
            set_pose_rot(arm_obj, f"Leg_{tag}_Lo", -10.0 * swing, sgn * 18.0 * lift, 0.0, f)
    finish_action(act, 0, 24)

    # 3) ATTACK (0..24f, windup 0..7f, ferocious horned upward gore/ram impact at 11f (~0.45s), recover 14..24f)
    act = start_action("attack")
    atk_frames = [
        # (f, body_z, body_y, body_rx, head_rx, ab_rx, leg_brace)
        ( 0,  0.00,  0.00,   0.0,   0.0,  0.0,  0.0),
        ( 5, -0.06,  0.14,  12.0,  18.0, -8.0,  1.0),  # crouch & pull back, lower horn
        ( 8, -0.02,  0.08,   8.0,  22.0, -6.0,  0.8),  # poised coil
        (11,  0.10, -0.26, -18.0, -28.0, 10.0, -0.7),  # EXPLOSIVE HORN GORE IMPACT (0.45s!)
        (14,  0.07, -0.18, -14.0, -20.0,  7.0, -0.4),  # follow-through
        (19,  0.01, -0.04,  -3.0,  -4.0,  2.0,  0.0),
        (24,  0.00,  0.00,   0.0,   0.0,  0.0,  0.0),
    ]
    for f, bz, by, brx, hrx, arx, brace in atk_frames:
        set_pose_loc(arm_obj, "Body", 0.0, by, bz, f)
        set_pose_rot(arm_obj, "Body", brx, 0.0, 0.0, f)
        set_pose_rot(arm_obj, "Head", hrx, 0.0, 0.0, f)
        set_pose_rot(arm_obj, "Abdomen", arx, 0.0, 0.0, f)
        for tag, sgn, _ in all_legs:
            front_boost = 1.6 if tag.startswith("F") else 0.7
            set_pose_rot(arm_obj, f"Leg_{tag}_Up", -12.0 * brace * front_boost, -sgn * 14.0 * max(0.0, -brace) * front_boost, 0.0, f)
            set_pose_rot(arm_obj, f"Leg_{tag}_Lo", 10.0 * brace * front_boost, sgn * 10.0 * brace, 0.0, f)
    finish_action(act, 0, 24)

    # 4) HIT (0..12f, sharp recoil shudder)
    act = start_action("hit")
    hit_frames = [
        ( 0,  0.00,  0.00,  0.0,  0.0,  0.0),
        ( 3,  0.05,  0.14, -14.0, -16.0, 8.0),
        ( 6, -0.02,  0.06,  -6.0, -8.0, -6.0),
        (12,  0.00,  0.00,  0.0,  0.0,  0.0),
    ]
    for f, bz, by, brx, hrx, bry in hit_frames:
        set_pose_loc(arm_obj, "Body", 0.0, by, bz, f)
        set_pose_rot(arm_obj, "Body", brx, bry, 0.0, f)
        set_pose_rot(arm_obj, "Head", hrx, -bry * 0.8, 0.0, f)
        set_pose_rot(arm_obj, "Abdomen", 5.0 if f == 3 else 0.0, 0.0, 0.0, f)
        for tag, sgn, _ in all_legs:
            curl = 14.0 if f == 3 else (6.0 if f == 6 else 0.0)
            set_pose_rot(arm_obj, f"Leg_{tag}_Up", 0.0, -sgn * curl, 0.0, f)
            set_pose_rot(arm_obj, f"Leg_{tag}_Lo", 0.0, sgn * curl * 0.8, 0.0, f)
    finish_action(act, 0, 12)

    # 5) DEATH (0..36f, dramatic jolt -> beetle rolls onto its crystal back with legs curled inward)
    act = start_action("death")
    death_frames = [
        ( 0,  0.00,   0.0,   0.0,   0.0,  0.0),
        ( 6,  0.18, -14.0,  35.0, -18.0, 15.0),
        (14,  0.26, -10.0, 115.0, -10.0, 34.0),
        (22,  0.08,  -4.0, 168.0,  10.0, 48.0),
        (28,  0.04,  -2.0, 162.0,  12.0, 44.0),
        (36,  0.02,  -2.0, 166.0,  12.0, 52.0),
    ]
    for f, bz, brx, roll, hrx, leg_curl in death_frames:
        set_pose_loc(arm_obj, "Body", 0.0, 0.0, bz, f)
        set_pose_rot(arm_obj, "Body", brx, roll, 0.0, f)
        set_pose_rot(arm_obj, "Head", hrx, 0.0, 0.0, f)
        set_pose_rot(arm_obj, "Abdomen", -8.0 if f >= 14 else 0.0, 0.0, 0.0, f)
        for tag, sgn, _ in all_legs:
            set_pose_rot(arm_obj, f"Leg_{tag}_Up", 10.0 if f >= 14 else 0.0, -sgn * leg_curl * 0.7, 0.0, f)
            set_pose_rot(arm_obj, f"Leg_{tag}_Lo", 0.0, sgn * leg_curl, 0.0, f)
    finish_action(act, 0, 36)

    reset_pose(arm_obj)
    bpy.ops.object.mode_set(mode="OBJECT")


def render_qa_and_portrait(arm_obj, mesh_obj):
    """Renders Bestiary 512x512 portrait AND 4-panel animation QA contact sheet."""
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 16
    scene.cycles.use_denoising = False
    scene.world = bpy.data.worlds.new("QAWorld")
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes.get("Background")
    bg.inputs[0].default_value = (0.03, 0.035, 0.065, 1.0)
    bg.inputs[1].default_value = 0.75

    def add_light(name, loc, energy, col=(1, 1, 1)):
        ld = bpy.data.lights.new(name, "AREA")
        ld.energy = energy; ld.size = 3.5; ld.color = col
        lo = bpy.data.objects.new(name, ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        d = mathutils.Vector((0, 0, 0.75)) - lo.location
        lo.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()

    add_light("Key", (3.5, -3.5, 4.2), 360, (1.0, 0.96, 0.92))
    add_light("Fill", (-3.5, -2.0, 2.8), 140, (0.55, 0.78, 1.0))
    add_light("Rim", (0.0, 4.0, 3.4), 280, (0.88, 0.45, 1.0))

    cd = bpy.data.cameras.new("QACam")
    cd.lens = 45
    co = bpy.data.objects.new("QACam", cd)
    scene.collection.objects.link(co)
    scene.camera = co

    # Bind our 2K extracted PBR + emissive for accurate Unity preview
    mat = mesh_obj.data.materials[0]
    nt = mat.node_tree
    bsdf = [n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"][0]
    em_node = nt.nodes.new("ShaderNodeTexImage")
    em_node.image = bpy.data.images.load(OUT_EMISSIVE)
    nt.links.new(em_node.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 2.2

    # 1) Bestiary Portrait (512x512 heroic 3/4)
    scene.render.resolution_x = 512
    scene.render.resolution_y = 512
    co.location = (2.6, -2.8, 1.85)
    d = mathutils.Vector((0.0, -0.15, 0.72)) - co.location
    co.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = OUT_PORTRAIT
    bpy.ops.render.render(write_still=True)
    print(f"[PORTRAIT] Saved Bestiary portrait: {OUT_PORTRAIT}")

    # 2) 4-Panel Rig QA Sheet (Idle, Walk, Attack Gore Impact, Death Flip)
    scene.render.resolution_x = 400
    scene.render.resolution_y = 400
    panels = []
    specs = [
        ("idle",   15, (2.9, -3.1, 1.85)),
        ("walk",    6, (3.2, -2.6, 1.75)),
        ("attack", 11, (3.0, -2.9, 1.80)),
        ("death",  28, (3.2, -2.8, 2.00)),
    ]
    for act_name, frame, cam_loc in specs:
        act = bpy.data.actions.get(act_name)
        arm_obj.animation_data.action = act
        for tr in arm_obj.animation_data.nla_tracks:
            tr.mute = True
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        co.location = cam_loc
        d = mathutils.Vector((0.0, -0.05, 0.70)) - co.location
        co.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
        tmp_p = os.path.join(SCRATCH_DIR, f"qa_{act_name}.png")
        scene.render.filepath = tmp_p
        bpy.ops.render.render(write_still=True)
        panels.append((act_name.upper(), Image.open(tmp_p).convert("RGB")))

    sheet = Image.new("RGB", (800, 800), (12, 14, 24))
    coords = [(0, 0), (400, 0), (0, 400), (400, 400)]
    for (_, im), xy in zip(panels, coords):
        sheet.paste(im, xy)
    sheet.save(OUT_QA_SHEET, "PNG")
    print(f"[QA] Saved 4-panel QA sheet: {OUT_QA_SHEET}")

    # Unmute NLA & clear active action for clean FBX export
    arm_obj.animation_data.action = None
    for tr in arm_obj.animation_data.nla_tracks:
        tr.mute = False


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=GLB_PATH)

    mesh_obj = [o for o in bpy.data.objects if o.type == "MESH"][0]
    mesh_obj.name = "monster_besouro_cristal"

    # Extract 2K Unity PBR maps BEFORE decimation
    extract_and_pack_textures()

    # Apply transforms, ground feet cleanly at Z=0, scale upright to canonical 1.55m height
    bpy.context.view_layer.objects.active = mesh_obj
    mesh_obj.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    bb = [mathutils.Vector(c) for c in mesh_obj.bound_box]
    min_z = min(v.z for v in bb)
    max_z = max(v.z for v in bb)
    cx = 0.5 * (min(v.x for v in bb) + max(v.x for v in bb))
    cy = 0.5 * (min(v.y for v in bb) + max(v.y for v in bb))
    cur_h = max(0.01, max_z - min_z)
    scale_factor = 1.55 / cur_h

    for v in mesh_obj.data.vertices:
        v.co.x = (v.co.x - cx) * scale_factor
        v.co.y = (v.co.y - cy) * scale_factor
        v.co.z = (v.co.z - min_z) * scale_factor
    mesh_obj.data.update()

    # Decimate 500k -> ~24k tris cleanly preserving UV & silhouette (remove loose/duplicate verts for fast Unity skinning)
    orig_polys = len(mesh_obj.data.polygons)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.00015)
    bpy.ops.mesh.delete_loose(use_verts=True, use_edges=True, use_faces=False)
    bpy.ops.object.mode_set(mode="OBJECT")

    dec = mesh_obj.modifiers.new("DecimateAAA", "DECIMATE")
    dec.decimate_type = "COLLAPSE"
    dec.ratio = 0.048
    dec.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=dec.name)

    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.delete_loose(use_verts=True, use_edges=True, use_faces=False)
    bpy.ops.object.mode_set(mode="OBJECT")

    new_polys = len(mesh_obj.data.polygons)
    print(f"[MESH] Decimated {orig_polys} -> {new_polys} tris (verts={len(mesh_obj.data.vertices)})")

    # Smooth shading for organic chitin + crystal
    mesh_obj.data.polygons.foreach_set("use_smooth", [True] * len(mesh_obj.data.polygons))
    mesh_obj.data.update()

    # Rename material cleanly
    if mesh_obj.data.materials:
        mesh_obj.data.materials[0].name = "Mat_monster_besouro_cristal"

    # Rig + 5 AAA hexapod animations
    arm_obj = build_rig_and_weights(mesh_obj)
    author_animations(arm_obj)

    # Export FBX (ONLY Armature + Mesh, no cameras/lights)
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=False,
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.2,
        path_mode="AUTO",
    )
    print(f"[FBX] Exported {OUT_FBX} ({os.path.getsize(OUT_FBX)//1024} KB)")

    # Render Bestiary portrait + 4-panel animation QA sheet
    render_qa_and_portrait(arm_obj, mesh_obj)
    print("BUILD_CRYSTAL_BEETLE_AAA_OK")


if __name__ == "__main__":
    main()
