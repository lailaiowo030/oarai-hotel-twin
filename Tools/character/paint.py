# Texture painting for the guest (all original): skin (body UV, 3D-aware), eyes, yukata fabric, collar, obi, cord, hair, wood.
import numpy as np, json, math, sys
from PIL import Image, ImageDraw, ImageFilter
OUT = '/tmp/char/tex'
MT = '/tmp/dl/mpfb2/src/mpfb/data/textures'
rng = np.random.default_rng(7)

def hexc(h): h = h.lstrip('#'); return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255
def ss(a, b, x): t = np.clip((np.asarray(x, np.float32) - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def mix(base, col, a): a = np.asarray(a, np.float32)[..., None]; return base * (1 - a) + np.asarray(col, np.float32) * a
def save(arr, name, size=None):
    im = Image.fromarray((np.clip(arr, 0, 1) * 255 + 0.5).astype(np.uint8))
    if size: im = im.resize(size, Image.LANCZOS)
    im.save(f'{OUT}/{name}'); return im
def vnoise3(P, freq, seed=0):
    Q = P * freq; i = np.floor(Q).astype(np.int64); f = Q - i; u = f * f * (3 - 2 * f)
    def h(ix, iy, iz):
        k = (ix * 73856093) ^ (iy * 19349663) ^ (iz * 83492791) ^ (seed * 2654435761)
        k = (k ^ (k >> 13)) * 1274126177; k = k ^ (k >> 16); return (k & 0xFFFF).astype(np.float32) / 65535
    r = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (u[:, 0] if dx else 1 - u[:, 0]) * (u[:, 1] if dy else 1 - u[:, 1]) * (u[:, 2] if dz else 1 - u[:, 2])
                r = r + w * h(i[:, 0] + dx, i[:, 1] + dy, i[:, 2] + dz)
    return r
def fbm3(P, f, oct=4, seed=0):
    s, a, t = 0, 1, 0
    for o in range(oct): s += a * vnoise3(P, f * 2 ** o, seed + o); t += a; a *= 0.5
    return s / t
def tile_noise(size, cells, seed, aspect=(1, 1)):
    """Smooth tileable 2D noise in [0,1], size=(w,h), cells=(cx,cy) lattice cells across the tile."""
    r = np.random.default_rng(seed).random((cells[1], cells[0])).astype(np.float32)
    big = np.tile(r, (3, 3)); im = Image.fromarray(big, 'F').resize((size[0] * 3, size[1] * 3), Image.BICUBIC)
    a = np.asarray(im)[size[1]:2 * size[1], size[0]:2 * size[0]]
    return (a - a.min()) / (a.max() - a.min() + 1e-9)
def dilate(img, ok, iters=12):
    img = img.copy(); ok = ok.copy()
    for _ in range(iters):
        acc = np.zeros_like(img); cnt = np.zeros(ok.shape, np.float32)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)):
            acc += np.roll(np.roll(img * ok[..., None], dy, 0), dx, 1); cnt += np.roll(np.roll(ok, dy, 0), dx, 1)
        new = (~ok) & (cnt > 0); img[new] = acc[new] / cnt[new][:, None]; ok = ok | new
    return img

def fill_all(img, ok):
    """Push-pull fill: every empty texel takes the average of the nearest filled area (no black between UV islands)."""
    if ok.all(): return img
    h, w = ok.shape; small = (max(1, w // 2), max(1, h // 2))
    wsum = np.asarray(Image.fromarray(ok.astype(np.float32), 'F').resize(small, Image.BOX), np.float32)
    acc = np.stack([np.asarray(Image.fromarray((img[..., c] * ok).astype(np.float32), 'F').resize(small, Image.BOX), np.float32) for c in range(3)], -1)
    okS = wsum > 1e-6; low = np.zeros_like(acc); low[okS] = acc[okS] / wsum[okS][:, None]
    low = fill_all(low, okS)
    up = np.stack([np.asarray(Image.fromarray(low[..., c], 'F').resize((w, h), Image.BILINEAR), np.float32) for c in range(3)], -1)
    out = img.copy(); out[~ok] = up[~ok]; return out

# ======================= skin =======================
def skin():
    m = np.load('/tmp/char/skin_map.npz'); pos, nrm, ok = m['pos'], m['nrm'], m['ok']; S = ok.shape[0]
    g = np.load('/tmp/char/skin_geo.npz'); LE, RE, ER = g['le'], g['re'], float(g['er'])
    mask = lambda n: np.asarray(Image.open(f'{MT}/mpfb_{n}.jpg').convert('L').resize((S, S), Image.BILINEAR), np.float32) / 255
    idx = np.where(ok); P = pos[idx]; N = nrm[idx]
    col = np.tile(hexc('#E6BC9C'), (len(P), 1))
    # natural variation: broad warmth, fine mottling
    n1 = fbm3(P, 9, 3, 1); n2 = fbm3(P, 60, 3, 5); n3 = vnoise3(P, 400, 9)
    col *= (0.965 + 0.07 * n1)[:, None]; col = mix(col, hexc('#D9A08E'), 0.10 * ss(0.45, 0.8, n1)); col *= (0.985 + 0.03 * n2 + 0.012 * n3)[:, None]
    x, y, z = P[:, 0], P[:, 1], P[:, 2]; front = ss(-0.07, -0.11, y)
    def blob(c, r): return np.exp(-np.sum((P - np.asarray(c)) ** 2, 1) / (2 * r * r))
    # warmth: cheeks, nose tip, chin, ears, knees, elbows, finger tips
    cheek = (blob((0.040, -0.112, 1.503), 0.014) + blob((-0.040, -0.112, 1.503), 0.014)) * front
    col = mix(col, hexc('#E39C93'), 0.30 * np.clip(cheek, 0, 1))
    col = mix(col, hexc('#E2A090'), 0.22 * blob((0, -0.15, 1.497), 0.007) + 0.10 * blob((0, -0.135, 1.445), 0.012))
    ears = mask('ears')[idx]; col = mix(col, hexc('#E0A08F'), 0.22 * ears)
    nails = np.maximum(mask('fingernails')[idx], mask('toenails')[idx])
    near_nail = np.zeros(len(P), np.float32)
    nailP = P[nails > 0.5]
    if len(nailP):
        from numpy.linalg import norm as _n
        # finger and toe tips: a touch rosier within ~1.5 cm of a nail
        sub = nailP[::4]
        for k in range(0, len(sub), 64):
            d = np.min(np.linalg.norm(P[:, None, :] - sub[None, k:k + 64, :], axis=2), axis=1); near_nail = np.maximum(near_nail, ss(0.016, 0.004, d))
    col = mix(col, hexc('#E39A8F'), 0.25 * near_nail)
    col = mix(col, hexc('#F2D6CC'), 0.75 * ss(0.3, 0.8, nails)); col = mix(col, hexc('#F7E8E0'), 0.5 * ss(0.3, 0.8, nails) * ss(0.4, 0.9, vnoise3(P, 900, 3)) * 0.4)
    # lips: soft coral red, darker parting line, slight sheen variation
    lips = mask('lips')[idx]; lipc = hexc('#C2756B') * (0.96 + 0.06 * n2)[:, None]
    col = mix(col, lipc, 0.62 * ss(0.2, 0.85, lips))
    zline = 1.4688 - 3.0 * x ** 2
    part = ss(0.0016, 0.0004, np.abs(z - zline)) * ss(0.05, 0.4, lips) * front
    col = mix(col, hexc('#7A3A37'), 0.75 * part)
    upper = ss(0.0005, 0.0025, z - zline) * ss(0.2, 0.7, lips); col = mix(col, hexc('#B25E5B'), 0.25 * upper)
    # eye shadow (very soft warm brown on the lids) and liner on the upper lid margin
    lids = mask('eyelids')[idx]
    for E, s in ((LE, 1), (RE, -1)):
        dE = np.linalg.norm(P - E, axis=1) - ER; ex = (x - E[0]) * s; ez = z - E[2]
        near = (np.abs(x - E[0]) < 0.03) & (np.abs(ez) < 0.025) & (y < -0.09)
        lid = ss(0.009, 0.002, dE) * ss(-0.001, 0.004, ez) * near
        col = mix(col, hexc('#B98A78'), 0.28 * lid)
        rim = ss(0.0032, 0.0008, dE) * near
        up = ss(-0.0015, 0.0025, ez + 0.0012 * ss(0.0, 0.012, ex))
        wing = 1 + 0.6 * ss(0.004, 0.013, ex)
        liner = rim * up * np.clip(wing, 0, 1.6)
        col = mix(col, hexc('#2B1D19'), np.clip(0.85 * liner, 0, 0.92))
        low = rim * (1 - up) * ss(-0.002, 0.008, ex + 0.004)
        col = mix(col, hexc('#8A6052'), 0.35 * low)
        # inner corner: a touch of pink (lacrimal caruncle is the eyeball's job; this is the skin around it)
        col = mix(col, hexc('#D99088'), 0.25 * ss(0.006, 0.001, np.hypot(ex + 0.0125, ez)) * near)
        # eyebrow: a soft natural arch, feathered, hair-stroke texture
        t = np.clip((ex + 0.0165) / 0.034, 0, 1)                         # 0 inner .. 1 outer
        bz = E[2] + np.interp(t, [0, 0.25, 0.62, 1], [0.0158, 0.0185, 0.0205, 0.0168])
        half = np.interp(t, [0, 0.3, 0.7, 1], [0.0042, 0.0039, 0.003, 0.0014])
        inside = (ex > -0.0185) & (ex < 0.0195) & (y < -0.085)
        d = np.abs(z - bz) / half
        strokes = vnoise3(np.stack([(ex * 0.35 + (z - bz)) * 1.0, ex * 0.1, np.zeros_like(ex)], -1), 2200, 11 if s > 0 else 12)
        a = ss(1.25, 0.45, d) * inside * ss(-0.0185, -0.0105, ex) * (0.8 + 0.2 * ss(0.3, 0.7, strokes)) * np.interp(t, [0, 0.45, 1], [0.78, 0.92, 0.8])
        col = mix(col, hexc('#33241D'), np.clip(a * 1.12, 0, 0.97))
    # a soft shadow of fine hairs just below the hairline (the hair cap meets the skin without a hard edge)
    HC = np.array([0, -0.012, 1.53]); ang = np.degrees(np.arctan2(np.abs(x), -(y - HC[1])))
    hlz = np.interp(ang, [0, 20, 35, 47, 56, 64, 74, 90, 115, 140, 162, 180], [1.598, 1.596, 1.588, 1.57, 1.548, 1.552, 1.548, 1.53, 1.49, 1.455, 1.438, 1.432])
    head = z > 1.4
    col = mix(col, hexc('#5A4034'), 0.55 * ss(-0.009, 0.0, z - hlz) * head)
    img = np.zeros((S, S, 3), np.float32); img[idx] = col
    img = dilate(img, ok, 16)
    img = fill_all(img, ok | np.any(img > 0, -1))
    save(img, 'Guest_Skin.png')

# ======================= eyes =======================
def eyes():
    S = 512; yy, xx = np.mgrid[0:S, 0:S]; u = (xx + 0.5) / S; v = 1 - (yy + 0.5) / S
    r = np.hypot(u - 0.5, v - 0.5); ang = np.arctan2(v - 0.5, u - 0.5)
    sc = np.tile(hexc('#EFEBE4'), (S, S, 1)); sc = mix(sc, hexc('#E9CFC8'), 0.6 * ss(0.33, 0.5, r))
    IR, PR = 0.215, 0.072
    fib = tile_noise((S, S), (48, 6), 3)                           # radial fibres via a polar lookup
    pr = np.clip(((ang / (2 * np.pi)) % 1) * S, 0, S - 1).astype(int); rr = np.clip(r / IR * S * 0.98, 0, S - 1).astype(int)
    f = fib[rr, pr]
    iris = mix(np.tile(hexc('#4A2E20'), (S, S, 1)), hexc('#7A5034'), 0.55 * ss(0.35, 0.85, f) * ss(PR, PR + 0.06, r))
    iris = mix(iris, hexc('#2A1A12'), ss(IR - 0.035, IR, r))       # limbal ring
    iris = mix(iris, hexc('#5E3A26'), 0.35 * ss(PR + 0.03, PR, r))  # collarette
    img = mix(sc, iris, ss(IR + 0.006, IR - 0.004, r)); img = mix(img, hexc('#0B0807'), ss(PR + 0.006, PR - 0.004, r))
    save(img, 'Guest_Eye.png')

# ======================= yukata fabric (navy, flowing water and bellflowers) =======================
def flower(draw, cx, cy, R, rot, fill, core, line, sz):
    pts = []
    for k in range(200):
        th = 2 * math.pi * k / 200
        petal = abs(math.cos(2.5 * th)); rr = R * (0.42 + 0.58 * petal ** 0.7)
        pts.append((cx + rr * math.cos(th + rot), cy + rr * math.sin(th + rot)))
    for ox in (-sz, 0, sz):
        for oy in (-sz, 0, sz):
            draw.polygon([(px + ox, py + oy) for px, py in pts], fill=fill)
            for k in range(5):                                             # petal centre veins
                th = rot + 2 * math.pi * k / 5
                draw.line([(cx + ox + R * 0.18 * math.cos(th), cy + oy + R * 0.18 * math.sin(th)), (cx + ox + R * 0.72 * math.cos(th), cy + oy + R * 0.72 * math.sin(th))], fill=line, width=max(2, int(R * 0.035)))
            draw.ellipse([cx + ox - R * 0.17, cy + oy - R * 0.17, cx + ox + R * 0.17, cy + oy + R * 0.17], fill=core)
def yukata():
    S = 4096; base = hexc('#1D2A4A')
    n = tile_noise((S, S), (6, 6), 21); n2 = tile_noise((S, S), (40, 40), 22)
    img = np.tile(base, (S, S, 1)) * (0.94 + 0.08 * n + 0.03 * n2)[..., None]
    # flowing water: pairs of thin pale lines, gently meandering, tileable (whole periods across the tile)
    layer = Image.new('L', (S, S), 0); d = ImageDraw.Draw(layer)
    for k, (y0, A, ph, per) in enumerate([(600, 210, 0.3, 1), (1900, 260, 2.1, 1), (3150, 190, 4.0, 2)]):
        for off in (0, 70):
            pts = []
            for xs in range(0, S + 1, 8):
                yv = y0 + off + A * math.sin(2 * math.pi * per * xs / S + ph) + 60 * math.sin(2 * math.pi * 3 * xs / S + ph * 1.7)
                pts.append((xs, yv))
            w = 22 if off == 0 else 12
            for oy in (-S, 0, S): d.line([(px, py + oy) for px, py in pts], fill=255, width=w, joint='curve')
    water = np.asarray(layer.filter(ImageFilter.GaussianBlur(1.5)), np.float32) / 255
    img = mix(img, hexc('#8EA7CC'), 0.55 * water)
    # bellflowers: white and pale lavender, with a few buds; Poisson-like spacing, wrapping at the tile edges
    fl = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(fl)
    r_ = np.random.default_rng(5); spots = []
    while len(spots) < 11:
        c = r_.random(2) * S
        if all(min(abs(c[0] - p[0]), S - abs(c[0] - p[0])) ** 2 + min(abs(c[1] - p[1]), S - abs(c[1] - p[1])) ** 2 > 1050 ** 2 for p in spots): spots.append(c)
    for i, (cx, cy) in enumerate(spots):
        R = r_.uniform(250, 360); rot = r_.uniform(0, 2 * math.pi)
        white = i % 3 != 2
        flower(d, cx, cy, R, rot, (242, 239, 230, 255) if white else (183, 168, 214, 255), (226, 214, 150, 255), (150, 160, 190, 255) if white else (120, 104, 160, 255), S)
        # leaf pair in mid indigo
        for sgn in (-1, 1):
            la = rot + sgn * 1.9; lx, ly = cx + math.cos(la) * R * 1.25, cy + math.sin(la) * R * 1.25
            leaf = [(lx + math.cos(la) * R * 0.55 * t - math.sin(la) * R * 0.2 * math.sin(math.pi * t) * s2, ly + math.sin(la) * R * 0.55 * t + math.cos(la) * R * 0.2 * math.sin(math.pi * t) * s2) for s2 in (1, -1) for t in (np.linspace(-1, 1, 30) if s2 == 1 else np.linspace(1, -1, 30))]
            for ox in (-S, 0, S):
                for oy in (-S, 0, S): d.polygon([(a + ox, b + oy) for a, b in leaf], fill=(79, 104, 150, 255))
    for i in range(14):                                                     # buds
        cx, cy = r_.random(2) * S; R = r_.uniform(60, 95)
        for ox in (-S, 0, S):
            for oy in (-S, 0, S): d.ellipse([cx + ox - R * 0.6, cy + oy - R, cx + ox + R * 0.6, cy + oy + R], fill=(225, 222, 236, 255))
    fa = np.asarray(fl.filter(ImageFilter.GaussianBlur(1.2)), np.float32) / 255
    # dyed look: the white is never pure, and the dye bleeds a little at the edges
    fcol = fa[..., :3] * (0.95 + 0.05 * n2[..., None])
    img = img * (1 - fa[..., 3:]) + fcol * fa[..., 3:]
    # weave: fine warp/weft threads
    yy, xx = np.mgrid[0:S, 0:S]
    weave = 0.5 + 0.5 * np.sin(xx * 2 * math.pi / 3.0) * np.sin(yy * 2 * math.pi / 3.0)
    img *= (0.965 + 0.05 * weave)[..., None]
    im = save(img, 'Guest_Yukata.png', (2048, 2048))
    # collar: same fabric (plain area) with a narrow off-white under-collar edge on the inside
    C = np.tile(base, (128, 512, 1)) * (0.95 + 0.05 * tile_noise((512, 128), (16, 4), 30))[..., None]
    v = (np.arange(128)[::-1] + 0.5) / 128
    C = mix(C, hexc('#EEE9DE'), ss(0.27, 0.22, v)[:, None] * np.ones((1, 512)))
    C = mix(C, hexc('#10182B'), 0.5 * (ss(0.2, 0.25, v) * ss(0.33, 0.27, v))[:, None] * np.ones((1, 512)))
    save(C, 'Guest_Collar.png')

# ======================= obi (mustard, woven stripes), cord =======================
def obi():
    W, H = 2048, 256; base = hexc('#C79A3B')
    yy, xx = np.mgrid[0:H, 0:W]; v = (H - 1 - yy + 0.5) / H; u = (xx + 0.5) / W
    img = np.tile(base, (H, W, 1)) * (0.95 + 0.06 * tile_noise((W, H), (64, 4), 41))[..., None]
    twill = 0.5 + 0.5 * np.sin((xx + yy) * 2 * math.pi / 4.0)
    img *= (0.96 + 0.05 * twill)[..., None]
    def band_v(c, w): return ss(w, w * 0.6, np.abs(v - c))
    for c in (0.085, 0.915): img = mix(img, hexc('#2A3A62'), band_v(c, 0.012))
    for c in (0.12, 0.88): img = mix(img, hexc('#A63C35'), band_v(c, 0.006))
    # motif columns across the width every ~4 cm: a lozenge between two thin lines
    per = W / 28.0; ph = (xx % per) / per
    col_line = ss(0.012, 0.006, np.abs(ph - 0.5)) * ss(0.17, 0.19, v) * ss(0.83, 0.81, v)
    img = mix(img, hexc('#7E5A22'), 0.7 * col_line)
    loz = ss(0.30, 0.26, np.abs(ph - 0.5) * 2 * 0.55 + np.abs(v - 0.5) * 1.6) * ss(0.16, 0.2, v) * ss(0.84, 0.8, v)
    img = mix(img, hexc('#E3C27A'), 0.55 * loz * (np.round(xx / per) % 2))
    save(img, 'Guest_Obi.png')
    W, H = 512, 64; yy, xx = np.mgrid[0:H, 0:W]
    tw = 0.5 + 0.5 * np.sin((xx * 0.5 + yy * 2.0) * 2 * math.pi / 32)
    cord = mix(np.tile(hexc('#CF5A42'), (H, W, 1)), hexc('#8F2F26'), 0.45 * ss(0.6, 0.9, tw))
    save(cord, 'Guest_Cord.png')

# ======================= hair =======================
def hair():
    S = 1024; yy, xx = np.mgrid[0:S, 0:S]
    st = tile_noise((S, S), (220, 3), 51); st2 = tile_noise((S, S), (90, 2), 52); lo = tile_noise((S, S), (6, 6), 53)
    img = np.tile(hexc('#1E1612'), (S, S, 1))
    img = mix(img, hexc('#4A3328'), 0.55 * ss(0.55, 0.95, st) * (0.6 + 0.4 * lo))
    img = mix(img, hexc('#0E0A08'), 0.6 * ss(0.45, 0.1, st2))
    save(img, 'Guest_Hair.png')

# ======================= wood (paulownia geta) =======================
def wood():
    S = 1024; yy, xx = np.mgrid[0:S, 0:S]
    warp = tile_noise((S, S), (4, 12), 61) * 18
    grain = 0.5 + 0.5 * np.sin((xx + warp) * 2 * math.pi / 22.0)
    fine = tile_noise((S, S), (160, 6), 62)
    img = mix(np.tile(hexc('#B98E5E'), (S, S, 1)), hexc('#8A6440'), 0.45 * ss(0.65, 0.98, grain) + 0.15 * fine)
    save(img, 'Guest_Wood.png')

if __name__ == '__main__':
    which = sys.argv[1:] or ['skin', 'eyes', 'yukata', 'obi', 'hair', 'wood']
    for w in which: globals()[w](); print('painted', w)
