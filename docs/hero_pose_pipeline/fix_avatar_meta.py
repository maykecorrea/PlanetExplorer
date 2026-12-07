#!/usr/bin/env python3
"""fix_avatar_meta.py [--mode tpose|model|self] <id...> : avatar e altura do clip autorado (Idle_Authored_<id>.fbx).
  self  : (padrão) CreateFromThisModel + altura Original — o FBX do clip é exportado com a T-pose do modelo como pose de ligação
          (export_idle.py), então o avatar do clip = o do modelo. Único modo que deu pés no chão no Unity (batch4).
  model : CopyFromOther avatar do PRÓPRIO modelo do personagem + altura Feet
  tpose : CopyFromOther Hero_TPose_Avatar (como o Kael) + Feet -> corpo desce a altura do tornozelo em quem tem outra proporção
  self  : CreateFromThisModel (avatar do próprio FBX do clip) -> base dos pés muda (pernas mais fechadas), mãos fora do alvo
  (altura Original: quadril vai para y~0, a raiz do clip fica no chão — não serve)
Antes: Hero_TPose_Avatar + Feet -> o corpo descia a altura do tornozelo (5-12 cm) em quem tem outra proporção.
O HeroModelAndAnimationImporter respeita o avatar do .meta para Idle_Authored_* (Feet). Kael não é tocado."""
import sys, re, json, subprocess
REPO = "/var/tmp/pe_heropose/Game/Assets"; R = "/var/tmp/hero_pose_authored"; TPOSE_GUID = "39a3c53ea102f5647bc2885b90f9c77d"
L = {x["id"]: x for x in json.load(open(f"{R}/loadouts.json"))}; C = json.load(open(f"{R}/characters.json"))["characters"]
args = sys.argv[1:]; mode = "model"
if args and args[0] == "--mode": mode = args[1]; args = args[2:]
KAEL = open(f"{REPO}/Resources/Animations/Hero/Hero_HeroicIdle_Sword.fbx.meta").read()   # modelo de humanDescription (T-pose Mixamo)
hd_kael = re.search(r"  humanDescription:\n.*?(?=  lastHumanDescriptionAvatarSource:)", KAEL, re.S).group(0)
for i in [x for x in args if x != "hero_prince_anu"]:
    act = C[i]["action"]
    if not act.startswith("Idle_Authored_"): continue
    p = f"{REPO}/Resources/Animations/Hero/{act}.fbx.meta"; s = open(p).read()
    hd = re.compile(r"  humanDescription:\n.*?(?=  lastHumanDescriptionAvatarSource:)", re.S)
    if mode == "self":
        s = hd.sub(lambda m: re.sub(r"    human:\n.*?(?=    armTwist:)", "    human: []\n    skeleton: []\n", m.group(0), flags=re.S), s)
        src = "{instanceID: 0}"; setup = 1
    else:
        s = hd.sub(lambda m: hd_kael, s)
        # esqueleto de referência com as medidas do PRÓPRIO modelo (gerado por avsync.sh / HeroAuthoredAvatarSync); sem ele o corpo afunda
        import os
        rs = f"{R}/work/{i}/ref_skeleton.txt"
        if mode == "model" and os.path.exists(rs):
            blk = open(rs).read(); s = re.sub(r"    skeleton:\n.*?(?=    armTwist:)", lambda m: blk, s, count=1, flags=re.S)
        elif mode == "model": print("AVISO", i, "sem ref_skeleton.txt: rode avsync.sh depois")
        g = TPOSE_GUID if mode == "tpose" else re.search(r"^guid: (\w+)", open(f"{REPO}/Resources/{L[i]['model']}.fbx.meta").read(), re.M).group(1)
        src = f"{{fileID: 9000000, guid: {g}, type: 3}}"; setup = 2
    s = re.sub(r"  lastHumanDescriptionAvatarSource: \{[^}]*\}", "  lastHumanDescriptionAvatarSource: " + src, s)
    s = re.sub(r"(?m)^  avatarSetup: \d", f"  avatarSetup: {setup}", s)
    s = s.replace("heightFromFeet: 1", "heightFromFeet: 0")                      # Original (o importer usa o mesmo p/ Idle_Authored_*)
    open(p, "w").write(s); print(i, act, mode)
