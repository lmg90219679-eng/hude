import bpy, sys, glob, os, json
root = sys.argv[sys.argv.index('--') + 1]
out = {}
for f in sorted(glob.glob(root + '/*/*.fbx')):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    try:
        bpy.ops.import_scene.fbx(filepath=f)
        out[f] = sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in bpy.context.scene.objects if o.type == 'MESH')
    except Exception as e:
        out[f] = -1
json.dump(out, open(sys.argv[sys.argv.index('--') + 2], 'w'), indent=1)
print("SURVEY DONE", len(out))
