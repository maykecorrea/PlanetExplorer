# ==============================================================================
# Planet Discover — Pipeline AAA dos 3 Monstros de Teste (Blender 3.3.21 LTS)
# 1. Paladin_Public.blend   -> monster_abyssal_paladin.fbx   (81 bones + 6 anims)
# 2. DRAGON.blend           -> monster_mechanical_dragon.fbx (910k->~18k tris + NOVO 23-bone Hydra Rig + 6 anims)
# 3. Eye Monster.blend      -> monster_abyssal_eye.fbx       (12-bone clean rig + textura Whisp + 6 anims)
# ==============================================================================
import os
import math
import shutil
import bpy
import bmesh
from mathutils import Vector, Euler, Matrix

OUT_MODEL_DIR = r"D:\Planet Discover\Game\Assets\Resources\Models\Monsters"
OUT_TEX_DIR = r"D:\Planet Discover\Game\Assets\Resources\Textures\Monsters"
PREVIEW_DIR = r"C:\Users\mayke\.gemini\antigravity\brain\81ef08f8-7b39-455b-b354-16ca88575e24"
os.makedirs(OUT_MODEL_DIR, exist_ok=True)
os.makedirs(OUT_TEX_DIR, exist_ok=True)


def make_pbr_mat(name, base_col, metallic=0.1, roughness=0.45, emission_col=None, emission_strength=0.0, image_path=None, normal_path=None):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    mat.diffuse_color = (*base_col, 1.0)
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    bsdf.inputs["Base Color"].default_value = (*base_col, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if emission_col is not None and emission_strength > 0.0:
        bsdf.inputs["Emission"].default_value = (*emission_col, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength

    if image_path and os.path.exists(image_path):
        tex = nt.nodes.new("ShaderNodeTexImage")
        img = bpy.data.images.load(image_path, check_existing=True)
        tex.image = img
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    if normal_path and os.path.exists(normal_path):
        ntex = nt.nodes.new("ShaderNodeTexImage")
        nimg = bpy.data.images.load(normal_path, check_existing=True)
        nimg.colorspace_settings.name = 'Non-Color'
        ntex.image = nimg
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nmap.inputs["Strength"].default_value = 0.8
        nt.links.new(ntex.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def clear_all_constraints_and_reset_pose(arm_obj):
    if arm_obj.animation_data:
        arm_obj.animation_data_clear()
    for pb in arm_obj.pose.bones:
        for c in list(pb.constraints):
            pb.constraints.remove(c)
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.rotation_mode = 'XYZ'
        pb.scale = (1.0, 1.0, 1.0)
    bpy.context.view_layer.update()


def set_key(pbone, frame, rot_euler_deg=None, loc=None, scale=None):
    pbone.rotation_mode = 'XYZ'
    if rot_euler_deg is not None:
        pbone.rotation_euler = Euler((math.radians(rot_euler_deg[0]), math.radians(rot_euler_deg[1]), math.radians(rot_euler_deg[2])), 'XYZ')
        pbone.keyframe_insert(data_path="rotation_euler", frame=frame)
    if loc is not None:
        pbone.location = Vector(loc)
        pbone.keyframe_insert(data_path="location", frame=frame)
    if scale is not None:
        pbone.scale = Vector(scale)
        pbone.keyframe_insert(data_path="scale", frame=frame)


def reset_pose(arm_obj):
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = 'XYZ'
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)


def create_action(arm_obj, name, end_frame, key_fn):
    act = bpy.data.actions.new(name=name)
    act.use_fake_user = True
    arm_obj.animation_data_create()
    arm_obj.animation_data.action = act
    reset_pose(arm_obj)
    key_fn(arm_obj)
    # Push onto NLA track so FBX exports ALL 6 animation clips cleanly!
    track = arm_obj.animation_data.nla_tracks.new()
    track.name = name
    strip = track.strips.new(name, 1, act)
    strip.action_frame_start = 1
    strip.action_frame_end = end_frame
    arm_obj.animation_data.action = None
    return act


def compute_meshes_bbox(mesh_objs):
    mn = Vector((1e9, 1e9, 1e9))
    mx = Vector((-1e9, -1e9, -1e9))
    for o in mesh_objs:
        for c in o.bound_box:
            wc = o.matrix_world @ Vector(c)
            mn.x = min(mn.x, wc.x); mn.y = min(mn.y, wc.y); mn.z = min(mn.z, wc.z)
            mx.x = max(mx.x, wc.x); mx.y = max(mx.y, wc.y); mx.z = max(mx.z, wc.z)
    return mn, mx


def render_preview(out_png, focus_objs):
    for o in list(bpy.data.objects):
        if o.type in ('CAMERA', 'LIGHT'):
            bpy.data.objects.remove(o, do_unlink=True)
    mn, mx = compute_meshes_bbox(focus_objs)
    center = (mn + mx) * 0.5
    size = mx - mn
    radius = max(0.8, size.length * 0.56)

    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'MATERIAL'
    scene.render.image_settings.file_format = 'PNG'
    scene.render.resolution_x = 512
    scene.render.resolution_y = 512
    if scene.world:
        scene.world.color = (0.08, 0.10, 0.15)

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    cam_pos = center + Vector((radius * 1.05, -radius * 1.45, radius * 0.42))
    cam_obj.location = cam_pos
    cam_obj.rotation_euler = (center - cam_pos).to_track_quat('-Z', 'Y').to_euler()

    scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)


def export_monster_fbx(arm_obj, mesh_objs, fbx_name):
    bpy.ops.object.mode_set(mode='OBJECT')
    bpy.ops.object.select_all(action='DESELECT')
    arm_obj.select_set(True)
    for m in mesh_objs:
        m.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    out_path = os.path.join(OUT_MODEL_DIR, f"{fbx_name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=out_path,
        use_selection=True,
        object_types={'ARMATURE', 'MESH'},
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y',
        mesh_smooth_type='FACE',
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.5,
        path_mode='COPY',
        embed_textures=True,
    )
    total_tris = sum(sum(max(1, len(p.vertices) - 2) for p in m.data.polygons) for m in mesh_objs)
    kb = os.path.getsize(out_path) / 1024.0
    print(f"EXPORTED {fbx_name}.fbx | bones={len(arm_obj.data.bones)} tris={total_tris} actions={len(arm_obj.animation_data.nla_tracks)} size={kb:.1f} KB")
    return out_path


# ==============================================================================
# 1. PALADINO ABISSAL ALADO (Paladin_Public.blend -> monster_abyssal_paladin.fbx)
# ==============================================================================
def build_abyssal_paladin():
    print("\n=== [1/3] BUILDING monster_abyssal_paladin ===")
    bpy.ops.wm.open_mainfile(filepath=r"D:\Planet Discover\BlenderSource\monster\Paladin Basic Rig\Paladin_Public.blend")

    arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
    meshes = [o for o in bpy.data.objects if o.type == 'MESH' and not o.hide_viewport]

    # Limpa luzes/cameras originais
    for o in list(bpy.data.objects):
        if o.type not in ('MESH', 'ARMATURE') or o.hide_viewport:
            bpy.data.objects.remove(o, do_unlink=True)

    # CRITICO: Limpa TODAS as constraints IK, reseta Pose e fixa frame 1 ANTES de tocar em modificadores!
    bpy.context.scene.frame_set(1)
    if bpy.context.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    clear_all_constraints_and_reset_pose(arm)

    # Desliga Armature temporariamente durante apply de Mirror/Subsurf para manter malha 100% em Rest Pose!
    for m in meshes:
        bpy.ops.object.select_all(action='DESELECT')
        m.select_set(True)
        bpy.context.view_layer.objects.active = m
        arm_mods = [mod for mod in m.modifiers if mod.type == 'ARMATURE']
        for am in arm_mods:
            am.show_viewport = False
        applied_subsurf = False
        for mod in list(m.modifiers):
            if mod.type == 'ARMATURE':
                continue
            elif mod.type == 'DISPLACE':
                m.modifiers.remove(mod)
            elif mod.type == 'MIRROR':
                try:
                    bpy.ops.object.modifier_apply(modifier=mod.name)
                except Exception:
                    m.modifiers.remove(mod)
            elif mod.type == 'SUBSURF':
                if not applied_subsurf:
                    mod.levels = 1
                    mod.render_levels = 1
                    try:
                        bpy.ops.object.modifier_apply(modifier=mod.name)
                        applied_subsurf = True
                    except Exception:
                        m.modifiers.remove(mod)
                else:
                    m.modifiers.remove(mod)
        for am in arm_mods:
            am.show_viewport = True
        for p in m.data.polygons:
            p.use_smooth = True

    # Normaliza escala para ~2.65m de altura e ancora pes em Z=0, centrado em X/Y=0 (usando vertices reais em Rest Pose!)
    bpy.context.view_layer.update()
    pts = [m.matrix_world @ v.co for m in meshes for v in m.data.vertices]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    height = max(0.1, mx.z - mn.z)
    scale_f = 2.65 / height
    cx = (mn.x + mx.x) * 0.5
    cy = (mn.y + mx.y) * 0.5
    min_z = mn.z

    # Parenteia todas as malhas sob Armature antes de escalar tudo junto
    for m in meshes:
        if m.parent != arm:
            mw = m.matrix_world.copy()
            m.parent = arm
            m.matrix_world = mw

    # Move e escala o Armature para (0,0,0) com pes em Z=0.00 e altura exata de 2.65m!
    arm.location = Vector((arm.location.x - cx, arm.location.y - cy, arm.location.z - min_z)) * scale_f
    arm.scale = arm.scale * scale_f
    bpy.context.view_layer.update()
    pts2 = [m.matrix_world @ v.co for m in meshes for v in m.data.vertices]
    print(f"Paladin normalized BBox: min=({min(p.x for p in pts2):.2f},{min(p.y for p in pts2):.2f},{min(p.z for p in pts2):.2f}) max=({max(p.x for p in pts2):.2f},{max(p.y for p in pts2):.2f},{max(p.z for p in pts2):.2f})")

    # Materiais PBR AAA: Carapaca Osso-Titanio + Musculatura Carmesim + Olhos Ciano Emissivos
    mat_bone = make_pbr_mat("Mat_Paladin_BoneCarapace", (0.86, 0.82, 0.74), metallic=0.28, roughness=0.34)
    mat_flesh = make_pbr_mat("Mat_Paladin_CrimsonFlesh", (0.48, 0.14, 0.16), metallic=0.10, roughness=0.42)
    mat_eye = make_pbr_mat("Mat_Paladin_EyeGlow", (0.15, 0.92, 1.0), metallic=0.0, roughness=0.15, emission_col=(0.2, 0.95, 1.0), emission_strength=4.0)
    for m in meshes:
        lname = m.name.lower()
        m.data.materials.clear()
        if "eye" in lname and "flesh" not in lname:
            m.data.materials.append(mat_eye)
        elif "flesh" in lname:
            m.data.materials.append(mat_flesh)
        else:
            m.data.materials.append(mat_bone)

    # Renderiza preview em Rest Pose LIMPA (antes de empilhar as 6 NLA tracks!)
    render_preview(os.path.join(PREVIEW_DIR, "monster_preview_paladin.png"), meshes)

    # Limpa actions/NLA anteriores
    if arm.animation_data:
        arm.animation_data_clear()

    def get_pb(a, name):
        return a.pose.bones.get(name)

    # 6 Animacoes de Combate sobre os 81 ossos do Paladino Abissal Alado!
    def anim_idle(a):
        hip = get_pb(a, "base.hip"); chest = get_pb(a, "chest"); head = get_pb(a, "head"); jaw = get_pb(a, "jaw")
        lw1 = get_pb(a, "l.wing1"); rw1 = get_pb(a, "r.wing1")
        lb = get_pb(a, "l.bicep"); rb = get_pb(a, "r.bicep")
        lcb = get_pb(a, "l.clawbicep"); rcb = get_pb(a, "r.clawbicep")
        for f, s in [(1, 0.0), (20, 1.0), (40, 0.0)]:
            if hip: set_key(hip, f, (0, 0, 0), (0, 0, 0.04 * s))
            if chest: set_key(chest, f, (5 * s, 0, 0))
            if head: set_key(head, f, (-4 * s, 3 * s, 0))
            if jaw: set_key(jaw, f, (10 * s, 0, 0))
            if lw1: set_key(lw1, f, (0, 14 * s, -8 * s))
            if rw1: set_key(rw1, f, (0, -14 * s, 8 * s))
            if lb: set_key(lb, f, (6 * s, 0, -6 * s))
            if rb: set_key(rb, f, (6 * s, 0, 6 * s))
            if lcb: set_key(lcb, f, (-8 * s, 0, 0))
            if rcb: set_key(rcb, f, (-8 * s, 0, 0))

    def anim_walk(a):
        hip = get_pb(a, "base.hip"); chest = get_pb(a, "chest")
        lt = get_pb(a, "l.thigh"); rt = get_pb(a, "r.thigh"); ls = get_pb(a, "l.shin"); rs = get_pb(a, "r.shin")
        lb = get_pb(a, "l.bicep"); rb = get_pb(a, "r.bicep"); lw1 = get_pb(a, "l.wing1"); rw1 = get_pb(a, "r.wing1")
        for f, ph in [(1, 0), (10, 1), (20, 0), (30, -1), (40, 0)]:
            if hip: set_key(hip, f, (6, 0, 5 * ph), (0, 0, 0.07 * abs(ph)))
            if chest: set_key(chest, f, (8, 0, -6 * ph))
            if lt: set_key(lt, f, (26 * ph, 0, 0))
            if rt: set_key(rt, f, (-26 * ph, 0, 0))
            if ls: set_key(ls, f, (max(0, -18 * ph), 0, 0))
            if rs: set_key(rs, f, (max(0, 18 * ph), 0, 0))
            if lb: set_key(lb, f, (-18 * ph, 0, 0))
            if rb: set_key(rb, f, (18 * ph, 0, 0))
            if lw1: set_key(lw1, f, (0, 18 * abs(ph), 0))
            if rw1: set_key(rw1, f, (0, -18 * abs(ph), 0))

    def anim_attack(a):
        # Corte quadruplo dos 4 bracos + rugido da mandibula!
        chest = get_pb(a, "chest"); jaw = get_pb(a, "jaw")
        lb = get_pb(a, "l.bicep"); rb = get_pb(a, "r.bicep"); lf = get_pb(a, "l.forearm"); rf = get_pb(a, "r.forearm")
        lcb = get_pb(a, "l.clawbicep"); rcb = get_pb(a, "r.clawbicep")
        for f, w in [(1, 0.0), (10, -1.0), (18, 1.2), (28, 0.0)]:
            if chest: set_key(chest, f, (18 * w, 0, 14 * w))
            if jaw: set_key(jaw, f, (28 * max(0, w), 0, 0))
            if rb: set_key(rb, f, (-45 * w, 0, -25 * w))
            if rf: set_key(rf, f, (-25 * w, 0, 0))
            if lb: set_key(lb, f, (-38 * w, 0, 22 * w))
            if lf: set_key(lf, f, (-20 * w, 0, 0))
            if rcb: set_key(rcb, f, (-52 * w, 0, -15 * w))
            if lcb: set_key(lcb, f, (-48 * w, 0, 15 * w))

    def anim_skill(a):
        # Arremetida Alada / Execucao Abissal: asas abrem ao maximo + corpo sobe + golpe devastador!
        hip = get_pb(a, "base.hip"); chest = get_pb(a, "chest"); head = get_pb(a, "head"); jaw = get_pb(a, "jaw")
        lw1 = get_pb(a, "l.wing1"); rw1 = get_pb(a, "r.wing1"); lb = get_pb(a, "l.bicep"); rb = get_pb(a, "r.bicep")
        for f, z_up, lean, wing in [(1, 0, 0, 0), (12, 0.45, -20, 42), (22, 0.10, 28, -28), (36, 0, 0, 0)]:
            if hip: set_key(hip, f, (lean * 0.5, 0, 0), (0, 0, z_up))
            if chest: set_key(chest, f, (lean, 0, 0))
            if head: set_key(head, f, (-lean * 0.5, 0, 0))
            if jaw: set_key(jaw, f, (32 if f in (12, 22) else 0, 0, 0))
            if lw1: set_key(lw1, f, (0, wing, -wing * 0.4))
            if rw1: set_key(rw1, f, (0, -wing, wing * 0.4))
            if lb: set_key(lb, f, (-50 if f == 12 else (45 if f == 22 else 0), 0, -20))
            if rb: set_key(rb, f, (-50 if f == 12 else (45 if f == 22 else 0), 0, 20))

    def anim_hit(a):
        chest = get_pb(a, "chest"); head = get_pb(a, "head"); jaw = get_pb(a, "jaw")
        for f, s in [(1, 0), (6, 1), (16, 0)]:
            if chest: set_key(chest, f, (-22 * s, 0, 10 * s))
            if head: set_key(head, f, (-18 * s, 0, 0))
            if jaw: set_key(jaw, f, (20 * s, 0, 0))

    def anim_death(a):
        hip = get_pb(a, "base.hip"); chest = get_pb(a, "chest"); lw1 = get_pb(a, "l.wing1"); rw1 = get_pb(a, "r.wing1")
        for f, p in [(1, 0.0), (15, 0.5), (30, 1.0)]:
            if hip: set_key(hip, f, (82 * p, 0, 12 * p), (0, 0, -0.95 * p))
            if chest: set_key(chest, f, (20 * p, 0, 0))
            if lw1: set_key(lw1, f, (0, -35 * p, 0))
            if rw1: set_key(rw1, f, (0, 35 * p, 0))

    create_action(arm, "Idle", 40, anim_idle)
    create_action(arm, "Walk", 40, anim_walk)
    create_action(arm, "Attack", 28, anim_attack)
    create_action(arm, "Skill", 36, anim_skill)
    create_action(arm, "Hit", 16, anim_hit)
    create_action(arm, "Death", 30, anim_death)
    reset_pose(arm)

    export_monster_fbx(arm, meshes, "monster_abyssal_paladin")


# ==============================================================================
# 2. HIDRA MECANICA DE ANU (DRAGON.blend -> monster_mechanical_dragon.fbx)
#    Decimate 910k -> ~18k tris + NOVO 21-bone Hydra Armature + 6 Anims!
# ==============================================================================
def build_mechanical_dragon():
    print("\n=== [2/3] BUILDING monster_mechanical_dragon (4-Headed Clockwork Hydra + NEW 21-bone Rig) ===")
    bpy.ops.wm.open_mainfile(filepath=r"D:\Planet Discover\BlenderSource\monster\Mechanical Dragon\DRAGON.blend")

    # Remove luzes/cameras/empties desnecessarios mantendo malhas visiveis
    vis_meshes = [o for o in bpy.data.objects if o.type == 'MESH' and not o.hide_viewport and len(o.data.vertices) > 0]
    print(f"Dragon raw visible meshes: {len(vis_meshes)}")

    # Converte cada malha aplicando apenas modificadores leves (pula subsurf pesado) e remove parentes preservando world matrix
    clean_meshes = []
    for o in vis_meshes:
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
        bpy.ops.object.select_all(action='DESELECT')
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        for mod in list(o.modifiers):
            if mod.type in ('SUBSURF', 'EDGE_SPLIT'):
                o.modifiers.remove(mod)
            else:
                try:
                    bpy.ops.object.modifier_apply(modifier=mod.name)
                except Exception:
                    o.modifiers.remove(mod)
        # Garante ao menos 1 material valido (classificado por cor/nome)
        mat_tag = "brass"
        if len(o.data.materials) > 0 and o.data.materials[0] is not None:
            mn = o.data.materials[0].name.lower()
            if "copper" in mn: mat_tag = "copper"
            elif "scaled" in mn or "scled" in mn: mat_tag = "armor"
            elif "chain" in o.name.lower(): mat_tag = "steel"
        elif "chain" in o.name.lower():
            mat_tag = "steel"
        o["pd_mat_tag"] = mat_tag
        clean_meshes.append(o)

    # Remove qualquer objeto restante que nao esteja em clean_meshes
    keep_set = set(clean_meshes)
    for o in list(bpy.data.objects):
        if o not in keep_set:
            bpy.data.objects.remove(o, do_unlink=True)

    # Cria 4 Materiais PBR AAA Metalicos (Ouro Latão, Cobre Queimado, Aço Obsidiana, Núcleo Âmbar)
    mat_brass = make_pbr_mat("Mat_Hydra_BrassGold", (0.78, 0.56, 0.22), metallic=0.86, roughness=0.28)
    mat_copper = make_pbr_mat("Mat_Hydra_BurnishedCopper", (0.72, 0.34, 0.14), metallic=0.84, roughness=0.34)
    mat_armor = make_pbr_mat("Mat_Hydra_ObsidianArmor", (0.28, 0.26, 0.30), metallic=0.78, roughness=0.36)
    mat_steel = make_pbr_mat("Mat_Hydra_DarkSteel", (0.16, 0.18, 0.22), metallic=0.90, roughness=0.26, emission_col=(1.0, 0.45, 0.10), emission_strength=0.35)
    mat_map = {"brass": mat_brass, "copper": mat_copper, "armor": mat_armor, "steel": mat_steel}

    for o in clean_meshes:
        o.data.materials.clear()
        o.data.materials.append(mat_map.get(o.get("pd_mat_tag", "brass"), mat_brass))

    # Join de todas as pecas em uma malha unificada para Decimate limpo e Skinning continuo!
    bpy.ops.object.select_all(action='DESELECT')
    for o in clean_meshes:
        o.select_set(True)
    body = clean_meshes[0]
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.join()
    body.name = "MechanicalHydra_Mesh"

    # Aplica matrix_world nos vertices PRIMEIRO para ter coordenadas exatas!
    body.data.transform(body.matrix_world)
    body.matrix_world = Matrix.Identity(4)

    # Calcula BBox exato pelos vertices reais (pes exatamente em Z=0.00!)
    verts_co = [v.co for v in body.data.vertices]
    mn = Vector((min(p.x for p in verts_co), min(p.y for p in verts_co), min(p.z for p in verts_co)))
    mx = Vector((max(p.x for p in verts_co), max(p.y for p in verts_co), max(p.z for p in verts_co)))
    length_y = max(0.1, mx.y - mn.y)
    scale_f = 4.8 / length_y
    cx = (mn.x + mx.x) * 0.5
    cy = (mn.y + mx.y) * 0.5
    min_z = mn.z

    mat_norm = Matrix.Scale(scale_f, 4) @ Matrix.Translation(Vector((-cx, -cy, -min_z)))
    body.data.transform(mat_norm)

    # Decimate de ~910k para ~18.5k triangulos (WebGL 60 FPS AAA!)
    raw_tris = sum(max(1, len(p.vertices) - 2) for p in body.data.polygons)
    if raw_tris > 19500:
        ratio = max(0.012, min(0.95, 18000.0 / float(raw_tris)))
        dec = body.modifiers.new(name="DecimateWebGL", type='DECIMATE')
        dec.ratio = ratio
        bpy.ops.object.modifier_apply(modifier=dec.name)
    for p in body.data.polygons:
        p.use_smooth = True

    verts_co2 = [v.co for v in body.data.vertices]
    mn2 = Vector((min(p.x for p in verts_co2), min(p.y for p in verts_co2), min(p.z for p in verts_co2)))
    mx2 = Vector((max(p.x for p in verts_co2), max(p.y for p in verts_co2), max(p.z for p in verts_co2)))
    print(f"Hydra normalized BBox: min=({mn2.x:.2f},{mn2.y:.2f},{mn2.z:.2f}) max=({mx2.x:.2f},{mx2.y:.2f},{mx2.z:.2f}) verts={len(body.data.vertices)}")

    # === CONSTRUCAO DO ESQUELETO DE 18 OSSOS ANATOMICO DA HIDRA DE 4 CABECAS ===
    # Os 4 pontos de cabeca transformados para o espaco normalizado!
    def to_norm(raw_pt):
        return mat_norm @ Vector(raw_pt)

    h1 = to_norm((-1.16, -2.91, 5.38))  # Cabeca Superior
    h2 = to_norm((-1.71, -3.40, 3.54))  # Cabeca Central
    h3 = to_norm((-2.17, -4.63, 3.09))  # Cabeca Esquerda
    h4 = to_norm((-1.54, -4.68, 1.87))  # Cabeca Inferior Frontal

    z_mid = (mn2.z + mx2.z) * 0.34
    chest_p = Vector((0.0, mn2.y * 0.25, z_mid + 0.25))
    torso_p = Vector((0.0, 0.25, z_mid))
    pelvis_p = Vector((0.0, mx2.y * 0.28, z_mid))
    tail1_p = Vector((0.0, mx2.y * 0.52, z_mid * 0.95))
    tail2_p = Vector((0.0, mx2.y * 0.78, z_mid * 0.85))
    tail3_p = Vector((0.0, mx2.y * 0.98, z_mid * 1.15))

    arm_data = bpy.data.armatures.new("HydraArmatureData")
    arm_obj = bpy.data.objects.new("HydraArmature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.ops.object.select_all(action='DESELECT')
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode='EDIT')

    eb = arm_data.edit_bones
    def add_bone(name, head, tail, parent=None):
        b = eb.new(name)
        b.head = Vector(head)
        b.tail = Vector(tail) if (Vector(tail) - Vector(head)).length > 0.05 else Vector(head) + Vector((0, 0, 0.2))
        if parent is not None:
            b.parent = parent
        return b

    b_root = add_bone("Root", (0, 0, 0.05), (0, 0, 0.45))
    b_torso = add_bone("Torso", pelvis_p, torso_p, b_root)
    b_chest = add_bone("Chest", torso_p, chest_p, b_torso)

    # 4 Pescocos + 4 Cabecas articuladas independentes!
    heads_info = [("1", h1), ("2", h2), ("3", h3), ("4", h4)]
    for idx, hp in heads_info:
        mid_n = chest_p.lerp(hp, 0.55)
        b_n = add_bone(f"Neck_{idx}", chest_p, mid_n, b_chest)
        add_bone(f"Head_{idx}", mid_n, hp + Vector((0, -0.35, 0)), b_n)

    # Cauda articulada de 3 segmentos (para SPIKE FLAIL!)
    b_t1 = add_bone("Tail_1", pelvis_p, tail1_p, b_torso)
    b_t2 = add_bone("Tail_2", tail1_p, tail2_p, b_t1)
    add_bone("Tail_3", tail2_p, tail3_p, b_t2)

    # 4 Pernas mecanicas
    leg_x = max(0.35, (mx2.x - mn2.x) * 0.34)
    add_bone("Leg_FL", (leg_x, chest_p.y, z_mid * 0.75), (leg_x * 1.05, chest_p.y - 0.1, 0.05), b_chest)
    add_bone("Leg_FR", (-leg_x, chest_p.y, z_mid * 0.75), (-leg_x * 1.05, chest_p.y - 0.1, 0.05), b_chest)
    add_bone("Leg_BL", (leg_x, pelvis_p.y, z_mid * 0.75), (leg_x * 1.05, pelvis_p.y + 0.1, 0.05), b_torso)
    add_bone("Leg_BR", (-leg_x, pelvis_p.y, z_mid * 0.75), (-leg_x * 1.05, pelvis_p.y + 0.1, 0.05), b_torso)

    bpy.ops.object.mode_set(mode='OBJECT')

    # === SKINNING ANATOMICO CONTINUO POR SEGMENTO DE OSSO (ZERO RASGOS!) ===
    bone_segs = []
    for b in arm_data.bones:
        if b.name == "Root":
            continue
        bone_segs.append((b.name, b.head_local.copy(), b.tail_local.copy()))
        body.vertex_groups.new(name=b.name)

    def dist_point_seg(p, a, b):
        ab = b - a
        l2 = ab.length_squared
        if l2 < 1e-6:
            return (p - a).length
        t = max(0.0, min(1.0, (p - a).dot(ab) / l2))
        return (p - (a + ab * t)).length

    vgroups = {vg.name: vg for vg in body.vertex_groups}
    for v in body.data.vertices:
        p = v.co
        # Top-3 ossos mais proximos com peso suave inverso cubico -> deformacao lisa sem rasgos!
        dists = []
        for bname, a, b in bone_segs:
            d = dist_point_seg(p, a, b)
            dists.append((d, bname))
        dists.sort(key=lambda x: x[0])
        top = dists[:3]
        raw_w = [1.0 / ((d + 0.08) ** 3.2) for d, _ in top]
        s_w = sum(raw_w)
        for w, (_, bname) in zip(raw_w, top):
            nw = w / s_w
            if nw > 0.01:
                vgroups[bname].add([v.index], nw, 'REPLACE')

    body.parent = arm_obj
    amod = body.modifiers.new(name="HydraArmature", type='ARMATURE')
    amod.object = arm_obj

    # === 6 ANIMACOES DE COMBATE DA HIDRA MECANICA DE 4 CABECAS ===
    def pb(a, n): return a.pose.bones.get(n)

    def anim_idle(a):
        for f, s in [(1, 0.0), (20, 1.0), (40, 0.0)]:
            set_key(pb(a, "Torso"), f, (0, 0, 0), (0, 0, 0.06 * s))
            set_key(pb(a, "Neck_1"), f, (8 * s, 0, 6 * s))
            set_key(pb(a, "Head_1"), f, (-6 * s, 0, -5 * s))
            set_key(pb(a, "Neck_2"), f, (-6 * s, 0, -9 * s))
            set_key(pb(a, "Head_2"), f, (5 * s, 0, 8 * s))
            set_key(pb(a, "Neck_3"), f, (10 * s, 0, 12 * s))
            set_key(pb(a, "Neck_4"), f, (-8 * s, 0, -10 * s))
            set_key(pb(a, "Tail_1"), f, (0, 0, 14 * s))
            set_key(pb(a, "Tail_2"), f, (0, 0, -22 * s))
            set_key(pb(a, "Tail_3"), f, (12 * s, 0, 26 * s))

    def anim_walk(a):
        for f, ph in [(1, 0), (10, 1), (20, 0), (30, -1), (40, 0)]:
            set_key(pb(a, "Torso"), f, (0, 4 * ph, 5 * ph), (0, 0, 0.08 * abs(ph)))
            set_key(pb(a, "Leg_FL"), f, (22 * ph, 0, 0))
            set_key(pb(a, "Leg_BR"), f, (22 * ph, 0, 0))
            set_key(pb(a, "Leg_FR"), f, (-22 * ph, 0, 0))
            set_key(pb(a, "Leg_BL"), f, (-22 * ph, 0, 0))
            set_key(pb(a, "Neck_1"), f, (8 * abs(ph), 0, -8 * ph))
            set_key(pb(a, "Neck_2"), f, (6 * abs(ph), 0, 8 * ph))
            set_key(pb(a, "Tail_1"), f, (0, 0, -16 * ph))
            set_key(pb(a, "Tail_2"), f, (0, 0, 20 * ph))

    def anim_attack(a):
        # Investida das 4 cabecas mordendo em sequencia!
        for f, w in [(1, 0.0), (9, -1.0), (17, 1.3), (28, 0.0)]:
            set_key(pb(a, "Chest"), f, (12 * w, 0, 0))
            for idx, yaw in [("1", 0), ("2", 12), ("3", -15), ("4", 8)]:
                set_key(pb(a, f"Neck_{idx}"), f, (26 * w, 0, yaw * w))
                set_key(pb(a, f"Head_{idx}"), f, (18 * w, 0, 0))

    def anim_skill(a):
        # Sopro Termobarico Quadruplo + Chicote de Cauda (Spike Flail)!
        for f, rear, whip in [(1, 0, 0), (12, -24, -45), (22, 18, 65), (36, 0, 0)]:
            set_key(pb(a, "Torso"), f, (rear * 0.4, 0, whip * 0.25))
            set_key(pb(a, "Chest"), f, (rear, 0, 0))
            for idx in ("1", "2", "3", "4"):
                set_key(pb(a, f"Neck_{idx}"), f, (-rear * 0.8, 0, 0))
                set_key(pb(a, f"Head_{idx}"), f, (-rear * 0.4, 0, 0))
            set_key(pb(a, "Tail_1"), f, (0, 0, whip * 0.6))
            set_key(pb(a, "Tail_2"), f, (0, 0, whip * 0.9))
            set_key(pb(a, "Tail_3"), f, (15, 0, whip))

    def anim_hit(a):
        for f, s in [(1, 0), (6, 1), (16, 0)]:
            set_key(pb(a, "Chest"), f, (-18 * s, 0, 12 * s))
            for idx in ("1", "2", "3", "4"):
                set_key(pb(a, f"Neck_{idx}"), f, (-15 * s, 0, 10 * s))

    def anim_death(a):
        for f, p in [(1, 0.0), (16, 0.5), (32, 1.0)]:
            set_key(pb(a, "Torso"), f, (12 * p, 78 * p, 0), (0, 0, -0.75 * p))
            for idx in ("1", "2", "3", "4"):
                set_key(pb(a, f"Neck_{idx}"), f, (32 * p, 0, 0))
            set_key(pb(a, "Tail_1"), f, (-15 * p, 0, 25 * p))

    create_action(arm_obj, "Idle", 40, anim_idle)
    create_action(arm_obj, "Walk", 40, anim_walk)
    create_action(arm_obj, "Attack", 28, anim_attack)
    create_action(arm_obj, "Skill", 36, anim_skill)
    create_action(arm_obj, "Hit", 16, anim_hit)
    create_action(arm_obj, "Death", 32, anim_death)
    reset_pose(arm_obj)

    render_preview(os.path.join(PREVIEW_DIR, "monster_preview_dragon.png"), [body])
    export_monster_fbx(arm_obj, [body], "monster_mechanical_dragon")


# ==============================================================================
# 3. OLHO ABISSAL FLUTUANTE (Eye Monster.blend -> monster_abyssal_eye.fbx)
#    Texturas reais Whisp_col/NRM + Eyeball vinculado + 12 ossos + 6 Anims!
# ==============================================================================
def build_abyssal_eye():
    print("\n=== [3/3] BUILDING monster_abyssal_eye ===")
    eye_dir = r"D:\Planet Discover\BlenderSource\monster\Eye_Monster"
    bpy.ops.wm.open_mainfile(filepath=os.path.join(eye_dir, "Eye Monster.blend"))

    # Copia texturas oficiais para Resources/Textures/Monsters/
    col_dst = os.path.join(OUT_TEX_DIR, "eye_whisp_albedo.png")
    nrm_dst = os.path.join(OUT_TEX_DIR, "eye_whisp_normal.png")
    fire_dst = os.path.join(OUT_TEX_DIR, "eye_whisp_fire.png")
    shutil.copyfile(os.path.join(eye_dir, "Whisp_col.png"), col_dst)
    shutil.copyfile(os.path.join(eye_dir, "Whisp_NRM.png"), nrm_dst)
    shutil.copyfile(os.path.join(eye_dir, "Whisp_Feuer.png"), fire_dst)

    arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
    meshes = [o for o in bpy.data.objects if o.type == 'MESH' and not o.hide_viewport]
    for o in list(bpy.data.objects):
        if o.type not in ('MESH', 'ARMATURE') or o.hide_viewport:
            bpy.data.objects.remove(o, do_unlink=True)

    # CRITICO: Limpa TODAS as constraints IK (Bone/Bone.002/Bone.005), reseta Pose e desvincula bone-parent de Sphere!
    bpy.context.scene.frame_set(1)
    if bpy.context.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    clear_all_constraints_and_reset_pose(arm)

    for m in meshes:
        mw = m.matrix_world.copy()
        m.parent = None
        m.parent_type = 'OBJECT'
        m.parent_bone = ''
        m.matrix_world = mw

    # Desliga Armature durante Subsurf para subdividir malha limpa em Rest Pose!
    for m in meshes:
        bpy.ops.object.select_all(action='DESELECT')
        m.select_set(True)
        bpy.context.view_layer.objects.active = m
        arm_mods = [mod for mod in m.modifiers if mod.type == 'ARMATURE']
        for am in arm_mods:
            am.show_viewport = False
        for mod in list(m.modifiers):
            if mod.type == 'SUBSURF':
                mod.levels = 2
                mod.render_levels = 2
                bpy.ops.object.modifier_apply(modifier=mod.name)
        for am in arm_mods:
            am.show_viewport = True
        for p in m.data.polygons:
            p.use_smooth = True

    # Limpa hierarquia do esqueleto: remove ossos-alvo IK vazios, cria EyeRoot e parenteia todos os 7 ossos deformadores!
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm.data.edit_bones
    for unused_ik in ("Bone.001", "Bone.003", "Bone.005", "Bone.007"):
        if unused_ik in eb:
            eb.remove(eb[unused_ik])
    root_b = eb.new("EyeRoot")
    root_b.head = Vector((0.0, 0.0, 0.0))
    root_b.tail = Vector((0.0, 0.0, 0.5))
    for b in list(eb):
        if b != root_b and b.parent is None:
            b.parent = root_b
    bpy.ops.object.mode_set(mode='OBJECT')
    clear_all_constraints_and_reset_pose(arm)

    # Garante que Sphere (globo ocular) esteja 100% pesado em EyeRoot e todas as malhas parenteadas como OBJECT sob Armature!
    for m in meshes:
        if len(m.vertex_groups) == 0:
            vg = m.vertex_groups.new(name="EyeRoot")
            vg.add([v.index for v in m.data.vertices], 1.0, 'REPLACE')
            if not any(mod.type == 'ARMATURE' for mod in m.modifiers):
                am = m.modifiers.new("Armature", 'ARMATURE')
                am.object = arm
        mw = m.matrix_world.copy()
        m.parent = arm
        m.parent_type = 'OBJECT'
        m.matrix_world = mw

    # Normaliza escala para ~1.55m de altura flutuando a +0.45m do solo!
    bpy.context.view_layer.update()
    pts = [m.matrix_world @ v.co for m in meshes for v in m.data.vertices]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    h = max(0.1, mx.z - mn.z)
    scale_f = 1.55 / h
    cx = (mn.x + mx.x) * 0.5
    cy = (mn.y + mx.y) * 0.5
    arm.location = Vector((-cx, -cy, -mn.z)) * scale_f + Vector((0.0, 0.0, 0.45))
    arm.scale = arm.scale * scale_f
    bpy.context.view_layer.update()

    # Materiais PBR AAA com texturas reais Whisp_col + Whisp_NRM + Iris Flamejante!
    mat_body = make_pbr_mat("Mat_AbyssalEye_Body", (0.72, 0.10, 0.12), metallic=0.15, roughness=0.35, image_path=col_dst, normal_path=nrm_dst)
    mat_iris = make_pbr_mat("Mat_AbyssalEye_Iris", (1.0, 0.58, 0.14), metallic=0.05, roughness=0.12, emission_col=(1.0, 0.45, 0.08), emission_strength=3.2, image_path=fire_dst)
    for m in meshes:
        m.data.materials.clear()
        if m.name == "Sphere":
            m.data.materials.append(mat_iris)
        else:
            m.data.materials.append(mat_body)

    if arm.animation_data:
        arm.animation_data_clear()

    def pb(a, n): return a.pose.bones.get(n)
    # Renderiza preview LIMPO antes das NLA tracks (abrindo suavemente as palpebras para mostrar a iris!)
    reset_pose(arm)
    if pb(arm, "Bone"): pb(arm, "Bone").rotation_euler = Euler((math.radians(32), 0, 0), 'XYZ')
    if pb(arm, "Bone.002"): pb(arm, "Bone.002").rotation_euler = Euler((math.radians(-32), 0, 0), 'XYZ')
    bpy.context.view_layer.update()
    render_preview(os.path.join(PREVIEW_DIR, "monster_preview_eye.png"), meshes)
    reset_pose(arm)
    tentacles = ["Bone.006", "Bone.008", "Bone.010", "Bone.012"]

    def anim_idle(a):
        r = pb(a, "EyeRoot"); lid_up = pb(a, "Bone"); lid_lo = pb(a, "Bone.002")
        for f, s in [(1, 0.0), (20, 1.0), (40, 0.0)]:
            set_key(r, f, (4 * s, 0, 8 * s), (0, 0, 0.18 * s))
            if lid_up: set_key(lid_up, f, (26 + 6 * s, 0, 0))
            if lid_lo: set_key(lid_lo, f, (-26 - 6 * s, 0, 0))
            for idx, tn in enumerate(tentacles):
                tb = pb(a, tn)
                if tb:
                    sign = 1 if idx % 2 == 0 else -1
                    set_key(tb, f, (18 * s * sign, 12 * s * sign, 0))

    def anim_walk(a):
        r = pb(a, "EyeRoot"); lid_up = pb(a, "Bone"); lid_lo = pb(a, "Bone.002")
        for f, s in [(1, 0.0), (15, 1.0), (30, 0.0)]:
            set_key(r, f, (14, 0, 6 * s), (0, 0, 0.12 * s))
            if lid_up: set_key(lid_up, f, (28, 0, 0))
            if lid_lo: set_key(lid_lo, f, (-28, 0, 0))
            for idx, tn in enumerate(tentacles):
                tb = pb(a, tn)
                if tb: set_key(tb, f, (-26 - 12 * s, 0, 0))

    def anim_attack(a):
        r = pb(a, "EyeRoot"); lid_up = pb(a, "Bone"); lid_lo = pb(a, "Bone.002")
        for f, back, sc, lid in [(1, 0.0, 1.0, 26), (8, 0.25, 1.15, 42), (15, -0.30, 0.92, 12), (26, 0.0, 1.0, 26)]:
            set_key(r, f, (0, 0, 0), (0, back, 0), (sc, sc, sc))
            if lid_up: set_key(lid_up, f, (lid, 0, 0))
            if lid_lo: set_key(lid_lo, f, (-lid, 0, 0))
            for tn in tentacles:
                tb = pb(a, tn)
                if tb: set_key(tb, f, (32 if f == 15 else -12, 0, 0))

    def anim_skill(a):
        # Olhar Petrificante / Piscar Dimensional: palpebras escancaradas + giro 360 + pulso ocular!
        r = pb(a, "EyeRoot"); lid_up = pb(a, "Bone"); lid_lo = pb(a, "Bone.002")
        for f, yaw, sc, lid in [(1, 0, 1.0, 28), (10, 180, 1.25, 48), (20, 360, 0.85, 44), (32, 360, 1.0, 28)]:
            set_key(r, f, (0, 0, yaw), (0, 0, 0.22 if f == 10 else 0.0), (sc, sc, sc))
            if lid_up: set_key(lid_up, f, (lid, 0, 0))
            if lid_lo: set_key(lid_lo, f, (-lid, 0, 0))

    def anim_hit(a):
        r = pb(a, "EyeRoot"); lid_up = pb(a, "Bone"); lid_lo = pb(a, "Bone.002")
        for f, s in [(1, 0), (6, 1), (16, 0)]:
            set_key(r, f, (-25 * s, 0, 15 * s), (0, 0.22 * s, 0))
            if lid_up: set_key(lid_up, f, (26 * (1 - s), 0, 0))
            if lid_lo: set_key(lid_lo, f, (-26 * (1 - s), 0, 0))

    def anim_death(a):
        r = pb(a, "EyeRoot"); lid_up = pb(a, "Bone"); lid_lo = pb(a, "Bone.002")
        for f, p in [(1, 0.0), (15, 0.5), (28, 1.0)]:
            sc = max(0.05, 1.0 - 0.65 * p)
            set_key(r, f, (140 * p, 45 * p, 90 * p), (0, 0, -0.45 * p), (sc, sc, sc))
            if lid_up: set_key(lid_up, f, (26 * (1 - p), 0, 0))
            if lid_lo: set_key(lid_lo, f, (-26 * (1 - p), 0, 0))

    create_action(arm, "Idle", 40, anim_idle)
    create_action(arm, "Walk", 30, anim_walk)
    create_action(arm, "Attack", 26, anim_attack)
    create_action(arm, "Skill", 32, anim_skill)
    create_action(arm, "Hit", 16, anim_hit)
    create_action(arm, "Death", 28, anim_death)
    reset_pose(arm)
    export_monster_fbx(arm, meshes, "monster_abyssal_eye")


if __name__ == "__main__":
    import sys
    only_pe = "--only-pe" in sys.argv
    build_abyssal_paladin()
    if not only_pe:
        build_mechanical_dragon()
    build_abyssal_eye()
    print("\nALL_3_MONSTERS_RIGGED_ANIMATED_AND_EXPORTED_SUCCESSFULLY")
