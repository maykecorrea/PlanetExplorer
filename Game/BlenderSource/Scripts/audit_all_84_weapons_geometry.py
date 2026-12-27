#!/usr/bin/env python3
"""
Audit ALL 84 weapon & shield FBXs in Game/Assets/Resources/Models/Weapons/*.fbx
using headless Blender (4.0.2+).

Coordinate Convention Verification (empirically verified against WeaponGripCalibration.cs,
WeaponHandOrientationRules.cs, and ResolveShieldMountCalibration):
  - All 84 FBXs contain 1 mesh object with loc=(0,0,0), rot_euler=(+90, 0, 0) deg, scale=(1,1,1)
    on Blender import (FBX is right-handed Y-up; Blender adds +90 deg X to make it Z-up).
  - Blender world point: (bx, by, bz)
  - Raw FBX Y-up RH point: (fx, fy, fz) = (bx, bz, -by)
  - Unity LH local point (as seen by CharacterWeaponAttachmentController on root prefab):
      (ux, uy, uz) = (-bx, bz, -by)
    (X is negated by Unity's RH->LH FBX importer; Y is up / blade / barrel; Z is depth.)
  - Verified against:
      * w1m_t1_machadinha_mercurio:  bl_x=-0.104 -> unity_x=+0.104 (WeaponGripCalibration: +0.0985)
      * w2m_t2_machado_gelo_glacial: bl_x=-0.160 -> unity_x=+0.160 (WeaponGripCalibration: +0.1529)
      * w2r_t1_arco_ossos_primitivo: bl_x=+0.138 -> unity_x=-0.138 (WeaponGripCalibration: -0.1403)
      * wpn_ultra_meialua_runica:    bl_x=+0.192 -> unity_x=-0.192 (WeaponGripCalibration: -0.1300)
      * w1r_t3_pistolas_quanticas:   grip at -X (-0.081), barrel/top at +X (+0.229), muzzle at +Y (+0.35)
      * Triangle winding is reversed (i0, i2, i1) when building Unity-space BVHTrees so normals point outward.

Outputs JSON keyed by weapon stem (84 entries) plus anomaly summary.
"""

import argparse
import glob
import json
import math
import os
import re
import sys
from collections import deque
from datetime import datetime, timezone

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree


SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "..", ".."))
DEFAULT_WEAPONS_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "Weapons")
DEFAULT_GRIP_CS = os.path.join(REPO_ROOT, "Game", "Assets", "Scripts", "Presentation", "WeaponGripCalibration.cs")
DEFAULT_CONTROLLER_CS = os.path.join(REPO_ROOT, "Game", "Assets", "Scripts", "Presentation", "CharacterWeaponAttachmentController.cs")
DEFAULT_ITEMS_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Scripts", "Core", "Items")
DEFAULT_OUT_JSON = (
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636/scratch/weapon_audit/weapons_84_metrics.json"
)

FORCE_BACK_GREATSWORD_HILT_UP = {
    "void_greatsword",
    "wpn_t4_espada_2m",
    "w2m_t3_espada_brasa_vulcanica",
    "wpn_ultra_espada_lira",
    "wpn_leg_grao_arquiteto",
    "wpn_leg_quebradora",
    "wpn_leg_mercenario",
}

CURVED_BLADE_WATCHLIST = {
    "wpn_ultra_meialua_runica",
    "w1m_t2_espada_dente_marinho",
    "w1m_t3_katana_prisma",
    "w1m_t2_sabre_foton",
    "wpn_kael_asa_borboleta",
}

KNOWN_SHIELD_FRONT_Z = {
    # Documented in CharacterWeaponAttachmentController.ResolveShieldMountCalibration
    "eq_t4_escudo_lendario": "+Z",
}

SHIELD_BACK_WALL_EXACT_REF = {
    "esc_t1_broquel_titanio": 0.015,
    "esc_t1_escotilha_blindada": 0.032,
    "esc_t2_casco_tartaruga_viva": 0.018,
    "esc_t2_escudo_safira": 0.034,
    "esc_t3_egide_obsidiana": 0.038,
    "esc_t3_olho_observador": 0.012,
    "esc_t4_sarcofago_farao": 0.068,
    "eq_t4_escudo_lendario": 0.054,
    "eq_ultra_escudo_nacar": 0.045,
    "esc_t5_baluarte_cranio_abissal": 0.096,
    "esc_t6_baluarte_eterno": 0.012,
    "eq_escudo_do_destino": 0.036,
    "eq_shield_aegis": 0.022,
    "esc_2m_t5_monolito_runico": 0.128,
}

BACK_ARCHETYPES = {
    "BackGreatswordHiltUp",
    "BackPolearmOrHeavy",
    "BackBow",
    "BackRifle",
    "BackShield",
}


def r4(v):
    return round(float(v), 4)


def percentile(vals, q):
    if not vals:
        return 0.0
    s = sorted(vals)
    idx = (len(s) - 1) * q
    lo = int(math.floor(idx))
    hi = min(len(s) - 1, lo + 1)
    frac = idx - lo
    return s[lo] * (1.0 - frac) + s[hi] * frac


def median(vals):
    return percentile(vals, 0.5)


def parse_existing_grip_calibration(path):
    """Parse WeaponGripCalibration.cs GripCenterXZ dictionary."""
    out = {}
    if not os.path.isfile(path):
        return out
    txt = open(path, "r", encoding="utf-8").read()
    for m in re.finditer(r'\{\s*"([^"]+)"\s*,\s*new\s+Vector2\(([-\d.]+)f\s*,\s*([-\d.]+)f\)\s*\}', txt):
        out[m.group(1).lower()] = (float(m.group(2)), float(m.group(3)))
    return out


def parse_existing_shield_calibration(path):
    """Parse ResolveShieldMountCalibration from CharacterWeaponAttachmentController.cs."""
    out = {}
    if not os.path.isfile(path):
        return out
    txt = open(path, "r", encoding="utf-8").read()
    m = re.search(r"public static ShieldMountCalibration ResolveShieldMountCalibration.*?\n        \}", txt, re.S)
    if not m:
        return out
    block = m.group(0)
    for cm in re.finditer(r'case\s+"([^"]+)":\s*return\s+new\s+ShieldMountCalibration\(([^;]+)\);', block):
        stem = cm.group(1).lower()
        args = cm.group(2)
        nums = re.findall(r"([-\d.]+)f", args)
        front = "+Z" if "kiteFrontPosZ" in args else "-Z"
        if len(nums) >= 4:
            out[stem] = {
                "scaleFemale": float(nums[0]),
                "scaleMale": float(nums[1]),
                "backWallDepth": float(nums[2]),
                "forearmYOffset": float(nums[3]),
                "frontFaceSignZ": front,
            }
    return out


def parse_item_catalog_metadata(items_dir):
    """Extract weaponKind, weaponCombatCategory, twoHanded, attachToBothSides per weapon stem."""
    out = {}
    if not os.path.isdir(items_dir):
        return out
    for fp in sorted(glob.glob(os.path.join(items_dir, "*.cs"))):
        txt = open(fp, "r", encoding="utf-8").read()
        for m in re.finditer(r'Models/Weapons/([a-zA-Z0-9_]+)', txt):
            stem = m.group(1).lower()
            start = max(0, m.start() - 360)
            end = min(len(txt), m.end() + 140)
            chunk = txt[start:end]
            # Limit chunk to the closest item definition ending before next MakeGear/new ItemDefinition
            wk = re.search(r"WeaponKind\.(\w+)", chunk)
            wc = re.search(r"WeaponCombatCategory\.(\w+)", chunk)
            th = re.search(r"twoHanded:\s*(true|false)", chunk)
            bs = re.search(r"bothSides:\s*(true|false)", chunk)
            # ItemCatalog.cs style uses positional/named args
            th2 = re.search(r"IsTwoHanded\s*=\s*(true|false)", chunk)
            bs2 = re.search(r"AttachToBothSides\s*=\s*(true|false)", chunk)
            rec = {
                "sourceFile": os.path.basename(fp),
                "weaponKind": wk.group(1) if wk else None,
                "weaponCategory": wc.group(1) if wc else None,
                "twoHanded": (th.group(1) == "true") if th else ((th2.group(1) == "true") if th2 else None),
                "attachToBothSides": (bs.group(1) == "true") if bs else ((bs2.group(1) == "true") if bs2 else False),
            }
            if stem not in out or (out[stem]["twoHanded"] is None and rec["twoHanded"] is not None):
                out[stem] = rec
    return out


# Exact mirror of C# helpers in CharacterWeaponAttachmentController.cs
def cs_is_bow_path(p):
    low = p.lower()
    return ("arco" in low) or ("bow" in low)


def cs_is_long_gun_path(p):
    low = p.lower()
    return ("rifle" in low) or ("canhao" in low) or ("engenheiro" in low)


def cs_is_two_handed_or_back_path(p):
    low = p.lower()
    if "machadinha" in low:
        return False
    tokens = (
        "w2m_", "w2r_", "espada_2m", "espada_lira", "void_greatsword",
        "cajado", "staff", "lanca", "trident", "paladina_solar",
        "foice", "marreta", "totem", "machado", "axe",
        "grao_arquiteto", "quebradora", "mercenario", "corsario",
    )
    return any(t in low for t in tokens)


def cs_should_holster_on_back(stem, is_shield, item_is_two_handed=None, is_attach_to_both_sides=False):
    if is_shield:
        return True
    if is_attach_to_both_sides:
        return False
    if item_is_two_handed is not None:
        return bool(item_is_two_handed)
    return cs_is_bow_path(stem) or cs_is_long_gun_path(stem) or cs_is_two_handed_or_back_path(stem)


def is_shield_stem(stem):
    low = stem.lower()
    return ("escudo" in low) or ("shield" in low) or low.startswith("esc_")


def is_firearm_stem(stem):
    low = stem.lower()
    return ("pistola" in low) or ("rifle" in low) or ("canhao" in low) or ("engenheiro" in low)


def is_pistol_stem(stem):
    return "pistola" in stem.lower()


def is_glove_stem(stem):
    return "luva" in stem.lower()


def is_floating_relic_stem(stem):
    low = stem.lower()
    return ("grimorio" in low) or ("orbe_safira" in low) or ("gemeos" in low)


def bl_world_to_unity(p):
    """Exact Blender world (RH Z-up, +90X imported FBX) -> Unity local prefab (LH Y-up)."""
    return Vector((-p.x, p.z, -p.y))


def import_fbx_unity_mesh(filepath):
    """Import FBX and return (unity_verts, unity_tris, meta_info)."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=filepath)
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]

    verts = []
    tris = []
    mesh_infos = []
    for o in objs:
        mw = o.matrix_world
        base_idx = len(verts)
        mesh = o.data
        mesh.calc_loop_triangles()
        for v in mesh.vertices:
            verts.append(bl_world_to_unity(mw @ v.co))
        for lt in mesh.loop_triangles:
            i0, i1, i2 = lt.vertices
            # Reverse winding for RH->LH reflection so BVHTree normals point outward in Unity space
            tris.append((base_idx + i0, base_idx + i2, base_idx + i1))
        rot_deg = tuple(round(math.degrees(a), 2) for a in o.rotation_euler)
        loc = tuple(round(c, 4) for c in o.location)
        scl = tuple(round(c, 4) for c in o.scale)
        mesh_infos.append({
            "name": o.name,
            "location": loc,
            "rotationEulerDeg": rot_deg,
            "scale": scl,
            "verts": len(mesh.vertices),
            "tris": len(mesh.loop_triangles),
        })

    is_std = (
        len(objs) == 1
        and mesh_infos[0]["location"] == (0.0, 0.0, 0.0)
        and mesh_infos[0]["rotationEulerDeg"] == (90.0, 0.0, 0.0)
        and mesh_infos[0]["scale"] == (1.0, 1.0, 1.0)
    )
    return verts, tris, {
        "meshCount": len(objs),
        "vertexCount": len(verts),
        "triCount": len(tris),
        "isStandardTransform": is_std,
        "meshes": mesh_infos,
    }


def connected_components_2d(points_xz, cell_size=0.025):
    """Fast spatial-hash BFS clustering of 2D XZ points inside a horizontal Y slice."""
    if not points_xz:
        return []
    cells = {}
    for idx, (x, z) in enumerate(points_xz):
        cx = int(math.floor(x / cell_size))
        cz = int(math.floor(z / cell_size))
        cells.setdefault((cx, cz), []).append(idx)

    visited = set()
    comps = []
    for key in cells:
        if key in visited:
            continue
        q = deque([key])
        visited.add(key)
        indices = []
        while q:
            kx, kz = q.popleft()
            indices.extend(cells[(kx, kz)])
            for dx in (-1, 0, 1):
                for dz in (-1, 0, 1):
                    if dx == 0 and dz == 0:
                        continue
                    nk = (kx + dx, kz + dz)
                    if nk in cells and nk not in visited:
                        visited.add(nk)
                        q.append(nk)
        if len(indices) >= 6:
            xs = [points_xz[i][0] for i in indices]
            zs = [points_xz[i][1] for i in indices]
            minx, maxx = min(xs), max(xs)
            minz, maxz = min(zs), max(zs)
            spanx = maxx - minx
            spanz = maxz - minz
            cx = 0.5 * (minx + maxx)
            cz = 0.5 * (minz + maxz)
            comps.append({
                "count": len(indices),
                "minX": minx, "maxX": maxx, "spanX": spanx,
                "minZ": minz, "maxZ": maxz, "spanZ": spanz,
                "cx": cx, "cz": cz,
                "meanX": sum(xs) / len(xs),
                "meanZ": sum(zs) / len(zs),
                "diam": max(spanx, spanz),
                "minSpan": min(spanx, spanz),
                "area": spanx * spanz,
                "dist0": math.hypot(cx, cz),
            })
    return comps


def measure_old_style_grip_xz(verts, half_band=0.045):
    """Nearest connected component to origin in Y in [-half_band, +half_band], matching legacy tool."""
    pts = [(v.x, v.z) for v in verts if abs(v.y) <= half_band]
    comps = connected_components_2d(pts, cell_size=0.020)
    if not comps:
        return None
    comps.sort(key=lambda c: (c["dist0"] + 0.15 * max(0.0, c["diam"] - 0.10)))
    c = comps[0]
    return (r4(c["cx"]), r4(c["cz"]), r4(c["diam"]), c["count"])


def analyze_slice_handles(verts, min_y, max_y, is_firearm=False, is_bow=False, is_fan=False):
    """
    Walk horizontal Y slices (step 0.02m) and find contiguous narrow shaft/handle runs.
    Returns (grip_xyz, grip_method, grip_diam, grip_confidence, shaft_y_range).
    """
    size_y = max_y - min_y
    step = 0.020
    half_band = 0.014
    if size_y < 0.18:
        step = max(0.010, size_y / 14.0)
        half_band = step * 0.7

    # Collect per-slice components
    slices = []
    y = min_y + step * 0.5
    while y < max_y - step * 0.25:
        if is_firearm:
            # Firearm grip hangs down in -X relative to the barrel (+X)
            pts = [(v.x, v.z) for v in verts if (y - half_band) <= v.y <= (y + half_band) and v.x <= 0.06]
        else:
            pts = [(v.x, v.z) for v in verts if (y - half_band) <= v.y <= (y + half_band)]
        comps = connected_components_2d(pts, cell_size=0.022)
        if comps:
            slices.append((y, comps))
        y += step

    if is_fan:
        # War fan handle/rivet sits at the very bottom narrow base (y <= 0.02)
        cands = []
        for sy, comps in slices:
            if sy > 0.03:
                continue
            for c in comps:
                if 0.008 <= c["diam"] <= 0.075 and c["count"] >= 20:
                    score = sy * 2.0 + c["diam"] * 5.0
                    cands.append((score, sy, c))
        if cands:
            cands.sort(key=lambda t: t[0])
            _, sy, c = cands[0]
            return (c["cx"], sy, c["cz"]), "fan_handle_rivet", c["diam"], "high", (sy - 0.015, sy + 0.015)

    if is_firearm:
        # Look specifically in the grip region (-X extension, y near [-0.12, +0.16])
        cands = []
        for sy, comps in slices:
            if not (-0.15 <= sy <= min(0.18, max_y * 0.65)):
                continue
            for c in comps:
                if c["cx"] > 0.04:
                    continue
                if c["diam"] > 0.20 or c["minSpan"] < 0.008:
                    continue
                score = (
                    abs(sy) * 4.0
                    + max(0.0, c["diam"] - 0.08) * 10.0
                    + c["dist0"] * 3.0
                    + (0.5 if c["cx"] > 0.0 else 0.0)
                )
                cands.append((score, sy, c))
        if cands:
            cands.sort(key=lambda t: t[0])
            _, sy, c = cands[0]
            nb = []
            for sy2, comps2 in slices:
                if abs(sy2 - sy) <= 0.035:
                    for c2 in comps2:
                        if math.hypot(c2["cx"] - c["cx"], c2["cz"] - c["cz"]) < 0.06 and c2["diam"] <= 0.20:
                            nb.append((sy2, c2))
            if nb:
                gx = median([t[1]["cx"] for t in nb])
                gz = median([t[1]["cz"] for t in nb])
                gd = median([t[1]["diam"] for t in nb])
                return (gx, sy, gz), "firearm_grip_lower_x", gd, "high", (min(t[0] for t in nb), max(t[0] for t in nb))
        return (0.0, 0.0, 0.0), "firearm_fallback_origin", 0.0, "low", (0.0, 0.0)

    if is_bow:
        cands = []
        for sy, comps in slices:
            if abs(sy) > min(0.22, size_y * 0.22):
                continue
            for c in comps:
                if 0.015 <= c["diam"] <= 0.18:
                    score = abs(sy) * 6.0 + max(0.0, c["spanX"] - 0.06) * 8.0 + abs(c["cz"]) * 12.0 + c["spanZ"] * 4.0
                    cands.append((score, sy, c))
        if cands:
            cands.sort(key=lambda t: t[0])
            _, sy0, c0 = cands[0]
            nb = []
            for sy2, comps2 in slices:
                if abs(sy2) <= 0.08:
                    for c2 in comps2:
                        if math.hypot(c2["cx"] - c0["cx"], c2["cz"] - c0["cz"]) < 0.08 and c2["diam"] <= 0.20:
                            nb.append((sy2, c2))
            if nb:
                gx = median([t[1]["cx"] for t in nb])
                gz = median([t[1]["cz"] for t in nb])
                gd = median([t[1]["diam"] for t in nb])
                ys = [t[0] for t in nb]
                gy = 0.0 if (min(ys) <= 0.02 and max(ys) >= -0.02) else median(ys)
                return (gx, gy, gz), "bow_riser_shaft", gd, "high", (min(ys), max(ys))

    # General melee/polearm/staff/wand/chakram handle shaft detection:
    chains = []
    active = []
    for sy, comps in slices:
        max_handle_diam = 0.17 if size_y >= 1.25 else 0.13
        handle_comps = [
            c for c in comps
            if 0.010 <= c["diam"] <= max_handle_diam and c["minSpan"] >= 0.006
            and (c["diam"] / max(c["minSpan"], 1e-4)) <= 3.2
        ]
        used_comp = set()
        new_active = []
        for ch in active:
            if sy - ch["last_y"] > step * 1.8:
                chains.append(ch["items"])
                continue
            lc = ch["last_c"]
            best_i = -1
            best_d = 0.065
            for i, c in enumerate(handle_comps):
                if i in used_comp:
                    continue
                d = math.hypot(c["cx"] - lc["cx"], c["cz"] - lc["cz"])
                if d < best_d and c["diam"] <= lc["diam"] * 2.1 and lc["diam"] <= c["diam"] * 2.1:
                    best_d = d
                    best_i = i
            if best_i >= 0:
                used_comp.add(best_i)
                ch["last_y"] = sy
                ch["last_c"] = handle_comps[best_i]
                ch["items"].append((sy, handle_comps[best_i]))
                new_active.append(ch)
            else:
                chains.append(ch["items"])
        for i, c in enumerate(handle_comps):
            if i not in used_comp:
                new_active.append({"last_y": sy, "last_c": c, "items": [(sy, c)]})
        active = new_active
    for ch in active:
        chains.append(ch["items"])

    # Compute blade centerline X (rough anchor so we prefer real handle shafts over outer knuckle-bow rings)
    mid_verts = [v for v in verts if (min_y + 0.35 * size_y) <= v.y <= (min_y + 0.80 * size_y)]
    blade_ref_x = median([v.x for v in mid_verts]) if mid_verts else 0.0

    best_score = 1e9
    best_result = None
    for items in chains:
        run_len = len(items)
        if run_len < 3:
            continue
        ys = [t[0] for t in items]
        y_lo, y_hi = min(ys), max(ys)
        span_len = y_hi - y_lo
        if span_len < 0.05:
            continue
        # STRICTLY reject distal blade/tip runs (handles are never strictly above +0.20m / 45% weapon height)
        if y_lo > min(0.18, min_y + size_y * 0.45):
            continue
        xs = [t[1]["cx"] for t in items]
        zs = [t[1]["cz"] for t in items]
        diams = [t[1]["diam"] for t in items]
        med_d = median(diams)
        med_x = median(xs)
        med_z = median(zs)
        dist0 = math.hypot(med_x, med_z)

        if y_lo <= 0.0 <= y_hi:
            dist_y0 = 0.0
        else:
            dist_y0 = min(abs(y_lo), abs(y_hi))

        if 0.022 <= med_d <= 0.075:
            diam_pen = 0.0
        elif med_d < 0.022:
            diam_pen = (0.022 - med_d) * 35.0
        else:
            diam_pen = (med_d - 0.075) * 18.0

        aspects = [t[1]["diam"] / max(t[1]["minSpan"], 1e-4) for t in items]
        med_aspect = median(aspects)
        aspect_pen = max(0.0, med_aspect - 1.55) * 1.6

        len_bonus = -min(span_len, 0.35) * 4.0
        # Penalize far-away Y0 distance & off-center knuckle guards (unless weapon itself is symmetric crescent)
        pos_pen = dist_y0 * 10.0 + dist0 * 3.0
        # Light tie-breaker toward blade axis X for asymmetric knuckle bows on straight blades
        if abs(blade_ref_x) < 0.06 and abs(med_x) > 0.08:
            pos_pen += 0.9

        y_mid = 0.5 * (y_lo + y_hi)
        rel_h = (y_mid - min_y) / max(size_y, 1e-4)
        upper_pen = max(0.0, rel_h - 0.50) * 8.0

        score = diam_pen + aspect_pen + len_bonus + pos_pen + upper_pen
        if score < best_score:
            best_score = score
            lo_trim = min(y_hi, y_lo + min(0.05, span_len * 0.25))
            hi_trim = max(y_lo, y_hi - min(0.04, span_len * 0.25))
            if y_lo <= 0.0 <= y_hi:
                # Y=0 is already inside the shaft (avoid unnecessary shift toward butt cap!)
                gy = 0.0 if (lo_trim <= 0.0 <= hi_trim) else max(lo_trim, min(hi_trim, 0.0))
                local = [t for t in items if abs(t[0] - gy) <= 0.05]
            else:
                # Shaft is shifted away from Y=0 -> place grip at the closest safe point inside [lo_trim, hi_trim]
                gy = max(lo_trim, min(hi_trim, 0.0)) if dist_y0 <= 0.14 else 0.5 * (y_lo + y_hi)
                local = [t for t in items if abs(t[0] - gy) <= 0.06]
            if not local:
                local = items
            gx = median([t[1]["cx"] for t in local])
            gz = median([t[1]["cz"] for t in local])
            gd = median([t[1]["diam"] for t in local])
            conf = "high" if (run_len >= 4 and med_aspect <= 2.4) else "medium"
            best_result = ((gx, gy, gz), "shaft_run_analysis", gd, conf, (y_lo, y_hi))

    if best_result is not None:
        return best_result

    # Check if origin is wrapped inside a wide cup-hilt / ornate guard (e.g. wpn_leg_inquisidor)
    y0_pts = [(v.x, v.z) for v in verts if abs(v.y) <= 0.045]
    if y0_pts:
        xs0 = [p[0] for p in y0_pts]
        zs0 = [p[1] for p in y0_pts]
        if (max(xs0) - min(xs0)) >= 0.24 and min(xs0) < -0.05 and max(xs0) > 0.05:
            return (0.0, 0.0, 0.0), "cup_hilt_origin_centered", 0.0, "medium", (-0.045, 0.045)

    # Fallback: closest narrow component near Y=0
    old = measure_old_style_grip_xz(verts, 0.06)
    if old is not None:
        return (old[0], 0.0, old[1]), "fallback_y0_component", old[2], "low", (-0.06, 0.06)
    return (0.0, 0.0, 0.0), "fallback_origin", 0.0, "low", (0.0, 0.0)


def analyze_flatness_and_blade(verts, min_x, max_x, min_y, max_y, min_z, max_z, grip_xyz):
    """
    Analyze weapon cross-section flatness, blade centroid, curvature, and cutting edge sign.
    """
    gx, gy, gz = grip_xyz
    size_x = max_x - min_x
    size_y = max_y - min_y
    size_z = max_z - min_z

    # Sample horizontal slices across body/blade (avoiding extreme tip and extreme pommel)
    body_spans_x = []
    body_spans_z = []
    grip_spans_x = []
    grip_spans_z = []
    n_slices = 24
    spine_pts = []  # (y, x_mid, x_mean, span_x, z_mean, span_z)

    for i in range(n_slices):
        t0 = i / n_slices
        t1 = (i + 1) / n_slices
        ya = min_y + t0 * size_y
        yb = min_y + t1 * size_y
        ym = 0.5 * (ya + yb)
        sl = [v for v in verts if ya <= v.y <= yb]
        if len(sl) < 6:
            continue
        xs = [v.x for v in sl]
        zs = [v.z for v in sl]
        sx = max(xs) - min(xs)
        sz = max(zs) - min(zs)
        x_mid = 0.5 * (min(xs) + max(xs))
        x_mean = sum(xs) / len(xs)
        z_mean = sum(zs) / len(zs)
        spine_pts.append((ym, x_mid, x_mean, sx, z_mean, sz, min(xs), max(xs)))
        if 0.15 <= (t0 + t1) * 0.5 <= 0.85:
            body_spans_x.append(sx)
            body_spans_z.append(sz)
        if abs(ym - gy) <= max(0.08, size_y * 0.08):
            grip_spans_x.append(sx)
            grip_spans_z.append(sz)

    med_body_x = median(body_spans_x) if body_spans_x else size_x
    med_body_z = median(body_spans_z) if body_spans_z else size_z

    # Thin axis is the narrower axis across the weapon's main body/blade
    thin_axis = "Z" if med_body_z <= med_body_x else "X"
    if abs(med_body_z - med_body_x) < 0.008:
        thin_axis = "Z" if size_z <= size_x else "X"

    if thin_axis == "Z":
        half_thickness_body = 0.5 * med_body_z
        half_thickness_grip = 0.5 * (median(grip_spans_z) if grip_spans_z else med_body_z)
        half_thickness_overall = 0.5 * size_z
        max_half_width = 0.5 * size_x
        body_half_width = 0.5 * med_body_x
    else:
        half_thickness_body = 0.5 * med_body_x
        half_thickness_grip = 0.5 * (median(grip_spans_x) if grip_spans_x else med_body_x)
        half_thickness_overall = 0.5 * size_x
        max_half_width = 0.5 * size_z
        body_half_width = 0.5 * med_body_z

    # Upper / blade region centroid
    blade_y_lo = max(gy + 0.08, min_y + 0.42 * size_y)
    blade_y_hi = max_y - 0.03 * size_y
    blade_verts = [v for v in verts if blade_y_lo <= v.y <= blade_y_hi]
    if len(blade_verts) < 10:
        blade_verts = [v for v in verts if v.y >= min_y + 0.5 * size_y]
    if blade_verts:
        blade_cx = sum(v.x for v in blade_verts) / len(blade_verts)
        blade_cz = sum(v.z for v in blade_verts) / len(blade_verts)
        blade_xs = [v.x for v in blade_verts]
        blade_zs = [v.z for v in blade_verts]
    else:
        blade_cx = 0.5 * (min_x + max_x)
        blade_cz = 0.5 * (min_z + max_z)
        blade_xs = [min_x, max_x]
        blade_zs = [min_z, max_z]

    # Curvature analysis along X (primary flat-blade plane)
    upper_spine = [p for p in spine_pts if p[0] >= max(min_y + 0.12 * size_y, gy)]
    tip_band = [p for p in spine_pts if p[0] >= max_y - max(0.08, 0.12 * size_y)]
    low_band = [p for p in spine_pts if p[0] <= min_y + max(0.08, 0.15 * size_y)]
    mid_band = [p for p in spine_pts if (min_y + 0.35 * size_y) <= p[0] <= (min_y + 0.65 * size_y)]

    tip_x = median([p[1] for p in tip_band]) if tip_band else blade_cx
    low_x = median([p[1] for p in low_band]) if low_band else gx
    mid_x = median([p[1] for p in mid_band]) if mid_band else blade_cx
    tip_z = median([p[4] for p in tip_band]) if tip_band else blade_cz

    # Sagitta: how far the mid-blade deviates from the straight chord connecting low_band to tip_band
    sagitta_x = mid_x - 0.5 * (low_x + tip_x)
    tip_offset_x = tip_x - gx
    blade_offset_x = blade_cx - gx
    max_abs_dev_from_grip_x = max([abs(p[1] - gx) for p in spine_pts], default=0.0)
    signed_max_dev_x = 0.0
    if spine_pts:
        farthest = max(spine_pts, key=lambda p: abs(p[1] - gx))
        signed_max_dev_x = farthest[1] - gx

    # Determine curveSignX robustly:
    # - Crescent / C-curve (sagitta dominant): sign of sagitta_x
    # - Swept saber/katana (tip offset dominant): sign of tip_offset_x
    # - Require meaningful geometric deviation (>= 0.020m)
    curve_threshold = 0.020
    if abs(sagitta_x) >= 0.045:
        curve_sign_x = 1 if sagitta_x > 0 else -1
        curve_metric_x = sagitta_x
    elif abs(tip_offset_x) >= curve_threshold and abs(tip_offset_x) >= abs(sagitta_x):
        curve_sign_x = 1 if tip_offset_x > 0 else -1
        curve_metric_x = tip_offset_x
    elif abs(sagitta_x) >= curve_threshold:
        curve_sign_x = 1 if sagitta_x > 0 else -1
        curve_metric_x = sagitta_x
    elif abs(blade_offset_x) >= curve_threshold:
        curve_sign_x = 1 if blade_offset_x > 0 else -1
        curve_metric_x = blade_offset_x
    else:
        curve_sign_x = 0
        curve_metric_x = 0.0

    # Cutting edge facing direction (edgeSignX):
    # Compare thickness along Z between the -X edge band and +X edge band of blade_verts.
    # The thinner/sharper side is the cutting edge! For curved blades, break ties by outer curve or blade offset.
    edge_sign_x = 0
    edge_thickness_neg_x = None
    edge_thickness_pos_x = None
    bmin_x, bmax_x = min(blade_xs), max(blade_xs)
    bspan_x = bmax_x - bmin_x
    if thin_axis == "Z" and bspan_x >= 0.025 and len(blade_verts) >= 24:
        neg_band = [v.z for v in blade_verts if v.x <= bmin_x + 0.22 * bspan_x]
        pos_band = [v.z for v in blade_verts if v.x >= bmax_x - 0.22 * bspan_x]
        if len(neg_band) >= 6 and len(pos_band) >= 6:
            th_neg = percentile(neg_band, 0.90) - percentile(neg_band, 0.10)
            th_pos = percentile(pos_band, 0.90) - percentile(pos_band, 0.10)
            edge_thickness_neg_x = r4(th_neg)
            edge_thickness_pos_x = r4(th_pos)
            # Only trust sharpness ratio if meaningful (> 12% difference)
            if th_neg < th_pos * 0.88:
                edge_sign_x = -1
            elif th_pos < th_neg * 0.88:
                edge_sign_x = 1
    if edge_sign_x == 0:
        if curve_sign_x != 0:
            edge_sign_x = curve_sign_x
        elif abs(blade_offset_x) > 0.03:
            edge_sign_x = 1 if blade_offset_x > 0 else -1

    # 5-point spine profile summary along Y for downstream visual checks
    spine_summary = []
    for frac in (0.10, 0.30, 0.50, 0.70, 0.90):
        yt = min_y + frac * size_y
        if spine_pts:
            p = min(spine_pts, key=lambda s: abs(s[0] - yt))
            spine_summary.append([r4(p[0]), r4(p[1]), r4(p[3]), r4(p[5])])

    return {
        "thinAxis": thin_axis,
        "halfThickness": r4(half_thickness_body),
        "halfThicknessGrip": r4(half_thickness_grip),
        "halfThicknessOverall": r4(half_thickness_overall),
        "maxHalfWidth": r4(max_half_width),
        "bodyHalfWidth": r4(body_half_width),
        "flatnessRatio": r4(half_thickness_body / max(max_half_width, 1e-4)),
        "bladeCenterX": r4(blade_cx),
        "bladeCenterZ": r4(blade_cz),
        "bladeTipX": r4(tip_x),
        "bladeTipZ": r4(tip_z),
        "midBladeX": r4(mid_x),
        "lowBladeX": r4(low_x),
        "curveSignX": curve_sign_x,
        "curveMetricX": r4(curve_metric_x),
        "sagittaX": r4(sagitta_x),
        "tipOffsetFromGripX": r4(tip_offset_x),
        "bladeOffsetFromGripX": r4(blade_offset_x),
        "maxSpineOffsetFromGripX": r4(signed_max_dev_x),
        "edgeSignX": edge_sign_x,
        "edgeThicknessNegX": edge_thickness_neg_x,
        "edgeThicknessPosX": edge_thickness_pos_x,
        "spineProfileY_X_W_D": spine_summary,
    }


def analyze_shield_raycast(stem, verts, tris, min_y, max_y, existing_shield_cal):
    """
    Raycast shield mesh in Unity space from both +Z and -Z faces to measure:
      - frontFaceSignZ ("+Z" or "-Z")
      - backWallDepth (solid rear wall depth inside any protruding leather/metal straps)
      - strapProtrusionDepth (outermost rear strap depth)
      - cross-validation against ResolveShieldMountCalibration
    """
    bvh = BVHTree.FromPolygons(verts, tris, all_triangles=True)
    # Central dense grid around forearm/boss zone + broader face grid
    ys = [0.0 + dy for dy in (-0.14, -0.10, -0.06, -0.02, 0.02, 0.06, 0.10, 0.14)]
    xs = [-0.14, -0.10, -0.06, -0.02, 0.02, 0.06, 0.10, 0.14]

    def sample_side(sign):
        """Cast rays from z = sign * 3.0 inward along -sign * Z. Collect first hit AND all hits."""
        first_depths = []
        second_depths = []  # hit behind strap/hollow if any
        all_hit_depths = []
        hit_count = 0
        double_hit_count = 0
        z_start = sign * 3.0
        direction = Vector((0.0, 0.0, -sign))
        for x in xs:
            for y in ys:
                if y < min_y * 0.92 or y > max_y * 0.92:
                    continue
                origin = Vector((x, y, z_start))
                hits = []
                cur = origin
                for _ in range(8):
                    loc, norm, idx, dist = bvh.ray_cast(cur, direction, 6.0)
                    if loc is None:
                        break
                    hits.append(loc.z * sign)  # positive distance toward `sign` face from Z=0
                    cur = loc + direction * 0.002
                if hits:
                    hit_count += 1
                    first_depths.append(hits[0])
                    all_hit_depths.extend(hits)
                    if len(hits) >= 2:
                        # Detect thin strap -> gap (>= 1.2cm) -> solid back wall
                        for k in range(len(hits) - 1):
                            if hits[k] - hits[k + 1] >= 0.015:
                                second_depths.append(hits[k + 1])
                                double_hit_count += 1
                                break
        if not first_depths:
            return {
                "hits": 0, "doubleHits": 0, "p10": 0.0, "p25": 0.0, "p50": 0.0,
                "p75": 0.0, "p90": 0.0, "max": 0.0, "spread": 0.0, "wallBehindStrapP50": 0.0,
            }
        return {
            "hits": hit_count,
            "doubleHits": double_hit_count,
            "p10": r4(percentile(first_depths, 0.10)),
            "p25": r4(percentile(first_depths, 0.25)),
            "p50": r4(percentile(first_depths, 0.50)),
            "p75": r4(percentile(first_depths, 0.75)),
            "p90": r4(percentile(first_depths, 0.90)),
            "max": r4(max(first_depths)),
            "spread": r4(percentile(first_depths, 0.90) - percentile(first_depths, 0.10)),
            "wallBehindStrapP50": r4(median(second_depths)) if second_depths else r4(percentile(first_depths, 0.50)),
        }

    # Also sample vertex density and outer relief on +Z vs -Z half (ornamented front vs plain/strap back)
    pos_verts = [v for v in verts if v.z > 0.005]
    neg_verts = [v for v in verts if v.z < -0.005]
    pos_mean_r = sum(v.z for v in pos_verts) / len(pos_verts) if pos_verts else 0.0
    neg_mean_r = sum(-v.z for v in neg_verts) / len(neg_verts) if neg_verts else 0.0

    # Broad face sampling (beyond central strap area) to distinguish smooth domed front vs recessed back
    bxs = [i * 0.06 for i in range(-4, 5)]
    bys = [i * 0.06 for i in range(-4, 5)]
    broad_pos = []
    broad_neg = []
    for x in bxs:
        for y in bys:
            lp, _, _, _ = bvh.ray_cast(Vector((x, y, 3.0)), Vector((0.0, 0.0, -1.0)), 6.0)
            ln, _, _, _ = bvh.ray_cast(Vector((x, y, -3.0)), Vector((0.0, 0.0, 1.0)), 6.0)
            if lp is not None:
                broad_pos.append(lp.z)
            if ln is not None:
                broad_neg.append(-ln.z)

    pos_stats = sample_side(+1.0)
    neg_stats = sample_side(-1.0)

    # Heuristic for frontFaceSignZ:
    # Check documented override first, else use vertex density + central dome protrusion + strap detection.
    # Back side typically has a strap loop right across the center (high doubleHits / protruding peak above flat wall).
    pos_strap_score = pos_stats["doubleHits"] + (10 if pos_stats["p90"] - pos_stats["p25"] > 0.055 else 0)
    neg_strap_score = neg_stats["doubleHits"] + (10 if neg_stats["p90"] - neg_stats["p25"] > 0.055 else 0)
    broad_pos_p50 = percentile(broad_pos, 0.50) if broad_pos else 0.0
    broad_neg_p50 = percentile(broad_neg, 0.50) if broad_neg else 0.0

    front_heuristic_score_pos = (
        (neg_strap_score - pos_strap_score) * 0.4
        + (broad_pos_p50 - broad_neg_p50) * 40.0
        + (len(pos_verts) - len(neg_verts)) / max(len(verts), 1) * 12.0
    )
    inferred_front = "+Z" if front_heuristic_score_pos > 0.5 else "-Z"
    low = stem.lower()
    existing = existing_shield_cal.get(low)
    front_sign = KNOWN_SHIELD_FRONT_Z.get(low, existing["frontFaceSignZ"] if existing else inferred_front)
    back_side = neg_stats if front_sign == "+Z" else pos_stats
    front_side = pos_stats if front_sign == "+Z" else neg_stats
    back_broad = broad_neg if front_sign == "+Z" else broad_pos

    # Solid back wall depth measurement (single-hit from back side over forearm/shield body band,
    # avoiding multi-hit bleed-through to the front face).
    back_sign = -1.0 if front_sign == "+Z" else 1.0
    back_band = []
    for xi in range(-10, 11):
        for yi in range(-10, 11):
            x = xi * 0.022
            y = yi * 0.022
            if abs(x) > 0.18 or abs(y) > 0.22:
                continue
            loc, _, _, _ = bvh.ray_cast(Vector((x, y, back_sign * 3.0)), Vector((0.0, 0.0, -back_sign)), 6.0)
            if loc is not None:
                back_band.append(loc.z * back_sign)
    back_wall_p25 = percentile(back_band, 0.25) if back_band else back_side["p25"]
    back_wall_p50 = percentile(back_band, 0.50) if back_band else back_side["p50"]
    back_wall_p75 = percentile(back_band, 0.75) if back_band else back_side["p75"]
    measured_back_wall = max(0.010, back_wall_p50)
    broad_wall_p50 = max(0.010, percentile(back_broad, 0.50)) if back_broad else measured_back_wall

    existing_bw = existing["backWallDepth"] if existing else None
    bw_diff = r4(measured_back_wall - existing_bw) if existing_bw is not None else None
    front_disagrees_with_heuristic = (inferred_front != front_sign)

    return {
        "frontFaceSignZ": front_sign,
        "inferredFrontFaceSignZ": inferred_front,
        "frontHeuristicDisagrees": front_disagrees_with_heuristic,
        "frontHeuristicScorePosZ": r4(front_heuristic_score_pos),
        "backWallDepth": r4(measured_back_wall),
        "backWallDepthP25": r4(back_wall_p25),
        "backWallDepthP50": r4(back_wall_p50),
        "backWallDepthP75": r4(back_wall_p75),
        "backWallDepthBroadP50": r4(broad_wall_p50),
        "backStrapMaxDepth": r4(max(back_band) if back_band else back_side["max"]),
        "frontFaceMaxProtrusion": r4(front_side["max"]),
        "frontFaceP50": r4(front_side["p50"]),
        "posZVertCount": len(pos_verts),
        "negZVertCount": len(neg_verts),
        "posZMeanDepth": r4(pos_mean_r),
        "negZMeanDepth": r4(neg_mean_r),
        "posZRaycast": pos_stats,
        "negZRaycast": neg_stats,
        "existingCalibratedBackWallDepth": existing_bw,
        "existingCalibratedFrontFaceSignZ": existing["frontFaceSignZ"] if existing else None,
        "backWallDeltaVsExisting": bw_diff,
        "missingFromExistingShieldTable": existing is None,
    }


def analyze_firearm(verts, min_x, max_x, min_y, max_y, grip_xyz):
    """Verify firearm barrel (+Y), slide/top (+X), and grip/stock (-X) convention."""
    # Split Y into grip/rear half and barrel/front half
    barrel_verts = [v for v in verts if v.y >= max_y * 0.45]
    rear_verts = [v for v in verts if v.y <= 0.08]
    barrel_x_mean = sum(v.x for v in barrel_verts) / len(barrel_verts) if barrel_verts else 0.0
    rear_min_x = min((v.x for v in rear_verts), default=0.0)
    rear_max_x = max((v.x for v in rear_verts), default=0.0)
    barrel_min_x = min((v.x for v in barrel_verts), default=0.0)
    barrel_max_x = max((v.x for v in barrel_verts), default=0.0)

    # Expected per WeaponHandOrientationRules.cs:
    # barrel along +Y (max_y > |min_y|), slide/top in +X (barrel_x_mean > 0 or barrel_max_x > |barrel_min_x|),
    # grip/stock descending toward -X (rear_min_x < barrel_min_x - 0.02 OR rear_min_x < -0.02).
    barrel_is_pos_y = max_y > abs(min_y) * 1.15
    top_is_pos_x = barrel_x_mean >= -0.01 and barrel_max_x > abs(barrel_min_x) * 0.85
    grip_is_neg_x = rear_min_x < -0.015 or (rear_min_x < barrel_min_x - 0.025)
    inverted_x = (barrel_x_mean < -0.03) and (rear_max_x > 0.03)
    return {
        "barrelIsPosY": barrel_is_pos_y,
        "topIsPosX": top_is_pos_x,
        "gripIsNegX": grip_is_neg_x,
        "invertedTopBottomX": inverted_x,
        "barrelMeanX": r4(barrel_x_mean),
        "barrelXRange": [r4(barrel_min_x), r4(barrel_max_x)],
        "rearXRange": [r4(rear_min_x), r4(rear_max_x)],
    }


def analyze_bow(verts, min_y, max_y, grip_xyz):
    """Measure bow limb tips and curve direction (front belly should point toward -X Unity)."""
    size_y = max_y - min_y
    upper_tip_verts = [v for v in verts if v.y >= max_y - max(0.06, 0.08 * size_y)]
    lower_tip_verts = [v for v in verts if v.y <= min_y + max(0.06, 0.08 * size_y)]
    upper_tip_x = median([v.x for v in upper_tip_verts]) if upper_tip_verts else 0.0
    lower_tip_x = median([v.x for v in lower_tip_verts]) if lower_tip_verts else 0.0
    tips_mean_x = 0.5 * (upper_tip_x + lower_tip_x)
    # Relative to riser grip X: if tips are at +X of riser, the bow belly curves forward toward -X!
    bow_front_sign_x = -1 if tips_mean_x > grip_xyz[0] + 0.03 else (1 if tips_mean_x < grip_xyz[0] - 0.03 else 0)
    return {
        "riserGripXYZ": [r4(grip_xyz[0]), r4(grip_xyz[1]), r4(grip_xyz[2])],
        "upperTipX": r4(upper_tip_x),
        "lowerTipX": r4(lower_tip_x),
        "bowFrontSignX": bow_front_sign_x,
        "matchesExpectedNegXFront": bow_front_sign_x == -1,
    }


def check_upside_down(stem, verts, min_y, max_y, is_shield, is_floating, is_glove, is_bow, is_firearm):
    """Detect potentially upside-down FBXs (head/blade/barrel pointing toward -Y instead of +Y)."""
    if is_shield or is_floating or is_glove or is_bow:
        return False, "exempt"
    size_y = max_y - min_y
    if size_y < 0.05:
        return False, "tiny"
    # Symmetry check (chakram/crescent)
    if "meialua" in stem.lower():
        return False, "symmetric_crescent"

    upper_verts = [v for v in verts if v.y > 0.0]
    lower_verts = [v for v in verts if v.y < 0.0]
    len_above = max_y
    len_below = abs(min_y)

    # Check max lateral width in top 35% vs bottom 35%
    top_slice = [v for v in verts if v.y >= max_y - 0.35 * size_y]
    bot_slice = [v for v in verts if v.y <= min_y + 0.35 * size_y]
    top_w = max([math.hypot(v.x, v.z) for v in top_slice], default=0.0)
    bot_w = max([math.hypot(v.x, v.z) for v in bot_slice], default=0.0)

    if len_below > max(len_above * 1.35, len_above + 0.08):
        return True, f"longer_below_origin (minY={min_y:.3f}, maxY={max_y:.3f})"
    if is_firearm and not (max_y > len_below * 1.10):
        return True, f"firearm_rear_longer_than_barrel (minY={min_y:.3f}, maxY={max_y:.3f})"
    if any(k in stem.lower() for k in ("maca", "marreta", "martelo", "machado", "totem", "foice", "cajado")):
        if bot_w > top_w * 1.45 and len_below > 0.15:
            return True, f"heavy_head_at_bottom (botW={bot_w:.3f}, topW={top_w:.3f})"
    return False, f"ok (ratio_above={len_above/max(size_y,1e-4):.2f}, topW={top_w:.3f}, botW={bot_w:.3f}, nUp={len(upper_verts)}, nDn={len(lower_verts)})"


def classify_holster_archetype(stem, curve_sign_x, total_length, is_shield, is_bow, is_firearm, is_glove, is_floating, cat_meta):
    """
    Classify into EXACTLY one of the 12 official holster archetypes:
      HipSword, HipCurvedBlade, HipDagger, HipAxeOrMace, HipPistol, HipFanOrWand,
      BackGreatswordHiltUp, BackPolearmOrHeavy, BackBow, BackRifle, BackShield,
      NoHolsterFloatingOrGlove
    """
    low = stem.lower()

    if is_glove or is_floating:
        return "NoHolsterFloatingOrGlove"
    if is_shield:
        return "BackShield"
    if low in FORCE_BACK_GREATSWORD_HILT_UP:
        return "BackGreatswordHiltUp"
    if is_bow:
        return "BackBow"
    if is_firearm:
        if is_pistol_stem(low):
            return "HipPistol"
        return "BackRifle"

    # Explicit 2H polearms / axes / hammers / scythes / staves / tridents / totems
    if (
        low.startswith("w2m_")
        or low.startswith("w2r_")
        or any(k in low for k in (
            "cajado", "staff", "lanca", "trident", "paladina_solar",
            "foice", "marreta", "martelo", "totem", "corsario",
        ))
        or ("machado" in low and "machadinha" not in low)
    ):
        return "BackPolearmOrHeavy"

    # 1H items
    if "adaga" in low:
        return "HipDagger"
    if "machadinha" in low or "maca" in low:
        return "HipAxeOrMace"
    if "leque" in low or "varinha" in low or "wand" in low:
        return "HipFanOrWand"

    # Curved 1H blades / chakram / whip-blade / curved katana/saber
    if (
        "meialua" in low
        or "sabre" in low
        or "katana" in low
        or "dente_marinho" in low
        or "hibrida" in low
        or (curve_sign_x != 0 and ("espada" in low or "lamina" in low))
    ):
        return "HipCurvedBlade"

    # Default 1H sword / rapier / blade
    return "HipSword"


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--weapons-dir", default=DEFAULT_WEAPONS_DIR)
    parser.add_argument("--out", default=DEFAULT_OUT_JSON)
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])

    fbx_paths = sorted(glob.glob(os.path.join(args.weapons_dir, "*.fbx")))
    if not fbx_paths:
        raise RuntimeError(f"No FBX files found in {args.weapons_dir}")

    existing_grips = parse_existing_grip_calibration(DEFAULT_GRIP_CS)
    existing_shields = parse_existing_shield_calibration(DEFAULT_CONTROLLER_CS)
    item_meta = parse_item_catalog_metadata(DEFAULT_ITEMS_DIR)

    print(f"[audit] Found {len(fbx_paths)} FBX files | {len(existing_grips)} existing grips | {len(existing_shields)} existing shields | {len(item_meta)} catalog entries")

    weapons_out = {}
    anomalies = {
        "gripYOver4cm": [],
        "gripXOver15mm": [],
        "gripZOver15mm": [],
        "curvedBlades": [],
        "curvedWatchlist": {},
        "missingFromShieldTable": [],
        "shieldFrontDisagreements": [],
        "shieldBackWallDeltaOver2cm": [],
        "possiblyUpsideDown": [],
        "firearmInvertedX": [],
        "bowFrontNotNegX": [],
        "holsterVsShouldHolsterOnBackPathOnlyMismatch": [],
        "holsterVsShouldHolsterOnBackCatalogMismatch": [],
        "nonStandardTransforms": [],
        "largeGripDeltaVsExisting": [],
    }

    for idx, fp in enumerate(fbx_paths, 1):
        stem = os.path.splitext(os.path.basename(fp))[0]
        low = stem.lower()
        verts, tris, mesh_meta = import_fbx_unity_mesh(fp)

        xs = [v.x for v in verts]
        ys = [v.y for v in verts]
        zs = [v.z for v in verts]
        min_x, max_x = min(xs), max(xs)
        min_y, max_y = min(ys), max(ys)
        min_z, max_z = min(zs), max(zs)
        size_x = max_x - min_x
        size_y = max_y - min_y
        size_z = max_z - min_z
        center_local = [r4(0.5 * (min_x + max_x)), r4(0.5 * (min_y + max_y)), r4(0.5 * (min_z + max_z))]

        shield_flag = is_shield_stem(low)
        bow_flag = (not shield_flag) and cs_is_bow_path(low)
        firearm_flag = is_firearm_stem(low)
        glove_flag = is_glove_stem(low)
        floating_flag = is_floating_relic_stem(low)
        fan_flag = "leque" in low

        # True 3D grip center
        if shield_flag or floating_flag or glove_flag:
            grip_xyz = (0.0, 0.0, 0.0)
            grip_method = "mount_origin_exempt"
            grip_diam = 0.0
            grip_conf = "exempt"
            shaft_yrange = (0.0, 0.0)
        else:
            grip_xyz, grip_method, grip_diam, grip_conf, shaft_yrange = analyze_slice_handles(
                verts, min_y, max_y, is_firearm=firearm_flag, is_bow=bow_flag, is_fan=fan_flag
            )
        old_style = measure_old_style_grip_xz(verts, 0.045)
        existing_xz = existing_grips.get(low)
        delta_vs_existing = None
        if existing_xz is not None and not (shield_flag or floating_flag or glove_flag):
            dx = grip_xyz[0] - existing_xz[0]
            dz = grip_xyz[2] - existing_xz[1]
            delta_vs_existing = {
                "existingX": r4(existing_xz[0]),
                "existingZ": r4(existing_xz[1]),
                "deltaX": r4(dx),
                "deltaZ": r4(dz),
                "distXZ": r4(math.hypot(dx, dz)),
            }

        # Flatness & blade profile
        profile = analyze_flatness_and_blade(verts, min_x, max_x, min_y, max_y, min_z, max_z, grip_xyz)

        # Category-specific analyses
        shield_info = analyze_shield_raycast(stem, verts, tris, min_y, max_y, existing_shields) if shield_flag else None
        firearm_info = analyze_firearm(verts, min_x, max_x, min_y, max_y, grip_xyz) if firearm_flag else None
        bow_info = analyze_bow(verts, min_y, max_y, grip_xyz) if bow_flag else None

        # Upside-down check
        upside_down, upside_reason = check_upside_down(
            stem, verts, min_y, max_y, shield_flag, floating_flag, glove_flag, bow_flag, firearm_flag
        )

        # Catalog info & holster classification
        cat = item_meta.get(low)
        archetype = classify_holster_archetype(
            stem, profile["curveSignX"], size_y,
            shield_flag, bow_flag, firearm_flag, glove_flag, floating_flag, cat
        )
        is_back_arch = archetype in BACK_ARCHETYPES
        cs_back_path_only = cs_should_holster_on_back(stem, shield_flag, None, False)
        cs_back_catalog = cs_should_holster_on_back(
            stem, shield_flag,
            cat["twoHanded"] if cat else None,
            cat["attachToBothSides"] if cat else False,
        )

        # Flags
        flag_gy = (not (shield_flag or floating_flag or glove_flag)) and abs(grip_xyz[1]) > 0.04
        flag_gx = (not (shield_flag or floating_flag or glove_flag)) and abs(grip_xyz[0]) > 0.015
        flag_gz = (not (shield_flag or floating_flag or glove_flag)) and abs(grip_xyz[2]) > 0.015

        entry = {
            "stem": stem,
            "file": os.path.basename(fp),
            "meshMeta": mesh_meta,
            "catalogMeta": cat,
            "bounds": {
                "minX": r4(min_x), "maxX": r4(max_x),
                "minY": r4(min_y), "maxY": r4(max_y),
                "minZ": r4(min_z), "maxZ": r4(max_z),
                "sizeX": r4(size_x), "sizeY": r4(size_y), "sizeZ": r4(size_z),
                "totalLength": r4(size_y),
                "centerLocal": center_local,
            },
            "profile": profile,
            "grip": {
                "gripX": r4(grip_xyz[0]),
                "gripY": r4(grip_xyz[1]),
                "gripZ": r4(grip_xyz[2]),
                "method": grip_method,
                "confidence": grip_conf,
                "shaftDiam": r4(grip_diam),
                "shaftYRange": [r4(shaft_yrange[0]), r4(shaft_yrange[1])],
                "oldStyleY0ComponentXZ": list(old_style) if old_style else None,
                "existingCalibrationDelta": delta_vs_existing,
                "flagGripYOver4cm": flag_gy,
                "flagGripXOver15mm": flag_gx,
                "flagGripZOver15mm": flag_gz,
            },
            "orientation": {
                "edgeSignX": profile["edgeSignX"],
                "isFirearm": firearm_flag,
                "isBow": bow_flag,
                "isShield": shield_flag,
                "isGlove": glove_flag,
                "isFloatingRelic": floating_flag,
                "possiblyUpsideDown": upside_down,
                "upsideDownCheck": upside_reason,
                "firearmCheck": firearm_info,
                "bowCheck": bow_info,
            },
            "shield": shield_info,
            "holster": {
                "archetype": archetype,
                "isBackArchetype": is_back_arch,
                "csShouldHolsterOnBackPathOnly": cs_back_path_only,
                "csShouldHolsterOnBackWithCatalog": cs_back_catalog,
                "matchesCsPathOnly": (is_back_arch == cs_back_path_only) or (archetype == "NoHolsterFloatingOrGlove"),
                "matchesCsWithCatalog": (is_back_arch == cs_back_catalog) or (archetype == "NoHolsterFloatingOrGlove"),
            },
        }
        weapons_out[stem] = entry

        # Collect anomalies
        if not mesh_meta["isStandardTransform"]:
            anomalies["nonStandardTransforms"].append(stem)
        if flag_gy:
            anomalies["gripYOver4cm"].append({"stem": stem, "gripY": r4(grip_xyz[1]), "gripX": r4(grip_xyz[0]), "gripZ": r4(grip_xyz[2]), "shaftYRange": [r4(shaft_yrange[0]), r4(shaft_yrange[1])]})
        if flag_gx:
            anomalies["gripXOver15mm"].append({"stem": stem, "gripX": r4(grip_xyz[0]), "existingX": delta_vs_existing["existingX"] if delta_vs_existing else None})
        if flag_gz:
            anomalies["gripZOver15mm"].append({"stem": stem, "gripZ": r4(grip_xyz[2]), "existingZ": delta_vs_existing["existingZ"] if delta_vs_existing else None})
        if delta_vs_existing and delta_vs_existing["distXZ"] > 0.035:
            anomalies["largeGripDeltaVsExisting"].append({"stem": stem, **delta_vs_existing})
        if profile["curveSignX"] != 0 and not shield_flag and not firearm_flag and not bow_flag:
            anomalies["curvedBlades"].append({
                "stem": stem, "curveSignX": profile["curveSignX"], "curveMetricX": profile["curveMetricX"],
                "sagittaX": profile["sagittaX"], "tipOffsetFromGripX": profile["tipOffsetFromGripX"],
                "edgeSignX": profile["edgeSignX"], "archetype": archetype,
            })
        if low in CURVED_BLADE_WATCHLIST:
            anomalies["curvedWatchlist"][stem] = {
                "curveSignX": profile["curveSignX"],
                "curveMetricX": profile["curveMetricX"],
                "sagittaX": profile["sagittaX"],
                "tipOffsetFromGripX": profile["tipOffsetFromGripX"],
                "bladeCenterX": profile["bladeCenterX"],
                "edgeSignX": profile["edgeSignX"],
                "gripXYZ": [r4(grip_xyz[0]), r4(grip_xyz[1]), r4(grip_xyz[2])],
                "thinAxis": profile["thinAxis"],
                "halfThickness": profile["halfThickness"],
                "archetype": archetype,
            }
        if shield_info:
            if shield_info["missingFromExistingShieldTable"]:
                anomalies["missingFromShieldTable"].append({
                    "stem": stem,
                    "frontFaceSignZ": shield_info["frontFaceSignZ"],
                    "backWallDepth": shield_info["backWallDepth"],
                    "backWallDepthBroadP50": shield_info["backWallDepthBroadP50"],
                })
            if shield_info["frontHeuristicDisagrees"]:
                anomalies["shieldFrontDisagreements"].append({
                    "stem": stem,
                    "assignedFront": shield_info["frontFaceSignZ"],
                    "inferredFront": shield_info["inferredFrontFaceSignZ"],
                    "score": shield_info["frontHeuristicScorePosZ"],
                })
            if shield_info["backWallDeltaVsExisting"] is not None and abs(shield_info["backWallDeltaVsExisting"]) > 0.020:
                anomalies["shieldBackWallDeltaOver2cm"].append({
                    "stem": stem,
                    "measured": shield_info["backWallDepth"],
                    "existing": shield_info["existingCalibratedBackWallDepth"],
                    "delta": shield_info["backWallDeltaVsExisting"],
                })
        if upside_down:
            anomalies["possiblyUpsideDown"].append({"stem": stem, "reason": upside_reason})
        if firearm_info and firearm_info["invertedTopBottomX"]:
            anomalies["firearmInvertedX"].append({"stem": stem, **firearm_info})
        if bow_info and not bow_info["matchesExpectedNegXFront"]:
            anomalies["bowFrontNotNegX"].append({"stem": stem, **bow_info})
        if not entry["holster"]["matchesCsPathOnly"]:
            anomalies["holsterVsShouldHolsterOnBackPathOnlyMismatch"].append({
                "stem": stem, "archetype": archetype, "isBack": is_back_arch, "csPathOnly": cs_back_path_only,
            })
        if not entry["holster"]["matchesCsWithCatalog"]:
            anomalies["holsterVsShouldHolsterOnBackCatalogMismatch"].append({
                "stem": stem, "archetype": archetype, "isBack": is_back_arch, "csCatalog": cs_back_catalog,
                "catalogTwoHanded": cat["twoHanded"] if cat else None,
            })

        if idx % 20 == 0 or idx == len(fbx_paths):
            print(f"[audit] Processed {idx}/{len(fbx_paths)} FBXs...")

    # Archetype histogram
    arch_counts = {}
    for w in weapons_out.values():
        a = w["holster"]["archetype"]
        arch_counts[a] = arch_counts.get(a, 0) + 1

    # Verify required 2H greatsword overrides
    forced_ok = all(weapons_out.get(k, {}).get("holster", {}).get("archetype") == "BackGreatswordHiltUp" for k in FORCE_BACK_GREATSWORD_HILT_UP)

    payload = {
        "metadata": {
            "generatedAtUtc": datetime.now(timezone.utc).isoformat(),
            "blenderVersion": bpy.app.version_string,
            "weaponsDir": args.weapons_dir,
            "weaponCount": len(weapons_out),
            "shieldCount": sum(1 for w in weapons_out.values() if w["orientation"]["isShield"]),
            "firearmCount": sum(1 for w in weapons_out.values() if w["orientation"]["isFirearm"]),
            "bowCount": sum(1 for w in weapons_out.values() if w["orientation"]["isBow"]),
            "existingGripCalibrationCount": len(existing_grips),
            "existingShieldCalibrationCount": len(existing_shields),
            "unityConversionFormula": "unity_local = (-bl_world.x, bl_world.z, -bl_world.y); tri_winding = (i0, i2, i1)",
            "forcedGreatswordsAllBackHiltUp": forced_ok,
            "archetypeCounts": dict(sorted(arch_counts.items())),
        },
        "anomalySummary": {
            "counts": {k: len(v) for k, v in anomalies.items()},
            **anomalies,
        },
        "weapons": weapons_out,
    }

    os.makedirs(os.path.dirname(args.out), exist_ok=True)
    with open(args.out, "w", encoding="utf-8") as f:
        json.dump(payload, f, indent=2, ensure_ascii=False)

    print(f"[audit] Saved {len(weapons_out)} entries -> {args.out}")
    print("[audit] Archetypes:", json.dumps(payload["metadata"]["archetypeCounts"]))
    print("[audit] Anomaly counts:", json.dumps(payload["anomalySummary"]["counts"]))
    print(f"[audit] forcedGreatswordsAllBackHiltUp={forced_ok}")


if __name__ == "__main__":
    main()
