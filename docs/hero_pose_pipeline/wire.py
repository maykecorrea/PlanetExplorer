#!/usr/bin/env python3
"""wire.py <id> [repo=/var/tmp/pe_heropose] : liga o idle autorado no jogo (catálogo de personalidade + perfil + FBX/meta).
Idempotente: se já houver MakeAuthored para o id, substitui."""
import sys, re, os, shutil, uuid, json
ID = sys.argv[1]; REPO = sys.argv[2] if len(sys.argv) > 2 else "/var/tmp/pe_heropose"
R = "/var/tmp/hero_pose_authored"; G = f"{REPO}/Game/Assets"
ent = json.load(open(f"{R}/characters.json"))["characters"][ID]; act = ent["action"]
snip = open(f"{R}/work/{ID}/snippet.cs").read().rstrip("\n") + "\n"
# 1) catálogo de personalidade
p = f"{G}/Scripts/Presentation/CharacterIdlePersonalityCatalog.cs"; s = open(p).read()
s = re.sub(r'            MakeAuthored\(_map\["%s"\].*?;\n' % re.escape(ID), "", s, flags=re.S)
i = s.index(f'Add("{ID}"')
m = re.compile(r"\n(            Add\(|            MakeAuthored\(|\n|            //)").search(s, s.index("\n", i))
# avança até o fim do statement Add (linha que termina em ';')
j = i
while True:
    k = s.index("\n", j); line = s[j:k]
    if line.rstrip().endswith(";"): break
    j = k + 1
s = s[:k+1] + snip + s[k+1:]
open(p, "w").write(s)
# 2) perfil: IdleClip -> autorado, fallback = antigo
p = f"{G}/Scripts/Presentation/CharacterActionProfileCatalog.cs"; s = open(p).read()
if f'ProfileId = "{ID}"' not in s and f'AddClassProfile("{ID}"' in s:
    # classes: entra no conjunto AuthoredClassIdles (AddClassProfile usa Idle_Authored_<id> com fallback no idle antigo)
    k0 = s.index("AuthoredClassIdles = new HashSet<string>(StringComparer.Ordinal)"); k1 = s.index("{", k0); k2 = s.index("};", k1)
    ids = re.findall(r'"([^"]+)"', s[k1:k2])
    if ID not in ids: ids.append(ID)
    s = s[:k1] + "{\n" + "".join(f'            "{x}",\n' for x in ids) + "        " + s[k2:]
    open(p, "w").write(s); s = None
if s is not None:
  i = s.index(f'ProfileId = "{ID}"'); end = s.index("AddProfile(", i) if "AddProfile(" in s[i:] else len(s)
  blk = s[i:end]
  if "IdleClipFallback" not in blk:
      mm = re.search(r'(?<![A-Za-z])IdleClip = ("[^"]*"|[A-Za-z_.]+)', blk)
      old = mm.group(1)
      blk = blk[:mm.start()] + f'IdleClip = "{act}", IdleClipFallback = {old}' + blk[mm.end():]
  else:
      blk = re.sub(r'(?<![A-Za-z])IdleClip = ("[^"]*"|[A-Za-z_.]+), IdleClipFallback', f'IdleClip = "{act}", IdleClipFallback', blk, count=1)
  s = s[:i] + blk + s[end:]; open(p, "w").write(s)
# 3) FBX + meta (guid novo só se ainda não existir)
d = f"{G}/Resources/Animations/Hero"; dst = f"{d}/{act}.fbx"
shutil.copy(f"{R}/work/{ID}/{act}.fbx", dst)
if not os.path.exists(dst + ".meta"):
    meta = open(f"{d}/Hero_HeroicIdle_Sword.fbx.meta").read()
    meta = re.sub(r"^guid: .*$", "guid: " + uuid.uuid4().hex, meta, count=1, flags=re.M)
    open(dst + ".meta", "w").write(meta)
import subprocess; subprocess.run([f"{R}/fix_avatar_meta.py", ID], check=True)
print("WIRED", ID, act)
