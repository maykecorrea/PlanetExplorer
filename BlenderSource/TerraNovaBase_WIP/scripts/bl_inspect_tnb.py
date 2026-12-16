import bpy, sys, os
d='/var/tmp/pe_tnbase/Game/Assets/Resources/Models/Stage01Props/'
for f in sorted(os.listdir(d)):
    if not f.endswith('.fbx'): continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=d+f)
    ms=[o for o in bpy.data.objects if o.type=='MESH']
    mats=[]
    for o in ms:
        for s in o.material_slots:
            m=s.material
            if not m: continue
            imgs=[]
            if m.use_nodes:
                imgs=[(n.image.name if n.image else None, n.image.filepath if n.image else None, n.image.packed_file is not None if n.image else None) for n in m.node_tree.nodes if n.type=='TEX_IMAGE']
            mats.append((m.name, tuple(round(c,2) for c in m.diffuse_color), imgs))
    verts=sum(len(o.data.vertices) for o in ms)
    print('==',f,'meshes',len(ms),'verts',verts,'uv',[len(o.data.uv_layers) for o in ms],'vcol',[len(o.data.color_attributes) for o in ms])
    for mm in mats: print('   ',mm)
    roots=[o for o in bpy.data.objects if o.parent is None]
    for o in roots: print('   root',o.name,o.type,[round(x,3) for x in o.rotation_euler],[round(x,3) for x in o.scale])
