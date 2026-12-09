# Guest animations (in place, 30 fps): Idle, Walk, Run, Fall. Legs by two-bone IK from foot paths; upper body by FK.
# Rotations are worked out in armature space (x left, -y front, z up) and written as pose-bone quaternions.
import sys, math, numpy as np
sys.path.insert(0, '/tmp/char')
import bpy
from mathutils import Matrix, Quaternion
from common import unit, rot_from_to, axis_angle, HANG
bpy.ops.wm.open_mainfile(filepath='/tmp/char/guest_a.blend')
RIG = bpy.data.objects['GuestRig']; ARM = RIG.data
REST = {b.name: np.array(b.matrix_local) for b in ARM.bones}
PAR = {b.name: (b.parent.name if b.parent else None) for b in ARM.bones}
H = {n: m[:3, 3].copy() for n, m in REST.items()}; RR = {n: m[:3, :3].copy() for n, m in REST.items()}
ORDER = []
def visit(n):
    if n in ORDER: return
    if PAR[n]: visit(PAR[n])
    ORDER.append(n)
for n in REST: visit(n)
Rx = lambda a: axis_angle((1, 0, 0), a); Ry = lambda a: axis_angle((0, 1, 0), a); Rz = lambda a: axis_angle((0, 0, 1), a)
D = math.radians
L1 = np.linalg.norm(H['calf_l'] - H['thigh_l']); L2 = np.linalg.norm(H['foot_l'] - H['calf_l'])
ANK = H['foot_l'][2]                         # ankle height when the geta stands flat
HANG_R = {s: rot_from_to(H['lowerarm_' + s] - H['upperarm_' + s], HANG[s]) for s in 'lr'}

def frame_from(d, pole):
    d = unit(d); sd = unit(np.cross(d, pole)); return np.stack([d, sd, np.cross(d, sd)], 1)
def leg_ik(hip, ank, pole, s):
    """World rotations of thigh and calf so the ankle reaches ank (clamped), knee towards pole."""
    v = ank - hip; d = np.linalg.norm(v); d = min(d, (L1 + L2) * 0.9995); dirv = unit(v)
    a = (L1 * L1 - L2 * L2 + d * d) / (2 * d); h = math.sqrt(max(0.0, L1 * L1 - a * a))
    pp = unit(pole - dirv * np.dot(pole, dirv)); knee = hip + dirv * a + pp * h; ank2 = hip + dirv * d
    r0 = (0, -1.0, 0)
    Wt = frame_from(knee - hip, pole) @ frame_from(H['calf_' + s] - H['thigh_' + s], r0).T
    Wc = frame_from(ank2 - knee, pole) @ frame_from(H['foot_' + s] - H['calf_' + s], r0).T
    return Wt, Wc

def solve(pose):
    """pose: dict with 'pelvis_t', local rotations 'loc' {bone: R}, feet {'l': (ankle pos, W_foot)}. -> basis quats, pelvis loc."""
    W = {}; T = {}
    out = {}
    for n in ORDER:
        p = PAR[n]
        if p is None: W[n] = np.eye(3); T[n] = np.zeros(3); continue
        Wp, Tp = W[p], T[p]
        if n == 'pelvis':
            Rl = pose['loc'].get(n, np.eye(3)); W[n] = Wp @ Rl; T[n] = pose['pelvis_t'] + H[n] - W[n] @ H[n]
        elif n in ('thigh_l', 'thigh_r', 'calf_l', 'calf_r', 'foot_l', 'foot_r', 'ball_l', 'ball_r'):
            s = n[-1]
            if n.startswith('thigh'):
                hip = Wp @ H[n] + Tp
                ank, Wf = pose['feet'][s]
                Wt, Wc = leg_ik(hip, ank, pose['pole'], s); pose.setdefault('_leg', {})[s] = (Wc, Wf)
                W[n] = Wt
            elif n.startswith('calf'): W[n] = pose['_leg'][s][0]
            elif n.startswith('foot'): W[n] = pose['_leg'][s][1]
            else: W[n] = W[p]
            T[n] = Wp @ H[n] + Tp - W[n] @ H[n]
        elif n.startswith('lowerarm') and 'fore' in pose:
            s = n[-1]; u = unit(W[p] @ (H[n] - H[p])); fwd = np.array([0, -1.0, 0]); fo = unit(fwd - u * np.dot(u, fwd))
            b = pose['fore'][s]; f = math.cos(b) * u + math.sin(b) * fo
            Rl = rot_from_to(H['hand_' + s] - H[n], Wp.T @ f); W[n] = Wp @ Rl; T[n] = Wp @ H[n] + Tp - W[n] @ H[n]
        else:
            Rl = pose['loc'].get(n, np.eye(3)); W[n] = Wp @ Rl; T[n] = Wp @ H[n] + Tp - W[n] @ H[n]
        Rl = W[p].T @ W[n]                                   # rotation in the parent's frame, about this bone's head
        B = RR[n].T @ Rl @ RR[n]
        out[n] = Quaternion(Matrix(B.tolist()).to_quaternion())
    loc = RR['pelvis'].T @ pose['pelvis_t']
    return out, loc

def base_upper(t_breath=0.0, look=0.0, swing=(0.0, 0.0), bend=(0.0, 0.0), lean=0.0, spine_yaw=0.0, pelvis_yaw=0.0, pelvis_roll=0.0, head_pitch=0.0, shrug=0.0, twist=0.0):
    L = {}
    L['pelvis'] = Rz(pelvis_yaw) @ Ry(pelvis_roll)
    L['spine_01'] = Rx(-lean * 0.3) @ Rz(-pelvis_yaw * 0.4)
    L['spine_02'] = Rx(-lean * 0.35 + t_breath * 0.004) @ Rz(spine_yaw * 0.5)
    L['spine_03'] = Rx(-lean * 0.35 - t_breath * 0.008) @ Rz(spine_yaw * 0.5)
    L['neck_01'] = Rx(lean * 0.5 + head_pitch * 0.4) @ Rz(-spine_yaw * 0.3 - pelvis_yaw * 0.3 + look * 0.4)
    L['head'] = Rx(lean * 0.3 + head_pitch * 0.6) @ Rz(look * 0.6)
    for s, sg in (('l', 1), ('r', -1)):
        L['clavicle_' + s] = Ry(sg * D(4) - sg * shrug)
        sw = swing[0] if s == 'l' else swing[1]
        L['upperarm_' + s] = Rx(-sw) @ axis_angle(HANG[s], sg * twist) @ HANG_R[s]
        bd = bend[0] if s == 'l' else bend[1]
        hinge = HANG_R[s].T @ np.array([1.0, 0, 0])
        L['lowerarm_' + s] = axis_angle(hinge, -bd)
    return L

def geta_foot(x, y, z_lift, pitch, yaw=0.0, pivot='toe'):
    """Ankle position and foot world rotation for a geta at (x, y) on the floor, lifted by z_lift, pitched about its toe or heel."""
    Wf = Rz(yaw) @ Rx(pitch)
    piv = np.array([0, -0.115, -ANK]) if pivot == 'toe' else np.array([0, 0.035, -ANK])   # front/back bottom edge of the geta relative to the ankle
    ank = np.array([x, y, ANK + z_lift]) + (-piv + Wf @ piv) * (1 if pitch else 0)
    return ank, Wf

def keyframe(act, frame, quats, loc):
    for n, q in quats.items():
        pb = RIG.pose.bones[n]; pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = q
        pb.keyframe_insert('rotation_quaternion', frame=frame, group=n)
    pb = RIG.pose.bones['pelvis']; pb.location = loc; pb.keyframe_insert('location', frame=frame, group='pelvis')

def make(name, frames, fn):
    act = bpy.data.actions.new(name); act.use_fake_user = True
    RIG.animation_data_create(); RIG.animation_data.action = act
    for f in range(frames + 1):
        q, loc = solve(fn(f / frames)); keyframe(act, f, q, loc)
    return act

def ss(a, b, x): t = min(1.0, max(0.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)
FX = {'l': 0.078, 'r': -0.078}

def gait(phi, cycle, duty, lift, base_drop, bob, lean, arm_sw, elbow, run=False):
    pose = {'pole': np.array([0.0, -1.0, 0.0]), 'feet': {}}
    half = cycle * duty / 2
    for s, off in (('r', 0.0), ('l', 0.5)):
        p = (phi - off) % 1.0
        if p < duty:                                  # stance: the foot slides back under the body
            k = p / duty; y = -half + 2 * half * k; z = 0.0
            heel = ss(0.62, 1.0, k) * (D(17) if not run else D(26)); toe_up = (1 - ss(0.0, 0.12, k)) * D(4)
            pitch = heel - toe_up; piv = 'toe' if heel > toe_up else 'heel'
        else:                                         # swing: forward and up
            k = (p - duty) / (1 - duty); e = k * k * (3 - 2 * k); y = half - 2 * half * e
            z = lift * math.sin(math.pi * k) ** (0.8 if not run else 0.7) 
            pitch = D(17 if not run else 26) * (1 - ss(0.0, 0.45, k)) - D(4) * ss(0.55, 1.0, k); piv = 'toe' if pitch > 0 else 'heel'
        pose['feet'][s] = geta_foot(FX[s], y, z, pitch, D(-6 if s == 'l' else 6) * 0.5, piv)
    c = math.cos(2 * math.pi * phi); sn = math.sin(2 * math.pi * phi)
    if run: bobv = -bob * math.cos(4 * math.pi * (phi - duty / 2))   # lowest at mid-stance
    else: bobv = -bob * math.cos(4 * math.pi * (phi - 0.06))          # lowest just after contact
    pose['pelvis_t'] = np.array([-0.011 * sn, 0.0, -base_drop + bobv])
    pose['loc'] = base_upper(swing=(arm_sw * c, -arm_sw * c), bend=(elbow + (0.1 * c if run else 0), elbow - (0.1 * c if run else 0)), lean=lean,
                             spine_yaw=-D(4) * c, pelvis_yaw=D(5) * c, pelvis_roll=D(2.5) * sn, twist=TWIST * (0.75 if run else 1.0))
    pose['fore'] = {'l': elbow + (0.1 * c if run else D(16) + D(5) * c), 'r': elbow - (0.1 * c if run else -D(16) + D(5) * c)}
    return pose

TWIST = D(float(__import__('os').environ.get('TWIST', '70')))
def walk(phi): return gait(phi, cycle=0.84, duty=0.6, lift=0.045, base_drop=0.034, bob=0.011, lean=D(2), arm_sw=D(11), elbow=D(-2))
def run(phi): return gait(phi, cycle=1.1, duty=0.4, lift=0.085, base_drop=0.052, bob=0.016, lean=D(6), arm_sw=D(18), elbow=D(48), run=True)
def idle(phi):
    a = 2 * math.pi * phi
    pose = {'pole': np.array([0.08, -1.0, 0.0]), 'feet': {'r': geta_foot(-0.08, -0.035, 0.0, 0.0, D(8)), 'l': geta_foot(0.075, 0.015, 0.0, 0.0, D(-5))}}
    pose['pelvis_t'] = np.array([-0.012 + 0.006 * math.sin(a), 0.006, -0.014 + 0.002 * math.sin(2 * a)])
    pose['loc'] = base_upper(t_breath=math.sin(3 * a), look=D(7) * math.sin(a) + D(2) * math.sin(3 * a + 1), swing=(D(4) + D(1) * math.sin(3 * a), D(3) + D(1) * math.sin(3 * a + 0.5)),
                             pelvis_roll=D(-1.5) + D(0.8) * math.sin(a), head_pitch=D(-2) + D(1.5) * math.sin(2 * a), twist=TWIST)
    pose['fore'] = {'l': D(13) + D(1) * math.sin(3 * a), 'r': D(11) + D(1) * math.sin(3 * a + 0.5)}   # arms hang relaxed, elbows only slightly bent, palms towards the thighs
    return pose
def fall(phi):
    pose = {'pole': np.array([0.0, -1.0, 0.0]), 'feet': {'r': geta_foot(-0.08, -0.06, 0.14, D(-6)), 'l': geta_foot(0.08, 0.08, 0.2, D(12))}}
    pose['pelvis_t'] = np.array([0.0, 0.0, -0.05]); pose['loc'] = base_upper(swing=(D(-10), D(-14)), lean=D(4), shrug=D(-10), twist=TWIST * 0.6); pose['fore'] = {'l': D(34), 'r': D(30)}
    return pose

acts = [make('Idle', 120, idle), make('Walk', 20, walk), make('Run', 12, run), make('Fall', 10, fall)]
RIG.animation_data.action = bpy.data.actions['Idle']
bpy.context.scene.render.fps = 30
bpy.ops.wm.save_as_mainfile(filepath='/tmp/char/guest_anim.blend')
print('actions', [(a.name, a.frame_range[:]) for a in acts])
