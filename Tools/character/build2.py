# Guest character: body, eyes, skeleton, yukata (top, sleeves, skirt, collar), obi with bow, geta, hair. Saves /tmp/char/guest.blend
from common import *
bpy.ops.wm.read_factory_settings(use_empty=True)
B = Base(); P = B.P
OUT = {}

# ---------------- skeleton ----------------
arm = bpy.data.armatures.new('GuestRig'); RIG = link(bpy.data.objects.new('GuestRig', arm))
bpy.context.view_layer.objects.active = RIG; bpy.ops.object.mode_set(mode='EDIT')
order = []
def visit(n):
    if n in order: return
    if B.rig[n]['parent']: visit(B.rig[n]['parent'])
    order.append(n)
for n in B.rig: visit(n)
for n in order:
    b = B.rig[n]; eb = arm.edit_bones.new(n); eb.head = Vector(B.joint[n]); eb.tail = Vector(B.tail[n])
    if (eb.tail - eb.head).length < 0.01: eb.tail = eb.head + (eb.tail - eb.head).normalized() * 0.03 if (eb.tail - eb.head).length > 1e-6 else eb.head + Vector((0, 0, 0.03))
    eb.roll = b['roll']
    if b['parent']: eb.parent = arm.edit_bones[b['parent']]
bpy.ops.object.mode_set(mode='OBJECT')

def bind(ob, weights=None):
    if weights is not None: set_weights(ob, weights)
    m = ob.modifiers.new('Armature', 'ARMATURE'); m.object = RIG; ob.parent = RIG

def bw(vi): return dict(B.wmap.get(vi, {'spine_01': 1.0}))
J = B.joint
def norm(v): v = np.asarray(v, float); return v / (np.linalg.norm(v) + 1e-9)

# ---------------- body ----------------
bf = B.faces({'body'}); bv = sorted({v for i in bf for v in B.F[i]}); brm = {v: k for k, v in enumerate(bv)}
body = mesh_from('Body', P[bv], [[brm[v] for v in B.F[i]] for i in bf], [[B.VT[t] for t in B.FT[i]] for i in bf])
bind(body, [bw(v) for v in bv])
OUT['body_map'] = bv
# BVH of the body for clearances
bvh_body = BVHTree.FromPolygons([tuple(p) for p in P[bv]], [[brm[v] for v in B.F[i]] for i in bf])

# ---------------- eyes ----------------
ef = B.faces({'helper-l-eye', 'helper-r-eye'}); ev = sorted({v for i in ef for v in B.F[i]}); erm = {v: k for k, v in enumerate(ev)}
eye_uv = []
for i in ef:
    fu = []
    for v in B.F[i]:
        side = 'helper-l-eye' if v in set(B.VG['helper-l-eye']) else 'helper-r-eye'
        c = P[B.VG[side]].mean(0); r = (P[B.VG[side]].max(0) - P[B.VG[side]].min(0)) / 2
        d = (P[v] - c) / r; fu.append((0.5 + d[0] * 0.5, 0.5 + d[2] * 0.5))   # front projection (iris at the centre)
    eye_uv.append(fu)
eyes = mesh_from('Eyes', P[ev], [[erm[v] for v in B.F[i]] for i in ef], eye_uv)
bind(eyes, [{'head': 1.0}] * len(ev))

# ---------------- collar line (V neck), as z of the opening for an angle around the neck ----------------
NECK_C = np.array([0.0, -0.01])
def collar_z(x, y):
    """z of the neck opening: a narrow V in front (crossing at 1.215 m), the nape a little open at the back (えり抜き)."""
    ax = np.abs(x)
    front = 1.215 + ax * 2.45
    back = 1.338 + np.maximum(0, ax - 0.045) * 1.6
    k = smoothstep(-0.07, 0.0, y)          # 0 in front of the neck, 1 behind it
    return np.minimum(1.42, front * (1 - k) + back * k)
# ---------------- yukata top (from the tights helper) ----------------
TORSO = {'pelvis', 'spine_01', 'spine_02', 'spine_03', 'clavicle_l', 'clavicle_r', 'neck_01'}
tv_all = set(B.VG['helper-tights'])
tf = []
for i in B.faces({'helper-tights'}):
    vs = B.F[i]; ok = True; below = False
    for v in vs:
        p = P[v]; d = B.dominant(v)
        if p[2] < 0.955: ok = False; break
        if d in ('upperarm_l', 'upperarm_r'):
            s_ = 'l' if p[0] > 0 else 'r'; a, b = J['upperarm_' + s_], J['lowerarm_' + s_]
            if np.dot(p - a, norm(b - a)) > 0.11: ok = False; break
        elif d not in TORSO: ok = False; break
        if p[2] <= collar_z(p[0], p[1]): below = True
    if ok and below: tf.append(i)
tvs = sorted({v for i in tf for v in B.F[i]}); trm = {v: k for k, v in enumerate(tvs)}
TP = P[tvs].copy(); TF = [[trm[v] for v in B.F[i]] for i in tf]
cz = collar_z(TP[:, 0], TP[:, 1]); TP[:, 2] = np.minimum(TP[:, 2], cz)      # a clean neck line
# neighbours for smoothing
nbr = [set() for _ in tvs]
for f in TF:
    for k in range(len(f)): nbr[f[k]].add(f[k - 1]); nbr[f[k]].add(f[(k + 1) % len(f)])
def relax(X, iters, lam, fixed=None):
    X = X.copy()
    for _ in range(iters):
        avg = np.array([X[list(n)].mean(0) if n else X[i] for i, n in enumerate(nbr)])
        upd = X + lam * (avg - X)
        if fixed is not None: upd[fixed] = X[fixed]
        X = upd
    return X
def push_out(X, clear):
    for i, p in enumerate(X):
        loc, nrm, idx, dist = bvh_body.find_nearest(Vector(p))
        if loc is None: continue
        d = Vector(p) - loc; inside = d.dot(nrm) < 0
        if inside or d.length < clear[i]: X[i] = np.array(loc + nrm * clear[i])
    return X
clear = 0.010 + 0.006 * smoothstep(1.13, 1.25, TP[:, 2]) * (TP[:, 1] < 0)   # a little more room over the bust
TP = push_out(TP, clear)
TP = relax(TP, 8, 0.5); TP[:, 2] = np.minimum(TP[:, 2], collar_z(TP[:, 0], TP[:, 1]))   # fabric hides anatomy
TP = push_out(TP, clear)
TP = relax(TP, 3, 0.4); TP = push_out(TP, clear * 0.9)
top = mesh_from('YukataTop', TP, TF)
bind(top, [bw(v) for v in tvs])

# ---------------- skirt (from the skirt helper), down to the ankle, slightly narrowing ----------------
sf = B.faces({'helper-skirt'}); sv = sorted({v for i in sf for v in B.F[i]}); srm = {v: k for k, v in enumerate(sv)}
SP = P[sv].copy()
z0, z1 = SP[:, 2].min(), SP[:, 2].max()
HEM = GETA_H + 0.032
t = (z1 - SP[:, 2]) / (z1 - z0)                       # 0 waist .. 1 hem
SP[:, 2] = z1 - t * (z1 - HEM)
cx = 0.0; cy = SP[:, 1].mean()
narrow = 1 - 0.10 * smoothstep(0.45, 1.0, t)           # 裾すぼまり
SP[:, 0] = cx + (SP[:, 0] - cx) * narrow; SP[:, 1] = cy + (SP[:, 1] - cy) * narrow
# keep clear of the legs and hips
SP = push_out(SP, np.full(len(SP), 0.012))
# the upper front panel (wearer's left, +x) laps over to the wearer's right: a small step at its edge
edge_x = -0.075 - 0.02 * t
over = (SP[:, 1] < cy) & (SP[:, 0] > edge_x)
nrm_out = np.stack([SP[:, 0] - cx, SP[:, 1] - cy, np.zeros(len(SP))], -1); nrm_out /= np.linalg.norm(nrm_out, axis=1, keepdims=True) + 1e-9
SP[over] += nrm_out[over] * 0.004
skirt = mesh_from('YukataSkirt', SP, [[srm[v] for v in B.F[i]] for i in sf])
sw = []
for k, p in enumerate(SP):
    tt = float(t[k]); side = 1 / (1 + math.exp(-p[0] / 0.035))
    leg = 0.56 * smoothstep(0.05, 0.75, tt); calf = 0.40 * smoothstep(0.45, 1.0, tt)
    w = {'pelvis': max(0.0, 1 - leg - calf) * 0.7, 'spine_01': max(0.0, 1 - leg - calf) * 0.3 * (1 - tt)}
    w['thigh_l'] = leg * side; w['thigh_r'] = leg * (1 - side); w['calf_l'] = calf * side; w['calf_r'] = calf * (1 - side)
    sw.append(w)
bind(skirt, sw)
OUT['skirt_t'] = t.tolist()

# ---------------- sleeves ----------------
def sleeve(s):
    sh, el, wr = J['upperarm_' + s], J['lowerarm_' + s], J['hand_' + s]
    L1, L2 = np.linalg.norm(el - sh), np.linalg.norm(wr - el)
    s0, s1 = 0.06, L1 + L2 - 0.055                      # from under the shoulder seam to just above the wrist
    NR, NA = 16, 28
    def at(d):
        if d <= L1: return sh + norm(el - sh) * d, norm(el - sh)
        k = min(1.0, (d - L1) / 0.08); u = norm((1 - k) * norm(el - sh) + k * norm(wr - el))
        return el + norm(wr - el) * (d - L1), u
    verts, rings, wts = [], [], []
    back = np.array([0, 1.0, 0]); up = np.array([0, 0, 1.0])
    # the bag (tamoto) hangs behind the arm when the arm is down at the side: design it in that pose, bring it back to the rig's A-pose
    sg = 1.0 if s == 'l' else -1.0; BW = arm_hang(J, s).T @ axis_angle(HANG[s], -sg * math.radians(70)) @ unit((sg * 0.2, 1.0, -0.32))   # the idle/walk poses turn the hanging arm in by 70° (palms to the thighs): design the bag for that
    for r in range(NR):
        tt = r / (NR - 1); d = s0 + (s1 - s0) * tt; c, u = at(d)
        v_up = norm(up - u * np.dot(up, u)); w_ = np.cross(u, v_up)
        bdir = norm(BW - u * np.dot(BW, u))
        rad = 0.078 - 0.022 * float(smoothstep(0.0, 0.5, tt))
        bag = 0.02 + 0.105 * float(smoothstep(0.05, 0.7, tt))
        ring = []
        for a in range(NA):
            al = 2 * math.pi * a / NA; dirv = math.cos(al) * v_up + math.sin(al) * w_
            k = max(0.0, float(np.dot(dirv, bdir))) ** 1.7
            p = c + dirv * rad + bdir * bag * k
            ring.append(len(verts)); verts.append(p)
            wu = 1 - float(smoothstep(L1 - 0.05, L1 + 0.10, d))
            wts.append({'upperarm_' + s: wu, 'lowerarm_' + s: 1 - wu})
        rings.append(ring)
    faces, fuv = [], []
    dv = [(s0 + (s1 - s0) * r / (NR - 1)) / 0.42 for r in range(NR)]
    for r in range(NR - 1):
        for a in range(NA):
            faces.append([rings[r][a], rings[r][(a + 1) % NA], rings[r + 1][(a + 1) % NA], rings[r + 1][a]])
            fuv.append([(2 * a / NA, dv[r]), (2 * (a + 1) / NA, dv[r]), (2 * (a + 1) / NA, dv[r + 1]), (2 * a / NA, dv[r + 1])])
    # cuff wall: bridge the last ring to a hand opening around the wrist
    c, u = at(s1); v_up = norm(up - u * np.dot(up, u)); w_ = np.cross(u, v_up); inner = []
    for a in range(NA):
        al = 2 * math.pi * a / NA; inner.append(len(verts)); verts.append(c + (math.cos(al) * v_up + math.sin(al) * w_) * 0.052 + u * 0.004)
        wts.append({'lowerarm_' + s: 1.0})
    for a in range(NA):
        faces.append([rings[-1][a], rings[-1][(a + 1) % NA], inner[(a + 1) % NA], inner[a]][::-1])
        fuv.append([(2 * a / NA, dv[-1]), (2 * (a + 1) / NA, dv[-1]), (2 * (a + 1) / NA, dv[-1] + 0.06), (2 * a / NA, dv[-1] + 0.06)][::-1])
    ob = mesh_from('Sleeve_' + s, np.array(verts), faces, fuv)
    bind(ob, wts); return ob
sleeves = [sleeve('l'), sleeve('r')]


# ---------------- helpers for extra parts ----------------
def world_bvh(obs):
    V, Fc = [], []
    for o in obs:
        base = len(V); me = o.data
        V += [tuple(v.co) for v in me.vertices]; Fc += [[base + i for i in p.vertices] for p in me.polygons]
    return BVHTree.FromPolygons(V, Fc)
def tube(name, pts, radii, sides=10, cap=True, ulen=0.05):
    """Swept tube; returns verts, faces, per-face uvs (u along the length in units of ulen, v round)."""
    pts = [np.asarray(p, float) for p in pts]; verts, faces, rings, uvs = [], [], [], []
    prev_n = None; acc = [0.0]
    for i in range(1, len(pts)): acc.append(acc[-1] + float(np.linalg.norm(pts[i] - pts[i - 1])))
    for i, p in enumerate(pts):
        t_ = norm(pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)])
        n0 = np.cross(t_, [0, 0, 1.0]) if prev_n is None else prev_n - t_ * np.dot(prev_n, t_)
        if np.linalg.norm(n0) < 1e-6: n0 = np.cross(t_, [1.0, 0, 0])
        n0 = norm(n0); prev_n = n0; b0 = np.cross(t_, n0); ring = []
        for a in range(sides):
            al = 2 * math.pi * a / sides; ring.append(len(verts)); verts.append(p + (math.cos(al) * n0 + math.sin(al) * b0) * radii[i])
        rings.append(ring)
    for r in range(len(rings) - 1):
        for a in range(sides):
            faces.append([rings[r][a], rings[r][(a + 1) % sides], rings[r + 1][(a + 1) % sides], rings[r + 1][a]])
            u0, u1 = acc[r] / ulen, acc[r + 1] / ulen; uvs.append([(u0, a / sides), (u0, (a + 1) / sides), (u1, (a + 1) / sides), (u1, a / sides)])
    if cap:
        for ring, p in ((rings[0], pts[0]), (rings[-1], pts[-1])):
            c = len(verts); verts.append(p)
            for a in range(sides):
                faces.append([ring[a], ring[(a + 1) % sides], c] if ring is rings[-1] else [ring[(a + 1) % sides], ring[a], c]); uvs.append([(0.5, 0.5)] * 3)
    return verts, faces, uvs
def spline(ctrl, n):
    ctrl = [np.asarray(c, float) for c in ctrl]; P_ = [ctrl[0]] + ctrl + [ctrl[-1]]; out = []
    for i in range(1, len(P_) - 2):
        for k in range(n):
            t_ = k / n; p0, p1, p2, p3 = P_[i - 1], P_[i], P_[i + 1], P_[i + 2]
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t_ + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t_ ** 2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t_ ** 3))
    out.append(ctrl[-1]); return out
def pillow(name, size, center, rot=(0, 0, 0), level=2):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = link(bpy.data.objects.new(name, me)); ob.scale = size; ob.location = center; ob.rotation_euler = rot
    m = ob.modifiers.new('S', 'SUBSURF'); m.levels = level; m.render_levels = level
    dg = bpy.context.evaluated_depsgraph_get(); ev = ob.evaluated_get(dg); me2 = bpy.data.meshes.new_from_object(ev)
    me2.transform(ob.matrix_world); ob.modifiers.clear(); ob.data = me2; ob.matrix_world = Matrix.Identity(4)
    for p in me2.polygons: p.use_smooth = True
    return ob
def join(name, obs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]; bpy.ops.object.join(); obs[0].name = name; obs[0].data.name = name; return obs[0]

# ---------------- collar band (eri) along the neck opening, and the overlap line down to the obi ----------------
bm = bmesh.new(); bm.from_mesh(top.data); bm.edges.ensure_lookup_table(); bm.verts.ensure_lookup_table()
bedges = [e for e in bm.edges if e.is_boundary and min(v.co.z for v in e.verts) > 1.12]
adj = {}
for e in bedges:
    a, b = e.verts[0].index, e.verts[1].index; adj.setdefault(a, []).append(b); adj.setdefault(b, []).append(a)
start = min(adj, key=lambda i: -bm.verts[i].co.y)   # back of the neck
loop = [start]; prev = None
while True:
    nx = [n for n in adj[loop[-1]] if n != prev]
    if not nx or nx[0] == start: break
    prev = loop[-1]; loop.append(nx[0])
    if len(loop) > 2000: break
LP = np.array([tuple(bm.verts[i].co) for i in loop]); bm.free()
def resample(pts, n, closed):
    pts = np.asarray(pts); seg = np.vstack([pts, pts[:1]]) if closed else pts
    d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(seg, axis=0), axis=1))]; s_ = np.linspace(0, d[-1], n, endpoint=not closed)
    return np.stack([np.interp(s_, d, seg[:, k]) for k in range(3)], -1)
LP = resample(LP, 120, True)
for _ in range(6): LP = (np.roll(LP, 1, 0) + 2 * LP + np.roll(LP, -1, 0)) / 4
bvh_top = world_bvh([top])
def band(name, pts, closed, width, side_sign_fn, lift=0.004, v0=0.0, smooth=6):
    """A folded fabric band along a line on the top: per point, the surface normal and the across direction are
    smoothed along the line first (no wavy edge), then a rounded profile is swept. UV: u along (0.5 m a tile), v across."""
    n = len(pts); locs, nns, ds = [], [], []
    for i, p in enumerate(pts):
        loc, nrm, _, _ = bvh_top.find_nearest(Vector(p)); locs.append(np.array(loc)); nns.append(np.array(nrm))
    locs = np.array(locs); nns = np.array(nns)
    for _ in range(smooth):
        if closed: nns = (np.roll(nns, 1, 0) + 2 * nns + np.roll(nns, -1, 0)) / 4
        else: nns[1:-1] = (nns[:-2] + 2 * nns[1:-1] + nns[2:]) / 4
        nns /= np.linalg.norm(nns, axis=1, keepdims=True)
    for i in range(n):
        t_ = norm(locs[(i + 1) % n] - locs[i - 1]) if closed else norm(locs[min(i + 1, n - 1)] - locs[max(i - 1, 0)])
        d = norm(np.cross(nns[i], t_)); ds.append(d * side_sign_fn(locs[i], d))
    ds = np.array(ds)
    for _ in range(smooth):
        if closed: ds = (np.roll(ds, 1, 0) + 2 * ds + np.roll(ds, -1, 0)) / 4
        else: ds[1:-1] = (ds[:-2] + 2 * ds[1:-1] + ds[2:]) / 4
        ds /= np.linalg.norm(ds, axis=1, keepdims=True)
    prof = [(-0.006, -0.002), (-0.002, lift + 0.0015), (0.012, lift + 0.0025), (width * 0.75, lift + 0.0015), (width, 0.0005)]
    vs = [v0 + (1 - v0) * (a + 0.006) / (width + 0.006) for a, _ in prof]
    acc = [0.0]
    for i in range(1, n + (1 if closed else 0)): acc.append(acc[-1] + float(np.linalg.norm(locs[i % n] - locs[i - 1])))
    verts, rows = [], []
    for i in range(n):
        row = []
        for a, h in prof: row.append(len(verts)); verts.append(locs[i] + ds[i] * a + nns[i] * h)
        rows.append(row)
    faces, fuv = [], []
    rng = range(n) if closed else range(n - 1)
    for i in rng:
        r0, r1 = rows[i], rows[(i + 1) % n]; u0, u1 = acc[i] / 0.5, acc[i + 1] / 0.5
        for k in range(len(r0) - 1):
            faces.append([r0[k], r0[k + 1], r1[k + 1], r1[k]]); fuv.append([(u0, vs[k]), (u0, vs[k + 1]), (u1, vs[k + 1]), (u1, vs[k])])
    return mesh_from(name, np.array(verts), faces, fuv)
collar = band('Collar', LP, True, 0.042, lambda p, d: 1 if d[2] < 0 else -1)
# overlap line: from the crossing down under the obi, the wearer's left panel lies on top
cross = LP[np.argmin(LP[:, 2] + (LP[:, 1] > 0) * 9)]
ov = []
for k in range(14):
    z = cross[2] - k * 0.011; x = cross[0] - (cross[2] - z) * 0.9
    hit = bvh_top.ray_cast(Vector((x, -0.6, z)), Vector((0, 1, 0)))
    if hit[0] is not None: ov.append(np.array(hit[0]))
overlap = band('CollarOverlap', np.array(ov), False, 0.034, lambda p, d: 1 if d[0] > 0 else -1, lift=0.005, v0=0.34, smooth=3)
cw = []
for o in (collar, overlap):
    ws = []
    for v in o.data.vertices:
        loc, _, idx, _ = bvh_body.find_nearest(v.co); fv = body.data.polygons[idx].vertices[0]; ws.append(bw(bv[fv]))
    bind(o, ws)

# ---------------- obi with cord and bunko bow ----------------
bvh_all = world_bvh([top, skirt])
CY = -0.012; Z0, Z1 = 0.985, 1.142; NPHI = 56
rad = np.zeros(NPHI)
for j in range(NPHI):
    ph = 2 * math.pi * j / NPHI; dv = np.array([math.sin(ph), -math.cos(ph), 0.0]); best = 0
    for z in np.linspace(Z0, Z1, 7):
        o_ = np.array([0, CY, z]) + dv * 0.45; hit = bvh_all.ray_cast(Vector(o_), Vector(-dv), 0.45)
        if hit[0] is not None: best = max(best, 0.45 - hit[3])
    rad[j] = min(best, 0.2) + 0.011
for _ in range(4): rad = (np.roll(rad, 1) + 2 * rad + np.roll(rad, -1)) / 4
prof = [(Z0, -0.012), (Z0, -0.004), (Z0 + 0.005, 0.0), (0.5 * (Z0 + Z1), 0.003), (Z1 - 0.005, 0.0), (Z1, -0.004), (Z1, -0.012)]
ov_, of_ = [], []
for j in range(NPHI):
    ph = 2 * math.pi * j / NPHI; dv = np.array([math.sin(ph), -math.cos(ph), 0.0])
    for z, dr in prof: ov_.append(np.array([0, CY, z]) + dv * (rad[j] + dr))
NP_ = len(prof)
ouv = []; pv = [min(1.0, max(0.0, (z - Z0) / (Z1 - Z0))) for z, _ in prof]; pv[0], pv[-1] = -0.04, 1.04
for j in range(NPHI):
    for k in range(NP_ - 1):
        a = j * NP_ + k; b = ((j + 1) % NPHI) * NP_ + k; of_.append([a, b, b + 1, a + 1])
        u0, u1 = j / NPHI * 2, (j + 1) / NPHI * 2; ouv.append([(u0, pv[k]), (u1, pv[k]), (u1, pv[k + 1]), (u0, pv[k + 1])])
obi = mesh_from('Obi', np.array(ov_), of_, ouv)
# 帯締め (cord) round the middle of the obi
cord_pts = [np.array([0, CY, 1.065]) + np.array([math.sin(2 * math.pi * j / NPHI), -math.cos(2 * math.pi * j / NPHI), 0]) * (rad[j] + 0.0045) for j in range(NPHI)] 
cv, cf, cu = tube('Cord', cord_pts + [cord_pts[0]], [0.0042] * (NPHI + 1), 8, cap=False, ulen=0.1)
cord = mesh_from('ObiCord', np.array(cv), cf, cu)
# bow at the back
rb_ = rad[NPHI // 2]; BC = np.array([0, CY + rb_ + 0.02, 1.085])
def loft(name, cs, hh, ht, ax_h, ax_t, sides=20, e=0.55):
    """Lofted cloth panel: centres cs, half height hh[i] along ax_h, half thickness ht[i] along ax_t (super-ellipse sections), closed ends."""
    verts, faces = [], []
    for i, c in enumerate(cs):
        for a in range(sides):
            al = 2 * math.pi * a / sides; ca, sa = math.cos(al), math.sin(al)
            verts.append(np.asarray(c) + np.asarray(ax_t[i]) * (math.copysign(abs(ca) ** e, ca) * ht[i]) + np.asarray(ax_h[i]) * (math.copysign(abs(sa) ** e, sa) * hh[i]))
    n = len(cs)
    for i in range(n - 1):
        for a in range(sides): faces.append([i * sides + a, i * sides + (a + 1) % sides, (i + 1) * sides + (a + 1) % sides, (i + 1) * sides + a])
    for i, c in ((0, cs[0]), (n - 1, cs[-1])):
        k = len(verts); verts.append(np.asarray(c))
        for a in range(sides): faces.append([i * sides + (a + 1) % sides, i * sides + a, k] if i == 0 else [i * sides + a, i * sides + (a + 1) % sides, k])
    ob = mesh_from(name, np.array(verts), faces, [[(0, 0)] * len(f) for f in faces])
    for p_ in ob.data.polygons: p_.use_smooth = True
    return ob
Z_ = np.array([0, 0, 1.0]); Y_ = np.array([0, 1.0, 0]); X_ = np.array([1.0, 0, 0])
parts = []
for sg in (-1, 1):
    for lay, (dz, Lw, H0, H1, dy) in enumerate(((0.024, 0.19, 0.022, 0.05, 0.0), (-0.024, 0.165, 0.02, 0.045, 0.012))):
        N = 14; cs, hh, ht, ah, at_ = [], [], [], [], []
        for i in range(N):
            t = i / (N - 1); x = sg * (0.022 + Lw * t)
            wrap = 0.05 * t * t                                    # the wing tips curve round the back towards the body
            cs.append(BC + np.array([x, 0.006 + dy - wrap, dz - 0.012 * t + 0.006 * math.sin(math.pi * t)]))
            tip = 1 - smoothstep(0.82, 1.0, t) * 0.75               # rounded, folded-over tip
            hh.append((H0 + (H1 - H0) * smoothstep(0.0, 0.55, t)) * tip); ht.append(0.011 + 0.004 * math.sin(math.pi * t))
            ah.append(Z_); at_.append(Y_)
        parts.append(loft('wing', cs, hh, ht, ah, at_))
parts.append(loft('knot', [BC + np.array([0, 0.018, z]) for z in np.linspace(-0.05, 0.05, 7)], [0.026] * 7, [0.016, 0.02, 0.022, 0.022, 0.022, 0.02, 0.016], [X_] * 7, [Y_] * 7))
for k, (sx, L_, ww) in enumerate(((-0.024, 0.2, 0.052), (0.02, 0.17, 0.047))):
    N = 10; cs = [BC + np.array([sx, 0.012 + 0.006 * k + 0.01 * (i / (N - 1)) ** 2, -0.02 - L_ * i / (N - 1)]) for i in range(N)]
    parts.append(loft('tail', cs, [ww * (1 - 0.12 * smoothstep(0.85, 1.0, i / (N - 1))) for i in range(N)], [0.008] * N, [X_] * N, [Y_] * N))
bow = join('ObiBow', parts)
for o in (obi, cord, bow):
    bind(o, [{'spine_01': 0.55, 'pelvis': 0.25, 'spine_02': 0.2}] * len(o.data.vertices))

# ---------------- geta ----------------
geta_parts = []
for s in ('l', 'r'):
    fv = [v for v in bv if B.dominant(v) in ('foot_' + s, 'ball_' + s) and P[v, 2] < 0.13]
    FP = P[fv]; heel = FP[np.argmax(FP[:, 1])]; toe = FP[np.argmin(FP[:, 1])]
    d = norm([toe[0] - heel[0], toe[1] - heel[1], 0]); side = np.array([-d[1], d[0], 0]) * (1 if s == 'l' else -1)
    L = np.dot(toe - heel, d) + 0.03; Wd = 0.106; c = (heel + toe) / 2; c[2] = 0
    yaw = math.atan2(d[0], -d[1])
    def at(fx, fs, z): return c + d * (fx - 0.5) * L + side * fs + np.array([0, 0, z])
    base = pillow('geta_base_' + s, (Wd, L, 0.019), at(0.5, 0, GETA_H - 0.0095), (0, 0, yaw), level=1)
    teeth = [pillow('geta_tooth', (Wd - 0.006, 0.024, GETA_H - 0.019), at(fx, 0, (GETA_H - 0.019) / 2), (0, 0, yaw), level=1) for fx in (0.2, 0.8)]
    post = at(0.8, 0.012 * (1 if s == 'l' else -1) * -1, GETA_H)
    straps = []
    for sg in (-1, 1):
        pts = spline([post + [0, 0, 0.004], post + d * -0.012 + [0, 0, 0.028], at(0.62, sg * 0.032, GETA_H + 0.038), at(0.47, sg * (Wd / 2 - 0.004), GETA_H + 0.012), at(0.45, sg * (Wd / 2 - 0.002), GETA_H)], 5)
        rr = [0.0078] * len(pts); tv_, tf_, tu_ = tube('strap', pts, rr, 8); straps.append(mesh_from('hanao', np.array(tv_), tf_, tu_))
    g = join('Geta_' + s, [base] + teeth); h = join('Hanao_' + s, straps)
    bind(g, [{'foot_' + s: 1.0}] * len(g.data.vertices)); bind(h, [{'foot_' + s: 1.0}] * len(h.data.vertices))
    geta_parts += [g, h]

# ---------------- hair (updo: cap, bun, face-framing strands, kanzashi) ----------------
H = J['head']; HC = np.array([0, -0.012, 1.53])
def hairline(ang):   # ang: 0 front, 180 back (degrees), z of the hairline
    a_ = [0, 14, 30, 45, 56, 64, 74, 90, 115, 140, 162, 180]; z_ = [1.589, 1.591, 1.584, 1.566, 1.551, 1.548, 1.546, 1.528, 1.483, 1.446, 1.428, 1.421]
    return np.interp(ang, a_, z_)
hf = []
for i in bf:
    vs = B.F[i]; ok = True; above = False
    for v in vs:
        p = P[v]
        if B.dominant(v) not in ('head', 'neck_01'): ok = False; break
        ang = math.degrees(math.atan2(abs(p[0]), -(p[1] - HC[1])))
        if p[2] >= hairline(ang): above = True
    if ok and above: hf.append(i)
hv = sorted({v for i in hf for v in B.F[i]}); hrm = {v: k for k, v in enumerate(hv)}
HP = P[hv].copy(); HF_ = [[hrm[v] for v in B.F[i]] for i in hf]
hl_ = hairline(np.degrees(np.arctan2(np.abs(HP[:, 0]), -(HP[:, 1] - HC[1]))))
low = HP[:, 2] < hl_
# lift the vertices below the hairline onto it along the head surface (a clean, soft hairline)
for k in np.where(low)[0]:
    p = HP[k].copy(); p[2] = hl_[k]
    loc, nrm_, _, _ = bvh_body.find_nearest(Vector(p)); HP[k] = np.array(loc)
# outward offset: thin at the hairline, fuller on top and at the back
nb = [set() for _ in hv]; ecount = {}
for f in HF_:
    for k in range(len(f)):
        nb[f[k]].add(f[k - 1]); nb[f[k]].add(f[(k + 1) % len(f)]); e_ = tuple(sorted((f[k], f[(k + 1) % len(f)]))); ecount[e_] = ecount.get(e_, 0) + 1
edge = np.zeros(len(hv), bool)
for e_, c in ecount.items():
    if c == 1: edge[list(e_)] = True
# every boundary vertex sits exactly on the hairline curve (a clean, smooth edge rather than the mesh's zigzag)
for k in np.where(edge)[0]:
    p = HP[k].copy(); p[2] = hl_[k]
    loc, nrm_, _, _ = bvh_body.find_nearest(Vector(p)); HP[k] = np.array(loc)
for _ in range(3):   # even out the spacing along the edge
    for k in np.where(edge)[0]:
        ns = [j for j in nb[k] if edge[j]]
        if len(ns) == 2:
            p = 0.5 * HP[k] + 0.25 * (HP[ns[0]] + HP[ns[1]]); p[2] = hairline(math.degrees(math.atan2(abs(p[0]), -(p[1] - HC[1]))))
            loc, _, _, _ = bvh_body.find_nearest(Vector(p)); HP[k] = np.array(loc)
dist_edge = np.full(len(hv), 9.0); dist_edge[edge] = 0
for _ in range(12):
    for i, n in enumerate(nb):
        if n: dist_edge[i] = min(dist_edge[i], min(dist_edge[j] for j in n) + 1)
vol = 0.0015 + 0.017 * smoothstep(0, 7, dist_edge) + 0.012 * smoothstep(1.57, 1.65, HP[:, 2])
nrm = HP - HC; nrm /= np.linalg.norm(nrm, axis=1, keepdims=True)
HP = HP + nrm * vol[:, None]
for _ in range(4):
    avg = np.array([HP[list(n)].mean(0) if n else HP[i] for i, n in enumerate(nb)]); HP = HP + 0.5 * (avg - HP) * (~edge)[:, None]
huv = []
for f in HF_:
    fu = []
    for k in f:
        p = HP[k]; ang = math.atan2(p[0], -(p[1] - HC[1])); fu.append((ang / math.pi * 3.0, (p[2] - 1.42) * 6.0))
    huv.append(fu)
cap = mesh_from('Hair', HP, HF_, huv)
# bun on the back of the crown, with a wrapped twist round it
BUN = HC + np.array([0, 0.088, 0.088])
bun = pillow('bun', (0.095, 0.075, 0.08), BUN, (0.5, 0, 0), level=3)
twist_pts = [BUN + np.array([math.cos(a) * 0.05, math.sin(a) * 0.012 - 0.012, math.sin(a) * 0.04]) for a in np.linspace(0, 2 * math.pi, 33)]
tv_, tf_, tu_ = tube('twist', twist_pts, [0.016] * len(twist_pts), 10, cap=False, ulen=0.12); twist = mesh_from('twist', np.array(tv_), tf_, [[(v * 0.3, u) for u, v in f] for f in tu_])
strands = []
for sg in (-1, 1):   # 後れ毛：こめかみから耳の前へ、ゆるく垂れる細い毛束（片側 2 本）
    for k, (a0, z0, L_, r0) in enumerate(((60, 1.551, 0.072, 0.0034),)):
        a = math.radians(a0); base = HC + np.array([sg * math.sin(a) * 0.088, -math.cos(a) * 0.088, 0]); base[2] = z0
        loc, nrm_, _, _ = bvh_body.find_nearest(Vector(base)); base = np.array(loc) + np.array(nrm_) * 0.003
        pts = [base + np.array([sg * (-0.006 * t * t + 0.002 * math.sin(t * 5)), -0.012 * t, -L_ * t]) for t in np.linspace(0, 1, 9)]
        for i, q in enumerate(pts):   # keep the lock just off the skin
            loc, nrm_, _, _ = bvh_body.find_nearest(Vector(q)); d_ = np.dot(q - np.array(loc), np.array(nrm_))
            if d_ < 0.0025: pts[i] = q + np.array(nrm_) * (0.0025 - d_)
        tv_, tf_, tu_ = tube('lock', pts, list(np.linspace(r0, 0.0008, 9)), 6, cap=True, ulen=0.1); strands.append(mesh_from('lock', np.array(tv_), tf_, [[(v * 0.3, u) for u, v in f] for f in tu_]))
hair_extra = join('HairBun', [bun, twist] + strands)
# kanzashi: lacquered pin through the bun with a coral bead
k0 = BUN + np.array([-0.075, 0.01, 0.03]); k1 = BUN + np.array([0.07, 0.0, -0.025])
kv, kf, ku = tube('pin', [k0, k1], [0.0028, 0.0022], 8); pin = mesh_from('pin', np.array(kv), kf, ku)
bead = pillow('bead', (0.022, 0.022, 0.022), k0 + norm(k0 - k1) * 0.008, level=3)
bead2 = pillow('bead2', (0.012, 0.012, 0.012), k0 + norm(k0 - k1) * 0.008 + np.array([0.004, 0.006, -0.016]), level=2)
MAT_LACQ = material('Guest_Lacquer', (0.02, 0.016, 0.016), 0.18); MAT_CORAL = material('Guest_Coral', (0.66, 0.16, 0.1), 0.32)
assign(pin, MAT_LACQ); assign(bead, MAT_CORAL); assign(bead2, MAT_CORAL)
kanz = join('Kanzashi', [pin, bead, bead2])
for o in (cap, hair_extra, kanz): bind(o, [{'head': 1.0}] * len(o.data.vertices))

# ---------------- hide body parts under the clothes ----------------
L1 = {s: np.linalg.norm(J['lowerarm_' + s] - J['upperarm_' + s]) for s in 'lr'}
def covered(v):
    p = P[v]; d = B.dominant(v)
    if p[2] > collar_z(p[0], p[1]) - 0.035: return False
    if d in TORSO or d in ('thigh_l', 'thigh_r'): return p[2] > HEM + 0.12
    if d in ('upperarm_l', 'upperarm_r'): return True
    if d in ('lowerarm_l', 'lowerarm_r'): return np.linalg.norm(p - J['hand_' + d[-1]]) > 0.105
    if d in ('calf_l', 'calf_r'): return p[2] > HEM + 0.12
    return False
cov = {v: covered(v) for v in bv}
bm = bmesh.new(); bm.from_mesh(body.data); bm.faces.ensure_lookup_table()
kill = [f for f in bm.faces if all(cov[bv[v.index]] for v in f.verts)]
bmesh.ops.delete(bm, geom=kill, context='FACES'); bm.to_mesh(body.data); bm.free()
print('body faces removed', len(kill))

# ---------------- UVs and materials (textures painted by paint.py; colours are linear) ----------------
TEX = '/tmp/char/tex/'
MATS = {
    'Skin': material('Guest_Skin', (1, 1, 1), 0.55, TEX + 'Guest_Skin.png'), 'Eye': material('Guest_Eye', (1, 1, 1), 0.08, TEX + 'Guest_Eye.png'),
    'Yukata': material('Guest_Yukata', (1, 1, 1), 0.85, TEX + 'Guest_Yukata.png'), 'Collar': material('Guest_Collar', (1, 1, 1), 0.85, TEX + 'Guest_Collar.png'),
    'Obi': material('Guest_Obi', (1, 1, 1), 0.62, TEX + 'Guest_Obi.png'), 'Cord': material('Guest_Cord', (1, 1, 1), 0.7, TEX + 'Guest_Cord.png'),
    'Hair': material('Guest_Hair', (1, 1, 1), 0.42, TEX + 'Guest_Hair.png'), 'Wood': material('Guest_Wood', (1, 1, 1), 0.6, TEX + 'Guest_Wood.png'),
    'Hanao': material('Guest_Hanao', (0.30, 0.03, 0.045), 0.75),
}
cyl_uv(top, 0.0, -0.01, 2, 0.5); cyl_uv(skirt, 0.0, -0.01, 2, 0.5)
for o in (bow,): box_uv(o, 0.16)
for o in geta_parts:
    if o.name.startswith('Geta'): box_uv(o, 0.25)
box_uv(hair_extra, 0.09)
assign(body, MATS['Skin']); assign(eyes, MATS['Eye'])
for o in (top, skirt, *sleeves): assign(o, MATS['Yukata'])
for o in (collar, overlap): assign(o, MATS['Collar'])
for o in (obi, bow): assign(o, MATS['Obi'])
assign(cord, MATS['Cord'])
for o in (cap, hair_extra): assign(o, MATS['Hair'])
for o in geta_parts: assign(o, MATS['Wood'] if o.name.startswith('Geta') else MATS['Hanao'])

bpy.ops.wm.save_as_mainfile(filepath='/tmp/char/guest_a.blend')
json.dump({'tights_v': tvs, 'skirt_v': sv}, open('/tmp/char/maps.json', 'w'))
# data for texture painting (rest pose)
me = body.data; me.calc_loop_triangles(); uvl = me.uv_layers['UVMap'].data
tri_p = np.array([[tuple(me.vertices[me.loops[l].vertex_index].co) for l in t.loops] for t in me.loop_triangles])
tri_uv = np.array([[tuple(uvl[l].uv) for l in t.loops] for t in me.loop_triangles])
tri_n = np.array([[tuple(me.vertices[me.loops[l].vertex_index].normal) for l in t.loops] for t in me.loop_triangles])
le = P[B.VG['helper-l-eye']]; re_ = P[B.VG['helper-r-eye']]
np.savez('/tmp/char/skin_geo.npz', p=tri_p, uv=tri_uv, n=tri_n, le=le.mean(0), re=re_.mean(0), er=float(((le.max(0) - le.min(0)) / 2).mean()))
print('tris', len(tri_p))
