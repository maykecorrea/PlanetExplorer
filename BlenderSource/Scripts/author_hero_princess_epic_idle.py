"""
PLANET DISCOVER — Author Brand-New Upright Epic Heroic Idle for Princesa de ANU (hero_princess_anu).

Uses the canonical `arcana_pipeline.idle_core` engine on `Hero_Female_Base.fbx`:
  - Frame 0: canonical T-Pose bind pose (`CONSTANT`, outside exported take)
  - Frames 1..204 (6.8s @ 30 FPS): bit-exact seamless periodic loop (`F1 == F204`)
  - Razor-straight epic heroic spine (`torsoFwdLean` ~ -1.5..+0.5 deg, zero hunch!)
  - Proud level chin (`headPitch` ~ -2.5 deg) with smooth royal horizon scan
  - Exact analytical 2-bone Foot IK (0.0 mm slide, flat sandals planted at +0.4 mm)
  - Iconic heroic heroine silhouette: left hand poised cleanly at the golden corset
    waist crest above the flared starry skirt; right hand commanding and ready outside
    the skirt flare (100% unarmed-clean AND sword/shield-safe in gameplay).
  - Exports `Idle_Authored_hero_princess_anu.fbx`, hand targets JSON, and optional
    multi-angle diagnostic renders.

Usage:
  blender -b --python BlenderSource/Scripts/author_hero_princess_epic_idle.py -- \
    [--out-fbx Game/Assets/Resources/Animations/Hero/Idle_Authored_hero_princess_anu.fbx] \
    [--hand-targets-out /tmp/hero_princess_targets.json] \
    [--render-dir /tmp/hero_princess_renders]
"""

from __future__ import annotations

import argparse
import json
import math
import os
import sys
from typing import Optional

import bpy
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from arcana_pipeline import ANIM_HERO_DIR, PROJECT_ROOT
from arcana_pipeline.idle_core import (
    ArmSpec,
    FingerSpec,
    IdleProfile,
    PoseSpec,
    RigContext,
    author_character_idle,
    upright_spine_eulers,
)

DEFAULT_MODEL_FBX = os.path.join(
    PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Characters", "Hero_Female_Base.fbx"
)
DEFAULT_OUT_FBX = os.path.join(ANIM_HERO_DIR, "Idle_Authored_hero_princess_anu.fbx")
DEFAULT_ALBEDO_PNG = os.path.join(
    PROJECT_ROOT,
    "Game",
    "Assets",
    "Resources",
    "Models",
    "Characters",
    "Textures",
    "RosterPBR",
    "Hero_Female_Base_albedo.png",
)


def eval_hero_princess_anu(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    Princesa de ANU (Hero_Female_Base V2 — Postura Reta e Herói Épico):
    - Coluna 100% ereta e altiva (peito aberto, ombros baixos/recuados, queixo alto);
    - Base heróica firme e simétrica sobre o pedestal (0,0 mm de deslize nos pés);
    - Mão esquerda pousada com porte régio na crista do cinto dourado (acima da saia rodada);
    - Braço direito firme e solto fora do volume da saia (épico desarmado e pronto para espada em combate);
    - Respiração profunda majestosa (3,4 s), troca de peso orgânica (6,8 s) e olhar soberano pelo horizonte.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    b2_lag = math.sin(ph * 2.0 - 0.45)
    l_lag = math.sin(ph * 2.0 - 0.25)
    sway = math.sin(ph + 0.15)
    look = math.sin(ph + 0.70) * 0.74 + math.sin(ph * 2.0 + 1.35) * 0.26
    hs = ctx.hs

    # Heroic grounded stance: sleek statuesque warrior-princess stance (left foot gracefully stepped forward)
    half_x = 0.155 * hs
    l_foot = Vector((+half_x, -0.042 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.036 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right arm: sleek, commanding low-ready heroic arm along the outside of the starry skirt flare.
    # Elbow tucked back-and-in (no chicken-wing flare!), fingers in confident semi-closed warrior poise
    # (unarmed looks powerful & natural; armed grips sword cleanly pointing forward-down outside skirt).
    r_pos = Vector((
        (-0.312 + sway * 0.004) * hs,
        (-0.088 - b2_lag * 0.007) * hs,
        (0.916 + b2_lag * 0.012) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.38, 0.88, -0.28)).normalized(),
        fingers_dir_w=Vector((0.06, -0.24, -0.97)).normalized(),
        palm_dir_w=Vector((0.96, -0.14, -0.24)).normalized(),
        clav_down_deg=3.6 - b2 * 0.65,
        clav_back_deg=5.2,
        fingers=FingerSpec(
            curl_index=44.0 + b2_lag * 3.5,
            curl_mid=50.0 + b2_lag * 4.0,
            curl_ring=56.0 + b2_lag * 3.5,
            curl_pinky=62.0 + b2_lag * 3.5,
            thumb_curl=34.0,
            spread=0.8,
        ),
    )

    # Left arm: sleek heroic warrior-princess poise slightly higher & forward of the right hand
    # (elbow ~134 deg, tucked cleanly back-out with zero pinch and zero wrist twist — looks epic unarmed
    # AND presents the Escudo do Destino cleanly on LeftForeArm in gameplay!).
    l_pos = Vector((
        (+0.302 + sway * 0.004) * hs,
        (-0.162 - l_lag * 0.008) * hs,
        (0.958 + l_lag * 0.013) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.48, 0.84, -0.26)).normalized(),
        fingers_dir_w=Vector((-0.14, -0.44, -0.89)).normalized(),
        palm_dir_w=Vector((-0.94, -0.16, -0.30)).normalized(),
        clav_down_deg=3.4 - b2 * 0.65,
        clav_back_deg=5.2,
        min_elbow_deg=115.0,
        max_elbow_deg=158.0,
        fingers=FingerSpec(
            curl_index=42.0 + l_lag * 3.5,
            curl_mid=48.0 + l_lag * 4.0,
            curl_ring=54.0 + l_lag * 3.5,
            curl_pinky=60.0 + l_lag * 3.5,
            thumb_curl=32.0,
            spread=0.8,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.006 * hs, b2 * 0.002 * hs, 0.0)),
        hips_yaw_deg=-1.2 + sway * 1.4,
        hips_roll_deg=sway * 0.70,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=9.0,
        right_toe_out_deg=11.0,
        knee_ratio=0.988,
        spine_eulers=upright_spine_eulers(
            breath=b2,
            sway=sway,
            spine_pitch_comp=2.15,
            breath_pitch_amp=0.85,
            roll_amp=0.50,
            yaw_amp=0.75,
        ),
        neck_euler=(-1.0 + b2 * 0.30, sway * 0.35, look * 3.0),
        head_euler=(-2.3 + b2 * 0.55, math.sin(ph + 0.30) * 1.0, look * 7.8),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0026 * hs,
    )


def build_profile() -> IdleProfile:
    return IdleProfile(
        class_id="hero_princess_anu",
        model_stem="Hero_Female_Base",
        summary_pt=(
            "Princesa de ANU (Herói Épico): postura perfeitamente reta e altiva, "
            "peito aberto, queixo erguido, base firme e braços em guarda heróica equilibrada fora da saia"
        ),
        stance_half_x=0.166,
        foot_y_offset_l=-0.024,
        foot_y_offset_r=0.024,
        toe_out_l=10.0,
        toe_out_r=10.0,
        eval_pose=eval_hero_princess_anu,
    )


def render_verification_views(model_fbx: str, anim_fbx: str, render_dir: str, frames=(1, 103)) -> None:
    os.makedirs(render_dir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=model_fbx)
    arm_m = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    mesh_obj = next(o for o in bpy.data.objects if o.type == "MESH")

    # Import authored animation and attach its Action to the model armature
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=anim_fbx)
    new_objs = [o for o in bpy.data.objects if o not in before]
    arm_a = next(o for o in new_objs if o.type == "ARMATURE")
    act = arm_a.animation_data.action
    arm_m.animation_data_clear()
    arm_m.animation_data_create()
    arm_m.animation_data.action = act
    for o in new_objs:
        bpy.data.objects.remove(o, do_unlink=True)

    # Apply albedo texture for crystal-clear inspection
    if os.path.isfile(DEFAULT_ALBEDO_PNG) and mesh_obj.data.materials:
        mat = mesh_obj.data.materials[0]
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if bsdf is not None:
            img = bpy.data.images.load(DEFAULT_ALBEDO_PNG)
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = img
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE"
    scene.render.resolution_x = 512
    scene.render.resolution_y = 640
    scene.render.film_transparent = False

    cam_data = bpy.data.cameras.new("Cam")
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam_data.lens = 50

    views = [
        ("front", (0.0, -3.1, 0.92)),
        ("three_quarter", (1.25, -2.85, 0.92)),
        ("side_left", (3.1, 0.0, 0.92)),
        ("side_right", (-3.1, 0.0, 0.92)),
        ("back", (0.0, 3.1, 0.92)),
    ]

    for f in frames:
        scene.frame_set(f)
        bpy.context.view_layer.update()
        for vname, pos in views:
            cam.location = pos
            direction = Vector((0.0, 0.0, 0.88)) - cam.location
            cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
            out_png = os.path.join(render_dir, f"princess_epic_f{f:03d}_{vname}.png")
            scene.render.filepath = out_png
            bpy.ops.render.render(write_still=True)


def main(argv: Optional[list[str]] = None) -> int:
    if argv is None:
        raw = sys.argv
        argv = raw[raw.index("--") + 1 :] if "--" in raw else []

    parser = argparse.ArgumentParser(description="Author upright epic heroic idle for hero_princess_anu")
    parser.add_argument("--model-fbx", default=DEFAULT_MODEL_FBX)
    parser.add_argument("--out-fbx", default=DEFAULT_OUT_FBX)
    parser.add_argument("--hand-targets-out", default=None)
    parser.add_argument("--render-dir", default=None)
    args = parser.parse_args(argv)

    profile = build_profile()
    result = author_character_idle(
        profile=profile,
        model_fbx=args.model_fbx,
        out_fbx=args.out_fbx,
        strict_invariants=True,
    )

    print("\n=== AUTHORED RESULT (hero_princess_anu) ===")
    print(json.dumps(result, indent=2, ensure_ascii=False))

    if args.hand_targets_out:
        os.makedirs(os.path.dirname(os.path.abspath(args.hand_targets_out)), exist_ok=True)
        with open(args.hand_targets_out, "w", encoding="utf-8") as fh:
            json.dump({"hero_princess_anu": result}, fh, indent=2, ensure_ascii=False)

    if args.render_dir:
        render_verification_views(args.model_fbx, args.out_fbx, args.render_dir)
        print(f"Rendered verification views to {args.render_dir}")

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
