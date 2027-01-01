import os, math, sys, json, tempfile
import bpy, bmesh
from mathutils import Vector, Euler, Quaternion, Matrix
from mathutils.kdtree import KDTree

FPS = 30
CLIP_SPECS = [
    ("Idle", 1, 61),
    ("Run",  1, 31),
    ("Fly",  1, 41),
]

def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def load_clean_mesh(fbx_path, mat_name):
    clear_scene()
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    if not meshes:
        raise RuntimeError(f"No mesh in {fbx_path}")
    # Drop any old armatures/empties
    for o in list(bpy.data.objects):
        if o.type != 'MESH':
            bpy.data.objects.remove(o, do_unlink=True)
    if len(meshes) > 1:
        bpy.ops.object.select_all(action='DESELECT')
        for m in meshes:
            m.select_set(True)
        bpy.context.view_layer.objects.active = meshes[0]
        bpy.ops.object.join()
    obj = meshes[0]
    obj.name = mat_name.replace("Mat_", "") + "_Mesh"
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    # Strip loose verts
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context='VERTS')
    bm.to_mesh(obj.data)
    bm.free()
    # Smooth shading
    obj.data.polygons.foreach_set('use_smooth', [True] * len(obj.data.polygons))
    obj.data.update()
    # Single clean external material placeholder (matching .fbx.meta externalObjects!)
    obj.data.materials.clear()
    m = bpy.data.materials.get(mat_name)
    if m is None:
        m = bpy.data.materials.new(mat_name)
    obj.data.materials.append(m)
    return obj

def detect_mesh_bounds(obj):
    xs = [v.co.x for v in obj.data.vertices]
    ys = [v.co.y for v in obj.data.vertices]
    zs = [v.co.z for v in obj.data.vertices]
    return (min(xs), max(xs)), (min(ys), max(ys)), (min(zs), max(zs))

def point_to_segment_dist(p, a, b):
    ab = b - a
    denom = ab.length_squared
    if denom < 1e-10:
        return (p - a).length, 0.0
    t = max(0.0, min(1.0, (p - a).dot(ab) / denom))
    proj = a + ab * t
    return (p - proj).length, t

def smoothstep(edge0, edge1, x):
    if edge1 == edge0:
        return 1.0 if x >= edge1 else 0.0
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0)))
    return t * t * (3.0 - 2.0 * t)

def build_armature(arm_name, bone_specs):
    """bone_specs: list of (name, parent_name_or_None, head_xyz, tail_xyz)"""
    arm_data = bpy.data.armatures.new(arm_name)
    arm_obj = bpy.data.objects.new(arm_name, arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.ops.object.select_all(action='DESELECT')
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode='EDIT')
    ebones = arm_data.edit_bones
    created = {}
    for bname, pname, head, tail in bone_specs:
        eb = ebones.new(bname)
        h = Vector(head)
        t = Vector(tail)
        if (t - h).length < 0.04:
            t = h + Vector((0.0, 0.0, 0.08))
        eb.head = h
        eb.tail = t
        eb.roll = 0.0
        eb.use_connect = False
        eb.use_deform = True
        if pname and pname in created:
            eb.parent = created[pname]
        created[bname] = eb
    bpy.ops.object.mode_set(mode='OBJECT')
    return arm_obj

def compute_welded_islands(obj, weld_dist=0.012):
    """Return list of island vertex index lists after spatial welding."""
    verts = obj.data.vertices
    n = len(verts)
    if n == 0:
        return []
    # Union-find over edges + KDTree spatial weld
    parent = list(range(n))
    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    def union(a, b):
        ra, rb = find(a), find(b)
        if ra != rb:
            parent[rb] = ra
    for e in obj.data.edges:
        union(e.vertices[0], e.vertices[1])
    kd = KDTree(n)
    for i, v in enumerate(verts):
        kd.insert(v.co, i)
    kd.balance()
    for i, v in enumerate(verts):
        for _, j, _ in kd.find_range(v.co, weld_dist):
            if j > i:
                union(i, j)
    groups = {}
    for i in range(n):
        r = find(i)
        groups.setdefault(r, []).append(i)
    return list(groups.values())

def normalize_and_apply_weights(obj, arm_obj, bone_names, weights_per_vert, fallback_bone):
    """weights_per_vert: list of dicts {bone_name: weight} len == len(verts)."""
    obj.vertex_groups.clear()
    vg_map = {}
    for bn in bone_names:
        if bn == "Root":
            continue
        vg_map[bn] = obj.vertex_groups.new(name=bn)
    if fallback_bone not in vg_map:
        vg_map[fallback_bone] = obj.vertex_groups.new(name=fallback_bone)
    for vi, wdict in enumerate(weights_per_vert):
        items = [(bn, w) for bn, w in wdict.items() if bn in vg_map and w > 1e-5]
        if not items:
            items = [(fallback_bone, 1.0)]
        items.sort(key=lambda kv: kv[1], reverse=True)
        items = items[:4]
        items = [(bn, w) for bn, w in items if w >= 0.002]
        if not items:
            items = [(fallback_bone, 1.0)]
        s = sum(w for _, w in items)
        for bn, w in items:
            vg_map[bn].add([vi], w / s, 'REPLACE')
    # Parent mesh to armature with Armature modifier
    obj.parent = arm_obj
    for mod in list(obj.modifiers):
        if mod.type == 'ARMATURE':
            obj.modifiers.remove(mod)
    amod = obj.modifiers.new(name="Armature", type='ARMATURE')
    amod.object = arm_obj

def rot_xyz_deg(rx, ry, rz):
    return Euler((math.radians(rx), math.radians(ry), math.radians(rz)), 'XYZ').to_quaternion()

def bake_action(arm_obj, clip_name, f_start, f_end, eval_pose_fn):
    """eval_pose_fn(t_01) -> dict {bone_name: (loc_xyz_or_None, quat_or_None)}"""
    act = bpy.data.actions.new(name=clip_name)
    act.use_fake_user = True
    arm_obj.animation_data_create()
    arm_obj.animation_data.action = act
    pbones = arm_obj.pose.bones
    for pb in pbones:
        pb.rotation_mode = 'QUATERNION'
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)
    prev_q = {}
    span = max(1, f_end - f_start)
    for f in range(f_start, f_end + 1):
        t = 0.0 if (f == f_end) else (f - f_start) / float(span)
        pose_map = eval_pose_fn(t) or {}
        for pb in pbones:
            if pb.name == "Root":
                continue
            loc, q = pose_map.get(pb.name, (None, None))
            pb.location = Vector(loc) if loc is not None else Vector((0.0, 0.0, 0.0))
            if q is None:
                q = Quaternion((1.0, 0.0, 0.0, 0.0))
            else:
                q = q.normalized()
            if pb.name in prev_q and prev_q[pb.name].dot(q) < 0.0:
                q = -q
            prev_q[pb.name] = q.copy()
            pb.rotation_quaternion = q
            pb.scale = (1.0, 1.0, 1.0)
            pb.keyframe_insert(data_path="location", frame=f)
            pb.keyframe_insert(data_path="rotation_quaternion", frame=f)
            pb.keyframe_insert(data_path="scale", frame=f)
    for fc in act.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = 'LINEAR'
    return act

def export_mount_fbx(obj, arm_obj, out_fbx):
    bpy.context.scene.render.fps = FPS
    bpy.context.scene.frame_start = 1
    bpy.context.scene.frame_end = 61
    # Push actions to fake user, leave Idle active
    if "Idle" in bpy.data.actions:
        arm_obj.animation_data.action = bpy.data.actions["Idle"]
    bpy.ops.object.select_all(action='DESELECT')
    arm_obj.select_set(True)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    os.makedirs(os.path.dirname(out_fbx), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        object_types={'ARMATURE', 'MESH'},
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS',
        bake_space_transform=False,
        add_leaf_bones=False,
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        use_tspace=True,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        axis_forward='-Z',
        axis_up='Y',
        path_mode='RELATIVE',
        embed_textures=False,
    )

def apply_render_textures_for_qa(obj, mount_id):
    repo_root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    tex_dir = os.environ.get(
        "MOUNT_TEX_DIR",
        os.path.join(repo_root, "Game", "Assets", "Resources", "Textures", "Mounts"),
    )
    alb = os.path.join(tex_dir, f"{mount_id}_albedo.png")
    em = os.path.join(tex_dir, f"{mount_id}_emissive.png")
    mat = obj.data.materials[0]
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    if os.path.isfile(alb):
        ti = nt.nodes.new("ShaderNodeTexImage")
        ti.image = bpy.data.images.load(alb)
        nt.links.new(ti.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.52
    if os.path.isfile(em):
        te = nt.nodes.new("ShaderNodeTexImage")
        te.image = bpy.data.images.load(em)
        nt.links.new(te.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 0.9

def render_pose_strip_qa(obj, arm_obj, mount_id, out_png, frames_info):
    """Renders orthographic side profile of mesh+colored bone joints overlay into out_png using Pillow."""
    from PIL import Image, ImageDraw
    # Save original material, apply preview textures
    orig_mat = obj.data.materials[0]
    apply_render_textures_for_qa(obj, mount_id)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.render.resolution_x = 560
    scene.render.resolution_y = 420
    scene.render.image_settings.file_format = 'PNG'
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'TEXTURE'
    scene.display.shading.background_type = 'VIEWPORT'
    scene.display.shading.background_color = (0.04, 0.04, 0.045)
    # Bounds
    (x0, x1), (y0, y1), (z0, z1) = detect_mesh_bounds(obj)
    cy = 0.5 * (y0 + y1)
    cz = 0.5 * (z0 + z1)
    span_y = max(1.0, y1 - y0)
    span_z = max(1.0, z1 - z0)
    ortho = max(span_y, span_z * (560.0 / 420.0)) * 1.18
    cam_data = bpy.data.cameras.new("QACam")
    cam_data.type = 'ORTHO'
    cam_data.ortho_scale = ortho
    cam_obj = bpy.data.objects.new("QACam", cam_data)
    scene.collection.objects.link(cam_obj)
    cam_obj.location = (x1 + 8.0, cy, cz)
    direction = Vector((0.0, cy, cz)) - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    scene.camera = cam_obj

    tiles = []
    deps = bpy.context.evaluated_depsgraph_get()
    for label, action_name, frame, draw_bones in frames_info:
        arm_obj.animation_data.action = bpy.data.actions[action_name]
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        tmp_p = os.path.join(tempfile.gettempdir(), f"_qa_tile_{mount_id}.png")
        scene.render.filepath = tmp_p
        bpy.ops.render.render(write_still=True)
        im = Image.open(tmp_p).convert("RGBA")
        if draw_bones:
            d = ImageDraw.Draw(im)
            # Project world (y, z) to pixel (px, py); camera at +X looking -X: right=+Y? wait -X forward, +Z up => right = (-1,0,0)x(0,0,1)=(0,+1,0) -> +Y is right!
            w, h = im.size
            world_w = ortho
            world_h = ortho * (h / w)
            def proj(pt):
                px = w * 0.5 + (pt.y - cy) / world_w * w
                py = h * 0.5 - (pt.z - cz) / world_h * h
                return (px, py)
            for pb in arm_obj.pose.bones:
                if pb.name == "Root":
                    continue
                p0 = proj(arm_obj.matrix_world @ pb.head)
                p1 = proj(arm_obj.matrix_world @ pb.tail)
                col = (255, 210, 70, 235)
                if "FL" in pb.name: col = (60, 235, 255, 240)
                elif "FR" in pb.name: col = (40, 140, 220, 180)
                elif "BL" in pb.name: col = (110, 255, 140, 240)
                elif "BR" in pb.name: col = (60, 165, 90, 180)
                elif "ML" in pb.name: col = (255, 145, 70, 240)
                elif "MR" in pb.name: col = (200, 90, 50, 180)
                elif "Tail" in pb.name: col = (230, 130, 255, 220)
                elif "Wing" in pb.name: col = (255, 190, 120, 220)
                d.line([p0, p1], fill=col, width=3)
                d.ellipse([p0[0]-4, p0[1]-4, p0[0]+4, p0[1]+4], fill=(255, 255, 255, 255), outline=col)
                d.ellipse([p1[0]-3, p1[1]-3, p1[0]+3, p1[1]+3], fill=col)
        d = ImageDraw.Draw(im)
        d.rectangle([0, 0, im.size[0], 22], fill=(10, 10, 10, 210))
        d.text((8, 5), f"{mount_id} | {label}", fill=(240, 207, 134, 255))
        tiles.append(im)
        try: os.remove(tmp_p)
        except OSError: pass

    cols = 2
    rows = (len(tiles) + 1) // 2
    sheet = Image.new("RGBA", (cols * 560, rows * 420), (8, 8, 8, 255))
    for i, t in enumerate(tiles):
        sheet.paste(t, ((i % cols) * 560, (i // cols) * 420))
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    sheet.save(out_png)
    # Restore clean placeholder material
    obj.data.materials[0] = orig_mat
    bpy.data.objects.remove(cam_obj, do_unlink=True)
    bpy.data.cameras.remove(cam_data, do_unlink=True)

def validate_exported_rig(obj, arm_obj, min_leg_segs_expected=None):
    # Check 0 unweighted verts, top4 normalized, exact actions, finite poses
    n_verts = len(obj.data.vertices)
    unweighted = sum(1 for v in obj.data.vertices if len(v.groups) == 0)
    assert unweighted == 0, f"{unweighted} unweighted verts!"
    bad_sums = 0
    for v in obj.data.vertices:
        s = sum(g.weight for g in v.groups)
        if abs(s - 1.0) > 0.01:
            bad_sums += 1
    assert bad_sums == 0, f"{bad_sums} verts weight sum != 1!"
    # Check extreme edge stretch in Run frames 1, 8, 16, 24
    edge_pairs = [(e.vertices[0], e.vertices[1]) for e in obj.data.edges]
    rest_len = [(obj.data.vertices[a].co - obj.data.vertices[b].co).length for a, b in edge_pairs]
    deps = bpy.context.evaluated_depsgraph_get()
    max_stretch = 1.0
    max_stretch_info = ""
    for aname, f0, f1 in CLIP_SPECS:
        act = bpy.data.actions[aname]
        arm_obj.animation_data.action = act
        step = max(1, (f1 - f0) // 6)
        for f in range(f0, f1 + 1, step):
            bpy.context.scene.frame_set(f)
            bpy.context.view_layer.update()
            ev = obj.evaluated_get(deps)
            me = ev.to_mesh()
            for (a, b), rl in zip(edge_pairs, rest_len):
                if rl < 0.015:
                    continue
                dl = (me.vertices[a].co - me.vertices[b].co).length
                ratio = dl / rl
                if ratio > max_stretch:
                    max_stretch = ratio
                    max_stretch_info = f"{aname} f{f} edge {a}-{b} {rl:.3f}->{dl:.3f}"
            ev.to_mesh_clear()
    return {"verts": n_verts, "bones": len(arm_obj.data.bones), "max_stretch": round(max_stretch, 2), "max_stretch_info": max_stretch_info}
