"""targets.json의 {fbx: 목표 삼각형 수}를 한 번에 줄여서 제자리에 덮어쓴다 (원본은 git에 있다).
blender -b -P batch_optimize.py -- targets.json
"""
import bpy, sys, json, os
targets = json.load(open(sys.argv[sys.argv.index('--') + 1]))
log = {}
for src, target in targets.items():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src)
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    tris = lambda ms: sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in ms)
    before = tris(meshes)
    if before > target:
        ratio = target / before
        for o in meshes:
            bpy.context.view_layer.objects.active = o
            bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
            bpy.ops.mesh.remove_doubles(threshold=1e-6); bpy.ops.object.mode_set(mode='OBJECT')
            mod = o.modifiers.new('dec', 'DECIMATE'); mod.decimate_type = 'COLLAPSE'
            mod.ratio = max(0.01, min(1.0, ratio)); mod.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier='dec')
    after = tris([o for o in bpy.context.scene.objects if o.type == 'MESH'])
    tmp = src + '.opt.fbx'
    bpy.ops.export_scene.fbx(filepath=tmp, path_mode='STRIP', embed_textures=False, bake_anim=False,
                             add_leaf_bones=False, mesh_smooth_type='FACE', apply_scale_options='FBX_SCALE_ALL')
    os.replace(tmp, src)
    log[src] = (before, after)
    print(f"OPT {os.path.basename(src)} {before} -> {after}", flush=True)
json.dump(log, open(sys.argv[sys.argv.index('--') + 1] + '.log.json', 'w'))
print("BATCH DONE", len(log))
