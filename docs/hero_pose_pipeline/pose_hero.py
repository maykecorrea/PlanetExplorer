import sys, json, math, os
exec(open("/var/tmp/hero_pose_scratch/bl/common.py").read())
argv = sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
TAG = argv[0] if argv else "iter_00"
CFG = dict(
    hip_drop=0.026, ankle_x=0.215, ankle_y_r=0.03, ankle_y_l=0.09, knee_ratio=0.98,
    spine=(1.5, 1.5, 2.2), clav_back=6.0, clav_down=2.0, head_up=2.0,
    r_grip=(-0.28, 0.0, 0.88), r_blade=(0.05, 0.79, 0.62),  # (right, forward, down) weights
    l_wrist=(0.255, -0.03, 1.15), breath=1.0,
    l_mode="hip", w_blade=1.6, dev_free=22.0,
)
if len(argv) > 1: CFG.update(json.loads(argv[1]))

def nm(f, x0, step, iters=250):
    n = len(x0); pts = [list(x0)] + [[x0[j] + (step[j] if j == i else 0) for j in range(n)] for i in range(n)]
    vals = [f(p) for p in pts]
    for _ in range(iters):
        o = sorted(range(n+1), key=lambda i: vals[i]); pts = [pts[i] for i in o]; vals = [vals[i] for i in o]
        c = [sum(pts[i][j] for i in range(n)) / n for j in range(n)]
        xr = [c[j] + (c[j] - pts[-1][j]) for j in range(n)]; fr = f(xr)
        if fr < vals[0]:
            xe = [c[j] + 2*(c[j] - pts[-1][j]) for j in range(n)]; fe = f(xe)
            if fe < fr: pts[-1], vals[-1] = xe, fe
            else: pts[-1], vals[-1] = xr, fr
        elif fr < vals[-2]: pts[-1], vals[-1] = xr, fr
        else:
            xc = [c[j] + 0.5*(pts[-1][j] - c[j]) for j in range(n)]; fc = f(xc)
            if fc < vals[-1]: pts[-1], vals[-1] = xc, fc
            else:
                for i in range(1, n+1):
                    pts[i] = [pts[0][j] + 0.5*(pts[i][j] - pts[0][j]) for j in range(n)]; vals[i] = f(pts[i])
    i = min(range(n+1), key=lambda i: vals[i]); return pts[i], vals[i]

reset_pose()
REST_W = {pb.name: W(pb).copy() for pb in PB}
REST_R = {k: v.to_3x3().normalized() for k, v in REST_W.items()}
# ---- authored grip: shift the sword (rotation unchanged = game's 52 deg) so the handle lies diagonally under the knuckles
GAME_PIVOT_M = Vector((0.01, 0.068, 0.02))
Hw0 = W(P("RightHand")); Hi0 = Hw0.inverted()
Sw0 = Hi0 @ SWORD.matrix_world
MESH_HANDLE = Vector((0.035, 0.035, 0.014))   # handle mid-point in sword mesh space (before scale)
Pt = Vector(CFG.get("grip_point", (0.004, 0.090, 0.038))) / 0.01   # target in hand bone units (cm)
cur = Sw0 @ MESH_HANDLE
shift_bone = Pt - cur                                            # bone units
SOCK.matrix_world = Hw0 @ Matrix.Translation(shift_bone) @ Hi0 @ SOCK.matrix_world
upd()
SHIFT_M = shift_bone * 0.01
print("GRIP shift_m(hand frame)=", tuple(round(x, 4) for x in SHIFT_M), " unity localPosition=", tuple(round(x, 4) for x in (-(GAME_PIVOT_M.x + SHIFT_M.x), GAME_PIVOT_M.y + SHIFT_M.y, GAME_PIVOT_M.z + SHIFT_M.z)))
SW_loc = W(P("RightHand")).inverted() @ SWORD.matrix_world      # hand bone -> sword object (constant)
blade_loc = (SW_loc.to_3x3() @ Vector((0, 1, 0))).normalized()  # blade direction in hand bone space
S_HAND = 0.01

FING = ("Index", "Middle", "Ring", "Pinky")
def side_sign(side): return 1 if side == "L" else -1     # world x sign of the side

def build(breath):
    reset_pose()
    # ---------------- hips + legs
    hh = head(P("Hips")); move_to(P("Hips"), hh + Vector((0, 0, -CFG["hip_drop"])))
    set_orient(P("Hips"), REST_R["mixamorig:Hips"])
    for side in ("R", "L"):
        sx = side_sign(side); up, lg, ft, tb = P(side_n(side) + "UpLeg"), P(side_n(side) + "Leg"), P(side_n(side) + "Foot"), P(side_n(side) + "ToeBase")
        Hh = head(up); K0 = head(lg); A0 = REST_W[ft.name].translation
        L1 = (K0 - Hh).length; L2 = (head(ft) - K0).length
        # use rest lengths
        L1 = (REST_W[lg.name].translation - REST_W[up.name].translation).length; L2 = (REST_W[ft.name].translation - REST_W[lg.name].translation).length
        Ta = Vector((sx*CFG["ankle_x"], CFG["ankle_y_l" if side == "L" else "ankle_y_r"], A0.z))
        v = Ta - Hh
        # soft knee: scale hip height so that dist = ratio*(L1+L2)
        d_t = CFG["knee_ratio"] * (L1 + L2)
        horiz = Vector((v.x, v.y, 0)).length
        dz = math.sqrt(max(d_t**2 - horiz**2, 0.01)); hips_dz = (Ta.z + dz) - Hh.z
        if side == "R": CFG["_hips_dz"] = hips_dz
    # re-place hips with computed drop (average of both sides)
    hh0 = REST_W["mixamorig:Hips"].translation; move_to(P("Hips"), Vector((hh0.x, hh0.y, hh0.z - CFG["hip_drop"] + CFG["_hips_dz"])))
    set_orient(P("Hips"), REST_R["mixamorig:Hips"])
    for side in ("R", "L"):
        sx = side_sign(side); n = side_n(side)
        up, lg, ft, tb = P(n + "UpLeg"), P(n + "Leg"), P(n + "Foot"), P(n + "ToeBase")
        Hh = head(up); A0 = REST_W[ft.name].translation
        L1 = (REST_W[lg.name].translation - REST_W[up.name].translation).length; L2 = (REST_W[ft.name].translation - REST_W[lg.name].translation).length
        Ta = Vector((sx*CFG["ankle_x"], CFG["ankle_y_l" if side == "L" else "ankle_y_r"], A0.z))
        pole = Vector((sx*0.25, -1.0, 0.0))
        K = two_bone(Hh, Ta, L1, L2, pole)
        swing_to(up, K - Hh); swing_to(lg, Ta - head(lg))
        set_orient(ft, REST_R[ft.name]); set_orient(tb, REST_R[tb.name])
        tt = P(n + "Toe_End"); set_orient(tt, REST_R[tt.name])
    # ---------------- spine / chest
    b = breath
    s0, s1, s2 = CFG["spine"]
    for bn, deg in (("Spine", s0 + 0.3*b), ("Spine1", s1 + 0.5*b), ("Spine2", s2 + 0.9*b)):
        rot_about(P(bn), R, deg)
    for side in ("L", "R"):
        sh = P(side_n(side) + "Shoulder"); sx = side_sign(side)
        toward(sh, Vector((0, 1, 0)), CFG["clav_back"] - 0.4*b)
        toward(sh, Vector((0, 0, -1)), CFG["clav_down"] - 1.0*b)   # inhale lifts shoulders a hair
    # neck + head: vertical, chin level/slightly up (absolute orientation, cancels the spine arch)
    set_orient(P("Neck"), REST_R["mixamorig:Neck"])
    hd = REST_R["mixamorig:Head"]
    set_orient(P("Head"), Matrix.Rotation(math.radians(CFG["head_up"] + 0.4*b), 3, R) @ hd)
    upd()
    right_arm(); left_arm()
    for sd in ("R", "L"): calibrate_sign(sd)
    res = fit_fingers_to_handle("R")
    # anti-penetração: abre levemente o dedo que entra no cabo (folga extra de 2,5 mm por rodada) até < 1 mm
    clear = {}
    for _ in range(6):
        per = {}; penetration("R", per=per)
        bad = [f for f in FING if per.get(f, 0) > 0.001]
        if not bad: break
        for f in bad: clear[f] = clear.get(f, 0.0) + 0.0025
        res.update(fit_fingers_to_handle("R", only=bad, clear=clear))
    CFG["_clear"] = {k: round(v*1000, 1) for k, v in clear.items()}
    CFG["_fingR"] = {f: [round(v, 1) for v in t] + [round(c, 4)] for f, (t, c) in res.items()}
    idx2 = head(P("RightHandIndex2"))
    tb = fit_thumb("R", lambda pos: 1e4*(((pos[3] - idx2).length - 0.021)**2), True)
    CFG["_thumbR"] = [round(v, 1) for v in tb[0]] + [round(tb[1], 4)]
    sgn = CFG["_fsign_L"]
    fist = CFG.get("l_fist", {"Index": (78, 98, 55), "Middle": (82, 100, 55), "Ring": (86, 100, 55), "Pinky": (90, 100, 55)})
    for f, a in fist.items(): apply_angles("L", f, [(a[0], 0), (a[1], 0), (a[2], 0)], sgn)
    lidx2 = head(P("LeftHandIndex2")); lmid2 = head(P("LeftHandMiddle2"))
    tl = fit_thumb("L", lambda pos: 1e4*(((pos[3] - (lidx2*0.6 + lmid2*0.4)).length - 0.020)**2), False)
    CFG["_thumbL"] = [round(v, 1) for v in tl[0]] + [round(tl[1], 4)]
    return capture()

def side_n(side): return ("Right" if side == "R" else "Left")

def toward(pb, vec, deg):
    ax = ydir(pb).cross(vec.normalized())
    if ax.length < 1e-6: return
    rot_about(pb, ax, deg)

def capture():
    return {pb.name: (pb.rotation_quaternion.copy(), pb.location.copy()) for pb in PB if not pb.name.startswith("Dread_")}


# ------------------------------------------------------------------ finger FK / fitting
def chain(side, f):
    n = side_n(side); return [P(f"{n}Hand{f}{k}") for k in range(1, 5)]

def bone_mats(pbs): return [W(pb).copy() for pb in pbs]

def fk_positions(Bs, angs, axes_fn):
    """Bs: world rest mats of bones 1..4 (with fingers at zero), angs: per joint (x,z) euler, returns heads of 1..4"""
    M = None; out = []
    for k in range(len(Bs)):
        if k == 0: Mk = Bs[0]
        else: Mk = M @ (Bs[k-1].inverted() @ Bs[k])
        if k < 3:
            x, z = angs[k]
            Rl = Euler((math.radians(x), 0, math.radians(z)), 'XYZ').to_matrix().to_4x4()
            Mk = Mk @ Rl
        M = Mk; out.append(Mk.translation.copy())
    return out

def line_dist(p, P0, D):
    v = p - P0; return (v - D * v.dot(D)).length

def apply_angles(side, f, angs, sign):
    pbs = chain(side, f)
    for k in range(3):
        x, z = angs[k]; pbs[k].rotation_mode = 'XYZ'
        pbs[k].rotation_euler = (math.radians(x*sign), 0, math.radians(z))
    upd()

def sword_axis():
    sw = SWORD.matrix_world
    P0 = sw @ MESH_HANDLE; D = (sw.to_3x3() @ Vector((0, 1, 0))).normalized()
    return P0, D

def fit_fingers_to_handle(side, only=None, clear=None):
    P0, D = sword_axis(); r_h = CFG.get("handle_r", 0.025); r_f = 0.0085; tgt0 = r_h + r_f
    sign = CFG["_fsign_" + side]; res = {}
    for f in (only or FING):
        tgt = tgt0 + (clear or {}).get(f, 0.0)
        Bs = bone_mats(chain(side, f))
        def cost(p):
            t1, t2, t3 = [min(max(v, -5), 112) for v in p]
            pen = sum(max(0, abs(v) - 112) for v in p)
            pos = fk_positions(Bs, [(t1*sign, 0), (t2*sign, 0), (t3*sign, 0)], None)
            c = sum((line_dist(pos[i], P0, D) - tgt)**2 for i in (1, 2, 3))
            c += (max(0, tgt - 0.004 - line_dist(pos[0], P0, D)))**2          # MCP must not enter the handle
            return c*1e4 + 1e-5*(t1*t1 + t2*t2 + t3*t3) + pen
        best = None
        for st in ((40, 50, 30), (70, 80, 50), (15, 20, 10)):
            p, c = nm(cost, list(st), [12, 12, 12], 160)
            if best is None or c < best[1]: best = (p, c)
        t = [min(max(v, -5), 112) for v in best[0]]; res[f] = (t, best[1])
        apply_angles(side, f, [(t[0], 0), (t[1], 0), (t[2], 0)], sign)
    return res

def fit_thumb(side, target_fn, handle=True):
    n = side_n(side); pbs = [P(f"{n}HandThumb{k}") for k in range(1, 5)]
    Bs = bone_mats(pbs); P0, D = sword_axis()
    def pose_pos(p):
        x1, z1, x2, z2, x3 = p
        return fk_positions(Bs, [(x1, z1), (x2, z2), (x3, 0)], None)
    def cost(p):
        pos = pose_pos(p)
        pen = sum(max(0, abs(v) - 70)**2 for v in p) * 1e-3
        c = target_fn(pos)
        if handle:
            c += 1e4*sum((line_dist(pos[i], P0, D) - (CFG.get("handle_r", 0.025) + 0.008))**2 for i in (2, 3)) * 0.3
        return c + pen
    best = None
    for st in ((20, 0, 20, 0, 20), (-20, 20, 20, 0, 10), (30, -20, 30, 10, 20), (0, 30, 10, 20, 30)):
        p, c = nm(cost, list(st), [15]*5, 300)
        if best is None or c < best[1]: best = (p, c)
    x1, z1, x2, z2, x3 = best[0]
    for k, (x, z) in enumerate(((x1, z1), (x2, z2), (x3, 0))):
        pbs[k].rotation_mode = 'XYZ'; pbs[k].rotation_euler = (math.radians(x), 0, math.radians(z))
    upd(); return best

def penetration(side, rf=0.0085, per=None, knuck=None):
    sw = SWORD.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = sw.to_mesh()
    verts = [SWORD.matrix_world @ v.co for v in me.vertices]; polys = [tuple(p.vertices) for p in me.polygons]
    bvh = BVHTree.FromPolygons(verts, polys)
    worst = 0; where = None
    n = side_n(side)
    for f in FING + ("Thumb",):
        pbs = [P(f"{n}Hand{f}{k}") for k in range(1, 5)]
        pts = [head(p) for p in pbs]
        samples = []
        for i in range(len(pts)):
            samples.append(pts[i])
            if i < len(pts)-1: samples.append((pts[i] + pts[i+1]) * 0.5)
        for si, p in enumerate(samples):
            loc, nrm, idx, dist = bvh.find_nearest(p)
            if loc is None: continue
            inside = (p - loc).dot(nrm) < 0
            pen = (rf + dist) if inside else max(0, rf - dist)
            if per is not None and si > 0: per[f] = max(per.get(f, 0), pen)
            if knuck is not None and si == 0: knuck[f] = max(knuck.get(f, 0), pen)
            if pen > worst: worst = pen; where = (f, si, round(dist*1000, 1), inside)
    return worst, where

# ------------------------------------------------------------------ arms
def hand_world(Wp, Rh):
    return Matrix.Translation(Wp) @ Rh.to_4x4() @ Matrix.Diagonal((S_HAND, S_HAND, S_HAND, 1))

def right_arm(dry=False, el=None, gt_override=None):
    ua, fa, hand = P("RightArm"), P("RightForeArm"), P("RightHand")
    S = head(ua)
    Lu = (REST_W[fa.name].translation - REST_W[ua.name].translation).length
    Lf = (REST_W[hand.name].translation - REST_W[fa.name].translation).length
    gt = Vector(CFG["r_grip"] if gt_override is None else gt_override); rr, ff, dd = CFG["r_blade"]
    if el is not None: rr, ff, dd = 0.05, math.cos(math.radians(el)), math.sin(math.radians(el))
    d_t = (R*rr + F*ff + (-U)*dd).normalized()
    pole = Vector((-0.5, 0.9, -0.2))
    perp1 = d_t.cross(U).normalized(); perp2 = d_t.cross(perp1).normalized()
    q0 = blade_loc.rotation_difference(d_t)
    R0 = q0.to_matrix()
    # palm side axis in hand-bone space: local +Z (palm in T-pose-down); neutral: palm faces inward (+X world) and a bit forward
    n_t = (-R*1.0 + F*0.3).normalized()
    def eval_(p, full=False):
        phi, a, b = p
        Rh = Matrix.Rotation(math.radians(phi), 3, d_t) @ Matrix.Rotation(math.radians(a), 3, perp1) @ Matrix.Rotation(math.radians(b), 3, perp2) @ R0
        # grip target -> wrist position: socket = hand_world @ SOCK_loc ; use sword object position (pivot)
        # sword pivot in hand bone space:
        # hand_world(Wp,Rh) @ SW_loc has translation Wp + Rh*S_HAND*SW_loc.translation(hand-bone units are 1:1 via diag scale)
        off = Rh @ (SW_loc.translation * S_HAND)
        Wp = gt - off
        E = two_bone(S, Wp, Lu, Lf, pole)
        fdir = (Wp - E).normalized()
        hy = Rh @ Vector((0, 1, 0)); hz = Rh @ Vector((0, 0, 1))
        blade = Rh @ blade_loc
        dev = ang(fdir, hy)
        # pronation: palm axis relative to target, measured about forearm axis
        hzp = hz - fdir*hz.dot(fdir); ntp = n_t - fdir*n_t.dot(fdir)
        pron = ang(hzp, ntp)
        cost = CFG['w_blade']*ang(blade, d_t) + 0.35*dev + 2.0*max(0, dev - CFG['dev_free']) + 0.30*pron
        if full: return cost, Wp, E, Rh, dev, pron, ang(blade, d_t)
        return cost
    best = None
    for phi0 in range(-180, 180, 30):
        p, c = nm(eval_, [phi0, 0, 0], [20, 6, 6], 120)
        if best is None or c < best[1]: best = (p, c)
    cost, Wp, E, Rh, dev, pron, berr = eval_(best[0], True)
    if dry: return dict(cost=cost, dev=dev, pron=pron, berr=berr, p=best[0], fdir_el=math.degrees(math.asin(((Wp-E).normalized()).z)), fwd=-(Wp-E).normalized().y)
    swing_to(ua, E - S)
    swing_to(fa, Wp - head(fa))
    # distribute pronation: forearm takes half of the roll between swing-only and final hand
    set_orient(hand, Rh)
    CFG["_r"] = dict(cost=cost, dev=dev, pron=pron, blade_err=berr, phi=best[0])
    # forearm half twist (skin candy-wrapper relief)
    hw = W(hand); fw = W(fa)
    upd()

def left_arm():
    ua, fa, hand = P("LeftArm"), P("LeftForeArm"), P("LeftHand")
    S = head(ua)
    Lu = (REST_W[fa.name].translation - REST_W[ua.name].translation).length
    Lf = (REST_W[hand.name].translation - REST_W[fa.name].translation).length
    if CFG["l_mode"] == "hip":
        Wp = Vector(CFG["l_wrist"]); pole = Vector((0.7, 1.0, 0.0))
        E = two_bone(S, Wp, Lu, Lf, pole)
        swing_to(ua, E - S); swing_to(fa, Wp - head(fa))
        # fist on hip: fingers down/inward/forward, palm facing the body
        Y = Vector((-0.30, -0.30, -0.90)).normalized(); Z = Vector((-0.9, 0.4, 0.0)); Z = (Z - Y*Z.dot(Y)).normalized()
        X = Y.cross(Z).normalized()
        Rh = Matrix(((X.x, Y.x, Z.x), (X.y, Y.y, Z.y), (X.z, Y.z, Z.z)))
        set_orient(hand, Rh)
    else:
        Wp = Vector((0.27, -0.05, 0.98)); pole = Vector((0.5, 1.0, 0))
        E = two_bone(S, Wp, Lu, Lf, pole)
        swing_to(ua, E - S); swing_to(fa, Wp - head(fa))
        Y = (Wp - E).normalized(); Z = Vector((-1, 0.2, 0)); Z = (Z - Y*Z.dot(Y)).normalized(); X = Y.cross(Z).normalized()
        set_orient(hand, Matrix(((X.x, Y.x, Z.x), (X.y, Y.y, Z.y), (X.z, Y.z, Z.z))))

# ------------------------------------------------------------------ fingers (local single-axis curl)
def curl_finger(side, f, amounts):
    n = side_n(side)
    for k, a in enumerate(amounts, start=1):
        pb = P(f"{n}Hand{f}{k}")
        pb.rotation_mode = 'XYZ'
        pb.rotation_euler = (math.radians(a * CFG.get("_fsign_" + side, 1)), 0, 0)
    upd()

def calibrate_sign(side):
    # +X euler on proximal should move the fingertip toward the palm side (+Z of the bone frame)
    n = side_n(side); pb = P(f"{n}HandMiddle1"); t0 = head(P(f"{n}HandMiddle3"))
    pb.rotation_mode = 'XYZ'; pb.rotation_euler = (math.radians(20), 0, 0); upd()
    t1 = head(P(f"{n}HandMiddle3")); pb.rotation_euler = (0, 0, 0); upd()
    zdir = (W(pb).to_3x3() @ Vector((0, 0, 1))).normalized()
    CFG["_fsign_" + side] = 1 if (t1 - t0).dot(zdir) > 0 else -1

if __name__ == "__main__" and CFG.get("scan"):
    build(0.0)
    for gz in (0.95,):
        for gy in (-0.04, -0.10, -0.18):
            for el in (20, 30, 38, 45, 55):
                reset_pose(); 
                r = right_arm(dry=True, el=el, gt_override=(-0.29, gy, gz)) if False else None
    # scan with arm only at current spine state
    for gz in (0.88, 0.91, 0.94):
      for gy in (0.0, -0.06):
        for el in (38, 48):
            r = right_arm(dry=True, el=el, gt_override=(-0.28, gy, gz))
            print("SCAN gz=%.2f gy=%.2f el=%d -> cost %.1f dev %.1f berr %.1f pron %.1f forearm_el %.0f fwd %.2f" % (gz, gy, el, r["cost"], r["dev"], r["berr"], r["pron"], r["fdir_el"], r["fwd"]))
    raise SystemExit
if __name__ == "__main__":
    outdir = "/var/tmp/hero_pose_caps"
    stateA = build(0.0)
    infoA = dict(CFG["_r"])
    print("RIGHT ARM", json.dumps({k: (round(v, 2) if isinstance(v, float) else v) for k, v in CFG["_r"].items() if k != "phi"}), "phi,a,b", [round(x, 1) for x in CFG["_r"]["phi"]])
    # measurements
    def meas():
        hips = head(P("Hips")); neck = head(P("Neck")); hd = head(P("Head"))
        sp = (head(P("Spine2")) - hips)
        sag = math.degrees(math.atan2(sp.y*-1, sp.z))  # + = leaning forward
        shl = head(P("LeftArm")) - head(P("RightArm")); sline = math.degrees(math.atan2(shl.z, abs(shl.x)))
        dg = bpy.context.evaluated_depsgraph_get(); me = MESH.evaluated_get(dg).to_mesh(); mw = MESH.matrix_world
        zmin = min((mw @ v.co).z for v in me.vertices)
        print("MEAS spine_lean_fwd_deg=%.1f (neg=back)  shoulder_line_tilt=%.1f  head_fwd_of_hips_cm=%.1f  head_fwd_of_neck_cm=%.1f  mesh_zmin=%.3f hips_z=%.3f" % (sag, sline, (hips.y - hd.y)*100, (neck.y - hd.y)*100, zmin, hips.z))
    meas()
    print("FINGERS R", json.dumps(CFG["_fingR"]), "thumb", CFG["_thumbR"], "| L thumb", CFG["_thumbL"], "signs", CFG["_fsign_R"], CFG["_fsign_L"])
    per = {}; kn = {}; pw, pwh = penetration("R", per=per, knuck=kn); print("PENETRATION R max_mm=%.1f at %s fingers=%s knuckles=%s clear_mm=%s" % (pw*1000, pwh, {k: round(v*1000,1) for k,v in per.items()}, {k: round(v*1000,1) for k,v in kn.items()}, CFG.get("_clear")))
    if CFG.get("norender"): raise SystemExit
    gp = SOCK.matrix_world.translation; print("GRIP world", tuple(round(x,3) for x in gp))
    hr = head(P("RightHand")); hl = head(P("LeftHand"))
    # write a working copy blend (never the operator's original)
    arm.animation_data_create()
    arm.animation_data.action = None
    sc.frame_set(1)
    files = render_set(TAG, outdir, handR=hr, handL=hl)
    print("RENDERS", files)
    bpy.ops.wm.save_as_mainfile(filepath="/var/tmp/hero_pose_scratch/bl/work_%s.blend" % TAG)
