# MakeHuman base mesh + macro targets (CC0 data from the MPFB2 repository), parsed by our own code.
import gzip, json, os, numpy as np
D = '/tmp/dl/mpfb2/src/mpfb/data'
def load_obj():
    V, VT, F, FT, FG = [], [], [], [], []
    g = None
    for line in open(f'{D}/3dobjs/base.obj'):
        if line.startswith('v '): V.append([float(x) for x in line.split()[1:4]])
        elif line.startswith('vt '): VT.append([float(x) for x in line.split()[1:3]])
        elif line.startswith('g '): g = line.split()[1]
        elif line.startswith('f '):
            idx = [p.split('/') for p in line.split()[1:]]
            F.append([int(p[0]) - 1 for p in idx]); FT.append([int(p[1]) - 1 for p in idx]); FG.append(g)
    return np.array(V), np.array(VT), F, FT, FG
def target(path):
    out = []
    with gzip.open(path, 'rt') as f:
        for line in f:
            if not line.strip() or line[0] == '#': continue
            p = line.split(); out.append((int(p[0]), float(p[1]), float(p[2]), float(p[3])))
    if not out: return np.zeros(0, int), np.zeros((0, 3))
    a = np.array(out); return a[:, 0].astype(int), a[:, 1:4]
def lohi(v):   # (min, average, max) weights for a 0..1 macro value
    return (max(0, 1 - v * 2), min(v * 2, 1), 0) if v < 0.5 else (0, 1 - (v - 0.5) * 2, (v - 0.5) * 2)
def macro(V, gender=0.0, age=0.5, muscle=0.5, weight=0.5, height=0.5, prop=0.5, race=('asian', 1.0)):
    V = V.copy(); M = f'{D}/targets/macrodetails'
    G = {'female': 1 - gender, 'male': gender}
    if age < 0.5: A = {'young': max(0, (age - 0.1875) * 3.2), 'child': max(0, 1 - (age - 0.1875) * 3.2)}
    else: A = {'young': max(0, 1 - (age - 0.5) * 2), 'old': max(0, (age - 0.5) * 2)}
    MU = dict(zip(['minmuscle', 'averagemuscle', 'maxmuscle'], lohi(muscle)))
    WE = dict(zip(['minweight', 'averageweight', 'maxweight'], lohi(weight)))
    used = []
    def add(path, w):
        if w <= 1e-4 or not os.path.exists(path): return
        i, d = target(path); V[i] += d * w; used.append((os.path.basename(path), round(w, 3)))
    for g, gw in G.items():
        for a, aw in A.items():
            add(f'{M}/{race[0]}-{g}-{a}.target.gz', gw * aw * race[1])
            for m, mw in MU.items():
                for w_, ww in WE.items():
                    add(f'{M}/universal-{g}-{a}-{m}-{w_}.target.gz', gw * aw * mw * ww)
                    if height != 0.5: add(f'{M}/height/{g}-{a}-{m}-{w_}-{"maxheight" if height > 0.5 else "minheight"}.target.gz', gw * aw * mw * ww * abs(height - 0.5) * 2)
                    if prop != 0.5: add(f'{M}/proportions/{g}-{a}-{m}-{w_}-{"idealproportions" if prop > 0.5 else "uncommonproportions"}.target.gz', gw * aw * mw * ww * abs(prop - 0.5) * 2)
    return V, used
def groups(F, FG):
    gv = {}
    for f, g in zip(F, FG): gv.setdefault(g, set()).update(f)
    return {k: np.array(sorted(v)) for k, v in gv.items()}
