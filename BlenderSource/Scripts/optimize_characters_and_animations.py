import bpy
import os
import glob

CHAR_DIR = r"z:\Planet Discover\BlenderSource\Characters"
UNITY_MODEL_DIR = r"z:\Planet Discover\Game\Assets\Resources\Models\Characters"
UNITY_ANIM_DIR = r"z:\Planet Discover\Game\Assets\Resources\Animations\Hero"
PREVIEW_DIR = r"C:\Users\Mayke\.gemini\antigravity\brain\bec9245a-fb99-493d-9efe-bcaea4afe29f"

os.makedirs(UNITY_MODEL_DIR, exist_ok=True)
os.makedirs(UNITY_ANIM_DIR, exist_ok=True)

fbx_files = sorted(glob.glob(os.path.join(CHAR_DIR, "*.fbx")))
print(f"Encontrados {len(fbx_files)} arquivos FBX para processar.")

# 1. Salvar o Modelo Base Mestre (Corpo + Rosto intacto) a partir do primeiro FBX
base_fbx = os.path.join(CHAR_DIR, "masculinocorreepara.fbx")
if os.path.exists(base_fbx):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=base_fbx)
    
    # Salvar .blend mestre do personagem com malha e rig 100% intactos
    base_blend_path = os.path.join(CHAR_DIR, "Hero_Male_Base.blend")
    bpy.ops.wm.save_as_mainfile(filepath=base_blend_path)
    
    # Exportar modelo base para a Unity
    unity_base_fbx = os.path.join(UNITY_MODEL_DIR, "Hero_Male_Base.fbx")
    bpy.ops.export_scene.fbx(
        filepath=unity_base_fbx,
        use_selection=False,
        bake_anim=False,
        object_types={'ARMATURE', 'MESH'},
        mesh_smooth_type='FACE'
    )
    print(f"[OK] Modelo Base Mestre salvo em {base_blend_path} e {unity_base_fbx}")
    
    # Renderizar preview do personagem (corpo e rosto) para confirmacao
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 960
    scene.render.resolution_y = 1080
    scene.render.filepath = os.path.join(PREVIEW_DIR, "character_hero_preview.png")
    
    bpy.ops.object.camera_add(location=(0, -2.4, 1.4), rotation=(1.5708, 0, 0))
    cam = bpy.context.active_object
    cam.data.lens = 45
    scene.camera = cam
    
    bpy.ops.object.light_add(type='SUN', location=(2, -3, 4), rotation=(0.7, 0.2, 0.5))
    sun = bpy.context.active_object
    sun.data.energy = 3.5
    
    bpy.ops.object.light_add(type='SUN', location=(-2, 3, 2), rotation=(-0.7, -0.2, -2.5))
    fill = bpy.context.active_object
    fill.data.energy = 1.0
    
    bpy.ops.render.render(write_still=True)
    print("[OK] Render de preview do personagem gerado.")

# 2. Processar cada animacao: manter Armature + Action, remover malha pesada duplicada
for fbx_path in fbx_files:
    fname = os.path.splitext(os.path.basename(fbx_path))[0]
    out_anim_fbx = os.path.join(UNITY_ANIM_DIR, f"{fname}.fbx")
    
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    
    # Remover objetos de malha (deixa apenas o Armature com as curvas de animacao)
    meshes = [obj for obj in bpy.data.objects if obj.type == 'MESH']
    for m in meshes:
        bpy.data.objects.remove(m, do_unlink=True)
        
    bpy.ops.export_scene.fbx(
        filepath=out_anim_fbx,
        use_selection=False,
        bake_anim=True,
        object_types={'ARMATURE'},
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False
    )
    sz_kb = os.path.getsize(out_anim_fbx) / 1024.0
    print(f"[ANIMACAO OTIMIZADA] {fname} -> {sz_kb:.1f} KB")

print("[CONCLUIDO COM SUCESSO]")
