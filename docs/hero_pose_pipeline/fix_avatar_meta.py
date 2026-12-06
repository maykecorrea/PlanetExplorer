#!/usr/bin/env python3
"""fix_avatar_meta.py <id...> : o clip autorado (Idle_Authored_<id>.fbx) usa o AVATAR GERADO DO PRÓPRIO ARQUIVO (CreateFromThisModel,
human/skeleton vazios = auto-mapeamento Mixamo, igual aos .meta dos modelos) e altura Original (heightFromFeet 0).
Antes: CopyFromOther Hero_TPose_Avatar (masculino) + Feet -> o corpo descia a altura do tornozelo (5-12 cm) em quem tem outra proporção.
O HeroModelAndAnimationImporter faz o mesmo no import (IsAuthoredIdle). Kael (Hero_HeroicIdle_Sword, aprovado) não é tocado."""
import sys, re, json
REPO = "/var/tmp/pe_heropose/Game/Assets"; R = "/var/tmp/hero_pose_authored"
C = json.load(open(f"{R}/characters.json"))["characters"]
for i in [x for x in sys.argv[1:] if x != "hero_prince_anu"]:
    act = C[i]["action"]
    if not act.startswith("Idle_Authored_"): continue
    p = f"{REPO}/Resources/Animations/Hero/{act}.fbx.meta"; s = open(p).read()
    s = re.sub(r"(  humanDescription:\n    serializedVersion: \d+\n)    human:\n.*?(    armTwist:)", r"\1    human: []\n    skeleton: []\n\2", s, flags=re.S)
    s = re.sub(r"  lastHumanDescriptionAvatarSource: \{[^}]*\}", "  lastHumanDescriptionAvatarSource: {instanceID: 0}", s)
    s = re.sub(r"(?m)^  avatarSetup: \d", "  avatarSetup: 1", s)
    s = s.replace("heightFromFeet: 1", "heightFromFeet: 0")
    assert "human: []" in s and "avatarSetup: 1" in s, i
    open(p, "w").write(s); print(i, act, "own-avatar + Original height")
