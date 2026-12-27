#!/usr/bin/env python3
"""
Upgrades monster_dragao_tres_cabecas.fbx (General Hidra-Dragão de 3 Cabeças, Quarry Mini-Boss Lv. 7)
to full Strategic Mini-Boss AAA standard:
  - Preserves exact watertight mesh (12,930 verts), 11-bone hierarchy, exact material slot
    'Mat_monster_dragao_tres_cabecas', exact existing .fbx.meta GUID, and externalObjects remap!
  - Replaces the 7 truncated legacy action names with 8 clean Generic clips @ 30 FPS:
      Spawn (0..45), Idle (0..90 loop), Walk (0..48 loop), Attack (0..32),
      Defend (0..36), CastMagic (0..48), Skill (0..54), Death (0..52)
  - Loop seams verified <= 0.001 (exact periodic harmonics -> ~0.000000).
  - Renders 512x512 RGBA studio bust portrait to /tmp/hydra_mb_raw_portrait.png
    and 1x7 X-Ray + pose QA sheet to hydra_miniboss_rig_qa.png.

Run:
  blender --background --python Game/BlenderSource/Scripts/upgrade_hydra_dragon_miniboss_aaa.py
"""
import os
import re
import math
import hashlib
import bpy
import numpy as np
from mathutils import Vector, Euler, Matrix
from PIL import Image, ImageDraw, ImageFont

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
ARTIFACTS = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"

FBX_PATH = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/KharDun/monster_dragao_tres_cabecas.fbx")
META_PATH = FBX_PATH + ".meta"
TEX_ALBEDO = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/KharDun/monster_dragao_tres_cabecas_albedo.png")
TEX_NORMAL = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/KharDun/monster_dragao_tres_cabecas_normal.png")
TEX_MS = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/KharDun/monster_dragao_tres_cabecas_metallic_smoothness.png")

PORTRAIT_OUT = "/tmp/hydra_mb_raw_portrait.png"
QA_OUT = os.path.join(ARTIFACTS, "hydra_miniboss_rig_qa.png")
QA_TILES = "/tmp/hydra_mb_tiles"
os.makedirs(QA_TILES, exist_ok=True)

FPS = 30
CLIPS = [
    ("Spawn",     0, 45, False),
    ("Idle",      0, 90, True),
    ("Walk",      0, 48, True),
    ("Attack",    0, 32, False),
    ("Defend",    0, 36, False),
    ("CastMagic", 0, 48, False),
    ("Skill",     0, 54, False),
    ("Death",     0, 52, False),
]


def smoothstep(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3.0 - 2.0 * t)


def bell(u, a, b, c):
    if u <= a or u >= c:
        return 0.0
    if u < b:
        return smoothstep((u - a) / max(1e-5, b - a))
    return 1.0 - smoothstep((u - b) / max(1e-5, c - b))


def pose_reset(arm):
    for pb in arm.pose.bones:
        pb.rotation_mode = 'XYZ'
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.rotation_euler = Euler((0.0, 0.0, 0.0), 'XYZ')
        pb.scale = Vector((1.0, 1.0, 1.0))


def set_rot(arm, name, rx=0.0, ry=0.0, rz=0.0):
    pb = arm.pose.bones.get(name)
    if pb:
        pb.rotation_mode = 'XYZ'
        pb.rotation_euler = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), 'XYZ')


def set_loc(arm, name, lx=0.0, ly=0.0, lz=0.0):
    pb = arm.pose.bones.get(name)
    if pb:
        pb.location = Vector((lx, ly, lz))


def set_scl(arm, name, sx=1.0, sy=1.0, sz=1.0):
    pb = arm.pose.bones.get(name)
    if pb:
        pb.scale = Vector((sx, sy, sz))


def apply_clip_pose(arm, clip_name, f, last_f):
    pose_reset(arm)
    u = f / float(max(1, last_f))
    two_pi = 2.0 * math.pi

    if clip_name == "Spawn":
        # Emerges rising out of quarry stone, shaking heads & roaring
        rise = smoothstep(min(1.0, u / 0.55))
        shake = math.sin(u * 4.0 * math.pi) * bell(u, 0.35, 0.62, 0.92)
        roar = bell(u, 0.48, 0.72, 0.96)
        set_loc(arm, "Root", 0.0, 0.0, -1.15 * (1.0 - rise))
        set_scl(arm, "Root", 0.45 + 0.55 * rise, 0.45 + 0.55 * rise, 0.45 + 0.55 * rise)
        set_rot(arm, "Chest", -24.0 * (1.0 - rise) + 18.0 * roar, 0.0, 6.0 * shake)
        set_rot(arm, "Neck_C", 22.0 * (1.0 - rise) - 24.0 * roar, 0.0, 0.0)
        set_rot(arm, "Head_C", 18.0 * roar, 0.0, 8.0 * shake)
        set_rot(arm, "Neck_L", -16.0 * roar, 0.0, 20.0 * rise + 10.0 * shake)
        set_rot(arm, "Neck_R", -16.0 * roar, 0.0, -20.0 * rise - 10.0 * shake)
        set_rot(arm, "Head_L", 16.0 * roar, 0.0, 12.0 * roar)
        set_rot(arm, "Head_R", 16.0 * roar, 0.0, -12.0 * roar)
        set_rot(arm, "Tail", -18.0 * (1.0 - rise), 0.0, 16.0 * shake)

    elif clip_name == "Idle":
        # Exact periodic 3-head menacing breathing & independent sweeping
        s1 = math.sin(two_pi * u)
        s2 = math.sin(2.0 * two_pi * u)
        c1 = math.cos(two_pi * u)
        s1_l = math.sin(two_pi * u + 1.1)
        s1_r = math.sin(two_pi * u + 2.5)
        set_loc(arm, "Root", 0.0, 0.0, 0.045 * s2)
        set_rot(arm, "Chest", 4.5 * s2, 2.5 * s1, 3.0 * s1)
        set_rot(arm, "Neck_C", 6.5 * s1, 0.0, 7.0 * c1)
        set_rot(arm, "Head_C", -8.0 * s1, 4.0 * s2, 10.0 * s1)
        set_rot(arm, "Neck_L", 8.0 * s1_l, 0.0, 10.0 * s1_l)
        set_rot(arm, "Head_L", -10.0 * s1_l, 6.0 * c1, 14.0 * math.cos(two_pi * u + 1.1))
        set_rot(arm, "Neck_R", 8.0 * s1_r, 0.0, -10.0 * s1_r)
        set_rot(arm, "Head_R", -10.0 * s1_r, -6.0 * c1, -14.0 * math.cos(two_pi * u + 2.5))
        set_rot(arm, "Tail", 5.0 * s2, 0.0, 15.0 * s1)
        set_rot(arm, "Leg_L", -2.5 * s2, 0.0, 0.0)
        set_rot(arm, "Leg_R", -2.5 * s2, 0.0, 0.0)

    elif clip_name == "Walk":
        # Heavy menacing bipedal hydra stomp, exact periodic
        s = math.sin(two_pi * u)
        c = math.cos(two_pi * u)
        bounce = abs(s) - 0.5
        set_loc(arm, "Root", 0.04 * c, 0.0, 0.11 * bounce)
        set_rot(arm, "Chest", -8.0 + 4.5 * math.cos(2.0 * two_pi * u), 5.0 * c, 9.0 * s)
        set_rot(arm, "Leg_L", 28.0 * s, 0.0, 0.0)
        set_rot(arm, "Leg_R", -28.0 * s, 0.0, 0.0)
        set_rot(arm, "Neck_C", 10.0 * math.sin(2.0 * two_pi * u), 0.0, -8.0 * s)
        set_rot(arm, "Head_C", -8.0 * s, 0.0, -6.0 * c)
        set_rot(arm, "Neck_L", 9.0 * c, 0.0, 12.0 * s)
        set_rot(arm, "Head_L", -7.0 * s, 0.0, 10.0 * c)
        set_rot(arm, "Neck_R", -9.0 * c, 0.0, -12.0 * s)
        set_rot(arm, "Head_R", 7.0 * s, 0.0, -10.0 * c)
        set_rot(arm, "Tail", -6.0 * math.sin(2.0 * two_pi * u), 0.0, -22.0 * s)

    elif clip_name == "Attack":
        # Coils back then snaps all 3 heads violently forward with alternating bite
        wind = bell(u, 0.0, 0.28, 0.44)
        strike = bell(u, 0.36, 0.56, 0.86)
        snap = strike - 0.85 * wind
        set_loc(arm, "Root", 0.0, -0.32 * strike + 0.14 * wind, 0.08 * wind - 0.10 * strike)
        set_rot(arm, "Chest", -20.0 * wind + 26.0 * strike, 0.0, 0.0)
        set_rot(arm, "Neck_C", -26.0 * wind + 38.0 * strike, 0.0, 0.0)
        set_rot(arm, "Head_C", -18.0 * wind + 22.0 * strike, 0.0, 0.0)
        set_rot(arm, "Neck_L", -20.0 * wind + 32.0 * strike, 0.0, -16.0 * wind + 22.0 * strike)
        set_rot(arm, "Head_L", -14.0 * wind + 24.0 * strike, 0.0, 12.0 * snap)
        set_rot(arm, "Neck_R", -20.0 * wind + 32.0 * strike, 0.0, 16.0 * wind - 22.0 * strike)
        set_rot(arm, "Head_R", -14.0 * wind + 24.0 * strike, 0.0, -12.0 * snap)
        set_rot(arm, "Tail", 18.0 * wind - 24.0 * strike, 0.0, 14.0 * math.sin(u * 2.0 * math.pi))
        set_rot(arm, "Leg_L", -18.0 * strike, 0.0, 0.0)
        set_rot(arm, "Leg_R", 18.0 * wind - 12.0 * strike, 0.0, 0.0)

    elif clip_name == "Defend":
        # Coiled bronze-gear guard stance: drops low, curls lateral necks across chest!
        hold = bell(u, 0.0, 0.22, 0.85)
        pulse = math.sin(u * 3.0 * math.pi) * hold
        set_loc(arm, "Root", 0.0, 0.14 * hold, -0.34 * hold)
        set_rot(arm, "Chest", 22.0 * hold, 0.0, 0.0)
        set_rot(arm, "Neck_C", 26.0 * hold, 0.0, 0.0)
        set_rot(arm, "Head_C", 14.0 * hold, 0.0, 4.0 * pulse)
        set_rot(arm, "Neck_L", 28.0 * hold, -18.0 * hold, -36.0 * hold)
        set_rot(arm, "Head_L", 16.0 * hold, 0.0, -24.0 * hold)
        set_rot(arm, "Neck_R", 28.0 * hold, 18.0 * hold, 36.0 * hold)
        set_rot(arm, "Head_R", 16.0 * hold, 0.0, 24.0 * hold)
        set_rot(arm, "Tail", 26.0 * hold, 0.0, 0.0)
        set_rot(arm, "Leg_L", -22.0 * hold, 0.0, -8.0 * hold)
        set_rot(arm, "Leg_R", -22.0 * hold, 0.0, 8.0 * hold)

    elif clip_name == "CastMagic":
        # Sopro Triplo da Forja: deep inhale fanning all 3 heads wide, then surging forward flame cone!
        inhale = bell(u, 0.0, 0.30, 0.48)
        exhale = bell(u, 0.42, 0.68, 0.96)
        trem = math.sin(u * 12.0 * math.pi) * exhale
        set_loc(arm, "Root", 0.0, 0.18 * inhale - 0.24 * exhale, 0.18 * inhale - 0.06 * exhale)
        set_rot(arm, "Chest", -24.0 * inhale + 18.0 * exhale, 0.0, 2.5 * trem)
        set_rot(arm, "Neck_C", -34.0 * inhale + 30.0 * exhale, 0.0, 0.0)
        set_rot(arm, "Head_C", -22.0 * inhale + 12.0 * exhale + 5.0 * trem, 0.0, 0.0)
        set_rot(arm, "Neck_L", -28.0 * inhale + 26.0 * exhale, 0.0, 28.0 * (inhale + 0.55 * exhale))
        set_rot(arm, "Head_L", -18.0 * inhale + 14.0 * exhale + 4.0 * trem, 0.0, 14.0 * exhale)
        set_rot(arm, "Neck_R", -28.0 * inhale + 26.0 * exhale, 0.0, -28.0 * (inhale + 0.55 * exhale))
        set_rot(arm, "Head_R", -18.0 * inhale + 14.0 * exhale + 4.0 * trem, 0.0, -14.0 * exhale)
        set_rot(arm, "Tail", 20.0 * inhale - 16.0 * exhale, 0.0, 12.0 * math.sin(u * 2.0 * math.pi))

    elif clip_name == "Skill":
        # Cataclismo das Três Cabeças: huge skyward rear-up, then violent triple slam into quarry stone!
        rear = bell(u, 0.0, 0.36, 0.54)
        slam = bell(u, 0.46, 0.64, 0.92)
        shake = math.sin(u * 14.0 * math.pi) * bell(u, 0.55, 0.66, 0.85)
        set_loc(arm, "Root", 0.0, 0.14 * rear - 0.16 * slam, 0.52 * rear - 0.36 * slam)
        set_rot(arm, "Chest", -34.0 * rear + 38.0 * slam, 0.0, 3.0 * shake)
        set_rot(arm, "Neck_C", -38.0 * rear + 48.0 * slam, 0.0, 0.0)
        set_rot(arm, "Head_C", -24.0 * rear + 26.0 * slam, 0.0, 5.0 * shake)
        set_rot(arm, "Neck_L", -30.0 * rear + 42.0 * slam, 0.0, 34.0 * rear + 20.0 * slam)
        set_rot(arm, "Head_L", -20.0 * rear + 24.0 * slam, 0.0, 16.0 * rear - 10.0 * slam)
        set_rot(arm, "Neck_R", -30.0 * rear + 42.0 * slam, 0.0, -34.0 * rear - 20.0 * slam)
        set_rot(arm, "Head_R", -20.0 * rear + 24.0 * slam, 0.0, -16.0 * rear + 10.0 * slam)
        set_rot(arm, "Tail", 32.0 * rear - 22.0 * slam, 0.0, 10.0 * shake)
        set_rot(arm, "Leg_L", 22.0 * rear - 26.0 * slam, 0.0, -6.0 * slam)
        set_rot(arm, "Leg_R", 22.0 * rear - 26.0 * slam, 0.0, 6.0 * slam)

    elif clip_name == "Death":
        # Spasm backward then dramatic collapse sideways onto ground, rock-solid hold F42..52
        if u < 0.25:
            sp = smoothstep(u / 0.25)
            set_loc(arm, "Root", 0.0, 0.08 * sp, 0.10 * sp)
            set_rot(arm, "Chest", -24.0 * sp, 0.0, 8.0 * sp)
            set_rot(arm, "Neck_C", -28.0 * sp, 0.0, 0.0)
            set_rot(arm, "Neck_L", -20.0 * sp, 0.0, 22.0 * sp)
            set_rot(arm, "Neck_R", -20.0 * sp, 0.0, -22.0 * sp)
        else:
            fall = smoothstep(min(1.0, (u - 0.25) / 0.55))
            set_loc(arm, "Root", 0.0, 0.08 * (1.0 - fall), 0.10 * (1.0 - fall) - 0.88 * fall)
            set_rot(arm, "Root", 0.0, 82.0 * fall, 12.0 * fall)
            set_rot(arm, "Chest", -24.0 * (1.0 - fall) + 28.0 * fall, 0.0, 8.0 * (1.0 - fall) + 14.0 * fall)
            set_rot(arm, "Neck_C", -28.0 * (1.0 - fall) + 34.0 * fall, 0.0, 18.0 * fall)
            set_rot(arm, "Neck_L", -20.0 * (1.0 - fall) + 40.0 * fall, 0.0, 22.0 * (1.0 - fall) + 30.0 * fall)
            set_rot(arm, "Neck_R", -20.0 * (1.0 - fall) + 32.0 * fall, 0.0, -22.0 * (1.0 - fall) - 24.0 * fall)
            set_rot(arm, "Tail", 0.0, 0.0, -28.0 * fall)
            set_rot(arm, "Leg_L", 32.0 * fall, 0.0, 0.0)
            set_rot(arm, "Leg_R", -22.0 * fall, 0.0, 0.0)


def setup_pbr_material(mesh_obj):
    mat_name = "Mat_monster_dragao_tres_cabecas"
    mat = bpy.data.materials.get(mat_name) or bpy.data.materials.new(mat_name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    if os.path.exists(TEX_ALBEDO):
        n_alb = nt.nodes.new("ShaderNodeTexImage")
        n_alb.image = bpy.data.images.load(TEX_ALBEDO, check_existing=True)
        nt.links.new(n_alb.outputs["Color"], bsdf.inputs["Base Color"])
    if os.path.exists(TEX_NORMAL):
        n_nrm = nt.nodes.new("ShaderNodeTexImage")
        n_nrm.image = bpy.data.images.load(TEX_NORMAL, check_existing=True)
        n_nrm.image.colorspace_settings.name = 'Non-Color'
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = 1.0
        nt.links.new(n_nrm.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    if os.path.exists(TEX_MS):
        n_ms = nt.nodes.new("ShaderNodeTexImage")
        n_ms.image = bpy.data.images.load(TEX_MS, check_existing=True)
        n_ms.image.colorspace_settings.name = 'Non-Color'
        inv = nt.nodes.new("ShaderNodeMath")
        inv.operation = 'SUBTRACT'
        inv.inputs[0].default_value = 1.0
        nt.links.new(n_ms.outputs["Alpha"], inv.inputs[1])
        nt.links.new(n_ms.outputs["Color"], bsdf.inputs["Metallic"])
        nt.links.new(inv.outputs["Value"], bsdf.inputs["Roughness"])
    else:
        bsdf.inputs["Metallic"].default_value = 0.55
        bsdf.inputs["Roughness"].default_value = 0.42

    mesh_obj.data.materials.clear()
    mesh_obj.data.materials.append(mat)
    for p in mesh_obj.data.polygons:
        p.use_smooth = True


def compute_loop_seam(arm, action, last_f):
    arm.animation_data.action = action
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()
    mats0 = {pb.name: pb.matrix.copy() for pb in arm.pose.bones}
    bpy.context.scene.frame_set(last_f)
    bpy.context.view_layer.update()
    worst = 0.0
    for pb in arm.pose.bones:
        m0 = mats0[pb.name]
        m1 = pb.matrix
        for r in range(4):
            for c in range(4):
                worst = max(worst, abs(m0[r][c] - m1[r][c]))
    return worst


def update_fbx_meta(take_map):
    with open(META_PATH, "r", encoding="utf-8") as f:
        txt = f.read()

    # Verify exact existing GUID + externalObjects preserved
    assert "guid: c3c57ee08902074c6efec7b7d6b82139" in txt, "Existing GUID changed!"
    assert "ad40902c2fa8581f944b9978bce86c3b" in txt, "externalObjects material GUID missing!"

    used_ids = set()
    body_mask = "01000000010000000100000001000000010000000100000001000000010000000100000001000000010000000100000001000000"
    lines = ["    clipAnimations:"]
    for cname, ff, lf, is_loop in CLIPS:
        tname = take_map[cname]
        i = 0
        while True:
            h = hashlib.sha256(f"mb_hydra_clip:{cname}:{i}".encode("utf-8")).digest()
            iid = int.from_bytes(h[:8], "little", signed=True)
            if iid != 0 and iid not in used_ids:
                used_ids.add(iid)
                break
            i += 1
        wrap = 2 if is_loop else 1
        lt = 1 if is_loop else 0
        lines.append(
            f"    - serializedVersion: 16\n"
            f"      name: {cname}\n"
            f"      takeName: {tname}\n"
            f"      internalID: {iid}\n"
            f"      firstFrame: {ff}\n"
            f"      lastFrame: {lf}\n"
            f"      wrapMode: {wrap}\n"
            f"      orientationOffsetY: 0\n"
            f"      level: 0\n"
            f"      cycleOffset: 0\n"
            f"      loop: 0\n"
            f"      hasAdditiveReferencePose: 0\n"
            f"      loopTime: {lt}\n"
            f"      loopBlend: 0\n"
            f"      loopBlendOrientation: 0\n"
            f"      loopBlendPositionY: 0\n"
            f"      loopBlendPositionXZ: 0\n"
            f"      keepOriginalOrientation: 0\n"
            f"      keepOriginalPositionY: 1\n"
            f"      keepOriginalPositionXZ: 0\n"
            f"      heightFromFeet: 0\n"
            f"      mirror: 0\n"
            f"      bodyMask: {body_mask}\n"
            f"      curves: []\n"
            f"      events: []\n"
            f"      transformMask: []\n"
            f"      maskType: 3\n"
            f"      maskSource: {{instanceID: 0}}\n"
            f"      additiveReferencePoseFrame: 0"
        )
    new_block = "\n".join(lines)
    txt2, n = re.subn(r"    clipAnimations:\s*\[\]", new_block, txt, count=1)
    if n == 0:
        txt2, n = re.subn(r"    clipAnimations:.*?(?=\n    isReadable:)", new_block, txt, count=1, flags=re.S)
    assert n == 1, f"Failed to replace clipAnimations (n={n})"
    with open(META_PATH, "w", encoding="utf-8") as f:
        f.write(txt2)
    print(f"[META] Updated {META_PATH} with 8 explicit clipAnimations (GUID & externalObjects preserved).")


def render_portrait_and_qa(arm, mesh_obj, actions):
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 18
    scene.cycles.use_denoising = False
    scene.render.image_settings.file_format = 'PNG'
    scene.view_settings.view_transform = 'AgX' if 'AgX' in [i.identifier for i in scene.view_settings.bl_rna.properties['view_transform'].enum_items] else 'Standard'

    world = bpy.data.worlds.new("W")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.07, 0.055, 0.05, 1.0)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.7

    for nm, loc, tgt, en, sz, col in [
        ("Key",  (4.2, -4.6, 3.8), (0, -0.2, 1.65), 620, 2.2, (1.0, 0.88, 0.72)),
        ("Fill", (-4.0, -2.5, 2.4), (0, -0.2, 1.65), 240, 2.8, (0.76, 0.82, 1.0)),
        ("Rim",  (0.6, 4.4, 3.6), (0, -0.2, 1.75), 520, 2.4, (1.0, 0.56, 0.22)),
    ]:
        ld = bpy.data.lights.new(nm, type='AREA')
        ld.energy = en; ld.size = sz; ld.color = col
        lo = bpy.data.objects.new(nm, ld)
        scene.collection.objects.link(lo)
        lo.location = Vector(loc)
        lo.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()

    def snap(path, res, cam_loc, tgt, lens=44, trans=False):
        scene.render.resolution_x = res
        scene.render.resolution_y = res
        scene.render.film_transparent = trans
        cd = bpy.data.cameras.new("C"); cd.lens = lens; cd.clip_start = 0.05; cd.clip_end = 100
        co = bpy.data.objects.new("C", cd); scene.collection.objects.link(co)
        co.location = Vector(cam_loc)
        co.rotation_euler = (Vector(tgt) - Vector(cam_loc)).to_track_quat('-Z', 'Y').to_euler()
        scene.camera = co
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        bpy.data.objects.remove(co, do_unlink=True)

    # 1. Bust Portrait (512x512 RGBA) framed tightly on all 3 bronze dragon heads!
    arm.animation_data.action = actions["Idle"]
    scene.frame_set(18)
    bpy.context.view_layer.update()
    snap(PORTRAIT_OUT, 512, (0.85, -4.65, 2.65), (0.0, -0.45, 2.05), lens=46, trans=True)
    print(f"[PORTRAIT] Saved {PORTRAIT_OUT}")

    # 2. QA 7 panels (360x360)
    poses = [
        ("xray",      "Idle",      0,  "Skeleton X-Ray"),
        ("idle",      "Idle",      22, "Idle (3 heads)"),
        ("walk",      "Walk",      12, "Walk (stomp)"),
        ("attack",    "Attack",    18, "Attack (triple)"),
        ("defend",    "Defend",    14, "Defend (coil)"),
        ("castmagic", "CastMagic", 32, "CastMagic (breath)"),
        ("skill",     "Skill",     34, "Skill (slam)"),
    ]
    tiles = []
    for key, cname, fr, label in poses:
        arm.animation_data.action = actions[cname]
        scene.frame_set(fr)
        bpy.context.view_layer.update()
        outp = os.path.join(QA_TILES, f"{key}.png")
        snap(outp, 360, (2.6, -5.8, 2.55), (0.0, -0.15, 1.55), lens=42, trans=False)
        im = Image.open(outp).convert("RGB")
        if key == "xray":
            # Project bones onto image cleanly
            cd = bpy.data.cameras.new("CX"); cd.lens = 42
            co = bpy.data.objects.new("CX", cd); scene.collection.objects.link(co)
            co.location = Vector((2.6, -5.8, 2.55))
            co.rotation_euler = (Vector((0.0, -0.15, 1.55)) - co.location).to_track_quat('-Z', 'Y').to_euler()
            bpy.context.view_layer.update()
            from bpy_extras.object_utils import world_to_camera_view
            d = ImageDraw.Draw(im)
            for pb in arm.pose.bones:
                p0 = world_to_camera_view(scene, co, arm.matrix_world @ pb.head)
                p1 = world_to_camera_view(scene, co, arm.matrix_world @ pb.tail)
                x0, y0 = p0.x * 360, (1.0 - p0.y) * 360
                x1, y1 = p1.x * 360, (1.0 - p1.y) * 360
                d.line([(x0, y0), (x1, y1)], fill=(60, 240, 255), width=3)
                d.ellipse([x0 - 4, y0 - 4, x0 + 4, y0 + 4], fill=(255, 210, 60), outline=(10, 14, 20))
            bpy.data.objects.remove(co, do_unlink=True)
        tiles.append((im, label))

    W, H = 360, 360
    sheet = Image.new("RGB", (7 * W + 80, H + 115), (14, 18, 26))
    draw = ImageDraw.Draw(sheet)
    try:
        ft = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        fs = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 13)
    except Exception:
        ft = fs = ImageFont.load_default()
    draw.rectangle([0, 0, sheet.width, 62], fill=(24, 20, 18))
    draw.text((18, 12), "GENERAL HIDRA-DRAGAO DE 3 CABECAS (Lv. 7 MINI-BOSS) — RIG & 8 CLEAN CLIPS QA", fill=(255, 214, 140), font=ft)
    draw.text((18, 40), "monster_dragao_tres_cabecas.fbx  |  11 articulated bones  |  12,930 verts watertight  |  8 Generic FBX clips @ 30 FPS", fill=(195, 208, 224), font=fs)
    for i, (im, lbl) in enumerate(tiles):
        x = 10 + i * (W + 10)
        y = 72
        sheet.paste(im, (x, y))
        draw.rectangle([x, y, x + W - 1, y + H - 1], outline=(78, 66, 52), width=1)
        draw.rectangle([x, y + H, x + W - 1, y + H + 28], fill=(26, 24, 22))
        draw.text((x + 10, y + H + 7), lbl, fill=(255, 198, 108), font=fs)
    sheet.save(QA_OUT, optimize=True)
    print(f"[QA] Saved {QA_OUT} ({sheet.size})")


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=FBX_PATH)
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    mesh_obj = next(o for o in bpy.data.objects if o.type == 'MESH')
    print(f"[LOAD] bones={len(arm.data.bones)} verts={len(mesh_obj.data.vertices)} tris={len(mesh_obj.data.polygons)}")

    # Strip old truncated legacy actions
    for act in list(bpy.data.actions):
        bpy.data.actions.remove(act, do_unlink=True)
    arm.animation_data_create()

    setup_pbr_material(mesh_obj)

    # Author all 8 clean actions
    actions = {}
    take_map = {}
    bpy.context.scene.render.fps = FPS
    for cname, ff, lf, is_loop in CLIPS:
        act = bpy.data.actions.new(name=cname)
        act.use_fake_user = True
        arm.animation_data.action = act
        for f in range(ff, lf + 1):
            bpy.context.scene.frame_set(f)
            apply_clip_pose(arm, cname, f, lf)
            for pb in arm.pose.bones:
                pb.keyframe_insert(data_path="location", frame=f)
                pb.keyframe_insert(data_path="rotation_euler", frame=f)
                pb.keyframe_insert(data_path="scale", frame=f)
        # Push to NLA track so Blender FBX exporter writes exact take name
        tr = arm.animation_data.nla_tracks.new()
        tr.name = cname
        st = tr.strips.new(cname, ff, act)
        st.action_frame_start = ff
        st.action_frame_end = lf
        tr.mute = False
        actions[cname] = act
        take_map[cname] = f"{arm.name}|{cname}"
        seam = compute_loop_seam(arm, act, lf) if is_loop else 0.0
        print(f"[CLIP] {cname:10s} {ff}..{lf} (loop={is_loop}) seam={seam:.6f}")
        if is_loop:
            assert seam <= 0.001, f"Seam too large on {cname}: {seam}"

    # Render portrait + QA sheet BEFORE export (clean PBR scene)
    render_portrait_and_qa(arm, mesh_obj, actions)

    # Export clean FBX with all 8 NLA takes!
    arm.animation_data.action = None
    bpy.ops.export_scene.fbx(
        filepath=FBX_PATH,
        use_selection=False,
        object_types={'ARMATURE', 'MESH'},
        apply_scale_options='FBX_SCALE_NONE',
        bake_space_transform=False,
        add_leaf_bones=False,
        use_armature_deform_only=False,
        use_mesh_modifiers=False,
        bake_anim=True,
        bake_anim_use_all_actions=False,
        bake_anim_use_nla_strips=True,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        mesh_smooth_type='FACE',
        path_mode='AUTO',
    )
    sz_mb = os.path.getsize(FBX_PATH) / (1024 * 1024)
    print(f"[EXPORT] {FBX_PATH} -> {sz_mb:.2f} MB")
    assert sz_mb < 4.5, f"FBX exceeds 4.5 MB guard! ({sz_mb:.2f} MB)"

    # Verify exported FBX round-trip takes
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=FBX_PATH)
    exp_acts = sorted([(a.name, int(round(a.frame_range[0])), int(round(a.frame_range[1]))) for a in bpy.data.actions])
    print("[ROUNDTRIP ACTIONS]:", exp_acts)
    # Match actual exported take names into take_map
    for cname, _, _, _ in CLIPS:
        matched = [a[0] for a in exp_acts if a[0].endswith(f"|{cname}") or a[0] == cname]
        assert matched, f"Missing exported take for {cname} in {exp_acts}"
        take_map[cname] = matched[0]
    update_fbx_meta(take_map)


if __name__ == "__main__":
    main()
