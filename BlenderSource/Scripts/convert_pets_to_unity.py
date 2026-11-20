import bpy
import os

# ==============================================================================
# PLANET DISCOVER - CONVERSÃO DOS 4 PETS (.glb -> .fbx Unity + Atlas PNG)
# - partoralemao (Pastor Alemão) e pug: esqueleto AnimalArmature + clipes limpos
#   (Idle, Walk, Run, Sniff, Idle2, Eat, Jump) exportados como takes FBX (Legacy).
# - roundrover e spacesgip: malhas estáticas (rodas separadas Wheel_1..4) — o
#   movimento é procedural na Unity (PetCompanionController.cs).
# Todos olham para -Y no Blender => +Z (frente) na Unity com os eixos padrão.
# ==============================================================================

PETS_DIR = r"z:\Planet Discover\BlenderSource\pets"
UNITY_PETS_DIR = r"z:\Planet Discover\Game\Assets\Resources\Models\Pets"
UNITY_PET_TEX_DIR = r"z:\Planet Discover\Game\Assets\Resources\Textures\Pets"
os.makedirs(UNITY_PETS_DIR, exist_ok=True)
os.makedirs(UNITY_PET_TEX_DIR, exist_ok=True)

KEEP_CLIPS = {
    "Idle": "Idle",
    "Walk": "Walk",
    "Run": "Run",
    "Idle_2_HeadLow": "Sniff",
    "Idle_2": "Idle2",
    "Eating": "Eat",
    "Run_Jump": "Jump",
}

PETS = ["partoralemao", "pug", "roundrover", "spacesgip"]


def clean_action_name(name):
    base = name.split("|")[-1]
    if base.endswith("_AnimalArmature"):
        base = base[: -len("_AnimalArmature")]
    return base


for stem in PETS:
    src = os.path.join(PETS_DIR, f"{stem}.glb")
    if not os.path.exists(src):
        print(f"[PET SKIP] {src}")
        continue

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=src)

    # 1. Desfaz o parentesco com RootNode mantendo a transformação de mundo
    roots = [o for o in bpy.data.objects if o.type in ('ARMATURE', 'MESH') and o.parent and o.parent.type == 'EMPTY']
    for o in roots:
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
    for o in list(bpy.data.objects):
        if o.type == 'EMPTY':
            bpy.data.objects.remove(o, do_unlink=True)

    # 2. Recentraliza malhas estáticas (Rover tem origem deslocada em X=8.6m)
    arm = next((o for o in bpy.data.objects if o.type == 'ARMATURE'), None)
    if arm is None:
        meshes = [o for o in bpy.data.objects if o.type == 'MESH']
        xs, ys, zs = [], [], []
        for o in meshes:
            for v in o.data.vertices:
                w = o.matrix_world @ v.co
                xs.append(w.x); ys.append(w.y); zs.append(w.z)
        cx, cy, minz = (min(xs) + max(xs)) * 0.5, (min(ys) + max(ys)) * 0.5, min(zs)
        for o in meshes:
            o.location.x -= cx
            o.location.y -= cy
            o.location.z -= minz

    # 3. Limpa e renomeia as ações dos cães
    if arm is not None:
        kept = {}
        for act in list(bpy.data.actions):
            base = clean_action_name(act.name)
            is_primary = act.name.startswith("AnimalArmature|")
            if base in KEEP_CLIPS and is_primary and KEEP_CLIPS[base] not in kept:
                act.name = KEEP_CLIPS[base]
                act.use_fake_user = True
                kept[act.name] = act
            else:
                bpy.data.actions.remove(act)
        if arm.animation_data is None:
            arm.animation_data_create()
        for track in list(arm.animation_data.nla_tracks):
            arm.animation_data.nla_tracks.remove(track)
        arm.animation_data.action = kept.get("Idle")
        print(f"[PET {stem}] clipes: {sorted(kept.keys())}")

    # 4. Salva o atlas de cores como PNG para a Unity (material garantido em runtime)
    for img in bpy.data.images:
        if img.size[0] > 0 and img.has_data:
            out_png = os.path.join(UNITY_PET_TEX_DIR, f"{stem}_atlas.png")
            img.filepath_raw = out_png
            img.file_format = 'PNG'
            img.save()
            print(f"[PET {stem}] atlas -> {out_png}")
            break

    # 5. Exporta FBX
    out_fbx = os.path.join(UNITY_PETS_DIR, f"pet_{stem}.fbx")
    bpy.ops.object.select_all(action='DESELECT')
    for o in bpy.data.objects:
        if o.type in ('ARMATURE', 'MESH'):
            o.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        object_types={'ARMATURE', 'MESH'},
        add_leaf_bones=False,
        mesh_smooth_type='FACE',
        bake_anim=arm is not None,
        bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=1.0,
        path_mode='COPY',
        embed_textures=True,
    )
    print(f"[PET EXPORTED] {out_fbx} ({os.path.getsize(out_fbx) / 1024.0:.0f} KB)")
