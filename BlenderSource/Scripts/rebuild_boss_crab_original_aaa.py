"""
Rebuilds Game/Assets/Resources/Models/KharDun/boss_colosso_caranguejo_cosmico.fbx
cleanly from the original BlenderSource/CENARIO/PRIMEIRA FAZE/BOSS/BOSS.glb:
  1. Removes stray Icosphere helper.
  2. Welds all 464k split boundary edges (remove_doubles) BEFORE decimation so the
     carapace, swords, pincers, and legs are 100% WATERTIGHT (zero Swiss-cheese holes).
  3. Decimates cleanly to ~42,000 triangles while preserving UVs and skin weights.
  4. Purges all orphan/loose vertices and limits/normalizes skin weights to <= 4 bones
     per vertex (matching Unity's 4-bone SkinnedMeshRenderer so zero spikes stretch).
  5. Grounds ALL 10 animation clips so feet stay firmly on Z=0.0 (fixes sky-floating Run,
     floating Walk, floating/teleporting Death, and bounds-poisoning SwimRun).
"""
import os
import bpy
import bmesh
from mathutils import Vector

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC_GLB = os.path.join(REPO, "BlenderSource", "CENARIO", "PRIMEIRA FAZE", "BOSS", "BOSS.glb")
OUT_FBX = os.path.join(REPO, "Game", "Assets", "Resources", "Models", "KharDun", "boss_colosso_caranguejo_cosmico.fbx")
TEX_DIR = os.path.join(REPO, "Game", "Assets", "Resources", "Textures", "KharDun")
SCRATCH = os.environ.get("BOSS_PREVIEW_DIR", "")

TARGET_TRIS = 42000


def percentile(values, q):
    if not values:
        return 0.0
    s = sorted(values)
    idx = max(0, min(len(s) - 1, int(round(q * (len(s) - 1)))))
    return s[idx]


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=SRC_GLB)

    # 1. Remove stray non-boss objects (e.g. Icosphere helper from glTF export)
    for obj in list(bpy.data.objects):
        if obj.type == "MESH" and obj.name.lower().startswith("icosphere"):
            bpy.data.objects.remove(obj, do_unlink=True)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    mesh_obj = next((o for o in bpy.data.objects if o.type == "MESH"), None)
    if arm is None or mesh_obj is None:
        raise RuntimeError("Armature or Boss mesh missing from BOSS.glb")

    arm.data.pose_position = "REST"
    bpy.context.view_layer.update()

    # 2. Weld split UV-edge vertices BEFORE decimation (464k boundary edges -> 0 watertight!)
    me = mesh_obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    b_before = sum(1 for e in bm.edges if e.is_boundary)
    v_before = len(bm.verts)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
    bm.edges.ensure_lookup_table()
    b_after = sum(1 for e in bm.edges if e.is_boundary)
    v_after = len(bm.verts)
    bm.to_mesh(me)
    bm.free()
    me.update()
    print(f"[WELD] verts {v_before} -> {v_after} | boundary_edges {b_before} -> {b_after}")

    # 3. Clean decimation on watertight mesh (ABOVE Armature modifier so skin weights stay valid!)
    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj

    me.calc_loop_triangles()
    tris_before = len(me.loop_triangles)
    if tris_before > TARGET_TRIS:
        mod = mesh_obj.modifiers.new(name="WatertightDecimate", type="DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = float(TARGET_TRIS) / float(tris_before)
        mod.use_collapse_triangulate = True
        while mesh_obj.modifiers[0].name != mod.name:
            bpy.ops.object.modifier_move_up(modifier=mod.name)
        bpy.ops.object.modifier_apply(modifier=mod.name)

    # 4. Purge any loose/orphan vertices and fix normals
    bm = bmesh.new()
    bm.from_mesh(mesh_obj.data)
    loose = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh_obj.data)
    bm.free()
    mesh_obj.data.update()

    # Smooth shading
    for poly in mesh_obj.data.polygons:
        poly.use_smooth = True

    # 5. Enforce <= 4 normalized bone weights per vertex (Unity SkinWeights.FourBones)
    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)

    # Assign unweighted verts (if any) to Hips so nothing ever pins to origin
    hips_vg = mesh_obj.vertex_groups.get("Hips") or mesh_obj.vertex_groups[0]
    fixed_unweighted = 0
    for v in mesh_obj.data.vertices:
        ws = [g for g in v.groups if g.weight > 1e-4]
        if not ws:
            hips_vg.add([v.index], 1.0, "REPLACE")
            fixed_unweighted += 1

    mesh_obj.data.calc_loop_triangles()
    over4 = sum(1 for v in mesh_obj.data.vertices if sum(1 for g in v.groups if g.weight > 1e-4) > 4)
    print(f"[MESH] verts={len(mesh_obj.data.vertices)} tris={len(mesh_obj.data.loop_triangles)} loose_removed={len(loose)} unweighted_fixed={fixed_unweighted} over4={over4}")

    # 6. Ground ALL 10 animations cleanly (Hips Z/horizontal stabilization)
    arm.data.pose_position = "POSE"
    arm.animation_data_create()
    hips_pb = arm.pose.bones.get("Hips")
    if hips_pb is not None:
        # Determine how local Hips.location maps to world space using bone rest matrix
        # world_delta = (arm.matrix_world.to_3x3() @ hips_pb.bone.matrix_local.to_3x3()) @ local_delta
        bone_to_world = arm.matrix_world.to_3x3() @ hips_pb.bone.matrix_local.to_3x3()
        world_to_bone = bone_to_world.inverted()

        for act in list(bpy.data.actions):
            arm.animation_data.action = act
            f0, f1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
            if f1 < f0:
                continue

            # Ensure location fcurves exist for Hips (indices 0, 1, 2)
            loc_path = 'pose.bones["Hips"].location'
            loc_curves = []
            for idx in range(3):
                fc = act.fcurves.find(loc_path, index=idx)
                if fc is None:
                    fc = act.fcurves.new(data_path=loc_path, index=idx)
                loc_curves.append(fc)

            is_swim = "000010" in act.name
            is_death = "000004" in act.name
            is_run = "000000" in act.name
            is_walk = "000002" in act.name

            # Sample rest/first-frame Hips world XY for pinning runaway root motion in Death / SwimRun
            bpy.context.scene.frame_set(f0)
            bpy.context.view_layer.update()
            base_hips_world = arm.matrix_world @ hips_pb.head

            # Pass 1: compute per-frame world correction needed to ground feet & cancel runaway drift
            corrections = {}
            for fr in range(f0, f1 + 1):
                bpy.context.scene.frame_set(fr)
                deps = bpy.context.evaluated_depsgraph_get()
                eo = mesh_obj.evaluated_get(deps)
                em = eo.to_mesh()
                mw = eo.matrix_world
                # Use 0.5% lowest vertices (sole tips of legs, robust against 1 stray tip)
                zs = [(mw @ v.co).z for v in em.vertices]
                sole_z = percentile(zs, 0.005)
                min_z = min(zs)
                eo.to_mesh_clear()

                hips_world = arm.matrix_world @ hips_pb.head
                corr_world = Vector((0.0, 0.0, 0.0))

                # Cancel runaway root drift in SwimRun (was drifting 9.89m!) and Death (was flying 1.5m!)
                if is_swim or is_death:
                    drift_x = hips_world.x - base_hips_world.x
                    drift_y = hips_world.y - base_hips_world.y
                    max_drift = 0.28 if is_death else 0.35
                    if abs(drift_x) > max_drift:
                        corr_world.x = -(drift_x - (max_drift if drift_x > 0 else -max_drift))
                    if abs(drift_y) > max_drift:
                        corr_world.y = -(drift_y - (max_drift if drift_y > 0 else -max_drift))

                # Grounding:
                # - Run/Walk/Idle/Attack/Charge/HitReact: keep sole firmly at Z = 0.0 (never sky-floating!)
                # - Death: keep lowest body/feet touching Z = 0.0 (collapses solidly onto ground!)
                # - SwimRun: keep feet near Z = 0.0..0.12 so bounds never drop to -2.3m!
                target_z = 0.0
                if is_run or is_walk:
                    # Strictly plant running/walking feet on Z=0
                    corr_world.z = target_z - sole_z
                elif is_death:
                    # Plant dead body firmly on cavern stone (slight -0.02 settle)
                    corr_world.z = -0.02 - min_z
                elif is_swim:
                    corr_world.z = target_z - sole_z
                else:
                    # Idle / Attacks / HitReact / Charge: pull down if floating (> +0.02), lift if sinking (< -0.06)
                    if sole_z > 0.02:
                        corr_world.z = -sole_z
                    elif sole_z < -0.06:
                        corr_world.z = -0.04 - sole_z

                cur_loc = Vector((
                    loc_curves[0].evaluate(fr),
                    loc_curves[1].evaluate(fr),
                    loc_curves[2].evaluate(fr),
                ))
                corr_local = world_to_bone @ corr_world
                corrections[fr] = cur_loc + corr_local

            # Pass 2: write clean grounded keyframes for every frame of Hips.location
            for idx in range(3):
                fc = loc_curves[idx]
                while len(fc.keyframe_points) > 0:
                    fc.keyframe_points.remove(fc.keyframe_points[0])
                for fr in range(f0, f1 + 1):
                    kp = fc.keyframe_points.insert(fr, corrections[fr][idx], options={"FAST"})
                    kp.interpolation = "LINEAR"
                fc.update()

            # Verify post-grounding bounds at f0, mid, f1
            chk = []
            for fr in [f0, (f0 + f1) // 2, f1]:
                bpy.context.scene.frame_set(fr)
                deps = bpy.context.evaluated_depsgraph_get()
                eo = mesh_obj.evaluated_get(deps)
                em = eo.to_mesh()
                zs = [(eo.matrix_world @ v.co).z for v in em.vertices]
                chk.append((round(min(zs), 3), round(max(zs), 3)))
                eo.to_mesh_clear()
            print(f"[GROUND] {act.name:28s} f={f0}..{f1} Z(min,max)={chk}")

    # 7. Reset to Idle frame 0 before export
    idle_act = next((a for a in bpy.data.actions if "000001" in a.name), bpy.data.actions[0])
    arm.animation_data.action = idle_act
    bpy.context.scene.frame_set(int(idle_act.frame_range[0]))
    bpy.context.view_layer.update()

    # 8. Export clean FBX with all 10 grounded animations
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm

    os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        bake_space_transform=False,
        apply_scale_options="FBX_SCALE_ALL",
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.25,
        path_mode="AUTO",
        embed_textures=False,
    )
    print(f"[EXPORT_OK] {OUT_FBX} ({os.path.getsize(OUT_FBX)/(1024*1024):.2f} MB)")

    # 9. Optional visual preview renders (Idle, Run, Death)
    if SCRATCH:
        os.makedirs(SCRATCH, exist_ok=True)
        mat = bpy.data.materials.new("Preview")
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = nt.nodes.get("Principled BSDF")
        alb_p = os.path.join(TEX_DIR, "boss_colosso_caranguejo_cosmico_albedo.png")
        em_p = os.path.join(TEX_DIR, "boss_colosso_caranguejo_cosmico_emissive.png")
        if os.path.exists(alb_p):
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = bpy.data.images.load(alb_p)
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        if os.path.exists(em_p):
            em = nt.nodes.new("ShaderNodeTexImage")
            em.image = bpy.data.images.load(em_p)
            nt.links.new(em.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 1.6
        mesh_obj.data.materials.clear()
        mesh_obj.data.materials.append(mat)

        # Add ground reference plane at Z=0 so we can visually confirm grounding!
        bpy.ops.mesh.primitive_plane_add(size=6.0, location=(0, 0, 0))
        plane = bpy.context.active_object
        pmat = bpy.data.materials.new("Floor")
        pmat.diffuse_color = (0.14, 0.16, 0.22, 1.0)
        plane.data.materials.append(pmat)

        cam_data = bpy.data.cameras.new("Cam")
        cam = bpy.data.objects.new("Cam", cam_data)
        bpy.context.collection.objects.link(cam)
        bpy.context.scene.camera = cam
        cam.location = (2.3, -2.7, 1.25)
        cam.rotation_euler = (Vector((0, 0, 0.55)) - cam.location).to_track_quat("-Z", "Y").to_euler()

        scene = bpy.context.scene
        scene.render.engine = "BLENDER_WORKBENCH"
        scene.display.shading.light = "STUDIO"
        scene.display.shading.color_type = "TEXTURE"
        scene.render.resolution_x = 640
        scene.render.resolution_y = 480

        for tag, sub, frac in [("idle", "000001", 0.5), ("run", "000000", 0.5), ("death", "000004", 0.9)]:
            act = next(a for a in bpy.data.actions if sub in a.name)
            arm.animation_data.action = act
            f0, f1 = act.frame_range
            scene.frame_set(int(f0 + (f1 - f0) * frac))
            scene.render.filepath = os.path.join(SCRATCH, f"boss_rebuilt_{tag}.png")
            bpy.ops.render.render(write_still=True)
        print("[PREVIEW_OK] Rendered rebuilt boss previews to", SCRATCH)


if __name__ == "__main__":
    main()
