#!/usr/bin/env python3
"""fix_avatar_meta.py <id...> : o clip autorado retargeta com o AVATAR DO PRÓPRIO MODELO (CopyFromOther), não com o Hero_TPose_Avatar:
com o T-pose masculino o corpo descia 5-12 cm (pés afundados) em quem tem outra proporção."""
import sys, re, json
REPO = "/var/tmp/pe_heropose/Game/Assets"; R = "/var/tmp/hero_pose_authored"
L = {x["id"]: x for x in json.load(open(f"{R}/loadouts.json"))}; C = json.load(open(f"{R}/characters.json"))["characters"]
for i in [x for x in sys.argv[1:] if x != "hero_prince_anu"]:  # Kael: meta aprovado, não mexe
    model = L[i]["model"]; mg = re.search(r"^guid: (\w+)", open(f"{REPO}/Resources/{model}.fbx.meta").read(), re.M).group(1)
    p = f"{REPO}/Resources/Animations/Hero/{C[i]['action']}.fbx.meta"; s = open(p).read()
    s2 = re.sub(r"lastHumanDescriptionAvatarSource: \{fileID: 9000000, guid: \w+, type: 3\}",
                f"lastHumanDescriptionAvatarSource: {{fileID: 9000000, guid: {mg}, type: 3}}", s)
    assert s2 != s or mg in s, i
    # altura do corpo: "Original" (a do clip, já com pés no chão no Blender). Com "Feet" o Unity estimava a altura do pé ~0
    # nesses avatares e o corpo descia exatamente a altura do tornozelo (paladina 12,1 cm).
    s2 = s2.replace("heightFromFeet: 1", "heightFromFeet: 0")
    open(p, "w").write(s2); print(i, model, mg)
