#!/usr/bin/env python3
"""mark_status.py <id> <state x|~> <text> : atualiza a linha do personagem no CHARACTER_POSE_STATUS.md (procura pelo id ou pelo perfil)."""
import sys, re, json
ID, st, txt = sys.argv[1], sys.argv[2], sys.argv[3]
MODEL = {x["id"]: x["model"].split("/")[-1] + ".fbx" for x in json.load(open("/var/tmp/hero_pose_authored/loadouts.json"))}.get(ID, "\0")
p = "/var/tmp/pe_heropose/docs/hero_pose_pipeline/CHARACTER_POSE_STATUS.md"; L = open(p).read().split("\n")
for k, l in enumerate(L):
    if re.match(r"- \[[ x~]\] ", l) and (f"perfil {ID})" in l or l[6:].startswith(ID + " ") or f"({ID})" in l or f" {ID} " in l or l[6:].startswith(MODEL)):
        head = re.sub(r"^- \[[ x~]\] ", "", l).split(" — ")[0].split(" (perfil")[0]
        L[k] = f"- [{st}] {head} (perfil {ID}) — {txt}"; break
else:
    raise SystemExit("not found " + ID)
open(p, "w").write("\n".join(L)); print(L[k])
