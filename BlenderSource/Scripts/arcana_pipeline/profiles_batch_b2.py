"""
Milestone 4 — Batch B2 Rigging Profiles (Classes 15–21)
=======================================================
Auto-discovered by `arcana_pipeline.discover_rig_profiles()` via
`profiles_batch_*.py`.

Classes covered:
  - 15: Class_15_ArcanistaPlasma (`arcanista_plasma`)
  - 16: Class_16_AtiradorFotons (`atirador_fotons`)
  - 17: Class_17_TecelaNeon (`tecela_neon`) — STRICTLY from `RiggedAll/`!
  - 18: Class_18_EspectroFase (`espectro_fase`)
  - 19: Class_19_InvocadorCosmico (`invocador_cosmico`)
  - 20: Class_20_Holografico (`holografico`)
  - 21: Class_21_NucleoPrimordial (`nucleo_primordial`)

CRITICAL SAFETY INVARIANTS:
  - Every profile sets `"out_blend": None` (in addition to passing `--skip-blend`
    on CLI) so the original clean A-pose `_Rigged.blend` sources for Classes 15–21
    can NEVER be overwritten.
  - `Class_17_TecelaNeon` loads ONLY from
    `BlenderSource/Characters/RiggedAll/Class_17_TecelaNeon_Rigged.blend`
    (NEVER the misnamed `RiggedClasses/Class_17_TecelaNeon_Rigged.blend`).
  - `08 cibermonge` is strictly excluded and absent from this module.
"""

from typing import Any, Dict

PROFILES: Dict[str, Dict[str, Any]] = {
    "Class_15_ArcanistaPlasma": {
        "class_id": "arcanista_plasma",
        "model_stem": "Class_15_ArcanistaPlasma",
        "subdir": "Classes",
        "source_type": "blend",
        "source_path": "BlenderSource/Characters/RiggedClasses/Class_15_ArcanistaPlasma_Rigged.blend",
        "out_blend": None,  # Preserve clean A-pose source (double defense with --skip-blend)
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_15_ArcanistaPlasma.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_arcanista_plasma.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_15_ArcanistaPlasma_albedo.png",
        "target_height": 1.80,
        "rescale_height": False,
        "recenter_xy": True,
        "arm_height_override": 1.86,  # Lifts neck_z cleanly above dorsal shoulder spikes (Z=1.358m)
        "mode": "apose",
        "arm_detect_y_max": 0.085,
        "arm_z_top_margin": 0.055,
        "upper_arm_sigma": 0.062,
        "arm_capsule_radius": 0.116,  # Protects full upper-arm/elbow (maxStr=2.383x, lt04<=12)
        "forearm_capsule_radius": 0.175,  # Captures full protruding rear forearm bracer fin in arm_core so back_fixture skips it
        "hand_capsule_radius": 0.130,
        "arm_back_y_margin": 0.175,  # Covers full rear forearm bracer fin depth while back_fixture closes medial gap
        "surgical_ops": [
            {
                "op": "weld_fill_decimate",
                "stage": "post_decimate",
                "weld_dist": 0.0022,
                "clean_fins": True,
                "fill_holes_sides": 16,
                "target_tris": None,
            }
        ],
        "cloth_masks": {
            "feather_m": 0.095,  # Smooth calf-to-coat feathering eliminates coat-seam stretch (maxStr<=2.39x)
            "rigid_head": True,
            "head_x_max": 0.165,  # Stays clear of dorsal shoulder spikes while horns stay 100% Head geodesically
            "head_y_max": 0.235,
            "head_z_max": 2.20,
            "protect_pauldrons": False,  # Prevents RightShoulder bleed onto wrist (DEAD_ENDS #6)
            "protect_back_fixture": True,  # Closes medial Z>=1.228m, Y>=0.048m back-bleed gap on Spine2; ~arm_core protects bracer/elbow
            "back_fixture_y_min": 0.048,
            "back_fixture_z_min": 1.228,
            "back_fixture_wing_x_min": 0.99,
            "protect_front_tabard": True,
            "front_tabard_x": 0.155,
            "front_tabard_z_min": 0.24,
            "front_tabard_y_offset": -0.032,
            "front_tabard_exclude_knees": True,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.28,
            # Intentionally omit back_cloak_y_min so y_back_hard_cut never chops rear forearm bracers!
            "back_cloak_y_offset": 0.038,
            "back_cloak_z_min": 0.24,  # >= 0.22 prevents Hips diffusion onto boot soles
            "back_cloak_z_top_offset": -0.10,
            "left_wing": False,
        },
    },
    "Class_16_AtiradorFotons": {
        "class_id": "atirador_fotons",
        "model_stem": "Class_16_AtiradorFotons",
        "subdir": "Classes",
        "source_type": "blend",
        "source_path": "BlenderSource/Characters/RiggedAll/Class_16_AtiradorFotons_Rigged.blend",
        "out_blend": None,
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_16_AtiradorFotons.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_atirador_fotons.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_16_AtiradorFotons_albedo.png",
        "target_height": 1.80,
        "rescale_height": False,
        "recenter_xy": True,
        "arm_height_override": 1.85,  # Lifts Neck above rear left-shoulder seam
        "mode": "apose",
        "arm_detect_y_max": 0.075,
        "arm_z_top_margin": 0.045,  # Keeps Arm strictly below inner collar/helmet line (eliminates head-box arm bleed)
        "upper_arm_sigma": 0.050,
        "arm_capsule_radius": 0.112,  # Full upper-arm capsule prevents elbow/bicep Spine2 splits (lt04<=15)
        "forearm_capsule_radius": 0.115,  # Full forearm capsule + no y_back_hard_cut keeps rear elbow clean
        "hand_capsule_radius": 0.120,
        "arm_back_y_margin": 0.062,  # Isolates medial upper back (backBleed<=16) while bf_y=0.071 protects rear arm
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
            "feather_m": 0.054,
            "rigid_head": True,
            "head_x_max": 0.148,  # Captures helmet+crest cleanly while staying clear of left golden wing (>0.155m)
            "head_y_max": 0.155,
            "head_z_max": 2.20,
            "left_wing": True,  # Asymmetric golden left shoulder wing -> 0.78 Spine2 + 0.22 LeftShoulder
            "protect_collar_petals": True,  # Keeps inner shoulder collar (Z~1.44m) on Spine2/Neck with 0% Arm bleed
            "protect_back_fixture": True,  # Locks dorsal cyan quiver strictly behind rear arms (Y>=0.071m, Z>=1.258m)
            "back_fixture_y_min": 0.071,
            "back_fixture_z_min": 1.258,
            "back_fixture_wing_x_min": 0.99,
            "protect_front_tabard": True,
            "front_tabard_x": 0.115,
            "front_tabard_z_min": 0.50,  # Blue tabard ends above knees (~0.54m)
            "front_tabard_y_offset": -0.032,
            "front_tabard_exclude_knees": True,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.250,  # Strictly medial (|X|<0.250) stays clear of underarm seam (maxStr<=2.20x)
            # Omit back_cloak_y_min so global y_back_hard_cut never chops rear arm/elbow sleeves!
            "back_cloak_y_offset": 0.040,  # Keeps thighs/buttocks clear of back_cloak (maxStr<=2.20x)
            "back_cloak_z_min": 0.52,  # Back loincloth ends above knees (~0.54m)
            "back_cloak_z_top_offset": +0.02,  # Covers medial upper back up to shoulder line cleanly
        },
    },
    "Class_17_TecelaNeon": {
        "class_id": "tecela_neon",
        "model_stem": "Class_17_TecelaNeon",
        "subdir": "Classes",
        "source_type": "blend",
        "source_path": "BlenderSource/Characters/RiggedAll/Class_17_TecelaNeon_Rigged.blend",  # NEVER RiggedClasses/!
        "out_blend": None,
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_17_TecelaNeon.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_tecela_neon.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_17_TecelaNeon_albedo.png",
        "target_height": 1.80,
        "rescale_height": False,
        "recenter_xy": True,
        "arm_height_override": 1.83,
        "mode": "apose",
        "arm_detect_y_max": 0.075,
        "arm_z_top_margin": 0.09,
        "upper_arm_sigma": 0.075,
        "arm_capsule_radius": 0.115,
        "forearm_capsule_radius": 0.105,
        "hand_capsule_radius": 0.125,
        "arm_back_y_margin": 0.080,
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
            "feather_m": 0.050,
            "rigid_head": True,
            "head_x_max": 0.160,
            "head_y_max": 0.12,
            "protect_front_tabard": False,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.42,
            "back_cloak_y_min": 0.10,
            "back_cloak_y_offset": 0.055,
            "back_cloak_z_min": 0.18,
            "back_cloak_z_top_offset": -0.22,
            "wrist_veil_gradient": {
                "arm_clearance": 0.045,
                "waist_x_min": 0.165,
                "cuff_x_max": 0.62,
                "z_min": 0.36,
                "y_min": -0.22,
                "y_max": 0.28,
                "feather_m": 0.050,
                "power": 1.0,
                "cuff_seed_radius": 0.125,
                "scalar_smooth_iters": 45,
            },
            "left_wing": False,
        },
    },
    "Class_18_EspectroFase": {
        "class_id": "espectro_fase",
        "model_stem": "Class_18_EspectroFase",
        "subdir": "Classes",
        "source_type": "blend",
        "source_path": "BlenderSource/Characters/RiggedClasses/Class_18_EspectroFase_Rigged.blend",
        "out_blend": None,
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_18_EspectroFase.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_espectro_fase.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_18_EspectroFase_albedo.png",
        "target_height": 1.80,
        "rescale_height": False,
        "recenter_xy": False,
        # Raw mesh is shifted -3.4cm X (pinhole density bias) and +3.8cm Y behind Mixamo shoulder/ankle plane (ymin=-0.206 >> -0.30)
        "center_offset_xy": [0.034, -0.038],
        "arm_height_override": 1.83,
        "mode": "joint_guided",  # Bent A-pose elbow (Y=-0.004m after -2.8cm Y align) -> forward wrist (Y=-0.073m)
        "arm_joints_refine": False,
        "arm_joints": {
            "Left": {
                "elbow": [0.330, 0.002, 1.180],
                "wrist": [0.490, -0.073, 1.036],
                "tip": [0.565, -0.096, 0.950],
            },
            "Right": {
                "elbow": [-0.330, -0.004, 1.180],
                "wrist": [-0.490, -0.073, 1.036],
                "tip": [-0.565, -0.096, 0.950],
            },
        },
        "arm_detect_y_max": 0.075,
        "arm_z_top_margin": 0.065,
        "upper_arm_sigma": 0.048,
        "arm_capsule_radius": 0.110,
        "forearm_capsule_radius": 0.118,
        "hand_capsule_radius": 0.118,
        "arm_back_y_margin": 0.047,  # Covers shifted elbows cleanly (lt04<=14) while keeping backBleed<=15/<=3
        "surgical_ops": [
            {
                "op": "weld_fill_decimate",
                "stage": "post_decimate",
                "weld_dist": 0.0028,
                "clean_fins": True,
                "fill_holes_sides": 16,
                "target_tris": 36000,
                "preserve_head_mask": True,
                "head_z_min": 1.46,
            }
        ],
        "cloth_masks": {
            "feather_m": 0.078,
            "cliff_thresh": 0.08,
            "cliff_smooth_iters": 96,
            "rigid_head": True,
            "head_x_max": 0.155,  # Captures centered crescent horns (|x|<=0.152) cleanly without collar tips
            "head_y_max": 0.145,
            "head_z_max": 2.20,
            "protect_back_fixture": True,  # Locks upper back (Z>=1.251, Y>=0.047) clear of Y<=0.040 arm seam
            "back_fixture_y_min": 0.047,
            "back_fixture_z_min": 1.251,
            "back_fixture_wing_x_min": 0.99,
            "protect_front_tabard": False,
            "protect_back_cloak": False,
            "lock_back_scabbard": {
                "y_min": 0.052,  # Shifted -2.8cm with center_offset_xy[1] to stay locked on lower-back scabbards
                "outboard_y_min": 0.086,
                "z_min": 0.78,
                "z_max": 1.18,  # Scabbard hilts end at 1.169m; <= 1.18 avoids rear armpit clip
                "x_max": 0.50,
                "feather_m": 0.055,
            },
            "left_wing": False,
        },
    },
    "Class_19_InvocadorCosmico": {
        "class_id": "invocador_cosmico",
        "model_stem": "Class_19_InvocadorCosmico",
        "subdir": "Classes",
        "source_type": "blend",
        "source_path": "BlenderSource/Characters/RiggedClasses/Class_19_InvocadorCosmico_Rigged.blend",
        "out_blend": None,
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_19_InvocadorCosmico.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_invocador_cosmico.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_19_InvocadorCosmico_albedo.png",
        "target_height": 1.80,
        "rescale_height": False,
        "recenter_xy": False,  # Raw trunk already centered; recenter_xy=True introduces +2.28cm cloak Y-bias
        "arm_height_override": 1.855,  # Places head_rigid floor (1.433m) inside 1.427..1.488m neck air gap
        "mode": "apose",
        "arm_detect_y_max": 0.045,
        "arm_z_top_margin": 0.060,
        "upper_arm_sigma": 0.058,
        "arm_capsule_radius": 0.100,  # Tight medial upper-arm keeps |X|<0.26 back_arm_bleed <= 12 (0 hard bleed)
        "forearm_capsule_radius": 0.116,
        "hand_capsule_radius": 0.110,  # Captures fingertips cleanly (maxStr<=2.10x) while keeping farHand25=0/0
        "arm_back_y_margin": 0.046,  # Covers forearm rear cleanly without grabbing hanging cloak (<0.4x<=20)
        "surgical_ops": [
            {
                "op": "weld_fill_decimate",
                "stage": "post_decimate",
                "weld_dist": 0.0028,
                "clean_fins": True,
                "fill_holes_sides": 12,
                "target_tris": None,
            }
        ],
        "cloth_masks": {
            "feather_m": 0.095,
            "cliff_thresh": 0.08,
            "cliff_smooth_iters": 96,
            "rigid_head": True,
            "head_x_max": 0.40,  # Captures full 9-ray solar sunburst crown (|x|<=0.390) rigidly on Head
            "head_y_max": 0.18,
            "head_z_max": 2.10,
            "protect_pauldrons": False,
            "protect_back_fixture": True,  # Locks upper back & cloak top (Z>=1.12m, Y>=0.055m) on Spine2 (bb<=12/0)
            "back_fixture_y_min": 0.055,
            "back_fixture_z_min": 1.12,
            "back_fixture_wing_x_min": 0.99,
            "protect_front_tabard": True,
            "front_tabard_x": 0.155,
            "front_tabard_z_min": 0.22,
            "front_tabard_y_offset": -0.032,
            "front_tabard_exclude_knees": True,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.44,  # Covers wide outer cape edge cleanly
            "back_cloak_y_min": 0.115,  # Stays cleanly behind boots (y<=0.108) and rear arm sleeves
            "back_cloak_y_offset": 0.065,
            "back_cloak_z_min": 0.055,  # Protects low trailing cloak tip (z_min=0.0538, y>=0.160)
            "back_cloak_z_top_offset": +0.02,  # Covers full upper cloak up to shoulder line
            "back_cloak_side_skirt_x_min": 0.20,
            "back_cloak_side_skirt_y_min": 0.02,
        },
    },
    "Class_20_Holografico": {
        "class_id": "holografico",
        "model_stem": "Class_20_Holografico",
        "subdir": "Classes",
        "source_type": "blend",
        "source_path": "BlenderSource/Characters/RiggedClasses/Class_20_Holografico_Rigged.blend",
        "out_blend": None,
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_20_Holografico.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_holografico.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_20_Holografico_albedo.png",
        "target_height": 1.72,  # Scales H_total 1.898m -> 1.810m (matches 08 cibermonge 1.811m)
        "rescale_height": True,
        "recenter_xy": True,  # Fixes raw -2.92cm X / +3.69cm Y off-center shift
        "arm_height_override": 1.91,  # Aligns Mixamo shoulders/neck to tall cyber-shoulder proportions
        "mode": "apose",
        "arm_detect_y_max": 0.08,
        "arm_z_top_margin": 0.035,  # Strictly below angular shoulder collar tips (eliminates 9.8% head-box arm bleed)
        "upper_arm_sigma": 0.070,
        "arm_capsule_radius": 0.110,
        "forearm_capsule_radius": 0.100,
        "hand_capsule_radius": 0.110,
        "arm_back_y_margin": 0.058,  # Locks upper back cleanly onto Spine2 (0 back arm bleed)
        "surgical_ops": [
            {
                "op": "weld_fill_decimate",
                "stage": "post_decimate",
                "weld_dist": 0.0020,
                "clean_fins": True,
                "fill_holes_sides": 16,
                "target_tris": None,
            }
        ],
        "cloth_masks": {
            "feather_m": 0.055,
            "rigid_head": True,
            "head_x_max": 0.115,  # Tight to spherical visor; avoids inner shoulder armor plates
            "head_y_max": 0.140,
            "head_z_max": 2.20,
            "protect_collar_petals": True,  # Locks inner cyber-collar plates (|X|<0.23, Z~1.48m) onto Spine2/Neck (0% Arm)
            "protect_back_fixture": True,  # Locks upper back behind shoulders (Y>=0.068m, Z>=1.20m) onto Spine2 (0% Arm)
            "back_fixture_y_min": 0.068,
            "back_fixture_z_min": 1.20,
            "back_fixture_wing_x_min": 0.99,
            "protect_pauldrons": False,
            "protect_front_tabard": False,
            "protect_back_cloak": False,
        },
    },
    "Class_21_NucleoPrimordial": {
        "class_id": "nucleo_primordial",
        "model_stem": "Class_21_NucleoPrimordial",
        "subdir": "Classes",
        "source_type": "blend",
        "source_path": "BlenderSource/Characters/RiggedAll/Class_21_NucleoPrimordial_Rigged.blend",
        "out_blend": None,
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_21_NucleoPrimordial.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_nucleo_primordial.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_21_NucleoPrimordial_albedo.png",
        "target_height": 1.80,
        "rescale_height": False,
        "recenter_xy": False,  # Preserves centered trunk origin (avoids +6.93cm trailing cape Y-bias)
        "arm_height_override": 1.79,
        "mode": "apose",
        "arm_detect_y_max": 0.055,
        "arm_z_top_margin": 0.065,
        "upper_arm_sigma": 0.052,
        "arm_capsule_radius": 0.098,  # Clean shoulder/armpit stretch (maxStr=2.10x) while keeping backBleed<=15!
        "forearm_capsule_radius": 0.116,
        "hand_capsule_radius": 0.100,  # Clean hand capture without cape bleed (farHand25=0/0, farHand22=0/0, maxDist<=0.22m)
        "arm_back_y_margin": 0.064,  # Covers rear elbow/forearm sleeve cleanly while keeping medial backBleed=13/1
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
            "feather_m": 0.100,  # Smooth calf-to-cape feathering prevents single-edge Hips/Leg seam stretch
            "cliff_thresh": 0.09,
            "cliff_smooth_iters": 96,
            "rigid_head": True,
            "head_x_max": 0.145,  # Head + spiked crown only
            "head_y_max": 0.185,  # Stops inside +0.18..+0.27m Y-gap before dorsal sunburst halo
            "head_z_max": 1.89,
            "protect_back_fixture": True,
            "back_fixture_y_min": 0.072,  # Locks dorsal halo/wings/upper-back cape on Spine2 (backBleed=13/1!)
            "back_fixture_z_min": 1.18,
            "back_fixture_wing_x_min": 0.165,
            "back_fixture_wing_z_min": 1.43,
            "protect_pauldrons": True,
            "pauldron_x_min": 0.165,
            "pauldron_arm_clearance": 0.060,
            "pauldron_z_floor_below_sh": 0.10,
            "pauldron_feather_m": 0.10,
            "protect_front_tabard": True,
            "front_tabard_x": 0.145,
            "front_tabard_z_min": 0.22,
            "front_tabard_y_offset": -0.032,
            "front_tabard_exclude_knees": True,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.38,  # Covers full royal-blue trailing cape below elbows (0 cape leg pull!)
            # Intentionally omit back_cloak_y_min so y_back_hard_cut never chops outboard rear elbows!
            "back_cloak_y_offset": 0.042,  # Captures inner calf-to-cape seam cleanly (maxStr=2.10x)
            "back_cloak_z_min": 0.190,  # Well above boots/ankles to keep Hips sole diffusion near 0mm
            "back_cloak_z_top_offset": -0.24,  # Stops cleanly below elbows (Z<=1.07m) so elbows stay free (<0.4x<=18!)
            "back_cloak_side_skirt_x_min": 0.21,
            "back_cloak_side_skirt_y_min": 0.04,
        },
    },
}
