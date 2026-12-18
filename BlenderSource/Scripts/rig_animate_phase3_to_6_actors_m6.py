#!/usr/bin/env python3
"""
Rigga e anima todos os 18 atores 3D das Fases 3-6 (Ferrum-IX, No-Zero, Miragem de Vidro e Selva Vyr):
  - Preserva 100% das malhas esculpidas, UVs, materiais PBR e .fbx.meta GUIDs existentes;
  - Cria Armature hierarquico adaptado a morfologia (Biped, Colossus/Boss, Floating/Creature);
  - Aplica skinning deterministico suave por distancia a segmento (top-2 bones normalizados, 0 explosao);
  - Grava animacao Idle_Loop de 60 frames (1..61, 24 fps, loop suave com rotacao + respiracao/flutuacao);
  - Re-exporta FBX in-place com bake_anim=True e add_leaf_bones=False;
  - Renderiza folha de contato QA Cycles CPU (use_denoising = False) no frame 16 (pose deformada)
    para inspecao visual de todos os 18 atores.
"""
import math
import os
import sys
from pathlib import Path
from typing import Dict, List, Tuple

import bpy
from mathutils import Vector

REPO_ROOT = Path("/home/antigravity/maykecorrea/PlanetExplorer")
MODELS_ROOT = REPO_ROOT / "Game/Assets/Resources/Models"
QA_DIR = Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636/scratch/qa_renders/m6_actors"
)

BIPED_STEMS = {
    "monster_ferrum_rail_trooper",
    "npc_ferrum_dra_neda",
    "npc_ferrum_operario",
    "npc_nozero_loop_citizen_a",
    "npc_nozero_loop_citizen_b",
    "npc_nozero_solenne_violinist",
    "npc_miragem_monk_novice",
    "npc_miragem_novico_elien",
    "boss_vyr_corrupted_alchemist",
}

COLOSSUS_STEMS = {
    "boss_ferrum_siege_walker",
    "boss_nozero_sentinel_of_yesterday",
    "boss_miragem_oracle_sphinx",
    "boss_vyr_bio_sovereign",
}

FLOATING_STEMS = {
    "monster_ferrum_smog_drone",
    "monster_nozero_loop_wraith",
    "boss_miragem_psychic_parasite",
}


def list_actor_fbxs() -> List[Path]:
    out: List[Path] = []
    for ch in ("FerrumIX", "NoZero", "MiragemDeVidro", "SelvaVyr"):
        for sub in ("Bosses", "Monsters", "NPCs"):
            d = MODELS_ROOT / ch / sub
            if d.is_dir():
                out.extend(sorted(d.glob("*.fbx")))
    return sorted(set(out))


def point_to_segment_dist(p: Vector, a: Vector, b: Vector) -> float:
    ab = b - a
    len_sq = ab.length_squared
    if len_sq < 1e-10:
        return (p - a).length
    t = max(0.0, min(1.0, (p - a).dot(ab) / len_sq))
    proj = a + ab * t
    return (p - proj).length


def build_skeleton_spec(stem: str, bb_min: Vector, bb_max: Vector) -> Tuple[str, List[Tuple[str, str, Vector, Vector, bool]]]:
    """Retorna (archetype, lista de (bone_name, parent_name, head, tail, use_deform))."""
    cx = 0.5 * (bb_min.x + bb_max.x)
    cy = 0.5 * (bb_min.y + bb_max.y)
    w = max(0.25, bb_max.x - bb_min.x)
    d = max(0.25, bb_max.y - bb_min.y)
    h = max(0.30, bb_max.z - bb_min.z)
    z0 = bb_min.z

    def pt(dx_f: float, dy_f: float, dz_f: float) -> Vector:
        return Vector((cx + dx_f * w, cy + dy_f * d, z0 + dz_f * h))

    if stem in BIPED_STEMS:
        bones = [
            ("Root", "", pt(0.0, 0.0, 0.0), pt(0.0, 0.0, 0.14), False),
            ("Hips", "Root", pt(0.0, 0.0, 0.44), pt(0.0, 0.0, 0.56), True),
            ("Spine", "Hips", pt(0.0, 0.0, 0.56), pt(0.0, 0.0, 0.71), True),
            ("Chest", "Spine", pt(0.0, 0.0, 0.71), pt(0.0, 0.0, 0.84), True),
            ("Head", "Chest", pt(0.0, 0.0, 0.84), pt(0.0, 0.0, 1.00), True),
            ("Arm_L", "Chest", pt(-0.14, 0.0, 0.79), pt(-0.32, 0.0, 0.64), True),
            ("Forearm_L", "Arm_L", pt(-0.32, 0.0, 0.64), pt(-0.46, 0.0, 0.46), True),
            ("Arm_R", "Chest", pt(0.14, 0.0, 0.79), pt(0.32, 0.0, 0.64), True),
            ("Forearm_R", "Arm_R", pt(0.32, 0.0, 0.64), pt(0.46, 0.0, 0.46), True),
            ("Leg_L", "Hips", pt(-0.14, 0.0, 0.44), pt(-0.16, 0.0, 0.22), True),
            ("Shin_L", "Leg_L", pt(-0.16, 0.0, 0.22), pt(-0.16, 0.0, 0.02), True),
            ("Leg_R", "Hips", pt(0.14, 0.0, 0.44), pt(0.16, 0.0, 0.22), True),
            ("Shin_R", "Leg_R", pt(0.16, 0.0, 0.22), pt(0.16, 0.0, 0.02), True),
        ]
        return "biped", bones

    if stem in COLOSSUS_STEMS:
        bones = [
            ("Root", "", pt(0.0, 0.0, 0.0), pt(0.0, 0.0, 0.14), False),
            ("Pelvis", "Root", pt(0.0, 0.0, 0.38), pt(0.0, 0.0, 0.54), True),
            ("Spine", "Pelvis", pt(0.0, 0.0, 0.54), pt(0.0, 0.0, 0.72), True),
            ("UpperTorso", "Spine", pt(0.0, 0.0, 0.72), pt(0.0, 0.0, 0.86), True),
            ("Head", "UpperTorso", pt(0.0, -0.08, 0.84), pt(0.0, -0.14, 1.00), True),
            ("WingArm_L", "UpperTorso", pt(-0.18, 0.0, 0.74), pt(-0.36, 0.0, 0.66), True),
            ("WingArmTip_L", "WingArm_L", pt(-0.36, 0.0, 0.66), pt(-0.48, 0.0, 0.52), True),
            ("WingArm_R", "UpperTorso", pt(0.18, 0.0, 0.74), pt(0.36, 0.0, 0.66), True),
            ("WingArmTip_R", "WingArm_R", pt(0.36, 0.0, 0.66), pt(0.48, 0.0, 0.52), True),
            ("Leg_L", "Pelvis", pt(-0.20, 0.0, 0.38), pt(-0.24, 0.0, 0.02), True),
            ("Leg_R", "Pelvis", pt(0.20, 0.0, 0.38), pt(0.24, 0.0, 0.02), True),
        ]
        return "colossus", bones

    # Floating / Creature / Crab / Drone / Hatchling
    arch = "floating" if stem in FLOATING_STEMS else "creature"
    bones = [
        ("Root", "", pt(0.0, 0.0, 0.0), pt(0.0, 0.0, 0.14), False),
        ("Core", "Root", pt(0.0, 0.0, 0.36), pt(0.0, 0.0, 0.66), True),
        ("UpperCore", "Core", pt(0.0, 0.0, 0.66), pt(0.0, 0.0, 0.88), True),
        ("Head", "UpperCore", pt(0.0, -0.16, 0.72), pt(0.0, -0.34, 0.86), True),
        ("Appendage_FL", "Core", pt(-0.20, -0.14, 0.44), pt(-0.44, -0.24, 0.22), True),
        ("Appendage_FR", "Core", pt(0.20, -0.14, 0.44), pt(0.44, -0.24, 0.22), True),
        ("Appendage_BL", "Core", pt(-0.20, 0.16, 0.42), pt(-0.44, 0.28, 0.18), True),
        ("Appendage_BR", "Core", pt(0.20, 0.16, 0.42), pt(0.44, 0.28, 0.18), True),
        ("TailOrThruster", "Core", pt(0.0, 0.20, 0.48), pt(0.0, 0.44, 0.36), True),
    ]
    return arch, bones


def create_armature_and_skin(
    stem: str,
    mesh_objs: List[bpy.types.Object],
    bb_min: Vector,
    bb_max: Vector,
) -> Tuple[bpy.types.Object, str]:
    arch, bone_specs = build_skeleton_spec(stem, bb_min, bb_max)
    h = max(0.30, bb_max.z - bb_min.z)

    arm_data = bpy.data.armatures.new(f"{stem}_RigData")
    arm_obj = bpy.data.objects.new(f"{stem}_Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    arm_obj.select_set(True)

    bpy.ops.object.mode_set(mode='EDIT')
    ebones: Dict[str, bpy.types.EditBone] = {}
    deform_segments: List[Tuple[str, Vector, Vector]] = []
    for bname, pname, head, tail, use_def in bone_specs:
        eb = arm_data.edit_bones.new(bname)
        eb.head = head
        # Garantir comprimento minimo nao-degenerado
        if (tail - head).length < 0.02:
            tail = head + Vector((0.0, 0.0, 0.05))
        eb.tail = tail
        eb.use_deform = use_def
        if pname and pname in ebones:
            eb.parent = ebones[pname]
        ebones[bname] = eb
        if use_def:
            deform_segments.append((bname, head.copy(), tail.copy()))
    bpy.ops.object.mode_set(mode='OBJECT')

    # Skinning suave top-2 por distancia ao segmento de osso (zero vertices sem peso, zero rasgo)
    eps = 0.075 * h
    for obj in mesh_objs:
        obj.vertex_groups.clear()
        vgroups = {bname: obj.vertex_groups.new(name=bname) for bname, _, _ in deform_segments}
        verts = obj.data.vertices
        for v in verts:
            p = v.co
            best1_d = 1e9
            best1_n = deform_segments[0][0]
            best2_d = 1e9
            best2_n = deform_segments[0][0]
            for bname, a, b in deform_segments:
                d = point_to_segment_dist(p, a, b)
                if d < best1_d:
                    best2_d, best2_n = best1_d, best1_n
                    best1_d, best1_n = d, bname
                elif d < best2_d:
                    best2_d, best2_n = d, bname

            w1 = 1.0 / ((best1_d + eps) ** 3.4)
            w2 = 1.0 / ((best2_d + eps) ** 3.4)
            if best2_n == best1_n or w2 < 0.06 * w1:
                vgroups[best1_n].add([v.index], 1.0, 'REPLACE')
            else:
                inv = 1.0 / (w1 + w2)
                vgroups[best1_n].add([v.index], w1 * inv, 'REPLACE')
                vgroups[best2_n].add([v.index], w2 * inv, 'REPLACE')

        # Remover modificadores Armature antigos e vincular ao novo
        for m in list(obj.modifiers):
            if m.type == 'ARMATURE':
                obj.modifiers.remove(m)
        obj.parent = arm_obj
        obj.parent_type = 'OBJECT'
        mod = obj.modifiers.new(name="Armature", type='ARMATURE')
        mod.object = arm_obj
        mod.use_vertex_groups = True

    return arm_obj, arch


def author_idle_action(arm_obj: bpy.types.Object, stem: str, arch: str, height_m: float) -> bpy.types.Action:
    scene = bpy.context.scene
    scene.render.fps = 24
    scene.frame_start = 1
    scene.frame_end = 61

    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()

    action = bpy.data.actions.new(name=f"{stem}_Idle_Loop")
    action.use_fake_user = True
    arm_obj.animation_data.action = action

    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode='POSE')
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = 'XYZ'

    # 5 keyframes em loop perfeito (frame 1 == frame 61)
    frames = [1, 16, 31, 46, 61]
    phases = [0.0, math.pi * 0.5, math.pi, math.pi * 1.5, math.pi * 2.0]

    # Amplitude de movimento sutil mas nitidamente real (max_rot_delta ~ 0.16..0.24 rad, max_loc_delta >= 0.025m)
    hover_amp = max(0.028, (0.042 if arch == "floating" else 0.018) * height_m)

    for fr, ph in zip(frames, phases):
        scene.frame_set(fr)
        s1 = math.sin(ph)
        c1 = math.cos(ph)
        s2 = math.sin(2.0 * ph)

        for pb in arm_obj.pose.bones:
            bn = pb.name
            loc = Vector((0.0, 0.0, 0.0))
            rot = Vector((0.0, 0.0, 0.0))

            if bn == "Root":
                loc.z = hover_amp * (0.5 - 0.5 * c1)
                if arch == "floating":
                    rot.z = 0.06 * s1
            elif bn in ("Hips", "Pelvis", "Core"):
                rot.z = 0.04 * s1
                rot.x = 0.03 * s2
            elif bn in ("Spine", "Chest", "UpperTorso", "UpperCore"):
                rot.x = 0.055 * (0.5 - 0.5 * c1)
                rot.z = 0.035 * s1
            elif bn == "Head":
                rot.z = 0.11 * s1
                rot.x = 0.045 * s2
            elif bn in ("Arm_L", "WingArm_L", "Appendage_FL"):
                rot.x = 0.09 * s1
                rot.y = 0.08 * (0.5 - 0.5 * c1)
            elif bn in ("Arm_R", "WingArm_R", "Appendage_FR"):
                rot.x = -0.09 * s1
                rot.y = -0.08 * (0.5 - 0.5 * c1)
            elif bn in ("Forearm_L", "WingArmTip_L", "Appendage_BL"):
                rot.x = 0.11 * (0.5 - 0.5 * c1)
                rot.z = 0.06 * s1
            elif bn in ("Forearm_R", "WingArmTip_R", "Appendage_BR"):
                rot.x = 0.11 * (0.5 + 0.5 * c1)
                rot.z = -0.06 * s1
            elif bn == "TailOrThruster":
                rot.z = 0.14 * s1
                rot.x = 0.07 * s2
            elif bn in ("Leg_L", "Leg_R"):
                rot.x = 0.025 * (0.5 - 0.5 * c1)

            pb.location = loc
            pb.rotation_euler = (rot.x, rot.y, rot.z)
            if bn == "Root":
                pb.keyframe_insert(data_path="location", frame=fr)
            pb.keyframe_insert(data_path="rotation_euler", frame=fr)

    bpy.ops.object.mode_set(mode='OBJECT')
    for fc in action.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = 'BEZIER'
    return action


def render_actor_thumb(
    idx: int,
    stem: str,
    bb_min: Vector,
    bb_max: Vector,
) -> Path:
    scene = bpy.context.scene
    scene.frame_set(16)  # Renderiza pose deformada no pico da animacao!
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 12
    scene.cycles.use_denoising = False
    scene.render.resolution_x = 320
    scene.render.resolution_y = 320
    scene.render.image_settings.file_format = 'PNG'

    world = bpy.data.worlds.new("ThumbWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.055, 0.06, 0.085, 1.0)
        bg.inputs[1].default_value = 0.75

    center = (bb_min + bb_max) * 0.5
    radius = max(0.35, (bb_max - bb_min).length * 0.52)

    for name, offset, energy, color in [
        ("Key", Vector((-1.6, -2.4, 1.8)), 160.0 * (radius ** 1.3), (1.0, 0.94, 0.86)),
        ("Fill", Vector((2.2, -1.5, 0.9)), 80.0 * (radius ** 1.3), (0.65, 0.82, 1.0)),
        ("Rim", Vector((0.3, 2.4, 1.6)), 120.0 * (radius ** 1.3), (0.92, 0.72, 1.0)),
    ]:
        ld = bpy.data.lights.new(name=name, type='AREA')
        ld.energy = energy
        ld.color = color
        ld.size = max(0.8, radius * 0.9)
        lo = bpy.data.objects.new(name, ld)
        lo.location = center + offset * radius
        lo.rotation_euler = (center - lo.location).to_track_quat('-Z', 'Y').to_euler()
        bpy.context.collection.objects.link(lo)

    cam_d = bpy.data.cameras.new("ThumbCam")
    cam_d.lens = 45.0
    cam_o = bpy.data.objects.new("ThumbCam", cam_d)
    cam_o.location = center + Vector((0.85, -2.55, 0.45)) * radius
    cam_o.rotation_euler = (center - cam_o.location).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.collection.objects.link(cam_o)
    scene.camera = cam_o

    out_png = QA_DIR / f"actor_{idx:02d}_{stem}.png"
    scene.render.filepath = str(out_png)
    bpy.ops.render.render(write_still=True)
    return out_png


def process_actor(idx: int, fbx_path: Path) -> Path:
    stem = fbx_path.stem
    bpy.ops.wm.read_factory_settings(use_empty=True)

    # Importar FBX existente mantendo malhas, UVs e materiais intactos
    bpy.ops.import_scene.fbx(filepath=str(fbx_path))

    # Remover armatures antigos se houver; manter todos os MESH objects
    mesh_objs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    if not mesh_objs:
        raise RuntimeError(f"No MESH found in {fbx_path}")

    # Soltar parents preservando transformacao mundial, aplicar transformacao em identidade
    bpy.ops.object.select_all(action='DESELECT')
    for o in mesh_objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = mesh_objs[0]
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Limpar objetos nao-mesh (empties, luzes, cameras ou rigs antigos)
    for o in list(bpy.context.scene.objects):
        if o.type != 'MESH':
            bpy.data.objects.remove(o, do_unlink=True)

    # Garantir que cada mesh tem pelo menos 1 material valido
    for o in mesh_objs:
        if len(o.data.materials) == 0:
            mat = bpy.data.materials.new(name=f"Mat_{stem}_Fallback")
            mat.use_nodes = True
            o.data.materials.append(mat)

    # Calcular bounding box unificado
    xs, ys, zs = [], [], []
    total_verts = 0
    for o in mesh_objs:
        for v in o.data.vertices:
            co = v.co
            if math.isfinite(co.x) and math.isfinite(co.y) and math.isfinite(co.z):
                xs.append(co.x)
                ys.append(co.y)
                zs.append(co.z)
                total_verts += 1

    bb_min = Vector((min(xs), min(ys), min(zs)))
    bb_max = Vector((max(xs), max(ys), max(zs)))
    height_m = max(0.30, bb_max.z - bb_min.z)

    arm_obj, arch = create_armature_and_skin(stem, mesh_objs, bb_min, bb_max)
    action = author_idle_action(arm_obj, stem, arch, height_m)

    # Exportar FBX in-place (preservando .fbx.meta intacto!)
    bpy.context.scene.frame_set(1)
    bpy.ops.object.select_all(action='DESELECT')
    arm_obj.select_set(True)
    for o in mesh_objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=str(fbx_path),
        use_selection=True,
        object_types={'ARMATURE', 'MESH'},
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        use_mesh_modifiers=False,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        path_mode='AUTO',
    )

    print(
        f"[RIG {idx:02d}/18] {stem} | arch={arch} bones={len(arm_obj.data.bones)} "
        f"meshes={len(mesh_objs)} verts={total_verts} act={action.name} "
        f"size={fbx_path.stat().st_size:,}B"
    )

    return render_actor_thumb(idx, stem, bb_min, bb_max)


def stitch_contact_sheet(thumbs: List[Tuple[str, Path]], out_sheet: Path) -> None:
    try:
        from PIL import Image, ImageDraw
    except ImportError:
        print("[RIG] Pillow not available in Blender python; skipping sheet stitch here")
        return

    cols, rows = 6, 3
    tw, th = 320, 320
    sheet = Image.new("RGB", (cols * tw, rows * th), (16, 18, 24))
    draw = ImageDraw.Draw(sheet)

    for idx, (stem, p) in enumerate(thumbs[: cols * rows]):
        if not p.is_file():
            continue
        im = Image.open(p).convert("RGB").resize((tw, th))
        r = idx // cols
        c = idx % cols
        sheet.paste(im, (c * tw, r * th))
        draw.rectangle([c * tw, r * th + th - 24, c * tw + tw, r * th + th], fill=(10, 12, 18))
        draw.text((c * tw + 6, r * th + th - 19), f"{idx+1:02d}. {stem[:26]}", fill=(235, 240, 255))

    sheet.save(out_sheet)
    print(f"[RIG] Saved 6x3 QA contact sheet: {out_sheet}")


def main() -> None:
    QA_DIR.mkdir(parents=True, exist_ok=True)
    actors = list_actor_fbxs()
    print(f"[RIG] Found {len(actors)} Phase 3-6 actor FBXs to rig & animate.")
    thumbs: List[Tuple[str, Path]] = []
    for idx, fbx in enumerate(actors, start=1):
        thumb = process_actor(idx, fbx)
        thumbs.append((fbx.stem, thumb))
    stitch_contact_sheet(thumbs, QA_DIR / "m6_18_actors_rigged_sheet.png")
    print("[RIG] Completed all 18 Phase 3-6 actor rigs & animations!")


if __name__ == "__main__":
    main()
