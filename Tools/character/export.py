import bpy, sys
bpy.ops.wm.open_mainfile(filepath='/tmp/char/guest_anim.blend')
rig = bpy.data.objects['GuestRig']; rig.animation_data.action = None
for pb in rig.pose.bones: pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0)
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
bpy.ops.object.select_all(action='DESELECT')
for o in meshes: o.select_set(True)
body = bpy.data.objects['Body']; bpy.context.view_layer.objects.active = body; bpy.ops.object.join(); body.name = 'GuestMesh'; body.data.name = 'GuestMesh'
print('joined', len(body.data.vertices), 'verts', len(body.data.polygons), 'faces', [m.name for m in body.data.materials])
bpy.ops.export_scene.fbx(filepath='/tmp/char/out/Guest.fbx', use_selection=False, object_types={'ARMATURE', 'MESH'},
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=False,
    add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', use_armature_deform_only=False, armature_nodetype='NULL',
    mesh_smooth_type='FACE', use_mesh_modifiers=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.0, path_mode='STRIP', embed_textures=False)
print('exported')
