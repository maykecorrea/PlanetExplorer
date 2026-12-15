
# Mão rígida dos 14 Avatares (corrige "mão quebrada" do refit v3 / 6b002b30).
# O esqueleto Mixamo dos corpos normalizados NÃO acompanha os dedos da malha: as juntas de Ring/Pinky (e parte de
# Middle/Index) ficam 2-4 cm FORA da mão. O passo "dedos" do fix_avatar_coverage_zones_all_slots.py distribuiu o peso de
# Hand para esses ossos (com soma de pesos até 2.0 por causa do REPLACE só nas falanges vencedoras), então qualquer curva
# de dedo dos clips (idle por gênero, empunhadura) rasgava/entortava a mão. As luvas são 100% Hand, então o corpo também
# volta a ser: todo o peso das falanges é devolvido ao osso Hand e a soma por vértice volta a 1.0.
# Todo o resto do corpo v3 (cores R/G/B/A, HeadHide UV2, Shrink_* shape keys, pesos fora da mão) é preservado.
# uso: blender -b -P fix_avatar_rigid_hand_weights.py -- <out_dir> <Avatar_*.fbx...>
import bpy, sys, os
a = sys.argv[sys.argv.index('--') + 1:]
out_dir, bodies = a[0], a[1:]
EXPORT = dict(use_selection=False, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=False,
              object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False,
              bake_anim=False, path_mode="AUTO", embed_textures=False, axis_forward="-Z", axis_up="Y")
FINGERS = ('Thumb', 'Index', 'Middle', 'Ring', 'Pinky')


def is_finger(short):
    for side in ('Left', 'Right'):
        for f in FINGERS:
            if short.startswith(side + 'Hand' + f):
                return side
    return None


for body in bodies:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=body)
    me = [o for o in bpy.data.objects if o.type == 'MESH'][0]
    groups = {g.index: g for g in me.vertex_groups}
    short = {g.index: g.name.split(':')[-1] for g in me.vertex_groups}
    hand_grp = {side: next((g for g in me.vertex_groups if g.name.split(':')[-1] == side + 'Hand'), None) for side in ('Left', 'Right')}
    finger_idx = {i: is_finger(s) for i, s in short.items() if is_finger(s)}
    moved = 0; fixed_sum = 0
    for v in me.data.vertices:
        fsum = {'Left': 0.0, 'Right': 0.0}; touched = set()
        for g in v.groups:
            side = finger_idx.get(g.group)
            if side and g.weight > 0:
                fsum[side] += g.weight; touched.add(side)
        if not touched:
            continue
        for side in touched:
            # peso fora da família da mão deste lado (antebraço etc.) continua igual; Hand recebe o restante até 1.0
            other = sum(g.weight for g in v.groups
                        if finger_idx.get(g.group) != side and short[g.group] != side + 'Hand')
            hand_grp[side].add([v.index], max(0.0, min(1.0, 1.0 - other)), 'REPLACE')
            moved += 1
        tot = sum(g.weight for g in v.groups if not finger_idx.get(g.group))
        if abs(tot - 1.0) > 0.02:
            fixed_sum += 1
    # remove os grupos de falanges (o osso continua no esqueleto; só a pele deixa de segui-lo)
    for i, side in sorted(finger_idx.items(), reverse=True):
        me.vertex_groups.remove(groups[i])
    me.data.update()
    out = os.path.join(out_dir, os.path.basename(body))
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=out, **EXPORT)
    print("RIGIDHAND %s finger_groups_removed=%d verts_rehanded=%d sum_off=%d" % (os.path.basename(body), len(finger_idx), moved, fixed_sum))
