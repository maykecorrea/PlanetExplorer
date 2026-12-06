#!/usr/bin/env python3
"""cmp_unity.py <capdir> <ids...> : Unity (metrics frame 0) x Blender (blref.json), em cm"""
import sys, re, json, math
cap = sys.argv[1]
for i in sys.argv[2:]:
    try: m = open(f"{cap}/{i}/metrics.txt").read()
    except Exception: print(i, "sem metrics"); continue
    l = [x for x in m.split("\n") if x.startswith("frame 0")]
    if not l: print(i, "FAIL", m[:300]); continue
    U = {k: [float(t) for t in v.split(",")] for k, v in re.findall(r"(\w+)=\[([-\d.,]+)\]", l[0])}
    B = json.load(open(f"/var/tmp/hero_pose_authored/work/{i}/blref.json"))
    out = []
    for k in ("hips", "head", "lfoot", "rfoot", "rhand", "lhand", "grip", "tip"):
        if k in U and k in B: out.append(f"{k}={math.dist(U[k], B[k])*100:.1f}")
    print(f"{i:24s}", " ".join(out))
