#!/usr/bin/env python3
"""Gera snippet C# MakeAuthored+HandTargets a partir de work/<id>/targets.json e approved_report.json."""
import json, sys, os
ID = sys.argv[1]; ROOT = "/var/tmp/hero_pose_authored"
t = json.load(open(f"{ROOT}/work/{ID}/targets.json"))
r = json.load(open(f"{ROOT}/work/{ID}/approved_report.json"))
u = (r.get("unity") or {}).get("R") or {}
off = u.get("offset") or [0, 0, 0]
# se free_grip gerou só translação, twist=0; senão usar rot_deg em Y aproximado
twist = 0.0
ent = json.load(open(f"{ROOT}/characters.json"))["characters"][ID]
action = ent.get("action", f"Idle_Authored_{ID}")
mood = ent.get("mood", "")
RH, LH = t["RightHand"], t["LeftHand"]
blade = t.get("blade_R", [0, -1, 0])
def v(a): return f"new UnityEngine.Vector3({a[0]:.4f}f, {a[1]:.4f}f, {a[2]:.4f}f)"
print(f'''            MakeAuthored(_map["{ID}"], "{action}", {v(off)}, {twist:.1f}f,
                "{mood}")
                .HandTargets(
                    {v(RH["pos"])}, {v(RH["Y"])}, {v(RH["Z"])},
                    {v(blade)},
                    {v(LH["pos"])}, {v(LH["Y"])}, {v(LH["Z"])})''' + (
    f'''\n                .GripRotation({u["rot"][0]:.5f}f, {u["rot"][1]:.5f}f, {u["rot"][2]:.5f}f, {u["rot"][3]:.5f}f);''' if u.get("rot_deg", 0) > 0.5 else ";"))
