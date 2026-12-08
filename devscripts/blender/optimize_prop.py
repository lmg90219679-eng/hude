"""Varco 소품 FBX 폴리곤 최적화 (Blender 백그라운드 실행).
사용: blender -b -P optimize_prop.py -- <in.fbx> <out.fbx> <target_tris>
오브젝트마다 Decimate(Collapse)로 목표 삼각형 수에 맞추고, 방향/크기는 가져온 그대로 내보낸다.
"""
import bpy, sys, math
argv = sys.argv[sys.argv.index('--') + 1:]
src, dst, target = argv[0], argv[1], int(argv[2])

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)

meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)
before = sum(tris(o) for o in meshes)

if before > target:
    ratio = target / before
    for o in meshes:
        bpy.context.view_layer.objects.active = o
        for m in list(o.modifiers):
            o.modifiers.remove(m)
        # 병합 정리 (UV 경계는 유지)
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.mesh.remove_doubles(threshold=1e-6, use_unselected=False)
        bpy.ops.object.mode_set(mode='OBJECT')
        mod = o.modifiers.new('dec', 'DECIMATE')
        mod.decimate_type = 'COLLAPSE'
        mod.ratio = max(0.01, min(1.0, ratio))
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier='dec')
after = sum(tris(o) for o in [o for o in bpy.context.scene.objects if o.type == 'MESH'])

bpy.ops.object.select_all(action='DESELECT')
for o in bpy.context.scene.objects:
    if o.type == 'MESH': o.select_set(True)
bpy.ops.export_scene.fbx(filepath=dst, use_selection=False, path_mode='STRIP', embed_textures=False,
                         bake_anim=False, add_leaf_bones=False, mesh_smooth_type='FACE', apply_scale_options='FBX_SCALE_ALL')
print(f"RESULT {src} tris {before} -> {after}")
