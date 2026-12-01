# Re-rig limpo da Legendary_06_RheaVoss direto do ZIP original (L6. QUEBRADORA DE SISTEMAS.zip)
# Braços reais: ombro (±0.21, 0.02, 1.47) -> cotovelo (±0.42, 0.01, 1.35) -> punho (±0.63, -0.09, 1.55) -> ponta (±0.72, -0.11, 1.60)
import bpy, bmesh, math, mathutils, numpy as np, os, sys, tempfile, zipfile

sys.path.insert(0, r"D:\Planet Discover\BlenderSource\Scripts")
import fix_all_31_characters_canonical_tpose as M

ZIP_PATH = r"D:\Planet Discover\BlenderSource\Characters\L6. QUEBRADORA DE SISTEMAS.zip"
OUT_ID = "Legendary_06_RheaVoss"
OUT_FBX = r"D:\Planet Discover\Game\Assets\Resources\Models\Characters\Legendaries\Legendary_06_RheaVoss.fbx"
OUT_TEX_DIR = r"D:\Planet Discover\Game\Assets\Resources\Models\Characters\Legendaries\Textures"
OUT_BLEND = r"D:\Planet Discover\BlenderSource\Characters\RiggedAll\Legendary_06_RheaVoss_Rigged.blend"

bpy.ops.wm.read_factory_settings(use_empty=True)
with tempfile.TemporaryDirectory() as td:
    with zipfile.ZipFile(ZIP_PATH, 'r') as z:
        glbs = [n for n in z.namelist() if n.lower().endswith('.glb')]
        glbs.sort(key=lambda n: 0 if 'pbr' in n.lower() else 1)
        g = z.extract(glbs[0], td)
        bpy.ops.import_scene.gltf(filepath=g)

meshes = [o for o in bpy.data.objects if o.type == 'MESH']
bpy.ops.object.select_all(action='DESELECT')
for m in meshes: m.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1: bpy.ops.object.join()
mesh = bpy.context.active_object
mesh.name = f"{OUT_ID}_Mesh"
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# Normaliza 1.80m, pés em Z=0, centraliza tronco
V = M.get_world_coords_np(mesh)
zmin, zmax = float(V[:, 2].min()), float(V[:, 2].max())
eff_h = max(0.2, float(np.percentile(V[:, 2], 99.2)) - zmin)
scale = 1.80 / eff_h
tm = (V[:, 2] >= zmin + eff_h * 0.35) & (V[:, 2] <= zmin + eff_h * 0.72)
cx, cy = float(np.median(V[tm, 0])), float(np.median(V[tm, 1]))
Vn = np.empty_like(V, dtype=np.float32)
Vn[:, 0] = (V[:, 0] - cx) * scale
Vn[:, 1] = (V[:, 1] - cy) * scale
Vn[:, 2] = (V[:, 2] - zmin) * scale
mesh.data.vertices.foreach_set("co", Vn.ravel())
mesh.data.update()

# Pre-weld + Decimate 24k tris
bm = bmesh.new(); bm.from_mesh(mesh.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0018)
loose = [v for v in bm.verts if not v.link_faces]
if loose: bmesh.ops.delete(bm, geom=loose, context='VERTS')
bm.to_mesh(mesh.data); bm.free(); mesh.data.update()

if len(mesh.data.polygons) > 24000:
    mod = mesh.modifiers.new("DecimateClean", 'DECIMATE')
    mod.decimate_type = 'COLLAPSE'
    mod.ratio = max(0.01, 24000.0 / len(mesh.data.polygons))
    mod.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=mod.name)

for p in mesh.data.polygons: p.use_smooth = True
mesh.data.use_auto_smooth = True
mesh.data.auto_smooth_angle = math.radians(55.0)

# Vincula material limpo às texturas PBR existentes
if mesh.data.materials:
    mat = mesh.data.materials[0]
    mat.name = f"Mat_{OUT_ID}"
    mat.use_nodes = True
    nodes = mat.node_tree.nodes; links = mat.node_tree.links
    nodes.clear()
    out_n = nodes.new("ShaderNodeOutputMaterial"); bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Metallic"].default_value = 0.35; bsdf.inputs["Roughness"].default_value = 0.42
    links.new(bsdf.outputs["BSDF"], out_n.inputs["Surface"])
    alb = os.path.join(OUT_TEX_DIR, f"{OUT_ID}_albedo.png")
    nrm = os.path.join(OUT_TEX_DIR, f"{OUT_ID}_normal.png")
    if os.path.exists(alb):
        t = nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(alb, check_existing=True)
        links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    if os.path.exists(nrm):
        t = nodes.new("ShaderNodeTexImage"); im = bpy.data.images.load(nrm, check_existing=True); im.colorspace_settings.name = 'Non-Color'; t.image = im
        nm = nodes.new("ShaderNodeNormalMap"); nm.inputs["Strength"].default_value = 0.85
        links.new(t.outputs["Color"], nm.inputs["Color"]); links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])

# Importa Armature Mixamo limpa
before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=M.MIXAMO_TPOSE_FBX)
new_objs = [o for o in bpy.data.objects if o not in before]
arm = next(o for o in new_objs if o.type == 'ARMATURE')
for o in new_objs:
    if o != arm: bpy.data.objects.remove(o, do_unlink=True)
arm.name = "Armature"
bpy.context.view_layer.update()

# Encaixa cotovelo + punho + mão exatamente nas juntas reais da malha!
V = M.get_world_coords_np(mesh)
bpy.ops.object.select_all(action='DESELECT')
arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
eb = arm.data.edit_bones

canon_dirs = {}
for s in ("Left", "Right"):
    for part in ("Arm", "ForeArm", "Hand"):
        b = eb[f"mixamorig:{s}{part}"]
        canon_dirs[b.name] = (b.tail - b.head).normalized()

mwi = arm.matrix_world.inverted()
mw_inv3 = arm.matrix_world.to_3x3().inverted()

def refine_pt(p, sign, r=0.055):
    p = np.array(p, dtype=np.float64)
    for _ in range(4):
        mk = (np.linalg.norm(V - p, axis=1) < r) & (sign * V[:, 0] > 0.25)
        if mk.sum() < 8: break
        p = V[mk].mean(axis=0)
    return p

for s, sign in (("Left", 1.0), ("Right", -1.0)):
    elbow_w = refine_pt((sign * 0.42, 0.01, 1.35), sign)
    wrist_w = refine_pt((sign * 0.63, -0.09, 1.55), sign)
    tip_w   = refine_pt((sign * 0.72, -0.11, 1.60), sign, r=0.04)

    a_b = eb[f"mixamorig:{s}Arm"]
    f_b = eb[f"mixamorig:{s}ForeArm"]
    h_b = eb[f"mixamorig:{s}Hand"]

    # 1) Alinha Arm -> cotovelo rigidamente
    sh_w = arm.matrix_world @ a_b.head
    cur1 = ((arm.matrix_world @ a_b.tail) - sh_w).normalized()
    tgt1 = (mathutils.Vector(elbow_w.tolist()) - sh_w).normalized()
    R1 = (mw_inv3 @ cur1).normalized().rotation_difference((mw_inv3 @ tgt1).normalized()).to_matrix()
    M.rotate_subtree_snapshot_rigid(eb, a_b.name, a_b.head.copy(), R1)

    # 2) Alinha ForeArm -> punho rigidamente
    el_w = arm.matrix_world @ f_b.head
    cur2 = ((arm.matrix_world @ f_b.tail) - el_w).normalized()
    tgt2 = (mathutils.Vector(wrist_w.tolist()) - el_w).normalized()
    R2 = (mw_inv3 @ cur2).normalized().rotation_difference((mw_inv3 @ tgt2).normalized()).to_matrix()
    M.rotate_subtree_snapshot_rigid(eb, f_b.name, f_b.head.copy(), R2)

    # 3) Alinha Hand -> ponta dos dedos rigidamente
    wr_w = arm.matrix_world @ h_b.head
    cur3 = ((arm.matrix_world @ h_b.tail) - wr_w).normalized()
    tgt3 = (mathutils.Vector(tip_w.tolist()) - wr_w).normalized()
    R3 = (mw_inv3 @ cur3).normalized().rotation_difference((mw_inv3 @ tgt3).normalized()).to_matrix()
    M.rotate_subtree_snapshot_rigid(eb, h_b.name, h_b.head.copy(), R3)
    print(f"[RHEA FIT] {s}: elbow={np.round(elbow_w,3)} wrist={np.round(wrist_w,3)} tip={np.round(tip_w,3)}")

bpy.ops.object.mode_set(mode='OBJECT')

# Parent + skinning geodésico limpo + bake para T-Pose canônica
bpy.ops.object.select_all(action='DESELECT')
mesh.select_set(True); arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.object.parent_set(type='ARMATURE_NAME')
M.build_clean_geodesic_skinning(mesh, arm)
M.bake_to_canonical_tpose(mesh, arm, canon_dirs)

bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
bpy.ops.export_scene.fbx(
    filepath=OUT_FBX, use_selection=False, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
    bake_space_transform=False, object_types={'ARMATURE', 'MESH'}, use_mesh_modifiers=True,
    mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO',
    embed_textures=False, axis_forward='-Z', axis_up='Y',
)
M.reset_stale_human_description_in_meta(OUT_FBX)
print("[RHEA DONE] Exported cleanly:", OUT_FBX)
