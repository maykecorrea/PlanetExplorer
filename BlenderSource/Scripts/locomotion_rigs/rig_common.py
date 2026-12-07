# Utilidades de rig/skin/animação por script (Blender 5.x). Usado por rig_monsters.py.
import bpy, bmesh, numpy as np, math, mathutils
from mathutils import Vector, Matrix, Quaternion

def reset_and_import(fbx):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx)
    ms = [o for o in bpy.data.objects if o.type == 'MESH']
    # aplica a transformação do objeto nos vértices (escala 0,09 da serpe, cilindros 8,6x da planta...): o skin do Unity
    # usa bindposes e o BakeMesh/bounds se perdem com escala de objeto sob o armature
    for o in ms:
        if o.data.users > 1: o.data = o.data.copy()
        mw = o.matrix_world.copy(); o.parent = None
        o.data.transform(mw); o.matrix_world = Matrix.Identity(4)
        if hasattr(o.data, 'update'): o.data.update()
    return ms

def world_verts(o):
    co = np.empty(len(o.data.vertices) * 3, dtype=np.float64); o.data.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
    mw = np.array(o.matrix_world)
    return (np.c_[co, np.ones(len(co))] @ mw.T)[:, :3]

def make_armature(spec, name='Armature'):
    """spec: list of (bone, head(xyz), tail(xyz), parent or None, roll_up_vector or None)."""
    arm = bpy.data.armatures.new(name); ob = bpy.data.objects.new(name, arm)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm.edit_bones
    for bname, h, t, parent, up in spec:
        b = eb.new(bname); b.head = Vector(h); b.tail = Vector(t)
        if up is not None: b.align_roll(Vector(up))
        if parent: b.parent = eb[parent]; b.use_connect = False
    bpy.ops.object.mode_set(mode='OBJECT')
    return ob

def seg_dist(P, a, b):
    a = np.asarray(a); b = np.asarray(b); ab = b - a; L2 = max(float(ab @ ab), 1e-12)
    t = np.clip(((P - a) @ ab) / L2, 0.0, 1.0)
    return np.linalg.norm(P - (a + t[:, None] * ab), axis=1)

def skin(mesh_obj, arm_obj, segs, allowed_fn, power=4.0, topk=3, smooth_iters=2):
    """segs: {bone: (head, tail)} em coordenadas de mundo. allowed_fn(P) -> {bone: bool mask}. Pesos = 1/d^p entre os
    ossos permitidos (top-k), normalizados; suavização laplaciana leve pela topologia."""
    P = world_verts(mesh_obj); n = len(P)
    names = list(segs.keys()); B = len(names)
    D = np.stack([seg_dist(P, *segs[b]) for b in names], axis=1)
    allow = allowed_fn(P)
    M = np.stack([allow.get(b, np.ones(n, bool)) for b in names], axis=1)
    W = np.where(M, 1.0 / np.maximum(D, 1e-4) ** power, 0.0)
    none = W.sum(1) == 0
    if none.any(): W[none] = 1.0 / np.maximum(D[none], 1e-4) ** power
    if topk < B:
        idx = np.argsort(-W, axis=1)[:, topk:]
        np.put_along_axis(W, idx, 0.0, axis=1)
    W /= W.sum(1, keepdims=True)
    # suavização pela malha (arestas), mantendo zeros fora do permitido
    if smooth_iters > 0:
        me = mesh_obj.data
        e = np.empty(len(me.edges) * 2, dtype=np.int64); me.edges.foreach_get('vertices', e); e = e.reshape(-1, 2)
        for _ in range(smooth_iters):
            acc = W.copy(); cnt = np.ones(n)
            np.add.at(acc, e[:, 0], W[e[:, 1]]); np.add.at(acc, e[:, 1], W[e[:, 0]])
            np.add.at(cnt, e[:, 0], 1); np.add.at(cnt, e[:, 1], 1)
            W = 0.5 * W + 0.5 * acc / cnt[:, None]
            W = np.where(M | none[:, None], W, 0.0)
            W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
    for vg in list(mesh_obj.vertex_groups): mesh_obj.vertex_groups.remove(vg)
    for j, b in enumerate(names):
        vg = mesh_obj.vertex_groups.new(name=b)
        nz = np.nonzero(W[:, j] > 0.004)[0]
        for i in nz: vg.add([int(i)], float(W[i, j]), 'REPLACE')
    mw = mesh_obj.matrix_world.copy()
    mesh_obj.parent = arm_obj
    mesh_obj.matrix_world = mw
    mod = mesh_obj.modifiers.new('Armature', 'ARMATURE'); mod.object = arm_obj
    return W

def rigid(mesh_obj, arm_obj, bone):
    for vg in list(mesh_obj.vertex_groups): mesh_obj.vertex_groups.remove(vg)
    vg = mesh_obj.vertex_groups.new(name=bone); vg.add(list(range(len(mesh_obj.data.vertices))), 1.0, 'REPLACE')
    mw = mesh_obj.matrix_world.copy(); mesh_obj.parent = arm_obj; mesh_obj.matrix_world = mw
    mod = mesh_obj.modifiers.new('Armature', 'ARMATURE'); mod.object = arm_obj

def arm_rot_to_local(arm_obj, bname, q_arm):
    """Rotação expressa nos eixos do ARMATURE (sobre a cabeça do osso) -> quaternion local do pose bone."""
    b = arm_obj.data.bones[bname]
    R = b.matrix_local.to_3x3().to_quaternion()
    return R.inverted() @ q_arm @ R

def axis_q(axis, deg):
    return Quaternion(Vector(axis).normalized(), math.radians(deg))

def make_action(arm_obj, name, frames, fps, pose_fn, loc_fn=None, loop=True):
    """pose_fn(t01) -> {bone: Quaternion em eixos do armature}; loc_fn(t01) -> {bone: Vector deslocamento em eixos do armature}.
    Loop exato (último quadro = primeiro). Cada ação vira um take no FBX."""
    sc = bpy.context.scene; sc.render.fps = fps
    act = bpy.data.actions.new(name); act.use_fake_user = True
    arm_obj.animation_data_create(); arm_obj.animation_data.action = act
    for pb in arm_obj.pose.bones: pb.rotation_mode = 'QUATERNION'
    for f in range(frames + 1):
        t = ((f % frames) if loop else f) / frames if frames > 0 else 0.0
        rots = pose_fn(t); locs = loc_fn(t) if loc_fn else {}
        for pb in arm_obj.pose.bones:
            q = rots.get(pb.name, Quaternion())
            pb.rotation_quaternion = arm_rot_to_local(arm_obj, pb.name, q)
            pb.keyframe_insert('rotation_quaternion', frame=f + 1)
            d = locs.get(pb.name)
            if d is not None:
                b = arm_obj.data.bones[pb.name]
                pb.location = b.matrix_local.to_3x3().inverted() @ Vector(d)
            else:
                pb.location = Vector()
            pb.keyframe_insert('location', frame=f + 1)
    return act

def push_actions_to_nla(arm_obj, actions):
    ad = arm_obj.animation_data
    ad.action = None
    for a in actions:
        tr = ad.nla_tracks.new(); tr.name = a.name
        st = tr.strips.new(a.name, 1, a); st.action_frame_end = a.frame_range[1]
        tr.mute = True

def export_fbx(path, arm_obj, meshes):
    # pose padrão do modelo = pose de repouso (bind); os takes carregam o movimento
    if arm_obj.animation_data: arm_obj.animation_data.action = None
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0); pb.scale = (1, 1, 1)
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action='DESELECT')
    arm_obj.select_set(True)
    for m in meshes: m.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'},
        add_leaf_bones=False, bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
        path_mode='COPY', embed_textures=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', global_scale=1.0, use_armature_deform_only=True, mesh_smooth_type='FACE')

def render_frames(arm_obj, action, out_prefix, nframes=6, view=(0.9, -1.0, 0.45), res=320):
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.render.resolution_x = res; sc.render.resolution_y = res
    sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'
    if 'qa_cam' not in bpy.data.objects:
        cam = bpy.data.objects.new('qa_cam', bpy.data.cameras.new('qa_cam')); sc.collection.objects.link(cam)
    cam = bpy.data.objects['qa_cam']; sc.camera = cam
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    pts = np.vstack([world_verts(o) for o in meshes]); c = Vector(pts.mean(0)); size = float((pts.max(0) - pts.min(0)).max())
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = size * 1.25
    dv = Vector(view).normalized(); cam.location = c + dv * size * 3; cam.data.clip_end = size * 10
    cam.rotation_euler = (-dv).to_track_quat('-Z', 'Y').to_euler()
    arm_obj.animation_data.action = action
    f0, f1 = action.frame_range
    paths = []
    for i in range(nframes):
        f = int(round(f0 + (f1 - f0) * i / nframes)); sc.frame_set(f)
        sc.render.filepath = f'{out_prefix}_{i}.png'; bpy.ops.render.render(write_still=True); paths.append(sc.render.filepath)
    return paths
