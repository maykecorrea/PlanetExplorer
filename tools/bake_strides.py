#!/usr/bin/env python3
"""monster_strides.csv -> MonsterStrideTable.cs (rig_sig|clip@ms). Round 3: método A (contato global) e B (mínimo por perna).
A ok: >=2 contatos e passada plausível; B ok: >=2 pernas concordando (CV<=0,35). Ambos ok e <=20% de diferença -> média;
ambos ok mas discordando -> descarta; só um ok -> ele."""
import csv, re
SRC='/var/tmp/locomotion_caps/monster_strides.csv'
DST='/var/tmp/pe_locomotion/Game/Assets/Scripts/Presentation/MonsterStrideTable.cs'
ent={}; report=[]
# round 4, inspeção visual (slide_onion): pés pisam praticamente no lugar; borrão dos pés cresce com a velocidade em todos
VISUAL={'monster_mecha_frog':0.25,'monster_photon_scorpion':0.25,'monster_rift_reaper':0.25,'monster_shadow_inquisitor':0.25,
        'monster_shroom_warden':0.25,'monster_slag_hound':0.25,'monster_venom_stalker':0.25}
import re as _re
FEETNAME=_re.compile(r'(foot|toe|paw|hoof|claw)',_re.I)
for r in csv.DictReader(open(SRC)):
    if not r.get('rig_sig') or not r.get('len_s'): continue
    # planta e serpe (rigs do round 3): a marcha é procedural (salto/voo) por cima dos clips — sem passada de clip
    if any(x in r['model'] for x in ('carnivore_plant','crystal_wyvern')): continue
    run='run' in r['clip'].lower() or r['clip'].endswith('lizard_000000_Armature')
    lo,hi=((0.5,5.0) if run else (0.2,1.6))
    f=lambda k: float(r[k]) if r.get(k) else None
    a=f('norm_per_height'); b=f('b_norm'); c=f('c_norm')
    ok={}
    if a is not None and int(r['feet'] or 0)>=2 and lo<=a<=hi: ok['A']=a
    if r.get('b_reliable')=='True' and b is not None: ok['B']=b
    if r.get('c_reliable')=='True' and c is not None: ok['C']=c
    n=None; src='unreliable'
    keys=list(ok)
    agree=[(x,y) for i,x in enumerate(keys) for y in keys[i+1:] if abs(ok[x]-ok[y])/max(ok[x],ok[y])<=0.20]
    if agree:
        grp=sorted({k for p in agree for k in p}); n=sum(ok[k] for k in grp)/len(grp); src='+'.join(grp)
    elif 'C' in ok and all(FEETNAME.search(t) for t in (r.get('c_bones') or '').split()[:4]) and r.get('c_bones'):
        n=ok['C']; src='C(named feet)'+(' vs '+','.join(f'{k}={v:.3f}' for k,v in ok.items() if k!='C') if len(ok)>1 else '')
    elif len(ok)==1:
        (k,v),=ok.items(); n=v; src=k
    elif len(ok)>1 and max(ok.values())/min(ok.values())<=1.5:
        n=sum(ok.values())/len(ok); src='mean '+','.join(f'{k}={v:.3f}' for k,v in ok.items())
    elif len(ok)>1: src='conflict '+','.join(f'{k}={v:.3f}' for k,v in ok.items())
    if n is None:
        # round 4 (só para quem não fechou no round 3): método D (malha) entra, e valores CRUS de B/C/D com >=2 pernas e
        # CV<=0,35 valem mesmo fora da faixa "plausível" de andar (ex.: guaxinim mecânico com pernas que giram 360°);
        # aplica onde >=2 métodos concordam em <=20%
        raw={}
        for k,legs_k,cv_k in (('B','b_feet','b_cv'),('C','c_feet','c_cv'),('D','d_legs','d_cv')):
            v=f(k.lower()+'_norm')
            if v and int(r.get(legs_k) or 0)>=2 and r.get(cv_k) and float(r[cv_k])<=0.35 and 0.08<=v<=12: raw[k]=v
        ks=list(raw)
        ag=[(x,y) for i,x in enumerate(ks) for y in ks[i+1:] if abs(raw[x]-raw[y])/max(raw[x],raw[y])<=0.20]
        if ag:
            grp=sorted({k for p in ag for k in p}); n=sum(raw[k] for k in grp)/len(grp); src='R4 '+'+'.join(grp)+' '+','.join(f'{k}={raw[k]:.3f}' for k in grp)
        else:
            src+=' | R4 raw '+(','.join(f'{k}={v:.3f}' for k,v in raw.items()) or 'none')
    mname=r['model'].split('/')[-1]
    if n is None and mname in VISUAL and r['clip']=='Walk':
        # round 4: nenhum método fechou — fator escolhido no contact sheet de slide (slide_onion/<modelo>.png):
        # fração da heurística 0,8×altura/ciclo do MonsterAnimationController
        fac=VISUAL[mname]; n=fac*0.8/float(r['len_s']); src=f'R4 visual x{fac:.2f} da heuristica (contact sheet)'
    report.append((r['model'].split('/')[-1],r['clip'],src,None if n is None else round(n,4)))
    if n: ent[f"{r['rig_sig']}|{r['clip']}@{round(float(r['len_s'])*1000)}"]=(n,r['model'],src)
lines=[f'            {{ "{k}", {n:.4f}f }}, // {m} ({s})' for k,(n,m,s) in sorted(ent.items())]
s=open(DST).read()
s=re.sub(r'(NormPerHeight = new Dictionary<string, float>\n        \{\n)(.*?)(\n        \};)', lambda m: m.group(1)+'            //@@STRIDES@@\n'+'\n'.join(lines)+m.group(3), s, flags=re.S)
open(DST,'w').write(s)
for x in report: print(*x)
print(len(ent),'entries')
