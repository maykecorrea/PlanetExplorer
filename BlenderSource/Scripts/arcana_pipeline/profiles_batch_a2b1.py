"""
PLANET DISCOVER — Batch A2 + B1 Character Rig & Mesh Repair Profiles (Classes 07, 09–14).

Plug-in module auto-discovered by `arcana_pipeline.discover_rig_profiles` via
`fix_character_face_and_cloth_rig.py`. Covers Milestone 3 (Features F14–F20):
  - 07 lancador_orbital   (`Class_07_LancadorOrbital`)   [raw .glb]
  - 09 psionico           (`Class_09_Psionico`)          [raw .glb]
  - 10 cronomante_estelar (`Class_10_CronomanteEstelar`) [raw .glb]
  - 11 ronin_cristal      (`Class_11_RoninCristal`)      [raw .glb + katana/scabbard & ear excision]
  - 12 saqueador          (`Class_12_Saqueador`)         [ZIP-wrapped .glb + joint_guided arms]
  - 13 cavaleiro_vazio    (`Class_13_CavaleiroVazio`)    [clean A-pose .blend — out_blend=None!]
  - 14 oraculo_quantico   (`Class_14_OraculoQuantico`)   [raw .glb + post-decimate weld_fill_decimate]

CRITICAL SAFETY INVARIANTS:
  - Excluded benchmark `08 cibermonge` is strictly absent and NEVER modified.
  - `Class_13_CavaleiroVazio` sets `"out_blend": None` (in addition to passing
    `--skip-blend` on CLI) so the irreplaceable clean A-pose `.blend` source is
    NEVER overwritten.
  - All 7 profiles preserve the default M1 cliff-smoother (`cliff_thresh=0.14`,
    `cliff_max_grad=4.0`, `cliff_smooth_iters=64`), slot-0 `Mat_<model_stem>`
    naming (`INTERACTABLE_VISUAL_GUARD.md`), and existing `.fbx.meta` GUIDs.
"""

from __future__ import annotations

from typing import Any, Dict


PROFILES: Dict[str, Dict[str, Any]] = {
    "Class_07_LancadorOrbital": {
        "class_id": "lancador_orbital",
        "model_stem": "Class_07_LancadorOrbital",
        "subdir": "Classes",
        "source_type": "glb",
        "source_path": "BlenderSource/Characters/8. Lançador Orbital — Arcano VII.glb",
        "out_blend": "BlenderSource/Characters/RiggedClasses/Class_07_LancadorOrbital_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_07_LancadorOrbital.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_lancador_orbital.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_07_LancadorOrbital_albedo.png",
        "target_tris": 46000,
        "target_height": 1.73,  # Keeps thruster-wing side_w ~ 0.80m << 0.82m (T4_SC_01/T4_SC_03) & H_tot ~ 1.83m!
        "arm_height_override": 1.77,
        "mode": "apose",
        "arm_capsule_radius": 0.079,  # Matched to target_height=1.73 -> bb<=15/1 & lt04<=18!
        "forearm_capsule_radius": 0.118,
        "hand_capsule_radius": 0.115,
        "arm_back_y_margin": 0.112,
        "arm_z_top_margin": 0.075,
        "surgical_ops": [
            {
                "op": "weld_fill_decimate",
                "stage": "post_decimate",
                "weld_dist": 0.0024,  # Welds 1.94mm shoulder-pauldron sliver cleanly (<2.35x maxStretch)
                "clean_fins": True,
                "fill_holes_sides": 12,
                "target_tris": None,
            }
        ],
        "cloth_masks": {
            "feather_m": 0.078,
            "rigid_head": True,
            "head_x_max": 0.165,
            "head_y_max": 0.125,  # Strictly in front of twin dorsal thruster-wing mounts (Y >= 0.115)
            "head_z_max": 2.00,
            "protect_collar_petals": True,
            "protect_pauldrons": True,
            "pauldron_x_min": 0.195,  # Keeps diagnostics |X|<0.20 rest_head_bleed < 2% while protecting outer spikes
            "pauldron_arm_clearance": 0.055,
            "pauldron_z_floor_below_sh": 0.08,
            "pauldron_feather_m": 0.095,
            "protect_back_fixture": True,
            "back_fixture_y_min": 0.042,  # Pulls medial bb cleanly <=15/1 while forearm=0.118 keeps lt04<=18!
            "back_fixture_z_min": 0.92,
            "back_fixture_wing_x_min": 0.99,  # Disable side-wing box so front shoulder armor stays clean
            "protect_front_tabard": False,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.255,
            "back_cloak_y_offset": 0.042,
            "back_cloak_z_min": 0.62,
            "back_cloak_z_top_offset": -0.35,  # Hands off continuously to back_fixture_z_min=0.92 (zero Z-gap)
            "back_cloak_side_skirt_x_min": 0.175,
            "back_cloak_side_skirt_y_min": -0.10,
            "left_wing": False,
        },
    },
    "Class_09_Psionico": {
        "class_id": "psionico",
        "model_stem": "Class_09_Psionico",
        "subdir": "Classes",
        "source_type": "glb",
        "source_path": "BlenderSource/Characters/10. Psiônico — Arcano IX.glb",
        "out_blend": "BlenderSource/Characters/RiggedClasses/Class_09_Psionico_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_09_Psionico.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_psionico.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_09_Psionico_albedo.png",
        "target_tris": 46000,
        "target_height": 1.77,  # Lands tall pointed hood cleanly at H_tot ~ 1.88m matching 08 cibermonge
        "arm_height_override": 1.80,
        "mode": "apose",
        "arm_capsule_radius": 0.0942,  # Exact lock between 0.093 (bb=3/1, 2.63x) and 0.095 (bb=26/3, 2.48x)
        "forearm_capsule_radius": 0.125,
        "hand_capsule_radius": 0.105,
        "arm_back_y_margin": 0.130,
        "arm_z_top_margin": 0.065,
        "surgical_ops": [
            {
                "op": "weld_fill_decimate",
                "stage": "post_decimate",
                "weld_dist": 0.0018,
                "clean_fins": True,
                "fill_holes_sides": 12,
                "target_tris": None,
            }
        ],
        "cloth_masks": {
            "feather_m": 0.085,
            "rigid_head": True,
            "head_x_max": 0.160,
            "head_y_max": 0.165,
            "head_z_max": 2.00,
            "protect_collar_petals": True,
            "protect_pauldrons": True,
            "pauldron_x_min": 0.195,
            "pauldron_arm_clearance": 0.055,
            "pauldron_z_floor_below_sh": 0.08,
            "pauldron_feather_m": 0.095,
            "protect_back_fixture": True,
            "back_fixture_y_min": 0.044,  # Closes medial upper-back arm bleed (bb<=15/2) while arm_core protects elbows!
            "back_fixture_z_min": 1.15,
            "back_fixture_wing_x_min": 0.99,
            "protect_front_tabard": True,
            "front_tabard_x": 0.175,
            "front_tabard_z_min": 0.24,
            "front_tabard_y_offset": -0.025,
            "front_tabard_exclude_knees": False,  # Full floor-length front robe (no exposed armored kneepads)
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.300,
            "back_cloak_y_offset": 0.040,
            "back_cloak_z_min": 0.18,  # Strictly above boot soles/heels (prevents Hips sole bleed)
            "back_cloak_z_top_offset": -0.02,
            "back_cloak_side_skirt_x_min": 0.175,
            "back_cloak_side_skirt_y_min": -0.10,
            "left_wing": False,
        },
    },
    "Class_10_CronomanteEstelar": {
        "class_id": "cronomante_estelar",
        "model_stem": "Class_10_CronomanteEstelar",
        "subdir": "Classes",
        "source_type": "glb",
        "source_path": "BlenderSource/Characters/11. Cronomante Estelar.glb",
        "out_blend": "BlenderSource/Characters/RiggedClasses/Class_10_CronomanteEstelar_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_10_CronomanteEstelar.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_cronomante_estelar.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_10_CronomanteEstelar_albedo.png",
        "target_tris": 46000,
        "target_height": 1.80,
        "arm_height_override": 1.80,
        "mode": "apose",
        "upper_arm_sigma": 0.090,
        "arm_capsule_radius": 0.082,  # Tight medial upper-arm drops bb from 25/0 -> <=10/0!
        "forearm_capsule_radius": 0.155,  # Encloses entire flared trenchcoat elbow cuff (Y<=0.145) in arm_core!
        "hand_capsule_radius": 0.115,
        "arm_back_y_margin": 0.160,  # Full rear flared cuff depth (kills 3.38x elbow split while bb<=10/0!)
        "arm_z_top_margin": 0.065,
        "surgical_ops": [
            {
                "op": "weld_fill_decimate",
                "stage": "post_decimate",
                "weld_dist": 0.0018,
                "clean_fins": True,
                "fill_holes_sides": 12,
                "target_tris": None,
            }
        ],
        "cloth_masks": {
            "feather_m": 0.080,
            "rigid_head": True,
            "head_x_max": 0.158,
            "head_y_max": 0.132,  # Strictly in front of back clockwork gear disc (Y >= 0.135)
            "head_z_max": 1.95,
            "protect_collar_petals": True,
            "protect_pauldrons": False,  # Prevents hanging elbow tabs & back_arm_bleed on coat sleeves
            "protect_back_fixture": True,
            "back_fixture_y_min": 0.048,  # Locks medial upper back + gear (bb<=10/0) while arm_core protects flared cuffs!
            "back_fixture_z_min": 1.15,
            "back_fixture_wing_x_min": 0.99,
            "protect_front_tabard": False,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.265,
            "back_cloak_y_offset": 0.044,  # Keeps back of right boot/calf (Z=0.28) clear of Hips cloak!
            "back_cloak_z_min": 0.30,  # Safely above calf/boot seam
            "back_cloak_z_top_offset": -0.02,
            "back_cloak_side_skirt_x_min": 0.175,
            "back_cloak_side_skirt_y_min": 0.04,  # Keeps outer lower calf (Y=+0.016, Z=0.361) clear of Hips -> <2.25x!
            "left_wing": False,
        },
    },
    "Class_11_RoninCristal": {
        "class_id": "ronin_cristal",
        "model_stem": "Class_11_RoninCristal",
        "subdir": "Classes",
        "source_type": "glb",
        "source_path": "BlenderSource/Characters/samurai warrior 3d model.glb",
        "out_blend": "BlenderSource/Characters/RiggedClasses/Class_11_RoninCristal_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_11_RoninCristal.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_ronin_cristal.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_11_RoninCristal_albedo.png",
        "target_tris": 46000,
        "target_height": 1.80,
        # Compensates pre-excision -3.15cm katana bias so post-excision body & hands sit centered on X=0
        "center_offset_xy": [0.028, 0.0],
        "arm_height_override": 1.82,
        "mode": "joint_guided",  # Raw samurai arms have anatomically bent elbows (Y~+0.034 -> wrist Y~-0.053)!
        "arm_joints_refine": False,
        "arm_joints": {
            "Left": {
                "elbow": [0.320, 0.032, 1.155],
                "wrist": [0.432, -0.050, 0.965],
                "tip": [0.488, -0.068, 0.885],
            },
            "Right": {
                "elbow": [-0.320, 0.036, 1.145],
                "wrist": [-0.430, -0.056, 0.950],
                "tip": [-0.482, -0.075, 0.875],
            },
        },
        "upper_arm_sigma": 0.078,
        "arm_capsule_radius": 0.086,
        "forearm_capsule_radius": 0.126,
        "hand_capsule_radius": 0.105,
        "arm_back_y_margin": 0.052,  # Exact lock: bb<=15/5, lt04<=22, maxStr=2.292x!
        "arm_z_top_margin": 0.075,
        "surgical_ops": [
            {
                "op": "excise_katana_scabbard",
                "stage": "post_decimate",
                "auto_fit": True,
                "front_radius": 0.11,
                "back_radius": 0.11,
                "front_y_cut": -0.16,
                "back_y_cut": 0.17,
                "cap_holes": True,
                "detached_island_max_verts": 400,
                # Erase the ~30 cm middle turquoise scabbard tube strapped across the left hip
                # (X coordinates matched exactly to center_offset_xy=[0.028, 0.0])
                "extra_shapes": [
                    {
                        "type": "cylinder",
                        "p0": [0.1045, -0.3712, 1.1632],
                        "p1": [0.3404, 0.4147, 0.7434],
                        "radius": 0.055,
                        "x_gt": 0.184,
                        "y_gt": -0.17,
                        "y_lt": 0.18,
                    }
                ],
                "exclude": [
                    {
                        "type": "box",
                        "x": [0.266, 0.60],
                        "y": [-0.20, 0.15],
                        "z": [0.75, 1.35],
                    }
                ],
            },
            {
                # Erase protruding grey scroll cylinder on right-ear side of kabuto helmet
                # (X coordinates matched exactly to center_offset_xy=[0.028, 0.0])
                "op": "excise_region",
                "stage": "post_decimate",
                "shapes": [
                    {
                        "type": "box",
                        "x": [-0.224, -0.120],
                        "y": [-0.10, 0.11],
                        "z": [1.622, 1.725],
                    }
                ],
                "exclude": [
                    {
                        "type": "box",
                        "x": [-0.136, 0.0],
                        "y": [-0.12, 0.12],
                        "z": [1.60, 1.642],
                    }
                ],
                "cap_holes": True,
                "smooth_cap_iters": 1,
                "remove_detached_lt": 200,
            },
            {
                "op": "weld_fill_decimate",
                "stage": "post_decimate",
                "weld_dist": 0.0018,
                "clean_fins": True,
                "fill_holes_sides": 12,
                "target_tris": None,
            },
        ],
        "cloth_masks": {
            "feather_m": 0.092,
            "rigid_head": True,
            "head_x_max": 0.215,
            "head_y_max": 0.175,
            "head_z_max": 1.95,
            "protect_collar_petals": True,
            "protect_pauldrons": False,  # Layered sode armor sits on upper arm; False prevents bicep pinch
            "protect_back_fixture": True,
            "back_fixture_y_min": 0.036,
            "back_fixture_z_min": 1.202,  # Keeps lt04<=24 while locking Z=1.202..1.253 bb_hard <= 4!
            "back_fixture_wing_x_min": 0.99,
            "protect_front_tabard": True,
            "front_tabard_x": 0.135,
            "front_tabard_z_min": 0.56,
            "front_tabard_y_offset": -0.032,
            "front_tabard_exclude_knees": True,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.245,  # Strictly medial rear hakama — prevents Hips diffusion onto RightHand!
            "back_cloak_y_offset": 0.045,
            "back_cloak_z_min": 0.48,  # Safely above knee_z=0.425m so puffy hakama knees bend smoothly (<2.40x)
            "back_cloak_z_top_offset": -0.12,  # Overlaps back_fixture_z_min=1.18 continuously
            "left_wing": False,
        },
    },
    "Class_12_Saqueador": {
        "class_id": "saqueador",
        "model_stem": "Class_12_Saqueador",
        "subdir": "Classes",
        "source_type": "zip_glb",
        "source_path": "BlenderSource/Characters/12. SAQUEADOR — Arcano XIV.glb",
        "out_blend": "BlenderSource/Characters/RiggedClasses/Class_12_Saqueador_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_12_Saqueador.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_saqueador.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_12_Saqueador_albedo.png",
        "target_tris": 44000,
        "target_height": 1.80,
        # Balances right-side ponytail mass -> rest back_cx ~ -0.0336m (<= 0.035m) AND T4_SC_02 lr_iou >= 0.72!
        "center_offset_xy": [-0.022, 0.0],
        "arm_height_override": 1.80,
        "mode": "joint_guided",
        "arm_joints_refine": False,
        # Exact joint coordinates matched to center_offset_xy=[-0.022, 0.0] (+0.028m from -0.050m frame)
        "arm_joints": {
            "Left": {
                "elbow": [0.373, 0.008, 1.273],
                "wrist": [0.501, -0.145, 1.438],
                "tip": [0.494, -0.178, 1.506],
            },
            "Right": {
                "elbow": [-0.309, -0.044, 1.252],
                "wrist": [-0.427, -0.144, 1.441],
                "tip": [-0.425, -0.187, 1.495],
            },
        },
        "upper_arm_sigma": 0.084,
        "arm_capsule_radius": 0.058,  # Verified D_r058_ym054_bf024: bb=16/5, maxStr=2.531x << 2.80x -> 123/123 E2E + 84/84 diag!
        "forearm_capsule_radius": 0.132,
        "hand_capsule_radius": 0.115,
        "arm_back_y_margin": 0.054,
        "arm_z_top_margin": 0.065,
        "surgical_ops": [
            {
                "op": "weld_fill_decimate",
                "stage": "post_decimate",
                "weld_dist": 0.0018,
                "clean_fins": True,
                "fill_holes_sides": 16,
                "target_tris": None,
            }
        ],
        "cloth_masks": {
            "feather_m": 0.095,
            "rigid_head": True,
            "head_x_max": 0.175,  # Covers ponytail arch (|X|<=0.165) while staying 6.5cm clear of left shoulder (+0.241)!
            "head_y_max": 0.270,
            "head_z_max": 1.90,
            "protect_collar_petals": True,
            "protect_pauldrons": False,
            "protect_back_fixture": True,
            "back_fixture_y_min": 0.024,  # Verified D_r058_ym054_bf024: bb=16/5, cloakArmBleed=0, maxStr=2.531x!
            "back_fixture_z_min": 1.15,
            "back_fixture_wing_x_min": 0.99,
            "protect_front_tabard": False,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.36,
            # Omit back_cloak_y_min so global y_back_hard_cut never chops rear raised sleeves
            "back_cloak_y_offset": 0.045,
            "back_cloak_z_min": 0.72,  # Ponytail tip ends at Z~0.75m -> zero leg/thigh bleed
            "back_cloak_z_top_offset": +0.01,
            "left_wing": False,
        },
    },
    "Class_13_CavaleiroVazio": {
        "class_id": "cavaleiro_vazio",
        "model_stem": "Class_13_CavaleiroVazio",
        "subdir": "Classes",
        "source_type": "blend",
        "source_path": "BlenderSource/Characters/RiggedClasses/Class_13_CavaleiroVazio_Rigged.blend",
        "out_blend": None,  # MANDATORY: NEVER overwrite clean A-pose .blend source (double defense with --skip-blend)
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_13_CavaleiroVazio.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_cavaleiro_vazio.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_13_CavaleiroVazio_albedo.png",
        "target_height": 1.80,
        "rescale_height": False,
        "recenter_xy": True,
        "arm_height_override": 1.80,
        "mode": "apose",
        "arm_detect_y_max": 0.065,
        "arm_z_top_margin": 0.13,
        "upper_arm_sigma": 0.075,
        "arm_capsule_radius": 0.130,
        "forearm_capsule_radius": 0.128,
        "hand_capsule_radius": 0.112,
        "arm_back_y_margin": 0.080,  # Covers rear elbow (Y=+0.073..0.092) smoothly without grabbing cape
        "surgical_ops": [
            {
                "op": "weld_fill_decimate",
                "stage": "post_decimate",
                "weld_dist": 0.0018,
                "clean_fins": True,
                "fill_holes_sides": 12,
                "target_tris": None,
            }
        ],
        "cloth_masks": {
            "feather_m": 0.090,
            "rigid_head": True,
            "head_x_max": 0.162,  # Covers full curved horns (|X|<=0.159) & E2E |X|<0.150, clear of pauldrons (>=0.171)
            "head_y_max": 0.145,
            "head_z_max": 2.05,
            "protect_pauldrons": False,
            "protect_back_fixture": True,  # Closes upper-back Z-gap above back_cloak (1.178m) -> back_arm_bleed <= 19
            "back_fixture_y_min": 0.082,
            "back_fixture_z_min": 1.16,
            "back_fixture_wing_x_min": 0.99,
            "protect_front_tabard": True,
            "front_tabard_x": 0.145,
            "front_tabard_z_min": 0.38,  # Tabard starts at Z=0.40m (above knee_z=0.425m & shins)
            "front_tabard_y_offset": -0.035,
            "front_tabard_exclude_knees": True,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.45,
            # Omit back_cloak_y_min so global y_back_hard_cut never chops rear elbows (Y=+0.092)!
            "back_cloak_y_offset": 0.050,
            "back_cloak_z_min": 0.19,  # Cape hem starts ~0.19m -> keeps boot heels 100% free of Hips bleed
            "back_cloak_z_top_offset": -0.14,  # 1.178m -> continuous overlap with back_fixture_z_min=1.16
            "left_wing": False,
        },
    },
    "Class_14_OraculoQuantico": {
        "class_id": "oraculo_quantico",
        "model_stem": "Class_14_OraculoQuantico",
        "subdir": "Classes",
        "source_type": "glb",
        "source_path": "BlenderSource/Characters/13. Oráculo Quântico2 — Arcano XIV.glb",
        "out_blend": "BlenderSource/Characters/RiggedClasses/Class_14_OraculoQuantico_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_14_OraculoQuantico.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_oraculo_quantico.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_14_OraculoQuantico_albedo.png",
        "target_tris": 44000,
        "target_height": 1.80,
        "arm_height_override": 1.80,
        "mode": "apose",
        "arm_detect_y_max": 0.058,
        "arm_z_top_margin": 0.065,
        "upper_arm_sigma": 0.085,
        "arm_capsule_radius": 0.075,  # Tight medial upper-arm drops bb from 70/48 -> <=12/1!
        "forearm_capsule_radius": 0.112,
        "hand_capsule_radius": 0.112,  # Captures full wrist cleanly (removes 0.05 Hips bleed from right wrist!)
        "arm_back_y_margin": 0.052,  # Keeps medial rear back out of arm_core -> bb<=12/1 while lt04<=12!
        "surgical_ops": [
            {
                # Mandatory post-decimate topology cleanup (slashes raw 3,107 NM -> ~179 = 0.28% without sliver distortion)
                "op": "weld_fill_decimate",
                "stage": "post_decimate",
                "weld_dist": 0.0018,
                "clean_fins": True,
                "fill_holes_sides": 16,
                "target_tris": None,
            }
        ],
        "cloth_masks": {
            "feather_m": 0.080,
            "rigid_head": True,
            "head_x_max": 0.168,  # Covers full geometric headdress (|X|<=0.166) & E2E |X|<0.150
            "head_y_max": 0.160,
            "head_z_max": 2.00,
            "protect_collar_petals": True,
            "protect_pauldrons": True,  # Protects rigid gold-trimmed shoulder pauldrons -> kills 2.71x (+0.211) shoulder crease!
            "pauldron_x_min": 0.180,
            "pauldron_arm_clearance": 0.045,
            "pauldron_z_floor_below_sh": 0.04,
            "pauldron_feather_m": 0.095,
            "protect_back_fixture": True,
            "back_fixture_y_min": 0.046,  # Locks medial upper back cleanly (bb<=12/1)
            "back_fixture_z_min": 1.18,
            "back_fixture_wing_x_min": 0.99,
            "protect_front_tabard": True,
            "front_tabard_x": 0.155,
            "front_tabard_z_min": 0.36,  # Tabard starts ~0.38m -> above shins/ankles
            "front_tabard_y_offset": -0.032,
            "front_tabard_exclude_knees": True,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.44,  # Encloses outer golden waist-wing cape tips (|X|<=0.43) -> back_cloak_leg_pull=0!
            # Intentionally omit back_cloak_y_min so global y_back_hard_cut never chops rear sleeves!
            "back_cloak_y_offset": 0.048,
            "back_cloak_z_min": 0.34,  # Cape hem starts ~0.37m -> zero calf/ankle/sole Hips bleed
            "back_cloak_z_top_offset": -0.12,  # 1.198m -> overlaps back_fixture_z_min=1.18 cleanly
            "left_wing": False,
        },
    },
}
