# Preview renders (Cycles CPU): front, 3/4 and side views of the guest, plus a face close-up.
import sys, math, bpy
from mathutils import Vector
blend, out = sys.argv[sys.argv.index('--') + 1], sys.argv[sys.argv.index('--') + 2]
pose = sys.argv[sys.argv.index('--') + 3] if len(sys.argv) > sys.argv.index('--') + 3 else ''
bpy.ops.wm.open_mainfile(filepath=blend)
sc = bpy.context.scene
sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 24; sc.cycles.use_denoising = True
sc.render.resolution_x, sc.render.resolution_y = 480, 720; sc.render.film_transparent = False
w = bpy.data.worlds.new('W'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (0.75, 0.78, 0.82, 1); w.node_tree.nodes['Background'].inputs[1].default_value = 0.35
def light(name, loc, energy, size=2):
    l = bpy.data.lights.new(name, 'AREA'); l.energy = energy; l.size = size; o = bpy.data.objects.new(name, l); sc.collection.objects.link(o); o.location = loc
    d = Vector((0, 0, 1.0)) - Vector(loc); o.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
light('key', (1.6, -2.4, 2.6), 160); light('fill', (-2.2, -1.5, 1.6), 50); light('rim', (0.5, 2.5, 2.2), 90)
plane = bpy.data.meshes.new('floor'); import bmesh; bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=4); bm.to_mesh(plane); po = bpy.data.objects.new('floor', plane); sc.collection.objects.link(po)
mf = bpy.data.materials.new('floorM'); mf.use_nodes = True; mf.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.55, 0.52, 0.48, 1); plane.materials.append(mf)
COL = {'Body': (0.8, 0.6, 0.5), 'Eyes': (0.9, 0.9, 0.9), 'Yukata': (0.12, 0.2, 0.42), 'Sleeve': (0.12, 0.2, 0.42), 'Obi': (0.85, 0.6, 0.2), 'Collar': (0.9, 0.88, 0.8), 'Geta': (0.45, 0.32, 0.22), 'Hair': (0.08, 0.05, 0.04)}
for o in sc.objects:
    if o.type == 'MESH' and not o.data.materials and o.name != 'floor':
        c = next((v for k, v in COL.items() if o.name.startswith(k)), (0.6, 0.6, 0.6)); m = bpy.data.materials.new(o.name + 'M'); m.use_nodes = True
        m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (*c, 1); m.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = 0.75; o.data.materials.append(m)
cam = bpy.data.cameras.new('cam'); co = bpy.data.objects.new('cam', cam); sc.collection.objects.link(co); sc.camera = co
if pose and pose in bpy.data.actions:
    rig = bpy.data.objects['GuestRig']; rig.animation_data_create(); rig.animation_data.action = bpy.data.actions[pose]; sc.frame_set(int(sys.argv[-1]) if sys.argv[-1].isdigit() else 1)
views = [('front', (0, -4.4, 0.9), 62), ('q', (2.7, -3.4, 1.0), 62), ('side', (4.4, 0, 0.9), 62), ('back', (0.4, 4.4, 0.95), 62), ('face', (0.2, -0.9, 1.5), 28)]
import os
for name, loc, lens in views:
    co.location = loc; cam.lens = lens * (2.2 if name == 'face' else 1)
    tgt = Vector((0, 0, 1.47 if name == 'face' else 0.8)); co.rotation_euler = (tgt - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    if name == 'face': sc.render.resolution_x, sc.render.resolution_y = 480, 480
    sc.render.filepath = f'{out}_{name}.png'; bpy.ops.render.render(write_still=True)
