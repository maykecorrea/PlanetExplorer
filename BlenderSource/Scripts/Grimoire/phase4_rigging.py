import bpy
import math
import os
import sys
from mathutils import Vector, Euler

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.append(SCRIPT_DIR)

from phase1_blockout import BLEND_OUT, T, get_or_create_collection

# ==============================================================================
# FASE 4 — RIGGING (ARMATURE Book_Rig + KEYFRAMES FRAME 1 FECHADO & FRAME 30 ABERTO ~155°)
# ==============================================================================


def parent_to_bone(obj, arm_obj, bone_name):
    if obj is None:
        return
    obj.parent = arm_obj
    obj.parent_type = "BONE"
    obj.parent_bone = bone_name
    # Mantém a posição mundial exata do objeto na pose de descanso (Frame 1 Fechado)
    bone = arm_obj.data.bones[bone_name]
    bone_tail_mat = arm_obj.matrix_world @ bone.matrix_local
    # No Blender, parent_type='BONE' ancora no tail do osso
    tail_offset = Vector((0.0, bone.length, 0.0))
    from mathutils import Matrix
    parent_mat = bone_tail_mat @ Matrix.Translation(tail_offset)
    obj.matrix_parent_inverse = parent_mat.inverted()


def run_phase4():
    bpy.ops.wm.open_mainfile(filepath=BLEND_OUT)

    # Remove rig antigo se existir
    old_rig = bpy.data.objects.get("Book_Rig")
    if old_rig:
        bpy.data.objects.remove(old_rig, do_unlink=True)

    rig_col = get_or_create_collection("05_Rig")

    arm_data = bpy.data.armatures.new("Book_Rig_Data")
    arm_obj = bpy.data.objects.new("Book_Rig", arm_data)
    arm_obj.show_in_front = True
    rig_col.objects.link(arm_obj)

    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_data.edit_bones

    def add_bone(name, head, tail, parent_bone=None):
        b = eb.new(name)
        b.head = Vector(head)
        b.tail = Vector(tail)
        b.roll = 0.0
        if parent_bone is not None:
            b.parent = parent_bone
        return b

    # Eixos alinhados ao eixo Y global (todas as dobradiças giram em torno do eixo local Y do osso!)
    # Root no centro da lombada
    b_root        = add_bone("Root",        (-0.110, 0.0, T * 0.5), (-0.110, 0.05, T * 0.5))
    # Dobradiça da Capa Traseira / Lado Direito quando aberto
    b_cover_left  = add_bone("Cover_Left",  (-0.104, 0.0, 0.010),   (-0.104, 0.04, 0.010),  b_root)
    b_pages_left  = add_bone("Pages_Left",  (-0.101, 0.0, 0.012),   (-0.101, 0.04, 0.012),  b_root)
    # Dobradiça da Capa Frontal / Lado Esquerdo quando aberto
    b_cover_right = add_bone("Cover_Right", (-0.104, 0.0, T - 0.010), (-0.104, 0.04, T - 0.010), b_root)
    b_pages_right = add_bone("Pages_Right", (-0.101, 0.0, T - 0.012), (-0.101, 0.04, T - 0.012), b_root)
    # Grupo de Hologramas e Telas LED
    b_holo_group  = add_bone("Holo_Group",  (0.0, 0.0, 0.080),      (0.0, 0.04, 0.080),     None)
    b_led_left    = add_bone("LED_Left",    (-0.092, 0.0, 0.0315),  (-0.092, 0.03, 0.0315), b_pages_left)
    b_led_right   = add_bone("LED_Right",   (-0.092, 0.0, 0.0335),  (-0.092, 0.03, 0.0335), b_pages_right)
    b_holo_closed = add_bone("Holo_Closed", (0.110, 0.0, T * 0.5),  (0.110, 0.03, T * 0.5), b_root)

    bpy.ops.object.mode_set(mode="OBJECT")

    # Parenteamento de todos os meshes aos respectivos ossos
    bone_map = {
        "Root": [
            "Spine_Body", "Spine_JointTrim",
            "Spine_Internal_PCB", "Spine_Internal_PCB_Pins",
            "Spine_Internal_PCB_Cyan", "Spine_Internal_PCB_Magenta",
            "Spine_Microchips_PCB", "Spine_Tech_Trim",
            "Spine_Circuits_Cyan", "Spine_Circuits_Magenta",
            "Spine_Data_Cables",
        ],
        "Cover_Left": [
            "Cover_Back_Plate", "Cover_Back_ArmorTrim",
        ],
        "Pages_Left": [
            "Pages_Block_Left", "Pages_Block_Left_CoreGlow",
        ],
        "Cover_Right": [
            "Cover_Front_Plate", "Cover_Front_ArmorTrim",
            "Cover_Front_Emblem_Armor", "Cover_Front_Emblem_Base",
            "Cover_Front_Emblem_Cyan", "Cover_Front_Emblem_Magenta",
            "Cover_Front_Circuits_Cyan", "Cover_Front_Circuits_Magenta",
            "Cover_Front_Circuit_Vias",
        ],
        "Pages_Right": [
            "Pages_Block_Right", "Pages_Block_Right_CoreGlow",
        ],
        "LED_Left":    ["LED_Screen_Left"],
        "LED_Right":   ["LED_Screen_Right"],
        "Holo_Group":  ["Holo_Open_Floating"],
        "Holo_Closed": ["Holo_Closed_Edge"],
    }

    for bname, obj_names in bone_map.items():
        for oname in obj_names:
            obj = bpy.data.objects.get(oname)
            if obj is not None:
                parent_to_bone(obj, arm_obj, bname)

    # Configurar Timeline (Frames 1..30)
    scene = bpy.context.scene
    scene.frame_start = 1
    scene.frame_end = 30

    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="POSE")
    pb = arm_obj.pose.bones

    for b in pb:
        b.rotation_mode = "XYZ"

    # --------------------------------------------------------------------------
    # FRAME 1 — LIVRO COMPLETAMENTE FECHADO (apoiado em Z=0)
    # --------------------------------------------------------------------------
    scene.frame_set(1)
    for b in pb:
        b.location = (0.0, 0.0, 0.0)
        b.rotation_euler = (0.0, 0.0, 0.0)
        b.scale = (1.0, 1.0, 1.0)

    # Oculta telas LED internas e hologramas do estado aberto no Frame 1
    pb["LED_Left"].scale   = (0.0001, 0.0001, 0.0001)
    pb["LED_Right"].scale  = (0.0001, 0.0001, 0.0001)
    pb["Holo_Group"].scale = (0.0001, 0.0001, 0.0001)
    pb["Holo_Closed"].scale = (1.0, 1.0, 1.0)

    for b in pb:
        b.keyframe_insert(data_path="location", frame=1)
        b.keyframe_insert(data_path="rotation_euler", frame=1)
        b.keyframe_insert(data_path="scale", frame=1)

    # --------------------------------------------------------------------------
    # FRAME 30 — LIVRO ABERTO EM ~155° (lombada centralizada na mesa, PCB para cima!)
    # Nota: Ossos apontam ao longo de +Y global, portanto o eixo local Y do osso é o eixo Y global!
    # --------------------------------------------------------------------------
    scene.frame_set(30)

    # Root gira -90° no eixo Y local (coloca lombada na horizontal embaixo, PCB voltado para +Z!)
    # e desloca para centralizar em X=0, Z≈0.012 sobre o plano Z=0
    pb["Root"].rotation_euler = (0.0, math.radians(-90.0), 0.0)
    pb["Root"].location = (0.110, 0.0, -0.020)

    # Capa Esquerda (traseira -> vai para +X aberto a +12.5° acima da mesa)
    pb["Cover_Left"].rotation_euler  = (0.0, math.radians(77.5), 0.0)
    pb["Pages_Left"].rotation_euler  = (0.0, math.radians(72.0), 0.0)

    # Capa Direita (frontal -> vai para -X aberto a +12.5° acima da mesa)
    # Abertura total entre capas = 77.5 + 77.5 = 155°!
    pb["Cover_Right"].rotation_euler = (0.0, math.radians(-77.5), 0.0)
    pb["Pages_Right"].rotation_euler = (0.0, math.radians(-72.0), 0.0)

    # Revela Telas LED curvas e Hologramas flutuantes do estado aberto
    pb["LED_Left"].scale    = (1.0, 1.0, 1.0)
    pb["LED_Right"].scale   = (1.0, 1.0, 1.0)
    pb["Holo_Group"].scale  = (1.0, 1.0, 1.0)
    pb["Holo_Closed"].scale = (0.0001, 0.0001, 0.0001)

    for b in pb:
        b.keyframe_insert(data_path="location", frame=30)
        b.keyframe_insert(data_path="rotation_euler", frame=30)
        b.keyframe_insert(data_path="scale", frame=30)

    # Volta para Frame 1 como padrão ao abrir o arquivo
    scene.frame_set(1)
    bpy.ops.object.mode_set(mode="OBJECT")

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"[FASE 4] Rig Book_Rig e poses (Frame 1 Fechado / Frame 30 Aberto 155°) salvos em {BLEND_OUT}")


if __name__ == "__main__":
    run_phase4()
    import render_checkpoint
    render_checkpoint.render_views(
        BLEND_OUT,
        [
            ("grimoire_p4_closed_f1.png", (-0.28, -0.32, 0.24), (0.0, 0.0, 0.032), 55, None),
        ],
        frame=1,
    )
    render_checkpoint.render_views(
        BLEND_OUT,
        [
            ("grimoire_p4_open_f30.png",  ( 0.00, -0.52, 0.34), (0.0, 0.0, 0.055), 50, None),
            ("grimoire_p4_open_side.png", ( 0.00, -0.55, 0.08), (0.0, 0.0, 0.045), 50, None),
        ],
        frame=30,
    )
