import sys, bpy
from mathutils import Vector
bpy.ops.wm.open_mainfile(filepath=sys.argv[-2])
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 32; sc.cycles.device = 'CPU'
w = bpy.data.worlds.new('W'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (0.7, 0.72, 0.75, 1); w.node_tree.nodes['Background'].inputs[1].default_value = 0.8
l = bpy.data.lights.new('k', 'AREA'); l.energy = 30; l.size = 1; o = bpy.data.objects.new('k', l); sc.collection.objects.link(o); o.location = (0.6, -1.2, 1.9); o.rotation_euler = (Vector((0, 0, 1.5)) - o.location).to_track_quat('-Z', 'Y').to_euler()
cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co
co.location = (0.12, -0.75, 1.53); cam.lens = 85; co.rotation_euler = (Vector((0, -0.05, 1.53)) - co.location).to_track_quat('-Z', 'Y').to_euler()
sc.render.resolution_x = sc.render.resolution_y = 700; sc.render.filepath = sys.argv[-1]; bpy.ops.render.render(write_still=True)
