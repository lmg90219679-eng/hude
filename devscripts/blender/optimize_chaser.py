"""리깅된 추적자 FBX(걷기/달리기)를 목표 삼각형 수로 줄인다. 뼈대와 애니메이션은 그대로 내보낸다.
blender -b -P optimize_chaser.py -- <in.fbx> <out.fbx> <target_tris>
"""
import bpy, sys
src, dst, target = sys.argv[sys.argv.index('--')+1:][:3]
target = int(target)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, automatic_bone_orientation=False)
objs = list(bpy.context.scene.objects)
print("OBJECTS", [(o.name, o.type) for o in objs])
meshes = [o for o in objs if o.type == 'MESH']
tri = lambda ms: sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in ms)
before = tri(meshes)
for o in meshes:
    print("MESH", o.name, "tris", tri([o]), "shape_keys", bool(o.data.shape_keys), "vgroups", len(o.vertex_groups), "mods", [m.type for m in o.modifiers])
if before > target:
    ratio = target/before
    for o in meshes:
        bpy.context.view_layer.objects.active = o
        for m in list(o.modifiers):
            if m.type != 'ARMATURE': pass
        mod = o.modifiers.new('dec','DECIMATE'); mod.decimate_type='COLLAPSE'; mod.ratio=ratio; mod.use_collapse_triangulate=True
        # 아머처 모디파이어보다 앞에 두어야 변형 전 모양을 줄인다
        while o.modifiers[0].name != 'dec': bpy.ops.object.modifier_move_up(modifier='dec')
        bpy.ops.object.modifier_apply(modifier='dec')
after = tri(meshes)
ac = [a.name for a in bpy.data.actions]; print("ACTIONS", ac)
arm = [o for o in objs if o.type == 'ARMATURE'][0]
print("ANIMDATA", arm.animation_data, arm.animation_data.action if arm.animation_data else None)
if arm.animation_data and arm.animation_data.action is None and bpy.data.actions:
    arm.animation_data.action = bpy.data.actions[0]
print("FRAMES", [tuple(a.frame_range) for a in bpy.data.actions])
bpy.context.scene.frame_start = int(bpy.data.actions[0].frame_range[0]); bpy.context.scene.frame_end = int(bpy.data.actions[0].frame_range[1])
bpy.ops.export_scene.fbx(filepath=dst, path_mode='STRIP', embed_textures=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                         add_leaf_bones=False, mesh_smooth_type='FACE', apply_scale_options='FBX_SCALE_ALL',
                         primary_bone_axis='Y', secondary_bone_axis='X')
print(f"RESULT {before} -> {after}")
