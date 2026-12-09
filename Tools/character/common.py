# Shared helpers for the guest build (Blender 5.3 as a Python module).
import sys, json, math, numpy as np
sys.path.insert(0, '/tmp/char')
import bpy, bmesh
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
from mh import load_obj, macro, D

GETA_H = 0.05                       # wooden sandal height: the whole figure stands on it
SETTINGS = dict(gender=0.0, age=0.52, muscle=0.5, weight=0.46, height=0.56, prop=0.85)

def smoothstep(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

class Base:
    """MakeHuman base mesh morphed to the guest, in Blender metres (z up, facing -y), standing on the geta."""
    def __init__(self):
        V0, self.VT, self.F, self.FT, self.FG = load_obj()
        V, _ = macro(V0, **SETTINGS)
        self.VG = {k: [i for a, b in v for i in range(a, b + 1)] for k, v in json.load(open(f'{D}/mesh_metadata/basemesh_vertex_groups.json')).items()}
        P = np.stack([V[:, 0] * 0.1, -V[:, 2] * 0.1, V[:, 1] * 0.1], -1)
        P[:, 2] -= P[self.VG['body'], 2].min(); P[:, 2] += GETA_H
        self.P = P
        self.rig = json.load(open(f'{D}/rigs/standard/rig.game_engine.json'))
        W = json.load(open(f'{D}/rigs/standard/weights.game_engine.json'))['weights']
        self.wmap = {}
        for bone, lst in W.items():
            for vi, w in lst:
                if w > 1e-4: self.wmap.setdefault(vi, {})[bone] = self.wmap.setdefault(vi, {}).get(bone, 0) + w
        self.joint = {n: self.jpos(b['head']) for n, b in self.rig.items()}
        self.tail = {n: self.jpos(b['tail']) for n, b in self.rig.items()}
    def jpos(self, spec):
        if spec['strategy'] == 'CUBE': return self.P[self.VG[spec['cube_name']]].mean(0)
        return self.P[spec['vertex_indices']].mean(0)
    def faces(self, groups):
        return [i for i, g in enumerate(self.FG) if g in groups]
    def dominant(self, vi):
        w = self.wmap.get(vi, {}); return max(w, key=w.get) if w else None

def link(ob):
    bpy.context.scene.collection.objects.link(ob); return ob

def mesh_from(name, verts, faces, uvs=None, smooth=True):
    me = bpy.data.meshes.new(name); me.from_pydata([tuple(map(float, v)) for v in verts], [], [list(f) for f in faces])
    if uvs is not None:
        uv = me.uv_layers.new(name='UVMap'); li = 0
        for f, fu in zip(faces, uvs):
            for t in fu: uv.data[li].uv = (float(t[0]), float(t[1])); li += 1
    me.validate(); me.update()
    for p in me.polygons: p.use_smooth = smooth
    return link(bpy.data.objects.new(name, me))

def set_weights(ob, weights):
    """weights: list (per vertex) of {bone: w}; normalised, max 4 influences."""
    groups = {}
    for i, w in enumerate(weights):
        items = sorted(w.items(), key=lambda kv: -kv[1])[:4]; s = sum(v for _, v in items) or 1
        for b, v in items:
            if v / s < 1e-3: continue
            if b not in groups: groups[b] = ob.vertex_groups.get(b) or ob.vertex_groups.new(name=b)
            groups[b].add([i], v / s, 'REPLACE')

def material(name, color, rough=0.8, tex=None, metal=0.0, alpha=None):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; bs = nt.nodes['Principled BSDF']
    bs.inputs['Base Color'].default_value = (*color, 1); bs.inputs['Roughness'].default_value = rough; bs.inputs['Metallic'].default_value = metal
    if tex:
        im = bpy.data.images.load(tex); t = nt.nodes.new('ShaderNodeTexImage'); t.image = im
        nt.links.new(t.outputs['Color'], bs.inputs['Base Color'])
    m.use_backface_culling = False
    return m

# ---------------- pose helpers shared by the build (sleeve shape) and the animation ----------------
def unit(v): v = np.asarray(v, float); return v / (np.linalg.norm(v) + 1e-12)
def rot_from_to(a, b):
    """Smallest rotation (3x3) taking direction a to direction b."""
    a, b = unit(a), unit(b); v = np.cross(a, b); c = float(np.dot(a, b))
    if np.linalg.norm(v) < 1e-9: return np.eye(3) if c > 0 else -np.eye(3)
    vx = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + vx + vx @ vx * (1 / (1 + c))
def axis_angle(axis, ang):
    a = unit(axis); x, y, z = a; c, s = math.cos(ang), math.sin(ang); C = 1 - c
    return np.array([[c + x * x * C, x * y * C - z * s, x * z * C + y * s], [y * x * C + z * s, c + y * y * C, y * z * C - x * s], [z * x * C - y * s, z * y * C + x * s, c + z * z * C]])
HANG = {'l': unit((0.16, -0.035, -1.0)), 'r': unit((-0.16, -0.035, -1.0))}   # relaxed upper arm at the side (armature space: x left, -y front, z up)
def arm_hang(J, s):
    """World rotation of the upper arm from the A-pose of the rig to hanging at the side."""
    return rot_from_to(J['lowerarm_' + s] - J['upperarm_' + s], HANG[s])

def set_uv(ob, fn):
    """Per-face UVs: fn(poly, coords[list of np.array]) -> list of (u, v)."""
    me = ob.data; uv = me.uv_layers.get('UVMap') or me.uv_layers.new(name='UVMap')
    for p in me.polygons:
        co = [np.array(me.vertices[v].co) for v in p.vertices]
        for li, t in zip(p.loop_indices, fn(p, co)): uv.data[li].uv = (float(t[0]), float(t[1]))
def cyl_uv(ob, cx, cy, rep, vtile, z0=0.0):
    """Cylindrical UVs round a vertical axis, whole repeats round the body (seam-free with a tiling texture)."""
    def fn(p, co):
        a = [math.atan2(c[0] - cx, -(c[1] - cy)) for c in co]; a0 = a[0]
        a = [x - 2 * math.pi * round((x - a0) / (2 * math.pi)) for x in a]
        return [(x / (2 * math.pi) * rep, (c[2] - z0) / vtile) for x, c in zip(a, co)]
    set_uv(ob, fn)
def box_uv(ob, s):
    def fn(p, co):
        n = np.abs(np.array(p.normal)); k = int(np.argmax(n)); ax = [(1, 2), (0, 2), (0, 1)][k]
        return [(c[ax[0]] / s, c[ax[1]] / s) for c in co]
    set_uv(ob, fn)
def assign(ob, mat):
    ob.data.materials.clear(); ob.data.materials.append(mat)
