# Rasterise the body triangles into UV space: per-texel rest-pose position and normal (for 3D-aware texture painting).
import numpy as np, sys
def raster(p, uv, n, size):
    pos = np.zeros((size, size, 3), np.float32); nrm = np.zeros((size, size, 3), np.float32); ok = np.zeros((size, size), bool)
    U = uv * size - 0.5                     # texel centres at integer coordinates
    for t in range(len(p)):
        a, b, c = U[t]
        x0, y0 = np.floor(np.minimum(np.minimum(a, b), c)).astype(int); x1, y1 = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int)
        x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, size - 1), min(y1, size - 1)
        if x1 < x0 or y1 < y0: continue
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
        d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(d) < 1e-12: continue
        w0 = ((b[1] - c[1]) * (xs - c[0]) + (c[0] - b[0]) * (ys - c[1])) / d
        w1 = ((c[1] - a[1]) * (xs - c[0]) + (a[0] - c[0]) * (ys - c[1])) / d
        w2 = 1 - w0 - w1
        m = (w0 >= -0.02) & (w1 >= -0.02) & (w2 >= -0.02)     # a slight overdraw closes hairline cracks
        if not m.any(): continue
        W = np.stack([w0[m], w1[m], w2[m]], -1)
        Y, X = size - 1 - ys[m], xs[m]              # image rows run top-down, v runs bottom-up
        pos[Y, X] = W @ p[t]; nn = W @ n[t]; nrm[Y, X] = nn / (np.linalg.norm(nn, axis=1, keepdims=True) + 1e-9); ok[Y, X] = True
    return pos, nrm, ok
if __name__ == '__main__':
    d = np.load('/tmp/char/skin_geo.npz'); size = int(sys.argv[1]) if len(sys.argv) > 1 else 2048
    pos, nrm, ok = raster(d['p'], d['uv'], d['n'], size)
    np.savez_compressed('/tmp/char/skin_map.npz', pos=pos, nrm=nrm, ok=ok)
    print('covered', ok.mean())
