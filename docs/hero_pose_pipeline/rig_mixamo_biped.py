# Família de rig: bípede Mixamo (mixamorig:*) — protagonistas, Lendários e Classes.
# Resolve UMA pose autorada por personagem a partir de characters.json (arquétipo de personalidade + modos de mão/arma),
# em coordenadas de mundo (IK/FK), com os dedos fechados em volta do cabo medido na malha da arma, renderiza 4 vistas + closes,
# mede a postura e salva work.blend. Generalização de pose_hero.py (Kael, aprovado).
# uso: blender -b work/<id>/scene.blend --python rig_mixamo_biped.py -- <id> <tag> ['{json overrides}']
import bpy, sys, json, math, os
from mathutils import Vector, Matrix, Quaternion, Euler
from mathutils.bvhtree import BVHTree
argv = sys.argv[sys.argv.index("--")+1:]
ID, TAG = argv[0], (argv[1] if len(argv) > 1 else "iter_01")
ROOT = "/var/tmp/hero_pose_authored"
TABLE = json.load(open(f"{ROOT}/characters.json"))
ARCH = TABLE["archetypes"]; ENT = TABLE["characters"][ID]
CFG = dict(ARCH["_base"]); CFG.update(ARCH.get(ENT.get("archetype", "_base"), {})); CFG.update(ENT.get("pose", {}))
if len(argv) > 2: CFG.update(json.loads(argv[2]))
OUTDIR = f"{ROOT}/work/{ID}"; os.makedirs(OUTDIR, exist_ok=True)

arm = bpy.data.objects["Hero_Armature"]; A = arm.matrix_world.copy(); Ai = A.inverted(); sc = bpy.context.scene
MESH = bpy.data.objects["Hero_Male_Mesh"]
def obj(prefix):
    l = [o for o in bpy.data.objects if o.name.startswith(prefix) and o.type == 'MESH']; return l[0] if l else None
WR, WL, SH = obj("Sword_of_R"), obj("Weapon_L"), obj("Shield_L")
SOCK_R = bpy.data.objects.get("Sword_Grip_Socket_R"); SOCK_L = bpy.data.objects.get("Grip_Socket_L")
PB = arm.pose.bones
def P(n): return PB["mixamorig:" + n]
def upd(): bpy.context.view_layer.update()
F = Vector((0, -1, 0)); R = Vector((-1, 0, 0)); U = Vector((0, 0, 1))
def SX(side): return R if side == "R" else -R          # lado "para fora" do personagem
def SN(side): return "Right" if side == "R" else "Left"

def reset_pose():
    for pb in PB:
        pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0); pb.scale = (1, 1, 1)
    upd()
def W(pb): return A @ pb.matrix
def head(pb): return W(pb).translation.copy()
def ydir(pb): return (W(pb).to_3x3() @ Vector((0, 1, 0))).normalized()
def set_world(pb, Wn): pb.matrix = Ai @ Wn; upd()
def rot_about(pb, axis, deg, pivot=None):
    w = W(pb); p = head(pb) if pivot is None else pivot; T = Matrix.Translation(p)
    set_world(pb, T @ Matrix.Rotation(math.radians(deg), 4, axis.normalized()) @ T.inverted() @ w)
def swing_to(pb, d):
    q = ydir(pb).rotation_difference(d.normalized()); w = W(pb); T = Matrix.Translation(head(pb))
    set_world(pb, T @ q.to_matrix().to_4x4() @ T.inverted() @ w)
def set_orient(pb, R3):
    w = W(pb); p = w.translation.copy(); s = w.to_scale()
    M = R3.to_4x4() @ Matrix.Diagonal((s.x, s.y, s.z, 1)); M.translation = p; set_world(pb, M)
def move_to(pb, pos): w = W(pb); w.translation = pos; set_world(pb, w)
def ang(a, b): return math.degrees(a.angle(b)) if a.length > 1e-9 and b.length > 1e-9 else 0.0
def two_bone(S, Wt, L1, L2, pole):
    v = Wt - S; d = min(max(v.length, abs(L1 - L2) + 1e-4), L1 + L2 - 1e-4); vh = v.normalized()
    a = max(-1, min(1, (L1*L1 + d*d - L2*L2) / (2*L1*d))); al = math.acos(a)
    n = pole - vh * pole.dot(vh)
    if n.length < 1e-6: n = U.cross(vh)
    n.normalize(); return S + (vh * math.cos(al) + n * math.sin(al)) * L1
def toward(pb, vec, deg):
    ax = ydir(pb).cross(vec.normalized())
    if ax.length > 1e-6: rot_about(pb, ax, deg)
def frame(Y, Z):
    Y = Y.normalized(); Z = (Z - Y*Z.dot(Y)).normalized(); X = Y.cross(Z).normalized()
    return Matrix(((X.x, Y.x, Z.x), (X.y, Y.y, Z.y), (X.z, Y.z, Z.z)))
def nm(f, x0, step, iters=250):
    n = len(x0); pts = [list(x0)] + [[x0[j] + (step[j] if j == i else 0) for j in range(n)] for i in range(n)]; vals = [f(p) for p in pts]
    for _ in range(iters):
        o = sorted(range(n+1), key=lambda i: vals[i]); pts = [pts[i] for i in o]; vals = [vals[i] for i in o]
        c = [sum(pts[i][j] for i in range(n)) / n for j in range(n)]
        xr = [c[j] + (c[j] - pts[-1][j]) for j in range(n)]; fr = f(xr)
        if fr < vals[0]:
            xe = [c[j] + 2*(c[j] - pts[-1][j]) for j in range(n)]; fe = f(xe)
            pts[-1], vals[-1] = (xe, fe) if fe < fr else (xr, fr)
        elif fr < vals[-2]: pts[-1], vals[-1] = xr, fr
        else:
            xc = [c[j] + 0.5*(pts[-1][j] - c[j]) for j in range(n)]; fc = f(xc)
            if fc < vals[-1]: pts[-1], vals[-1] = xc, fc
            else:
                for i in range(1, n+1): pts[i] = [pts[0][j] + 0.5*(pts[i][j] - pts[0][j]) for j in range(n)]; vals[i] = f(pts[i])
    i = min(range(n+1), key=lambda i: vals[i]); return pts[i], vals[i]

reset_pose()
REST_W = {pb.name: W(pb).copy() for pb in PB}; REST_R = {k: v.to_3x3().normalized() for k, v in REST_W.items()}
KAEL_H = 1.5265
HS = (REST_W["mixamorig:Head"].translation.z) / KAEL_H                      # escala do personagem vs Kael
HAND_S = ((REST_W["mixamorig:RightHandMiddle1"].translation - REST_W["mixamorig:RightHand"].translation).length) / 0.0906 if True else 1
def V3(t): return R*t[0]*HS + F*t[1]*HS + U*t[2]*HS                         # (direita, frente, cima) em "metros Kael"
def D3(t): return (R*t[0] + F*t[1] + U*t[2]).normalized()

# ---------------------------------------------------------------- arma: eixo, cabo, ponta (medidos na malha)
def weapon_info(wo):
    if wo is None: return None
    me = wo.data; mw = wo.matrix_world; ml = wo.matrix_local
    ys = [v.co.y for v in me.vertices]; ymin, ymax = min(ys), max(ys)
    scale = (mw.to_3x3() @ Vector((0, 1, 0))).length                        # metros por unidade local
    near = [v.co for v in me.vertices if abs(v.co.y) < 0.035 / scale]
    if len(near) < 6: near = sorted(me.vertices, key=lambda v: abs(v.co.y))[:max(6, len(me.vertices)//50)]; near = [v.co for v in near]
    cx = sum(c.x for c in near) / len(near); cz = sum(c.z for c in near) / len(near)
    rad = sorted(math.hypot(c.x - cx, c.z - cz) for c in near)[len(near)//2] * scale
    return dict(obj=wo, handle_local=Vector((cx, 0, cz)), r=max(0.010, min(0.035, rad)), up_len=ymax*scale, down_len=-ymin*scale, scale=scale)
INFO = {"R": weapon_info(WR), "L": weapon_info(WL)}
def w_axis(side):
    i = INFO[side]; mw = i["obj"].matrix_world
    return mw @ i["handle_local"], (mw.to_3x3() @ Vector((0, 1, 0))).normalized()

# encaixe autorado (como o Kael): desliza a arma no referencial da mão para o cabo ficar sob os nós dos dedos (+ deslize ao longo do eixo)
SHIFT = {}
def seat_weapon(side, slide=0.0):
    i = INFO[side]; sock = SOCK_R if side == "R" else SOCK_L
    if i is None or sock is None: return
    hb = P(SN(side) + "Hand"); Hw = W(hb); Hi = Hw.inverted()
    tgt = Vector(CFG.get("grip_point", (0.004, 0.090, 0.038))) * HAND_S / 0.01
    if side == "L": tgt.x = -tgt.x
    cur = Hi @ (i["obj"].matrix_world @ i["handle_local"])
    ax = (Hi.to_3x3() @ (i["obj"].matrix_world.to_3x3() @ Vector((0, 1, 0)))).normalized()
    sh = (tgt - cur) - ax * (slide / 0.01)
    sock.matrix_world = Hw @ Matrix.Translation(sh) @ Hi @ sock.matrix_world; upd()
    SHIFT[side] = sh * 0.01

# ---------------------------------------------------------------- pernas, quadril, tronco, cabeça (personalidade)
def build_body(b):
    c = CFG
    hh0 = REST_W["mixamorig:Hips"].translation
    # pés: largura/avanço; quadril: queda (joelhos soltos), deslocamento lateral (peso numa perna), giro e inclinação
    ank = {"R": V3((c["ankle_x"], c["ankle_f_r"], 0)), "L": V3((-c["ankle_x"], c["ankle_f_l"], 0))}
    for s in "RL": ank[s].z = REST_W[f"mixamorig:{SN(s)}Foot"].translation.z
    hips = P("Hips")
    lens = {}
    for s in "RL":
        n = SN(s); up, lg, ft = P(n + "UpLeg"), P(n + "Leg"), P(n + "Foot")
        lens[s] = ((REST_W[lg.name].translation - REST_W[up.name].translation).length, (REST_W[ft.name].translation - REST_W[lg.name].translation).length)
    hp = hh0 + R*c["hip_shift"]*HS + F*c.get("hip_fwd", 0)*HS
    Rh = Matrix.Rotation(math.radians(c["hip_yaw"]), 3, U) @ Matrix.Rotation(math.radians(c["hip_tilt"]), 3, F) @ REST_R["mixamorig:Hips"]
    move_to(hips, hp); set_orient(hips, Rh)
    # altura do quadril para os joelhos ficarem em knee_ratio (perna de apoio = a mais esticada)
    dzs = []
    for s in "RL":
        Hh = head(P(SN(s) + "UpLeg")); L1, L2 = lens[s]; v = ank[s] - Hh; hor = Vector((v.x, v.y, 0)).length
        kr = c["knee_ratio"] if s != c.get("relaxed_leg") else c["knee_ratio"] - c.get("relaxed_bend", 0.03)
        dzs.append((ank[s].z + math.sqrt(max((kr*(L1+L2))**2 - hor*hor, 0.01))) - Hh.z)
    move_to(hips, hp + U*(min(dzs) - c["hip_drop"]*HS*0))
    for s in "RL":
        n = SN(s); up, lg, ft, tb = P(n + "UpLeg"), P(n + "Leg"), P(n + "Foot"), P(n + "ToeBase")
        Hh = head(up); L1, L2 = lens[s]
        K = two_bone(Hh, ank[s], L1, L2, SX(s)*c.get("knee_out", 0.25) + F)
        swing_to(up, K - Hh); swing_to(lg, ank[s] - head(lg))
        yaw = c.get("toe_out", 8) * (1 if s == "L" else -1)
        set_orient(ft, Matrix.Rotation(math.radians(yaw), 3, U) @ REST_R[ft.name]); set_orient(tb, Matrix.Rotation(math.radians(yaw), 3, U) @ REST_R[tb.name])
    # coluna: arco heroico (para trás = +), contra-giro do tronco, inclinação lateral
    s0, s1, s2 = c["spine"]; ty = c["torso_yaw"]; tl = c["torso_lean"]
    for bn, deg, k in (("Spine", s0 + 0.3*b, 0.3), ("Spine1", s1 + 0.5*b, 0.3), ("Spine2", s2 + 0.9*b, 0.4)):
        rot_about(P(bn), R, deg); rot_about(P(bn), U, ty*k - c["hip_yaw"]*k); rot_about(P(bn), F, tl*k - c["hip_tilt"]*k)
    for s in "LR":
        sh = P(SN(s) + "Shoulder")
        toward(sh, Vector((0, 1, 0)), c["clav_back"] - 0.4*b); toward(sh, Vector((0, 0, -1)), c["clav_down"] - 1.0*b)
    set_orient(P("Neck"), Matrix.Rotation(math.radians(c["head_turn"]*0.4), 3, U) @ REST_R["mixamorig:Neck"])
    set_orient(P("Head"), Matrix.Rotation(math.radians(c["head_turn"]), 3, U) @ Matrix.Rotation(math.radians(c["head_tilt"]), 3, F)
               @ Matrix.Rotation(math.radians(c["head_up"] + 0.4*b), 3, R) @ REST_R["mixamorig:Head"])

# ---------------------------------------------------------------- braço com arma (solver do Kael, generalizado por lado)
def arm_lens(side):
    n = SN(side); ua, fa, hd = P(n + "Arm"), P(n + "ForeArm"), P(n + "Hand")
    return ua, fa, hd, (REST_W[fa.name].translation - REST_W[ua.name].translation).length, (REST_W[hd.name].translation - REST_W[fa.name].translation).length

def hold_weapon(side, gt, d_t, n_t, pole, dev_free=22.0, w_blade=1.6):
    ua, fa, hand, Lu, Lf = arm_lens(side); S = head(ua)
    i = INFO[side]; wo = i["obj"]
    SW_loc = W(hand).inverted() @ wo.matrix_world
    blade_loc = (SW_loc.to_3x3() @ Vector((0, 1, 0))).normalized()
    hl = SW_loc @ i["handle_local"]                                          # cabo no espaço do osso (unidades do osso)
    sc_h = W(hand).to_scale().x
    perp1 = d_t.cross(U if abs(d_t.dot(U)) < 0.95 else F).normalized(); perp2 = d_t.cross(perp1).normalized()
    R0 = blade_loc.rotation_difference(d_t).to_matrix()
    def ev(p):
        phi, a, bb = p
        Rh = Matrix.Rotation(math.radians(phi), 3, d_t) @ Matrix.Rotation(math.radians(a), 3, perp1) @ Matrix.Rotation(math.radians(bb), 3, perp2) @ R0
        Wp = gt - Rh @ (hl * sc_h)
        E = two_bone(S, Wp, Lu, Lf, pole); fdir = (Wp - E).normalized()
        hy = Rh @ Vector((0, 1, 0)); hz = Rh @ Vector((0, 0, 1))
        dev = ang(fdir, hy); berr = ang(Rh @ blade_loc, d_t)
        palm = hz - fdir*hz.dot(fdir); nt = n_t - fdir*n_t.dot(fdir); pron = ang(palm, nt)
        reach = (Wp - S).length - (Lu + Lf)*0.995
        cost = max(0, dev - dev_free)**2*0.5 + berr*w_blade + max(0, pron - 50)*0.6 + max(0, reach)*4e4
        return cost, Wp, E, Rh, dev, pron, berr
    best = None
    for st in ((0, 0, 0), (60, 0, 0), (-60, 0, 0), (120, 0, 0), (-120, 0, 0), (180, 0, 0)):
        p, cst = nm(lambda q: ev(q)[0], list(st), [25, 10, 10], 200)
        if best is None or cst < best[1]: best = (p, cst)
    cost, Wp, E, Rh, dev, pron, berr = ev(best[0])
    swing_to(ua, E - S); swing_to(fa, Wp - head(fa)); set_orient(hand, Rh)
    return dict(cost=round(cost, 1), dev=round(dev, 1), pron=round(pron, 1), blade_err=round(berr, 1))

def place_hand(side, Wp, fingers_dir, palm_dir, pole):
    ua, fa, hand, Lu, Lf = arm_lens(side); S = head(ua)
    E = two_bone(S, Wp, Lu, Lf, pole); swing_to(ua, E - S); swing_to(fa, Wp - head(fa))
    set_orient(hand, frame(fingers_dir, palm_dir))

# ---------------------------------------------------------------- dedos
FING = ("Index", "Middle", "Ring", "Pinky")
def chain(side, f): return [P(f"{SN(side)}Hand{f}{k}") for k in range(1, 5)]
def calibrate_sign(side):
    n = SN(side); pb = P(f"{n}HandMiddle1"); t0 = head(P(f"{n}HandMiddle3"))
    pb.rotation_mode = 'XYZ'; pb.rotation_euler = (math.radians(20), 0, 0); upd()
    t1 = head(P(f"{n}HandMiddle3")); pb.rotation_euler = (0, 0, 0); upd()
    zdir = (W(pb).to_3x3() @ Vector((0, 0, 1))).normalized(); return 1 if (t1 - t0).dot(zdir) > 0 else -1
def fk_positions(Bs, angs):
    M = None; out = []
    for k in range(len(Bs)):
        Mk = Bs[0] if k == 0 else M @ (Bs[k-1].inverted() @ Bs[k])
        if k < 3: Mk = Mk @ Euler((math.radians(angs[k][0]), 0, math.radians(angs[k][1])), 'XYZ').to_matrix().to_4x4()
        M = Mk; out.append(Mk.translation.copy())
    return out
def line_dist(p, P0, D): v = p - P0; return (v - D*v.dot(D)).length
def apply_angles(side, f, angs, sign):
    pbs = chain(side, f)
    for k in range(3): pbs[k].rotation_mode = 'XYZ'; pbs[k].rotation_euler = (math.radians(angs[k][0]*sign), 0, math.radians(angs[k][1]))
    upd()
def fit_fingers(side, P0, D, r_h, sign, only=None, clear=None):
    res = {}
    for f in (only or FING):
        tgt = r_h + 0.0085*HAND_S + (clear or {}).get(f, 0.0)
        Bs = [W(pb).copy() for pb in chain(side, f)]
        def cost(p):
            t = [min(max(v, -5), 112) for v in p]; pos = fk_positions(Bs, [(t[0]*sign, 0), (t[1]*sign, 0), (t[2]*sign, 0)])
            c = sum((line_dist(pos[i], P0, D) - tgt)**2 for i in (1, 2, 3)) + (max(0, tgt - 0.004 - line_dist(pos[0], P0, D)))**2
            return c*1e4 + 1e-5*sum(v*v for v in t) + sum(max(0, abs(v) - 112) for v in p)
        best = min((nm(cost, list(st), [12, 12, 12], 160) for st in ((40, 50, 30), (70, 80, 50), (15, 20, 10))), key=lambda r: r[1])
        t = [min(max(v, -5), 112) for v in best[0]]; res[f] = [round(v, 1) for v in t]
        apply_angles(side, f, [(t[0], 0), (t[1], 0), (t[2], 0)], sign)
    return res
def fit_thumb(side, target_fn, handle=None):
    pbs = [P(f"{SN(side)}HandThumb{k}") for k in range(1, 5)]; Bs = [W(pb).copy() for pb in pbs]
    def cost(p):
        x1, z1, x2, z2, x3 = p; pos = fk_positions(Bs, [(x1, z1), (x2, z2), (x3, 0)])
        c = target_fn(pos) + sum(max(0, abs(v) - 70)**2 for v in p)*1e-3
        if handle: c += 1e4*sum((line_dist(pos[i], handle[0], handle[1]) - (handle[2] + 0.008))**2 for i in (2, 3))*0.3
        return c
    best = min((nm(cost, list(st), [15]*5, 300) for st in ((20, 0, 20, 0, 20), (-20, 20, 20, 0, 10), (30, -20, 30, 10, 20), (0, 30, 10, 20, 30))), key=lambda r: r[1])
    x1, z1, x2, z2, x3 = best[0]
    for k, (x, z) in enumerate(((x1, z1), (x2, z2), (x3, 0))):
        pbs[k].rotation_mode = 'XYZ'; pbs[k].rotation_euler = (math.radians(x), 0, math.radians(z))
    upd()
def penetration(side, wo, rf=0.0085):
    if wo is None: return 0.0, {}
    me = wo.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    bvh = BVHTree.FromPolygons([wo.matrix_world @ v.co for v in me.vertices], [tuple(p.vertices) for p in me.polygons])
    per = {}
    for f in FING + ("Thumb",):
        pts = [head(P(f"{SN(side)}Hand{f}{k}")) for k in range(1, 5)]
        smp = [pts[0], (pts[0]+pts[1])/2, pts[1], (pts[1]+pts[2])/2, pts[2], (pts[2]+pts[3])/2, pts[3]]
        for si, p in enumerate(smp):
            loc, nrm, _, dist = bvh.find_nearest(p)
            if loc is None: continue
            inside = (p - loc).dot(nrm) < 0
            pen = (rf*HAND_S + dist) if inside else max(0, rf*HAND_S - dist)
            if si > 0: per[f] = max(per.get(f, 0), pen)
    return max(per.values()) if per else 0.0, per
def grip_fingers(side, sign):
    P0, D = w_axis(side); r = INFO[side]["r"]
    res = fit_fingers(side, P0, D, r, sign); clear = {}
    for _ in range(6):
        _, per = penetration(side, INFO[side]["obj"]); bad = [f for f in FING if per.get(f, 0) > 0.001]
        if not bad: break
        for f in bad: clear[f] = clear.get(f, 0) + 0.0025
        res.update(fit_fingers(side, P0, D, r, sign, bad, clear))
    i2 = head(P(f"{SN(side)}HandIndex2"))
    fit_thumb(side, lambda pos: 1e4*(((pos[3] - i2).length - 0.021*HAND_S)**2), (P0, D, r))
    return res
def pose_fist(side, sign, amt):
    fist = {"Index": (78, 98, 55), "Middle": (82, 100, 55), "Ring": (86, 100, 55), "Pinky": (90, 100, 55)}
    for f, a in fist.items(): apply_angles(side, f, [(a[0]*amt, 0), (a[1]*amt, 0), (a[2]*amt, 0)], sign)
    i2 = head(P(f"{SN(side)}HandIndex2")); m2 = head(P(f"{SN(side)}HandMiddle2"))
    if amt > 0.7: fit_thumb(side, lambda pos: 1e4*(((pos[3] - (i2*0.6 + m2*0.4)).length - 0.020*HAND_S)**2))
    else: fit_thumb(side, lambda pos: 1e4*(((pos[3] - i2).length - 0.035*HAND_S)**2))
def pose_open(side, sign, spread=1.0):
    for k, f in enumerate(FING): apply_angles(side, f, [(12 + 4*k, (k - 1.5)*4*spread), (14 + 3*k, 0), (10, 0)], sign)

# ---------------------------------------------------------------- modos de mão (cada personagem escolhe os seus em characters.json)
def mode_targets(mode, side, info):
    """retorna (grip_world, weapon_dir, palm_dir, elbow_pole, slide) para segurar a arma no modo pedido"""
    c = CFG; out = SX(side)
    g = lambda t: V3((t[0] if side == "R" else -t[0], t[1], t[2]))
    d = lambda t: D3((t[0] if side == "R" else -t[0], t[1], t[2]))
    if mode == "blade_low":       # lâmina baixa à frente, pronta (Kael)
        return g(c.get("grip_low", (0.28, 0.0, 0.88))), d(c.get("blade_low_dir", (0.05, 0.79, -0.62))), (-out + F*0.3).normalized(), out*0.5 - U*0.2 + Vector((0, 0.9, 0)), 0.0
    if mode == "blade_rest":      # ponta no chão ao lado do pé, mão no punho
        L = info["up_len"]; T = g((0.42, 0.42, 0)); T.z = 0.02
        hz = V3((0.30, 0.12, 0)); hor = (Vector((T.x, T.y, 0)) - Vector((hz.x, hz.y, 0))).length
        z = math.sqrt(max(L*L - hor*hor, 0.04)); gt = Vector((hz.x, hz.y, min(z, 1.05*HS)))
        return gt, (T - gt).normalized(), (-out*0.6 + F*0.6).normalized(), -out*0.3 + Vector((0, 1.0, 0)), 0.0
    if mode == "blade_shoulder":  # lâmina deitada no ombro
        return g((0.17, 0.20, 1.12)), d((0.12, -0.75, 0.62)), (-out*0.4 - F*0.6 + U*0.2).normalized(), out*0.4 - U*0.8 - F*0.2, 0.0
    if mode == "blade_guard":     # guarda alta, ponta para frente/cima
        return g((0.20, 0.30, 1.05)), d((-0.15, 0.85, 0.45)), (-out).normalized(), out*0.6 - U*0.6, 0.0
    if mode == "pole_planted":    # haste em pé ao lado, base no chão
        dd = d((0.10, 0.06, 1.0)); gt = g(c.get("pole_hand", (0.34, 0.06, 1.12)))
        need = info["down_len"] * dd.z; slide = (gt.z - need) / max(0.3, dd.z)      # desliza a haste para a base tocar o chão
        return gt, dd, (-out*0.8 + F*0.2).normalized(), out*0.5 - U*0.5 + Vector((0, 0.6, 0)), slide
    if mode == "planted_2h":      # ponta cravada à frente, mãos no pomo
        L = info["up_len"]; dd = d((0.0, 0.10, -1.0)); gt = g((0.03, 0.30, 0)); gt.z = min(L*0.97, 1.05*HS)
        return gt, dd, (-out*0.2 + F*0.9).normalized(), out*0.8 - U*0.4 + Vector((0, 0.5, 0)), 0.0
    if mode == "rifle_low":       # rifle baixo atravessado, duas mãos
        return g((0.20, 0.16, 0.98)), d((-0.70, 0.66, -0.20)), (-U*0.5 - out*0.5 + F*0.1).normalized(), out*0.8 - U*0.6, 0.0
    if mode == "rifle_shoulder":  # cano para cima, apoiado no ombro
        return g((0.22, 0.12, 1.05)), d((0.02, -0.15, 1.0)), (-out*0.7 + F*0.3).normalized(), out*0.5 - U*0.6 + Vector((0, 0.6, 0)), 0.0
    if mode == "pole_cradle":     # haste na diagonal à frente, duas mãos
        return g((0.24, 0.18, 0.98)), d((-0.78, 0.15, 0.62)), (-out*0.5 - U*0.5).normalized(), out*0.8 - U*0.6, 0.0
    if mode == "blade_up":        # arma de empunhadura central em pé ao lado
        return g((0.30, 0.10, 1.00)), d((0.05, 0.10, 1.0)), (-out*0.8 + F*0.2).normalized(), out*0.5 - U*0.5 + Vector((0, 0.6, 0)), 0.0
    raise ValueError(mode)

def do_hand(side, mode, sign, rinfo):
    c = CFG; out = SX(side)
    info = INFO.get(side)
    if mode in ("hip", "hang", "fist_low", "open_palm", "shield", "on_weapon", "fist_chest", "orb") or info is None:
        if mode == "on_weapon" and INFO["R"] is not None:
            P0, D = w_axis("R"); t = P0 + D * (c.get("second_hand_along", -0.11) * HS)
            ua, fa, hand, Lu, Lf = arm_lens(side)
            Y = (D.cross(out) if D.cross(out).length > 0.1 else D.cross(U)).normalized()
            if Y.dot(t - head(ua)) < 0: Y = -Y
            Zp = (P0 - t); Zp = (Zp - D*Zp.dot(D)) if Zp.length > 1e-4 else -out
            Rh = frame(Y, (head(ua) - t).cross(D).normalized() if Zp.length < 1e-3 else -(Y.cross(D)).normalized())
            Wp = t - Rh @ Vector(c.get("grip_point", (0.004, 0.090, 0.038))) * HAND_S * (1 if side == "R" else 1)
            place_hand(side, Wp, Rh @ Vector((0, 1, 0)), Rh @ Vector((0, 0, 1)), out*0.6 - U*0.6)
            res = fit_fingers(side, P0, D, INFO["R"]["r"], sign)
            i2 = head(P(f"{SN(side)}HandIndex2")); fit_thumb(side, lambda pos: 1e4*(((pos[3] - i2).length - 0.021*HAND_S)**2), (P0, D, INFO["R"]["r"]))
            return {"mode": mode, "fingers": res}
        if mode == "hip":                 # punho fechado no quadril, cotovelo para fora e para trás (Kael)
            hw = c.get("hip_wrist", (0.255, 0.03, 1.15))
            Wp = out*hw[0]*HS + F*hw[1]*HS + U*hw[2]*HS
            place_hand(side, Wp, (-out*0.30 + F*0.30 - U*0.90).normalized(), -out*0.9 - F*0.4, out*0.7 + Vector((0, 1.0, 0)))
            pose_fist(side, sign, 1.0)
        elif mode == "hang":
            Wp = out*c.get("hang_x", 0.27)*HS + F*c.get("hang_f", 0.05)*HS + U*c.get("hang_z", 0.86)*HS
            place_hand(side, Wp, (-U + F*0.15 + out*0.05).normalized(), -out + F*0.2, out*0.5 + Vector((0, 1.0, 0)))
            pose_fist(side, sign, c.get("hang_curl", 0.55))
        elif mode == "fist_low":
            Wp = out*0.25*HS + F*0.10*HS + U*0.90*HS
            place_hand(side, Wp, (-U + F*0.3).normalized(), -out, out*0.5 + Vector((0, 1.0, 0)))
            pose_fist(side, sign, 1.0)
        elif mode == "fist_chest":     # punho cerrado à frente do peito (monge/lutador)
            Wp = out*0.12*HS + F*0.30*HS + U*1.18*HS
            place_hand(side, Wp, (U*0.6 + F*0.4 - out*0.3).normalized(), -out*0.7 - F*0.3, out*0.8 - U*0.5)
            pose_fist(side, sign, 1.0)
        elif mode in ("open_palm", "orb"):   # mão de magia: palma para cima à frente, dedos soltos
            Wp = out*c.get("palm_x", 0.22)*HS + F*c.get("palm_f", 0.30)*HS + U*c.get("palm_z", 1.12)*HS
            place_hand(side, Wp, (F*0.85 - out*0.35 + U*0.15).normalized(), U, out*0.8 - U*0.6)
            pose_open(side, sign, 1.2)
        elif mode == "shield":
            Wp = out*0.16*HS + F*0.30*HS + U*1.02*HS
            place_hand(side, Wp, (-out*0.75 + U*0.25 + F*0.2).normalized(), -U*0.2 + F*0.2 - out*0.2 if False else (U*0.3 + F*-0.2 - out*0.3), out*1.0 - U*0.4)
            pose_fist(side, sign, 1.0)
        return {"mode": mode}
    gt, dd, nt, pole, slide = mode_targets(mode, side, info)
    if abs(slide) > 1e-4: seat_weapon(side, slide)
    r = hold_weapon(side, gt, dd, nt, pole, c.get("dev_free", 22), c.get("w_blade", 1.6))
    r["fingers"] = grip_fingers(side, sign); r["mode"] = mode; r["slide"] = round(slide, 3)
    return r

def build(b):
    reset_pose()
    for s in "RL":
        if INFO[s] is not None: seat_weapon(s, 0.0)
    build_body(b)
    sg = {s: calibrate_sign(s) for s in "RL"}
    rr = do_hand("R", CFG["r_mode"], sg["R"], None)
    lr = do_hand("L", CFG["l_mode"], sg["L"], rr)
    return rr, lr

def meas():
    hips = head(P("Hips")); hd = head(P("Head")); sp = head(P("Spine2")) - hips
    shl = head(P("LeftArm")) - head(P("RightArm"))
    dg = bpy.context.evaluated_depsgraph_get(); me = MESH.evaluated_get(dg).to_mesh(); mw = MESH.matrix_world
    zmin = min((mw @ v.co).z for v in me.vertices)
    tips = {}
    for s in "RL":
        if INFO[s] is not None:
            P0, D = w_axis(s); i = INFO[s]
            tips[s] = [round(x, 3) for x in (P0 + D*i["up_len"])], [round(x, 3) for x in (P0 - D*i["down_len"])]
    return dict(spine_lean_fwd=round(math.degrees(math.atan2(-sp.y, sp.z)), 1), shoulder_tilt=round(math.degrees(math.atan2(shl.z, abs(shl.x))), 1),
                head_fwd_of_hips_cm=round((hips.y - hd.y)*100, 1), head_side_cm=round(-hd.x*100, 1), mesh_zmin=round(zmin, 3), tips=tips, HS=round(HS, 3))

def render_set(tag, hR, hL):
    tgt = bpy.data.objects["CamTarget(chest)"]; tgt.location = (0, 0, 0.95*HS)
    for n, a in (("CAM_Front", 0), ("CAM_ThreeQuarter", 45), ("CAM_Back", 180)):
        o = bpy.data.objects[n]; ar = math.radians(a); D = 3.2*max(1.0, HS); o.location = (D*math.sin(ar), -D*math.cos(ar), 0.98*HS)
    bpy.data.objects["CAM_Side"].location = (-3.2*max(1.0, HS), 0, 0.98*HS)
    sc.render.engine = 'BLENDER_EEVEE'; sc.eevee.taa_render_samples = 12
    outs = []
    def shot(cam, name, res):
        sc.render.resolution_x, sc.render.resolution_y = res; sc.camera = cam
        sc.render.filepath = f"{OUTDIR}/{tag}_{name}.png"; bpy.ops.render.render(write_still=True); outs.append(sc.render.filepath)
    for n in ("CAM_Front", "CAM_ThreeQuarter", "CAM_Side", "CAM_Back"): shot(bpy.data.objects[n], n[4:], (540, 675))
    for side, hp in (("R", hR), ("L", hL)):
        sg = -1 if side == "R" else 1
        for k, off in (("a", Vector((sg, -0.8, 0.35))), ("c", Vector((-sg, -1.0, 0.25)))):
            cam = bpy.data.objects[f"CAM_Hand{side}{k}"]; t = bpy.data.objects[f"HandTgt{side}{k}"]
            t.location = hp; cam.location = hp + off.normalized()*0.8; shot(cam, f"hand{side}{k}", (540, 675))
    from PIL import Image
    ims = [Image.open(f) for f in outs]; w, h = ims[0].size; s = Image.new("RGB", (w*4, h*2))
    for i, im in enumerate(ims): s.paste(im.convert("RGB"), ((i % 4)*w, (i//4)*h))
    s = s.resize((w*2, h)); s.save(f"{OUTDIR}/{tag}_sheet.png"); return f"{OUTDIR}/{tag}_sheet.png"

if __name__ == "__main__":
    rr, lr = build(0.0)
    m = meas()
    pen = {s: round(penetration(s, INFO[s]["obj"] if INFO[s] else None)[0]*1000, 1) for s in "RL"}
    print("POSE", ID, TAG, json.dumps({"R": rr, "L": lr, "meas": m, "pen_mm": pen, "shift": {k: [round(x, 4) for x in v] for k, v in SHIFT.items()}}))
    json.dump({"R": rr, "L": lr, "meas": m, "pen_mm": pen, "shift": {k: list(v) for k, v in SHIFT.items()}, "cfg": {k: v for k, v in CFG.items() if not k.startswith("_")}},
              open(f"{OUTDIR}/{TAG}_report.json", "w"), indent=1, default=str)
    if not CFG.get("norender"):
        print("SHEET", render_set(TAG, head(P("RightHand")), head(P("LeftHand"))))
    sc.frame_set(1)
    bpy.ops.wm.save_as_mainfile(filepath=f"{OUTDIR}/work.blend")
