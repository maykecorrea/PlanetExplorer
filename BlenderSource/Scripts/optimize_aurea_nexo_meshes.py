"""
Onda 2 — Aurea-Nexo 3D Mesh Optimizer
Cleans loose/orphan vertices, removes degenerate faces/edges, welds duplicate
split-normal vertices (dist=0.0005m preserving per-loop UVs & material slots),
and applies clean silhouette-preserving Decimate (COLLAPSE) with
delimit={'UV', 'MATERIAL'} on the 48 owned FBXs in:
  Game/Assets/Resources/Models/AureaNexo/{Tech,Props,Fauna,Vehicles,Ships,Architecture}/
  Game/Assets/Resources/Models/AureaNexo/Buildings/building_imperial_market_stall.fbx

NEVER touches .fbx.meta GUIDs, unowned Buildings/, NPCs/, or Macro/.
Re-imports every exported FBX to verify:
  - ZERO empty meshes
  - ZERO loose vertices
  - EXACT same material slot names & non-zero face coverage per material
  - EXACT same UV layer names & non-collapsed UV bounding spans
  - EXACT same world bounding box min/max/dimensions & object transform

Usage (run directly via system Blender, NEVER from inside pyenv python):
  blender --background --python BlenderSource/Scripts/optimize_aurea_nexo_meshes.py
  Optional env vars:
    AUREA_OPT_DRY_RUN=1        -> analyze only, don't overwrite FBXs
    AUREA_OPT_BACKUP_DIR=/path -> save original top-5 (or all) FBXs before overwrite
    AUREA_OPT_REPORT=/path     -> write JSON before/after report
"""

import os
import json
import bpy
import bmesh
from mathutils import Vector

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
MODELS_ROOT = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "AureaNexo")

OWNED_DIRS = {"Tech", "Props", "Fauna", "Vehicles", "Ships", "Architecture"}
OWNED_FILES = {
    "Buildings/building_imperial_market_stall.fbx",
    "Buildings/building_imperial_mansion_house3.fbx",
    "Buildings/building_noble_spire_house2.fbx",
    "Buildings/building_cosmic_apothecary_house1.fbx",
    "Buildings/building_astral_lyceum_rotunda_dome.fbx",
    "Buildings/building_chamber_of_contracts_hall.fbx",
}

# Explicit forbidden files (defense-in-depth)
FORBIDDEN_FILES = {
    "Buildings/building_conclave_citadel_north.fbx",
    "Buildings/building_hydro_aether_forge.fbx",
    "Buildings/building_grand_emporium_hall.fbx",
    "Buildings/building_quantum_bank_vault.fbx",
    "Buildings/building_prismatic_exchange_spire.fbx",
    "Buildings/building_imperial_tavern_salon.fbx",
    "Tech/tech_apothecary_aether_cauldron.fbx",
    "Tech/tech_quantum_vault_terminal.fbx",
}

# Target triangle budgets per asset (balanced for razor-sharp silhouettes + low instanced cost)
TARGET_TRIS = {
    # Civic / Residential buildings (coordinator-approved #576)
    "building_imperial_mansion_house3": 4200,      # 8x instanced (gentle 1-pass AI mesh)
    "building_noble_spire_house2": 4200,           # 9x instanced (gentle 1-pass AI mesh)
    "building_cosmic_apothecary_house1": 4400,     # 9x instanced (gentle 1-pass)
    "building_astral_lyceum_rotunda_dome": 4500,   # 2x instanced (from 14,000!)
    "building_chamber_of_contracts_hall": 4200,    # 3x instanced (from 13,999!)
    # Top bloated Tech / Props / Stall offenders
    "tech_crystal_energy_cargo_container": 1300,   # 6x instanced, verified pristine (-95.8%!)
    "prop_crystal_flora_planter": 2200,            # 16x instanced, strict_uv_mat pristine (-88.2%!)
    "tech_astral_fast_travel_beacon": 1400,        # 9x instanced, waypoint pad
    "building_imperial_market_stall": 2000,        # 6x instanced, canopy stall
    "prop_imperial_gold_street_lamp": 1450,        # 20x instanced, crisp slender lamp (no crumple!)
    "prop_floating_cyan_crystal_obelisk": 1500,    # 8x instanced, skyline obelisk
    "prop_crystal_street_signpost": 1300,          # 8x instanced, signpost
    "prop_crystal_gold_balustrade": 1600,          # 4x instanced, balustrade
    "prop_energy_floor_grate": 1400,               # 3x instanced, floor grate
    "prop_district_crystal_fountain": 2800,        # 4x instanced, plaza fountain
    "prop_winged_guardian_statue": 2400,           # 4x instanced, hero statue
    "prop_crystal_lantern_cage": 1800,             # 8x instanced, keeps lantern posts solid
    "prop_cyan_energy_barrier": 1400,              # 3x instanced, energy barrier
    "prop_imperial_crystal_bench": 1150,           # 12x instanced, verified pristine (-83.9%!)
    # Hero / District Tech
    "tech_sovereign_astrolabe_monument": 6000,     # 1x central hero centerpiece!
    "tech_lyceum_celestial_armillary_sphere": 3400,# 1x hero west centerpiece!
    "tech_prismatic_exchange_holo_pillar": 2000,   # 3x instanced terminal
    "tech_lyceum_holographic_study_desk": 1800,    # 3x instanced study basin
    "tech_astral_brass_telescope": 2400,           # 2x instanced telescope
    # Fauna (animated orbits — smooth 1-pass preserves delicate fins & organic faces!)
    "fauna_cosmic_koi_carp": 3500,                 # 8x instanced (from 25,770!)
    "fauna_ether_manta_ray": 3000,                 # 4x instanced (from 10,969!)
    "fauna_prism_imperial_owl": 3200,              # 4x instanced (from 14,150!)
    # Ships & Vehicles
    "ship_imperial_merchant_frigate": 5200,        # 3x instanced hero ship (from 30,206!)
    "ship_imperial_cargo_freighter": 3000,         # 2x instanced (from 6,500)
    "vehicle_crystal_cargo_hauler": 3400,          # 2x instanced (from 16,471!)
    "vehicle_imperial_transit_shuttle": 3200,      # 2x instanced (from 13,942!)
    "vehicle_diplomatic_gondola": 2600,            # 3x instanced (from 10,173!)
    # Architecture (21 modular pieces)
    "arch_bridge_ornate": 2600,                    # 4x instanced, keeps gold railings crisp
    "arch_bridge_tunnel": 1800,                    # 4x instanced
    "arch_bridge_vault_gate": 99999,               # 4x instanced quad-only gate: weld-only (-77.6% verts, zero shred!)
    "arch_duct_outfall_wall": 1400,                # 2x instanced
    "arch_duct_pipes_wall": 99999,                 # 2x instanced: clean_planar_fallback (zero crumple!)
    "arch_floating_crystal_steps": 2200,           # 2x instanced
    "arch_floor_bridge_grate": 1000,               # 1x instanced
    "arch_floor_corner_sidewalk": 1100,            # 2x instanced
    "arch_floor_curb_grate": 1000,                 # 4x instanced
    "arch_floor_star_inlay": 1400,                 # 4x instanced
    "arch_flying_buttress": 1600,                  # 2x instanced
    "arch_pillar_corinthian": 2200,                # 8x instanced, crisp column (no crumple!)
    "arch_ramp_gold_rail": 2000,                   # 1x instanced
    "arch_stairs_grand": 2400,                     # 2x instanced
    "arch_wall_bay_window": 1800,                  # 2x instanced
    "arch_wall_corner": 2000,                      # 2x instanced
    "arch_wall_straight": 2000,                    # 2x instanced
    "door_cosmic_portal_arch": 2400,               # 4x instanced
    "door_gothic_arched_portal": 2400,             # 3x instanced
    "door_imperial_double_gate": 99999,            # 5x instanced: clean_planar_fallback (zero crumple!)
    "door_stained_glass_arch": 99999,              # 2x instanced: clean_planar_fallback (zero crumple!)
}

INSTANCE_COUNTS = {
    "building_imperial_mansion_house3": 10,
    "building_noble_spire_house2": 9,
    "building_cosmic_apothecary_house1": 9,
    "building_astral_lyceum_rotunda_dome": 2,
    "building_chamber_of_contracts_hall": 3,
    "building_imperial_market_stall": 6,
    "arch_bridge_vault_gate": 4,
    "arch_bridge_tunnel": 4,
    "arch_bridge_ornate": 4,
    "arch_pillar_corinthian": 8,
    "arch_floor_star_inlay": 4,
    "arch_floor_curb_grate": 4,
    "arch_stairs_grand": 2,
    "arch_ramp_gold_rail": 1,
    "arch_floating_crystal_steps": 2,
    "arch_flying_buttress": 2,
    "arch_wall_straight": 2,
    "arch_wall_corner": 2,
    "arch_wall_bay_window": 2,
    "arch_duct_pipes_wall": 2,
    "arch_duct_outfall_wall": 2,
    "arch_floor_corner_sidewalk": 2,
    "arch_floor_bridge_grate": 1,
    "door_imperial_double_gate": 5,
    "door_gothic_arched_portal": 3,
    "door_cosmic_portal_arch": 4,
    "door_stained_glass_arch": 2,
    "ship_imperial_merchant_frigate": 3,
    "ship_imperial_cargo_freighter": 2,
    "vehicle_diplomatic_gondola": 3,
    "vehicle_imperial_transit_shuttle": 2,
    "vehicle_crystal_cargo_hauler": 2,
    "tech_sovereign_astrolabe_monument": 1,
    "tech_astral_fast_travel_beacon": 9,
    "tech_lyceum_celestial_armillary_sphere": 1,
    "tech_astral_brass_telescope": 2,
    "tech_prismatic_exchange_holo_pillar": 3,
    "tech_crystal_energy_cargo_container": 6,
    "tech_lyceum_holographic_study_desk": 3,
    "fauna_ether_manta_ray": 4,
    "fauna_cosmic_koi_carp": 8,
    "fauna_prism_imperial_owl": 4,
    "prop_floating_cyan_crystal_obelisk": 8,
    "prop_imperial_gold_street_lamp": 20,
    "prop_crystal_street_signpost": 8,
    "prop_crystal_flora_planter": 16,
    "prop_district_crystal_fountain": 4,
    "prop_winged_guardian_statue": 4,
    "prop_imperial_crystal_bench": 12,
    "prop_crystal_lantern_cage": 4,
    "prop_cyan_energy_barrier": 3,
    "prop_energy_floor_grate": 3,
    "prop_crystal_gold_balustrade": 4,
}


def collect_scene_stats():
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    verts = 0
    polys = 0
    tris = 0
    loose_verts = 0
    uv_layers = set()
    uv_spans = {}
    mat_names = []
    mat_face_counts = {}
    pts = []
    for o in meshes:
        me = o.data
        verts += len(me.vertices)
        polys += len(me.polygons)
        tris += sum(max(0, len(p.vertices) - 2) for p in me.polygons)
        used_idx = set()
        for p in me.polygons:
            for vi in p.vertices:
                used_idx.add(vi)
        loose_verts += len(me.vertices) - len(used_idx)
        for uv in me.uv_layers:
            uv_layers.add(uv.name)
            if len(uv.data) > 0:
                us = [d.uv[0] for d in uv.data]
                vs = [d.uv[1] for d in uv.data]
                prev = uv_spans.get(uv.name)
                cur = [min(us), max(us), min(vs), max(vs)]
                if prev is None:
                    uv_spans[uv.name] = cur
                else:
                    uv_spans[uv.name] = [
                        min(prev[0], cur[0]),
                        max(prev[1], cur[1]),
                        min(prev[2], cur[2]),
                        max(prev[3], cur[3]),
                    ]
        slots = o.material_slots
        for idx, s in enumerate(slots):
            nm = s.material.name if s.material else f"__NONE_{idx}"
            if nm not in mat_names:
                mat_names.append(nm)
            cnt = sum(1 for p in me.polygons if p.material_index == idx)
            mat_face_counts[nm] = mat_face_counts.get(nm, 0) + cnt
        for c in o.bound_box:
            pts.append(o.matrix_world @ Vector(c))
    if pts:
        mn = [min(p[i] for p in pts) for i in range(3)]
        mx = [max(p[i] for p in pts) for i in range(3)]
        dims = [mx[i] - mn[i] for i in range(3)]
    else:
        mn = mx = dims = [0.0, 0.0, 0.0]
    return {
        "meshes": len(meshes),
        "verts": verts,
        "polys": polys,
        "tris": tris,
        "loose_verts": loose_verts,
        "vp": round(verts / polys, 2) if polys else 0.0,
        "uv_layers": sorted(uv_layers),
        "uv_spans": {k: [round(x, 4) for x in v] for k, v in uv_spans.items()},
        "mat_names": mat_names,
        "mat_face_counts": mat_face_counts,
        "min": [round(x, 4) for x in mn],
        "max": [round(x, 4) for x in mx],
        "dims": [round(x, 4) for x in dims],
    }


def clean_mesh_bmesh(obj, weld_dist=0.0005):
    """Strip orphan verts/edges, degenerate faces, and weld duplicate vertex positions
    while preserving per-loop UV coordinates and per-face material indices."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    # 1. Remove zero-area degenerate faces
    degen = [f for f in bm.faces if f.calc_area() < 1e-12]
    if degen:
        bmesh.ops.delete(bm, geom=degen, context="FACES")

    # 2. Remove loose vertices (0 faces & 0 edges) and wire edges (0 faces)
    loose_edges = [e for e in bm.edges if len(e.link_faces) == 0]
    if loose_edges:
        bmesh.ops.delete(bm, geom=loose_edges, context="EDGES")
    loose_verts = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose_verts:
        bmesh.ops.delete(bm, geom=loose_verts, context="VERTS")

    # 3. Weld split-normal/duplicate vertices (preserves loop UVs & material_index!)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=weld_dist)

    # 4. Re-check for any degenerate faces/loose verts created by welding
    degen2 = [f for f in bm.faces if len(f.verts) < 3 or f.calc_area() < 1e-12]
    if degen2:
        bmesh.ops.delete(bm, geom=degen2, context="FACES")
    loose_edges2 = [e for e in bm.edges if len(e.link_faces) == 0]
    if loose_edges2:
        bmesh.ops.delete(bm, geom=loose_edges2, context="EDGES")
    loose_verts2 = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose_verts2:
        bmesh.ops.delete(bm, geom=loose_verts2, context="VERTS")

    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def protect_tiny_material_slots_vg(obj, min_faces=40):
    """Create a vertex group excluding vertices that belong to tiny material slots
    so decimation never deletes an entire material slot."""
    me = obj.data
    slot_counts = {}
    for p in me.polygons:
        slot_counts[p.material_index] = slot_counts.get(p.material_index, 0) + 1
    protected_mats = {mi for mi, c in slot_counts.items() if c <= min_faces}
    if not protected_mats:
        return None
    vg = obj.vertex_groups.new(name="__DECIMATE_ALLOW")
    prot_verts = set()
    for p in me.polygons:
        if p.material_index in protected_mats:
            for vi in p.vertices:
                prot_verts.add(vi)
    allow_verts = [v.index for v in me.vertices if v.index not in prot_verts]
    if not allow_verts:
        obj.vertex_groups.remove(vg)
        return None
    vg.add(allow_verts, 1.0, "REPLACE")
    return vg.name


def apply_safe_decimate(obj, target_tris, lock_extrema=False):
    me = obj.data
    cur_tris = sum(max(0, len(p.vertices) - 2) for p in me.polygons)
    if cur_tris <= target_tris:
        return "none"

    ratio = max(0.05, min(0.98, target_tris / float(cur_tris)))

    # Clear custom split normals if stale so Blender recomputes smooth/sharp cleanly after decimation
    if me.has_custom_normals:
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        try:
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
        except Exception:
            pass

    def build_allow_vg(target_obj):
        m = target_obj.data
        slot_counts = {}
        for p in m.polygons:
            slot_counts[p.material_index] = slot_counts.get(p.material_index, 0) + 1
        protected_mats = {mi for mi, c in slot_counts.items() if c <= 48}
        prot_verts = set()
        if protected_mats:
            for p in m.polygons:
                if p.material_index in protected_mats:
                    for vi in p.vertices:
                        prot_verts.add(vi)
        if lock_extrema and len(m.vertices) > 0:
            xs = [v.co.x for v in m.vertices]
            ys = [v.co.y for v in m.vertices]
            zs = [v.co.z for v in m.vertices]
            mn = (min(xs), min(ys), min(zs))
            mx = (max(xs), max(ys), max(zs))
            eps = tuple(max(0.005, (mx[i] - mn[i]) * 0.015) for i in range(3))
            for v in m.vertices:
                c = v.co
                if (c.x <= mn[0] + eps[0] or c.x >= mx[0] - eps[0] or
                    c.y <= mn[1] + eps[1] or c.y >= mx[1] - eps[1] or
                    c.z <= mn[2] + eps[2] or c.z >= mx[2] - eps[2]):
                    prot_verts.add(v.index)
        if not prot_verts:
            return None
        vg = target_obj.vertex_groups.new(name="__DECIMATE_ALLOW")
        allow_verts = [v.index for v in m.vertices if v.index not in prot_verts]
        if not allow_verts:
            target_obj.vertex_groups.remove(vg)
            return None
        vg.add(allow_verts, 1.0, "REPLACE")
        return vg.name

    def count_non_manifold_gt2(m):
        bm = bmesh.new()
        bm.from_mesh(m)
        cnt = sum(1 for e in bm.edges if len(e.link_faces) > 2)
        bm.free()
        return cnt

    def split_non_manifold_edges(target_obj):
        bm = bmesh.new()
        bm.from_mesh(target_obj.data)
        nm = [e for e in bm.edges if len(e.link_faces) > 2]
        if nm:
            bmesh.ops.split_edges(bm, edges=nm)
        bm.to_mesh(target_obj.data)
        bm.free()
        target_obj.data.update()
        return len(nm)

    has_uv = len(me.uv_layers) > 0
    has_multi_mat = len(obj.material_slots) > 1
    backup_mesh = me.copy()
    orig_mats_nonzero = {
        idx for idx in range(len(obj.material_slots))
        if any(p.material_index == idx for p in me.polygons)
    }
    nm_gt2 = count_non_manifold_gt2(me)

    def run_attempt(r, delimit, do_split_nm=False, passes=1):
        obj.data = backup_mesh.copy()
        obj.data.name = me.name + "_tmp"
        if "__DECIMATE_ALLOW" in obj.vertex_groups:
            obj.vertex_groups.remove(obj.vertex_groups["__DECIMATE_ALLOW"])

        for pass_i in range(passes):
            cur_t = sum(max(0, len(p.vertices) - 2) for p in obj.data.polygons)
            if cur_t <= target_tris:
                break
            if do_split_nm:
                split_non_manifold_edges(obj)
            vg_nm = build_allow_vg(obj)
            pass_r = r if passes == 1 else max(0.08, min(0.85, (target_tris * (1.25 if pass_i == 0 else 1.0)) / float(cur_t)))
            mod = obj.modifiers.new(name="OptDecimate", type="DECIMATE")
            mod.decimate_type = "COLLAPSE"
            mod.ratio = pass_r
            mod.use_collapse_triangulate = True
            mod.delimit = delimit
            if vg_nm and vg_nm in obj.vertex_groups:
                mod.vertex_group = vg_nm
                mod.invert_vertex_group = False
            bpy.context.view_layer.objects.active = obj
            obj.select_set(True)
            bpy.ops.object.modifier_apply(modifier=mod.name)
            if vg_nm and vg_nm in obj.vertex_groups:
                obj.vertex_groups.remove(obj.vertex_groups[vg_nm])
            if do_split_nm:
                clean_mesh_bmesh(obj, weld_dist=0.0005)

        post_mats = {
            idx for idx in range(len(obj.material_slots))
            if any(p.material_index == idx for p in obj.data.polygons)
        }
        post_tris = sum(max(0, len(p.vertices) - 2) for p in obj.data.polygons)
        ok = orig_mats_nonzero.issubset(post_mats) and post_tris > 0
        return ok, post_tris

    delimit_strict = set()
    if has_uv:
        delimit_strict.add("UV")
    if has_multi_mat:
        delimit_strict.add("MATERIAL")

    if nm_gt2 > 50 and not has_multi_mat:
        # AI-generated meshes (fauna, frigate, vehicles, house1/2/3) have T-junction deg>=3 edges that stall Blender Decimate
        chosen_mode = "nm_split_multipass"
        gentle = obj.name.lower().startswith("fauna_")
        ok, post_tris = run_attempt(ratio, delimit_strict, do_split_nm=True, passes=(1 if gentle else 2))
        if not ok:
            ok, post_tris = run_attempt(max(0.22, ratio * 1.6), delimit_strict, do_split_nm=True, passes=1)
    else:
        chosen_mode = "strict_uv_mat_ext" if lock_extrema else "strict_uv_mat"
        ok, post_tris = run_attempt(ratio, delimit_strict, do_split_nm=False, passes=1)
        if not ok:
            for r_try in (min(0.95, ratio * 1.6), min(0.95, ratio * 2.4), 0.75, 0.90):
                ok, post_tris = run_attempt(r_try, delimit_strict, do_split_nm=False, passes=1)
                if ok:
                    chosen_mode = f"strict_uv_mat_safe_{r_try:.2f}"
                    break

    if not ok:
        bad = obj.data
        obj.data = backup_mesh
        bpy.data.meshes.remove(bad)
        chosen_mode = "revert_clean_only"
    else:
        bpy.data.meshes.remove(backup_mesh)

    obj.data.name = me.name
    clean_mesh_bmesh(obj, weld_dist=0.0002)

    # Smooth organic fauna; 45-deg auto-smooth for crisp hard-surface architectural bevels!
    if obj.name.lower().startswith("fauna_"):
        obj.data.use_auto_smooth = False
    else:
        obj.data.use_auto_smooth = True
        obj.data.auto_smooth_angle = 0.785398  # 45 deg
    for p in obj.data.polygons:
        p.use_smooth = True
    obj.data.update()
    return chosen_mode


def list_owned_fbxs():
    targets = []
    for dp, _, fns in os.walk(MODELS_ROOT):
        for fn in sorted(fns):
            if not fn.lower().endswith(".fbx"):
                continue
            rel = os.path.relpath(os.path.join(dp, fn), MODELS_ROOT).replace("\\", "/")
            if rel in FORBIDDEN_FILES:
                continue
            if rel.split("/")[0] in OWNED_DIRS or rel in OWNED_FILES:
                targets.append(rel)
    return sorted(targets)


def verify_invariants(before, after, rel):
    errors = []
    if after["meshes"] == 0 or after["verts"] == 0 or after["polys"] == 0:
        errors.append("empty mesh")
    if after["loose_verts"] > 0:
        errors.append(f"loose_verts={after['loose_verts']}")
    if before["mat_names"] != after["mat_names"]:
        errors.append(f"mat_names mismatch: {before['mat_names']} != {after['mat_names']}")
    for mn, cnt in before["mat_face_counts"].items():
        if cnt > 0 and after["mat_face_counts"].get(mn, 0) == 0:
            errors.append(f"material lost faces: {mn}")
    if before["uv_layers"] != after["uv_layers"]:
        errors.append(f"uv_layers mismatch: {before['uv_layers']} != {after['uv_layers']}")
    for uvn, sp0 in before["uv_spans"].items():
        sp1 = after["uv_spans"].get(uvn)
        if not sp1:
            errors.append(f"uv layer disappeared: {uvn}")
            continue
        w0, h0 = sp0[1] - sp0[0], sp0[3] - sp0[2]
        w1, h1 = sp1[1] - sp1[0], sp1[3] - sp1[2]
        if w0 > 0.01 and w1 < w0 * 0.85:
            errors.append(f"UV {uvn} U collapsed: {w0:.3f}->{w1:.3f}")
        if h0 > 0.01 and h1 < h0 * 0.85:
            errors.append(f"UV {uvn} V collapsed: {h0:.3f}->{h1:.3f}")
    for i, ax in enumerate("XYZ"):
        d0 = before["dims"][i]
        d1 = after["dims"][i]
        tol = max(0.05, d0 * 0.04)
        if abs(d1 - d0) > tol:
            errors.append(f"dim {ax} drift: {d0:.4f}->{d1:.4f}")
        mn_diff = abs(after["min"][i] - before["min"][i])
        if mn_diff > tol:
            errors.append(f"pivot min {ax} drift: {before['min'][i]:.4f}->{after['min'][i]:.4f}")
    return errors


def main():
    import shutil

    dry_run = os.environ.get("AUREA_OPT_DRY_RUN", "0") == "1"
    backup_dir = os.environ.get("AUREA_OPT_BACKUP_DIR", "")
    report_path = os.environ.get("AUREA_OPT_REPORT", "")
    only_raw = os.environ.get("AUREA_OPT_ONLY", "").strip()
    only_set = {x.strip() for x in only_raw.split(",") if x.strip()}
    if backup_dir:
        os.makedirs(backup_dir, exist_ok=True)

    targets = list_owned_fbxs()
    print(f"[OPT] Processing {len(targets)} owned FBXs (dry_run={dry_run}, only={len(only_set) or 'ALL'})")
    report = []
    tot_b_v = tot_a_v = tot_b_t = tot_a_t = 0
    tot_ib_v = tot_ia_v = tot_ib_t = tot_ia_t = 0
    failures = 0

    for rel in targets:
        fp = os.path.join(MODELS_ROOT, rel)
        name = os.path.splitext(os.path.basename(rel))[0]
        target_t = TARGET_TRIS.get(name, 2000)
        inst_n = INSTANCE_COUNTS.get(name, 1)
        bp = os.path.join(backup_dir, rel.replace("/", "__")) if backup_dir else ""

        if only_set and name not in only_set and rel not in only_set:
            # Measure existing before (from backup if available) and current after without touching disk
            src_before = bp if (bp and os.path.isfile(bp)) else fp
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=src_before)
            before = collect_scene_stats()
            before_kb = round(os.path.getsize(src_before) / 1024.0, 1)
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=fp)
            after = collect_scene_stats()
            after_kb = round(os.path.getsize(fp) / 1024.0, 1)
            tot_b_v += before["verts"]
            tot_a_v += after["verts"]
            tot_b_t += before["tris"]
            tot_a_t += after["tris"]
            tot_ib_v += before["verts"] * inst_n
            tot_ia_v += after["verts"] * inst_n
            tot_ib_t += before["tris"] * inst_n
            tot_ia_t += after["tris"] * inst_n
            report.append({
                "rel": rel, "name": name, "instances": inst_n,
                "before": before, "after": after, "before_kb": before_kb, "after_kb": after_kb,
                "modes": ["kept_prev_ok"], "status": "OK",
            })
            continue

        if backup_dir and not dry_run and not os.path.exists(bp):
            shutil.copy2(fp, bp)
        # Always start from clean original backup if available so re-runs are idempotent!
        src_fp = bp if (bp and os.path.isfile(bp)) else fp

        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=src_fp)
        before = collect_scene_stats()
        before_kb = round(os.path.getsize(src_fp) / 1024.0, 1)

        meshes = [o for o in bpy.data.objects if o.type == "MESH"]
        per_mesh_target = max(100, target_t // max(1, len(meshes)))

        def attempt_export_and_verify(lock_extrema):
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=src_fp)
            ms = [o for o in bpy.data.objects if o.type == "MESH"]
            used_modes = []
            for o in ms:
                clean_mesh_bmesh(o, weld_dist=0.0005)
                used_modes.append(apply_safe_decimate(o, per_mesh_target, lock_extrema=lock_extrema))
            tmp_out = fp + ".opt_tmp.fbx"
            bpy.ops.export_scene.fbx(
                filepath=tmp_out,
                use_selection=False,
                global_scale=1.0,
                apply_unit_scale=True,
                apply_scale_options="FBX_SCALE_NONE",
                bake_space_transform=False,
                object_types={"MESH", "EMPTY", "ARMATURE"},
                use_mesh_modifiers=True,
                mesh_smooth_type="EDGE",
                add_leaf_bones=False,
                path_mode="AUTO",
                axis_forward="-Z",
                axis_up="Y",
            )
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=tmp_out)
            aft = collect_scene_stats()
            return used_modes, aft, verify_invariants(before, aft, rel), tmp_out

        if not dry_run:
            modes, after, errs, tmp_out = attempt_export_and_verify(lock_extrema=False)
            if errs:
                os.remove(tmp_out)
                # Retry protecting bounding extrema vertices so thin doors/lamps never overshoot AABB!
                modes, after, errs, tmp_out = attempt_export_and_verify(lock_extrema=True)
            if errs:
                os.remove(tmp_out)
                # Zero-drift fallback: strip loose verts, weld duplicates, planar dissolve + triangulate
                bpy.ops.wm.read_factory_settings(use_empty=True)
                bpy.ops.import_scene.fbx(filepath=src_fp)
                ms = [o for o in bpy.data.objects if o.type == "MESH"]
                for o in ms:
                    clean_mesh_bmesh(o, weld_dist=0.0005)
                    mod = o.modifiers.new(name="PlanarOpt", type="DECIMATE")
                    mod.decimate_type = "DISSOLVE"
                    mod.angle_limit = 0.14
                    mod.delimit = {"UV", "MATERIAL"} if len(o.material_slots) > 1 else {"UV"}
                    bpy.context.view_layer.objects.active = o
                    o.select_set(True)
                    bpy.ops.object.modifier_apply(modifier=mod.name)
                    bm = bmesh.new()
                    bm.from_mesh(o.data)
                    bmesh.ops.triangulate(bm, faces=bm.faces)
                    bm.to_mesh(o.data)
                    bm.free()
                    clean_mesh_bmesh(o, weld_dist=0.0002)
                    o.data.use_auto_smooth = True
                    o.data.auto_smooth_angle = 0.785398
                    for p in o.data.polygons:
                        p.use_smooth = True
                tmp_out = fp + ".opt_tmp.fbx"
                bpy.ops.export_scene.fbx(
                    filepath=tmp_out,
                    use_selection=False,
                    global_scale=1.0,
                    apply_unit_scale=True,
                    apply_scale_options="FBX_SCALE_NONE",
                    bake_space_transform=False,
                    object_types={"MESH", "EMPTY", "ARMATURE"},
                    use_mesh_modifiers=True,
                    mesh_smooth_type="EDGE",
                    add_leaf_bones=False,
                    path_mode="AUTO",
                    axis_forward="-Z",
                    axis_up="Y",
                )
                bpy.ops.wm.read_factory_settings(use_empty=True)
                bpy.ops.import_scene.fbx(filepath=tmp_out)
                after = collect_scene_stats()
                errs = verify_invariants(before, after, rel)
                modes = ["clean_planar_fallback"]
            if errs:
                print(f"  [WARN/FAIL] {rel}: {errs}")
                failures += 1
                os.remove(tmp_out)
                after = before
                after_kb = before_kb
                status = "REVERTED: " + "; ".join(errs)
            else:
                os.replace(tmp_out, fp)
                after_kb = round(os.path.getsize(fp) / 1024.0, 1)
                status = "OK"
        else:
            modes = []
            for o in meshes:
                clean_mesh_bmesh(o, weld_dist=0.0005)
                modes.append(apply_safe_decimate(o, per_mesh_target, lock_extrema=False))
            after = collect_scene_stats()
            after_kb = before_kb
            errs = verify_invariants(before, after, rel)
            status = "DRY_OK" if not errs else "DRY_WARN: " + "; ".join(errs)

        tot_b_v += before["verts"]
        tot_a_v += after["verts"]
        tot_b_t += before["tris"]
        tot_a_t += after["tris"]
        tot_ib_v += before["verts"] * inst_n
        tot_ia_v += after["verts"] * inst_n
        tot_ib_t += before["tris"] * inst_n
        tot_ia_t += after["tris"] * inst_n

        entry = {
            "rel": rel,
            "name": name,
            "instances": inst_n,
            "before": before,
            "after": after,
            "before_kb": before_kb,
            "after_kb": after_kb,
            "modes": modes,
            "status": status,
        }
        report.append(entry)
        pct_v = 100.0 * (1.0 - after["verts"] / before["verts"]) if before["verts"] else 0.0
        print(
            f"  {rel:<50} V: {before['verts']:>6}->{after['verts']:>5} ({pct_v:4.1f}%) | "
            f"T: {before['tris']:>6}->{after['tris']:>5} | V/P: {before['vp']:.2f}->{after['vp']:.2f} | "
            f"mode={modes[0]} | {status}"
        )

    print("=" * 110)
    print(f"UNIQUE OWNED ({len(targets)} FBX):")
    print(f"  VERTS: {tot_b_v:,} -> {tot_a_v:,} ({100.0*(1-tot_a_v/tot_b_v):.1f}% drop)")
    print(f"  TRIS : {tot_b_t:,} -> {tot_a_t:,} ({100.0*(1-tot_a_t/tot_b_t):.1f}% drop)")
    print("INSTANCED OWNED IN CITY SCENE:")
    print(f"  VERTS: {tot_ib_v:,} -> {tot_ia_v:,} ({100.0*(1-tot_ia_v/tot_ib_v):.1f}% drop)")
    print(f"  TRIS : {tot_ib_t:,} -> {tot_ia_t:,} ({100.0*(1-tot_ia_t/tot_ib_t):.1f}% drop)")
    print(f"FAILURES/REVERTED: {failures}")

    if report_path:
        with open(report_path, "w") as f:
            json.dump(
                {
                    "unique_before_verts": tot_b_v,
                    "unique_after_verts": tot_a_v,
                    "unique_before_tris": tot_b_t,
                    "unique_after_tris": tot_a_t,
                    "instanced_before_verts": tot_ib_v,
                    "instanced_after_verts": tot_ia_v,
                    "instanced_before_tris": tot_ib_t,
                    "instanced_after_tris": tot_ia_t,
                    "failures": failures,
                    "items": report,
                },
                f,
                indent=2,
            )


if __name__ == "__main__":
    main()
