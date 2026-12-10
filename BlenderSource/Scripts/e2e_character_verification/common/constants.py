"""Constants, 22-class registry, SHA-256 exclusion baselines, and calibrated E2E thresholds."""

from dataclasses import dataclass
from typing import Dict, List, Tuple


@dataclass(frozen=True)
class ClassSpec:
    prefix: str          # "00".."21"
    class_id: str        # "sucateiro".."nucleo_primordial"
    model_stem: str      # "Class_00_Sucateiro"
    mat_name: str        # "Mat_Class_00_Sucateiro"
    idle_stem: str       # "Idle_Authored_sucateiro"
    has_emissive: bool
    excluded: bool = False


ALL_22_CLASSES: Tuple[ClassSpec, ...] = (
    ClassSpec("00", "sucateiro", "Class_00_Sucateiro", "Mat_Class_00_Sucateiro", "Idle_Authored_sucateiro", False),
    ClassSpec("01", "bio_alquimista", "Class_01_BioAlquimista", "Mat_Class_01_BioAlquimista", "Idle_Authored_bio_alquimista", False),
    ClassSpec("02", "luminar", "Class_02_Luminar", "Mat_Class_02_Luminar", "Idle_Authored_luminar", False),
    ClassSpec("03", "terraformador", "Class_03_Terraformador", "Mat_Class_03_Terraformador", "Idle_Authored_terraformador", False),
    ClassSpec("04", "vanguarda", "Class_04_Vanguarda", "Mat_Class_04_Vanguarda", "Idle_Authored_vanguarda", False),
    ClassSpec("05", "emissario", "Class_05_Emissario", "Mat_Class_05_Emissario", "Idle_Authored_emissario", False),
    ClassSpec("06", "sintetizador", "Class_06_Sintetizador", "Mat_Class_06_Sintetizador", "Idle_Authored_sintetizador", False),
    ClassSpec("07", "lancador_orbital", "Class_07_LancadorOrbital", "Mat_Class_07_LancadorOrbital", "Idle_Authored_lancador_orbital", False),
    ClassSpec("08", "cibermonge", "Class_08_Cibermonge", "Mat_Class_08_Cibermonge", "Idle_Authored_cibermonge", False, excluded=True),
    ClassSpec("09", "psionico", "Class_09_Psionico", "Mat_Class_09_Psionico", "Idle_Authored_psionico", False),
    ClassSpec("10", "cronomante_estelar", "Class_10_CronomanteEstelar", "Mat_Class_10_CronomanteEstelar", "Idle_Authored_cronomante_estelar", False),
    ClassSpec("11", "ronin_cristal", "Class_11_RoninCristal", "Mat_Class_11_RoninCristal", "Idle_Authored_ronin_cristal", False),
    ClassSpec("12", "saqueador", "Class_12_Saqueador", "Mat_Class_12_Saqueador", "Idle_Authored_saqueador", True),
    ClassSpec("13", "cavaleiro_vazio", "Class_13_CavaleiroVazio", "Mat_Class_13_CavaleiroVazio", "Idle_Authored_cavaleiro_vazio", True),
    ClassSpec("14", "oraculo_quantico", "Class_14_OraculoQuantico", "Mat_Class_14_OraculoQuantico", "Idle_Authored_oraculo_quantico", False),
    ClassSpec("15", "arcanista_plasma", "Class_15_ArcanistaPlasma", "Mat_Class_15_ArcanistaPlasma", "Idle_Authored_arcanista_plasma", True),
    ClassSpec("16", "atirador_fotons", "Class_16_AtiradorFotons", "Mat_Class_16_AtiradorFotons", "Idle_Authored_atirador_fotons", True),
    ClassSpec("17", "tecela_neon", "Class_17_TecelaNeon", "Mat_Class_17_TecelaNeon", "Idle_Authored_tecela_neon", True),
    ClassSpec("18", "espectro_fase", "Class_18_EspectroFase", "Mat_Class_18_EspectroFase", "Idle_Authored_espectro_fase", False),
    ClassSpec("19", "invocador_cosmico", "Class_19_InvocadorCosmico", "Mat_Class_19_InvocadorCosmico", "Idle_Authored_invocador_cosmico", True),
    ClassSpec("20", "holografico", "Class_20_Holografico", "Mat_Class_20_Holografico", "Idle_Authored_holografico", True),
    ClassSpec("21", "nucleo_primordial", "Class_21_NucleoPrimordial", "Mat_Class_21_NucleoPrimordial", "Idle_Authored_nucleo_primordial", True),
)

CLASS_BY_ID: Dict[str, ClassSpec] = {c.class_id: c for c in ALL_22_CLASSES}
CLASS_BY_PREFIX: Dict[str, ClassSpec] = {c.prefix: c for c in ALL_22_CLASSES}
TARGET_21_CLASSES: Tuple[ClassSpec, ...] = tuple(c for c in ALL_22_CLASSES if not c.excluded)
TARGET_21_IDS: Tuple[str, ...] = tuple(c.class_id for c in TARGET_21_CLASSES)
EXCLUDED_CLASS_ID = "cibermonge"

# 10 Armed Legendaries that MUST remain in HeroAuthoredBatchTests.AuthoredIdsWithWeapon() alongside cibermonge
ARMED_LEGENDARY_10_IDS: Tuple[str, ...] = (
    "paladina_solar",
    "grao_arquiteto_lamina",
    "engenheiro_balistico",
    "inquisidor_psionico",
    "hibrida_draconica",
    "quebradora_sistemas",
    "mercenario_dimensional",
    "gemea_celeste",
    "gemeo_abissal",
    "corsario_estelar",
)

# 16 Core Mixamo skeleton bones checked against Hero_TPose_Avatar.fbx bind pose
HERO_TPOSE_CORE_16_BONES: Tuple[str, ...] = (
    "mixamorig:Hips",
    "mixamorig:Spine",
    "mixamorig:Spine1",
    "mixamorig:Spine2",
    "mixamorig:Neck",
    "mixamorig:Head",
    "mixamorig:LeftUpLeg",
    "mixamorig:RightUpLeg",
    "mixamorig:LeftLeg",
    "mixamorig:RightLeg",
    "mixamorig:LeftFoot",
    "mixamorig:RightFoot",
    "mixamorig:LeftShoulder",
    "mixamorig:RightShoulder",
    "mixamorig:LeftArm",
    "mixamorig:RightArm",
)

# Pre-existing 4 modified files inside Game/Assets/Scenes & Game/Assets/Scripts/Core (only allowed diffs there)
PREEXISTING_SCENES_CORE_4_FILES = frozenset({
    "Game/Assets/Scenes/Scene_KharDun_CenarioA.unity",
    "Game/Assets/Scenes/Scene_KharDun_CenarioC.unity",
    "Game/Assets/Scripts/Core/Items/TreasureChestApproachFacing.cs",
    "Game/Assets/Scripts/Core/Story/KharDunCenarioCGridData.cs",
})

# Repo-relative directories
CLASSES_MODELS_REL = "Game/Assets/Resources/Models/Characters/Classes"
CLASSES_MATS_REL = "Game/Assets/Resources/Models/Characters/Classes/Materials"
CLASSES_TEX_REL = "Game/Assets/Resources/Models/Characters/Classes/Textures"
HERO_ANIMS_REL = "Game/Assets/Resources/Animations/Hero"
HERO_TPOSE_REL = "Game/Assets/Resources/Animations/Hero/Hero_TPose_Avatar.fbx"

# Unity URP Lit shader GUID (verified on 22/22 Mat_Class_*.mat)
URP_LIT_SHADER_GUID = "933532a4fcc9baf4fa0491de14d08ed7"

CORE_PBR_SLOTS: Tuple[Tuple[str, str, int], ...] = (
    ("_BaseMap", "albedo", 1024),
    ("_BumpMap", "normal", 512),
    ("_MetallicGlossMap", "metallic_smoothness", 512),
    ("_OcclusionMap", "occlusion", 512),
)
EMISSIVE_PBR_SLOT = ("_EmissionMap", "emissive", 512)

# Canonical FBX KTime constants (46,186,158,000 ticks/sec; 30 fps)
KTIME_PER_SECOND = 46_186_158_000
KTIME_PER_FRAME_30FPS = 1_539_538_600

# All 25 repository files belonging to excluded benchmark `08 cibermonge` (HEAD 00593edd)
CIBERMONGE_FILES_SHA256: Dict[str, Tuple[int, str]] = {
    "Game/Assets/Resources/Models/Characters/Classes/Class_08_Cibermonge.fbx": (
        1240444, "6ef6b44b13f53f3cb17dd2a408f9c07837c5942f0b48a90cd584090286581379"
    ),
    "Game/Assets/Resources/Models/Characters/Classes/Class_08_Cibermonge.fbx.meta": (
        3086, "612d48f0a138a66563deb912eae09956cbd7f6d7dc9ca7ccd6754029a8c0f2b0"
    ),
    "Game/Assets/Resources/Animations/Hero/Idle_Authored_cibermonge.fbx": (
        1413068, "920acbb200c64be17bfc218ea138d095d3ae49f74024c681dd3a43f7050ef58b"
    ),
    "Game/Assets/Resources/Animations/Hero/Idle_Authored_cibermonge.fbx.meta": (
        36730, "fbde1df1af98576a5556f55f07d011f1052b0634c9125a2e03d93f23eeb70c2e"
    ),
    "BlenderSource/Characters/RiggedClasses/Class_08_Cibermonge_Rigged.blend": (
        13720496, "a40d26ebf2612b7b3adef0c2a8a5c07e74e0aa0942ee2fc2b452ee1aba794800"
    ),
    "BlenderSource/Characters/9. Cibermonge — Arcano VIII.glb": (
        66075504, "1bde9e2be5f890184baa3631c716733effe119a220b1c58af08d124c5f371dae"
    ),
    "BlenderSource/Characters/COMPECTS/9. Cibermonge — Arcano VIII.jpg": (
        2652404, "8ea6d710e63e3b0da96a92344cb355a3ea69884bf5e8152be0b7571df71904bc"
    ),
    "Game/Assets/Resources/Models/Characters/Classes/Materials/Mat_Class_08_Cibermonge.mat": (
        4136, "e70174ba2915a6809319d4707c8d3863d1e3febf3c0aaa6e7e1fdefce5a351ac"
    ),
    "Game/Assets/Resources/Models/Characters/Classes/Materials/Mat_Class_08_Cibermonge.mat.meta": (
        188, "a82849ef37d60b070bbbc68840851e3ff4bb25a86ef8595e8108ca07feeda835"
    ),
    "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_08_Cibermonge_albedo.png": (
        5800114, "a1884da388af41ef0fbfa953ff1ecf11778d967c7b2e3d4cec125680a213e256"
    ),
    "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_08_Cibermonge_albedo.png.meta": (
        3007, "26eea803f6679621d88e13e58f4efb1e4d1f39f8580d5d584235b3c8e761246f"
    ),
    "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_08_Cibermonge_metallic_smoothness.png": (
        1649841, "4347ea198a11e56344b6d72baf8c3344af71e1af95dca8adbd46db556c090ef6"
    ),
    "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_08_Cibermonge_metallic_smoothness.png.meta": (
        2913, "0bed69d854bdf351691e8e458d20de37b234ce66927b30f2951ce2024d47eb41"
    ),
    "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_08_Cibermonge_normal.png": (
        904076, "4c7402cdfde71fd39a5c1b7365235fd78b692ab137e1547d8084d6ff7807f077"
    ),
    "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_08_Cibermonge_normal.png.meta": (
        3007, "dc4977235d651de08dfea3ac36503b215c2ef3ddfc4edaed81a78033ecb67e0b"
    ),
    "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_08_Cibermonge_occlusion.png": (
        698627, "ce2719810ff0ade3386cdee6cccd39e1abae9e8d8108d22cbe9811c0c051e2fc"
    ),
    "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_08_Cibermonge_occlusion.png.meta": (
        2913, "6200aa2fec2e936e13c18e4daf190aadc3f019988c777b3235f97c91092922da"
    ),
    "Game/Assets/Resources/Textures/UI/Deities/cibermonge_lv100.jpg": (
        37080, "2cfe44d6e90a87903482622904ee433a1caa8463fdc758e3319476ae7e7bdb4e"
    ),
    "Game/Assets/Resources/Textures/UI/Deities/cibermonge_lv100.jpg.meta": (
        3007, "c0070db20965ce930c80cb0bfe532c7859627fc6ba6f93605b910cfd47bafca8"
    ),
    "Game/Assets/Resources/Textures/UI/Portraits/cibermonge.jpg": (
        25635, "58de937af2977134655f69d5868def9e5c16535e6fb2dcf8f644213d4cab41bf"
    ),
    "Game/Assets/Resources/Textures/UI/Portraits/cibermonge.jpg.meta": (
        3007, "288625f4a0ca9e736b3090acae69bc8a1a4f98ab9c6f062f8f210ce2a9d843fd"
    ),
    "Game/Assets/Resources/Textures/UI/Professions/Cards/card_cibermonge.png": (
        1023171, "b20ceb8560bfb8868d0e91ad76af1bf6594e3b3da3a88144910d7fefc5cfe104"
    ),
    "Game/Assets/Resources/Textures/UI/Professions/Cards/card_cibermonge.png.meta": (
        3006, "584fc4377fbd810f0f99f8441c22278afae8100f0927db72a1e6953295f6ca8c"
    ),
    "Game/Assets/Resources/Textures/UI/Skills/arc_08_cibermonge.png": (
        186273, "62b1d5ca9f9b5423983acd53d930fc2673a081aa8af96d15ba3ce5ef547d38ac"
    ),
    "Game/Assets/Resources/Textures/UI/Skills/arc_08_cibermonge.png.meta": (
        3008, "5a9492fd601c07933b15885cbb9468189d566d3353866f31e46a6f69107db496"
    ),
}

# All 9 C# code blocks referencing `cibermonge` (line-independent regex anchor -> exact block SHA-256)
CIBERMONGE_CSHARP_BLOCKS: Tuple[Dict[str, str], ...] = (
    {
        "id": "catalog_alias",
        "path": "Game/Assets/Scripts/Presentation/CharacterIdlePersonalityCatalog.cs",
        "regex": r'(?m)^[ \t]*\{ "party_cibermonge", "cibermonge" \},$',
        "sha256": "732d83d497537a005cebeddc6735af3e93c6f2129d68175776b08167a8238a60",
    },
    {
        "id": "catalog_entry",
        "path": "Game/Assets/Scripts/Presentation/CharacterIdlePersonalityCatalog.cs",
        "regex": r'(?ms)^[ \t]*Add\("cibermonge",.*?\.HandTargets\(.*?\)\);$',
        "sha256": "e7097860d6943574a1fc2764fb14abd000f9916879af79b24684f835849ae260",
    },
    {
        "id": "action_profile",
        "path": "Game/Assets/Scripts/Presentation/CharacterActionProfileCatalog.cs",
        "regex": r'(?ms)^[ \t]*AddClassProfile\("cibermonge",.*?\);$',
        "sha256": "d410262d46dfa6bc6e2d1a3534398486cd916c9b7fb319f0cef4116ab136ec50",
    },
    {
        "id": "action_authored_set",
        "path": "Game/Assets/Scripts/Presentation/CharacterActionProfileCatalog.cs",
        "regex": r'(?m)^[ \t]*"cibermonge",$',
        "sha256": "1894d0d4d403fd78550d4c52c3f73a3a8586fd3cd4c81dd45d207d95d9efa8b7",
    },
    {
        "id": "weapon_loadout",
        "path": "Game/Assets/Scripts/Presentation/CharacterWeaponAttachmentController.cs",
        "regex": r'(?ms)^[ \t]*case "cibermonge":\n[ \t]*case "party_cibermonge":\n.*?return;$',
        "sha256": "4fb34062bbf33658db6aef3a15d1b975d3e20c9078781e18b74b880e7726d6cc",
    },
    {
        "id": "weapon_palm_anchor",
        "path": "Game/Assets/Scripts/Presentation/CharacterWeaponAttachmentController.cs",
        "regex": r'(?m)^[ \t]*case "cibermonge": case "party_cibermonge":.*return;$',
        "sha256": "3517532c5303e6d0734fd5f7958fb803efb644e611f4d2a7407fc5ab8ffeef4e",
    },
    {
        "id": "profession_catalog",
        "path": "Game/Assets/Scripts/Core/Combat/ArcanaProfessionCatalog.cs",
        "regex": r'(?ms)^[ \t]*Add\("cibermonge", ArcanaProfessionGroup\.Ordem,.*?\);$',
        "sha256": "9c7464c7684ccbd996b5e150eafcfce06fdbb4a7cccec59bbf886290ccc8a554",
    },
    {
        "id": "professions_ui_model",
        "path": "Game/Assets/Scripts/Presentation/UI/SplitCharacterModalPanel.Professions.cs",
        "regex": r'(?m)^[ \t]*case "cibermonge": return "Models/Characters/Classes/Class_08_Cibermonge";$',
        "sha256": "8b1df02102a51f3eb4a29e627fc356636587cfd2671f075c71a0a36b170438f5",
    },
    {
        "id": "chronicles_catalog",
        "path": "Game/Assets/Scripts/Core/Combat/AetherChroniclesCatalog.cs",
        "regex": r'(?ms)^[ \t]*// 5\. Cibermonge — Arcano VIII:.*?ReactionSkills = new\[\] \{ "Contra-Ataque", "Reflexo Preventivo", "Sobrevivência Crítica" \},$',
        "sha256": "23f92a958bf2954294771f4cef496fed3e2785dc6d4aa9d12982cfa634bcfba7",
    },
)

# Exact code-only (C# comments stripped, case-insensitive) occurrence counts of
# `cibermonge` and `Class_08_Cibermonge` across all 6 files in CIBERMONGE_CSHARP_BLOCKS
# plus 3 zero-occurrence runtime/test files (Driver, Stage, EditMode Tests).
CIBERMONGE_CSHARP_OCCURRENCE_COUNTS: Dict[str, Dict[str, int]] = {
    "Game/Assets/Scripts/Presentation/CharacterIdlePersonalityCatalog.cs": {
        "cibermonge_code": 7,
        "class_08_cibermonge_code": 0,
    },
    "Game/Assets/Scripts/Presentation/CharacterActionProfileCatalog.cs": {
        "cibermonge_code": 3,
        "class_08_cibermonge_code": 1,
    },
    "Game/Assets/Scripts/Presentation/CharacterWeaponAttachmentController.cs": {
        "cibermonge_code": 4,
        "class_08_cibermonge_code": 0,
    },
    "Game/Assets/Scripts/Core/Combat/ArcanaProfessionCatalog.cs": {
        "cibermonge_code": 1,
        "class_08_cibermonge_code": 0,
    },
    "Game/Assets/Scripts/Presentation/UI/SplitCharacterModalPanel.Professions.cs": {
        "cibermonge_code": 2,
        "class_08_cibermonge_code": 1,
    },
    "Game/Assets/Scripts/Core/Combat/AetherChroniclesCatalog.cs": {
        "cibermonge_code": 5,
        "class_08_cibermonge_code": 0,
    },
    "Game/Assets/Scripts/Presentation/CharacterIdlePersonalityDriver.cs": {
        "cibermonge_code": 0,
        "class_08_cibermonge_code": 0,
    },
    "Game/Assets/Scripts/Presentation/UI/Hero3DInspectionStage.cs": {
        "cibermonge_code": 0,
        "class_08_cibermonge_code": 0,
    },
    "Game/Assets/Tests/EditMode/CharacterIdlePersonalityTests.cs": {
        "cibermonge_code": 0,
        "class_08_cibermonge_code": 0,
    },
}

# Pre-existing 9 modified local files (bytes, file_sha256, git_diff_sha256)
PREEXISTING_MODIFIED_FILES: Dict[str, Tuple[int, str, str]] = {
    "Game/Assets/Scenes/Scene_KharDun_CenarioA.unity": (
        15045462,
        "9a7cbfe5ac710344b45acd3d2486832d8949868556aed68b69dafc9ac33dc8fb",
        "f57dd0367e30447d815e96bd24ae1f49a8f66300696becc9a4170a306c325bb8",
    ),
    "Game/Assets/Scenes/Scene_KharDun_CenarioC.unity": (
        6084750,
        "395a35e4bd8bc73f087e3eb0e51ba275931151e32d419df35bb4979027036c4e",
        "043372d8dc638ec2e65afab7f5f3d6a79428cee14776b0351344b9bd34104ba2",
    ),
    "Game/Assets/Scripts/Core/Items/TreasureChestApproachFacing.cs": (
        6667,
        "c1d762670156ccbf2eb359f674128dd0d816b0467ab1712b948ccdf90d4eb6bf",
        "ed0ae8e0ae0b6541878dd2844f12e773eb0c4508bc1ae053ed63d4c8b7c19490",
    ),
    "Game/Assets/Scripts/Core/Story/KharDunCenarioCGridData.cs": (
        24430,
        "6f23f8d162ee04198cb163dc55783c66c97d3ad8bdd6435e4f5f8757b5e528f1",
        "a22e13c57e8d9b44ce63fbe4803d824da86e58c1fa9f355553189d377ecf878d",
    ),
    "Game/Assets/Scripts/Presentation/UI/LoginAndMainMenuPanel.cs": (
        102725,
        "eb7afab5cca931483fc6f46c9f8df58d7c6a554b5b76e9f9c26f82ed9321e6f2",
        "2886033e0805dbfc1904a1146508c0112b370ed5b1c7d3bcdb6385973ce6a198",
    ),
    "Game/Assets/Scripts/Presentation/UI/MapTransitionLoadingController.cs": (
        83580,
        "28ae277f46ca77872ac463d9d367674884c067c503a2a8495e38a8a434a6a236",
        "e3868bc864209389cd50567467db55e715a26960adfb87492c97c1a1ba14396c",
    ),
    "Game/Assets/Scripts/Presentation/UI/StartupLanguageSelectionPanel.cs": (
        17127,
        "3472fb2403a37522705aab13189059fb0748542037c3f06230144688787162c2",
        "99b86be1a60564a5a68b1911e3e724682711bdda9b1fb69491bdd7fde3e9957f",
    ),
    "Game/Assets/Scripts/Presentation/VaelMora/VaelMoraWorldBuilder.cs": (
        114811,
        "ba8cd21be3c9ab6c6fde555780a89a7cfa75229aa2bc9090d4c1a43ff7876195",
        "24cf8fd5eb50a855b68db9d2dd72667120fd15953f0b15f26728d8bf262e5f4f",
    ),
    "Game/Assets/Tests/EditMode/TreasureChestFacingTests.cs": (
        7420,
        "e4799e1e11e8888d9792eb0e257d204b3dab81f5f53a3751eac702a5847c277b",
        "4d603b5590cc74bd1f9372d42abc5056da8eaed2b3f36c5aee14f85779686e7b",
    ),
}

# Pre-existing 6 untracked UI loading assets (bytes, file_sha256)
PREEXISTING_UNTRACKED_FILES: Dict[str, Tuple[int, str]] = {
    "Game/Assets/Resources/Shaders/UI/UI_LoadingSandsOfTime.shader": (
        11719, "cc8041d2be15aab770b7c1d7e33b675dc05db81fce11b2e2151b41fb8ad7dac7"
    ),
    "Game/Assets/Resources/Shaders/UI/UI_LoadingSandsOfTime.shader.meta": (
        204, "2ee775fcf9d5b137f8166fa9562ffe9c5040b2b210dfa2236e672b9804580bac"
    ),
    "Game/Assets/Resources/Textures/UI/Loading/loading_bar_frame_hourglass.png": (
        193855, "ce6f82964e6560e0377f30ad773c456265c5cf1129fa4f8d526b677b9f7ae29a"
    ),
    "Game/Assets/Resources/Textures/UI/Loading/loading_bar_frame_hourglass.png.meta": (
        2265, "ab43575790f51eb3cf7fe9207aa81fd14067b44f97473bdeac20eaa6912c5627"
    ),
    "Game/Assets/Resources/UI/LoadingSandsOfTime.mat": (
        1380, "7dc1f2e73637164454b37ccf9cb2825cc3d5be1528bb9cc6fc652776d3c1414c"
    ),
    "Game/Assets/Resources/UI/LoadingSandsOfTime.mat.meta": (
        188, "b47a6f18385b63079aac43c93cf0417c68b834916a4e361eb06df72aaa09ca6b"
    ),
}

# Exact `08 cibermonge` C# Catalog Reference Values
CIBERMONGE_CSHARP_REF = {
    "clip_name": "Idle_Authored_cibermonge",
    "authored_pose": True,
    "authored_hand_ik": True,
    "r_hand_pos": (0.1046, 1.0285, 0.2615),
    "r_hand_up": (-0.3841, 0.7682, 0.5121),
    "r_hand_fwd": (-0.8711, -0.1176, -0.4769),
    "blade_dir": (-0.3841, 0.7682, 0.5121),
    "l_hand_pos": (-0.1046, 1.0285, 0.2615),
    "l_hand_up": (0.3841, 0.7682, 0.5121),
    "l_hand_fwd": (0.8711, -0.1176, -0.4769),
    "breath_period": 4.2,
    "bounce_meters": 0.008,
    "levitate_meters": 0.0,
    "fallback_clip": "Pro_Melee_Axe_Pack_standing block idle",
}

_CIBERMONGE_POSTURE_17 = (
    ("Left Shoulder Down-Up", -0.084),
    ("Right Shoulder Down-Up", -0.084),
    ("Left Shoulder Front-Back", -0.056),
    ("Right Shoulder Front-Back", -0.056),
    ("Chest Front-Back", -0.056),
    ("UpperChest Front-Back", -0.035),
    ("Spine Front-Back", -0.028),
    ("Head Nod Down-Up", -0.042),
    ("Neck Nod Down-Up", -0.021),
    ("Left Arm Down-Up", -0.056),
    ("Right Arm Down-Up", -0.056),
    ("Left Arm Front-Back", 0.056),
    ("Right Arm Front-Back", 0.056),
    ("Left Forearm Stretch", -0.112),
    ("Right Forearm Stretch", -0.112),
    ("Left Upper Leg In-Out", 0.084),
    ("Right Upper Leg In-Out", 0.084),
)

# Full compiled 37-field + Signature + Posture + Fallback ground-truth snapshot of `08 cibermonge`
CIBERMONGE_FULL_SNAPSHOT = {
    "CharacterId": "cibermonge",
    "ClipName": "Idle_Authored_cibermonge",
    "Speed": 1.0,
    "StartNormalized": 0.0,
    "Mood": "Cibermonge (A Força): guarda de punhos erguida à frente do peito, base de luta",
    "BladeCarry": "BladeLowReady",
    "PoleCarry": "PolePlanted",
    "RifleCarry": "RifleLowReady",
    "BreathPeriod": 4.2,
    "BreathAmount": 1.15,
    "SwayPeriod": 6.0,
    "SwayAmount": 0.015,
    "HeadLookPeriod": 9.0,
    "HeadLookAmount": 0.0,
    "BounceMeters": 0.008,
    "BouncePeriod": 1.15,
    "LevitateMeters": 0.0,
    "LevitatePeriod": 3.2,
    "GlitchAmount": 0.0,
    "FreeHandHip": False,
    "FacingFix": 0.8,
    "BladedDegrees": 22.0,
    "MaxArmOutDegrees": 0.0,
    "AuthoredPose": True,
    "AuthoredGripOffsetMeters": (0.0, 0.0, 0.0),
    "AuthoredGripTwistDegrees": 0.0,
    "AuthoredGripRotation": (0.0, 0.0, 0.0, 1.0),
    "AuthoredHandIK": True,
    "AuthoredRHandPos": (0.1046, 1.0285, 0.2615),
    "AuthoredRHandUp": (-0.3841, 0.7682, 0.5121),
    "AuthoredRHandFwd": (-0.8711, -0.1176, -0.4769),
    "AuthoredBladeDir": (-0.3841, 0.7682, 0.5121),
    "AuthoredLHandPos": (-0.1046, 1.0285, 0.2615),
    "AuthoredLHandUp": (0.3841, 0.7682, 0.5121),
    "AuthoredLHandFwd": (0.8711, -0.1176, -0.4769),
    "Posture": _CIBERMONGE_POSTURE_17,
    "Signature": (
        "Idle_Authored_cibermonge|1.00|0.00|BladeLowReady/PolePlanted/RifleLowReady|"
        "4.2x1.2|6.0x0.015|0.00|0.008|clip|0.000|0.00|0.80/22/0|authored|"
        "Left Shoulder Down-Up=-0.08|Right Shoulder Down-Up=-0.08|"
        "Left Shoulder Front-Back=-0.06|Right Shoulder Front-Back=-0.06|"
        "Chest Front-Back=-0.06|UpperChest Front-Back=-0.04|Spine Front-Back=-0.03|"
        "Head Nod Down-Up=-0.04|Neck Nod Down-Up=-0.02|Left Arm Down-Up=-0.06|"
        "Right Arm Down-Up=-0.06|Left Arm Front-Back=0.06|Right Arm Front-Back=0.06|"
        "Left Forearm Stretch=-0.11|Right Forearm Stretch=-0.11|"
        "Left Upper Leg In-Out=0.08|Right Upper Leg In-Out=0.08"
    ),
    "Fallback": {
        "CharacterId": "cibermonge",
        "ClipName": "Pro_Melee_Axe_Pack_standing block idle",
        "Speed": 0.9,
        "StartNormalized": 0.15,
        "Mood": "Cibermonge (A Força): guarda de punhos erguida, quica leve na base",
        "BladeCarry": "BladeLowReady",
        "PoleCarry": "PolePlanted",
        "RifleCarry": "RifleLowReady",
        "BreathPeriod": 4.2,
        "BreathAmount": 1.15,
        "SwayPeriod": 6.0,
        "SwayAmount": 0.015,
        "HeadLookPeriod": 9.0,
        "HeadLookAmount": 0.0,
        "BounceMeters": 0.008,
        "BouncePeriod": 1.15,
        "LevitateMeters": 0.0,
        "LevitatePeriod": 3.2,
        "GlitchAmount": 0.0,
        "FreeHandHip": False,
        "FacingFix": 0.8,
        "BladedDegrees": 22.0,
        "MaxArmOutDegrees": 0.0,
        "AuthoredPose": False,
        "AuthoredGripOffsetMeters": (0.0, 0.0, 0.0),
        "AuthoredGripTwistDegrees": 0.0,
        "AuthoredGripRotation": (0.0, 0.0, 0.0, 1.0),
        "AuthoredHandIK": False,
        "AuthoredRHandPos": (0.0, 0.0, 0.0),
        "AuthoredRHandUp": (0.0, 0.0, 0.0),
        "AuthoredRHandFwd": (0.0, 0.0, 0.0),
        "AuthoredBladeDir": (0.0, 0.0, 0.0),
        "AuthoredLHandPos": (0.0, 0.0, 0.0),
        "AuthoredLHandUp": (0.0, 0.0, 0.0),
        "AuthoredLHandFwd": (0.0, 0.0, 0.0),
        "Posture": _CIBERMONGE_POSTURE_17,
        "Signature": (
            "Pro_Melee_Axe_Pack_standing block idle|0.90|0.15|BladeLowReady/PolePlanted/RifleLowReady|"
            "4.2x1.2|6.0x0.015|0.00|0.008|clip|0.000|0.00|0.80/22/0|"
            "Left Shoulder Down-Up=-0.08|Right Shoulder Down-Up=-0.08|"
            "Left Shoulder Front-Back=-0.06|Right Shoulder Front-Back=-0.06|"
            "Chest Front-Back=-0.06|UpperChest Front-Back=-0.04|Spine Front-Back=-0.03|"
            "Head Nod Down-Up=-0.04|Neck Nod Down-Up=-0.02|Left Arm Down-Up=-0.06|"
            "Right Arm Down-Up=-0.06|Left Arm Front-Back=0.06|Right Arm Front-Back=0.06|"
            "Left Forearm Stretch=-0.11|Right Forearm Stretch=-0.11|"
            "Left Upper Leg In-Out=0.08|Right Upper Leg In-Out=0.08"
        ),
    },
}

# Ironclad Class_17_TecelaNeon Identity Discriminators (pure-Python binary FBX)
TECELA_NEON_IDENTITY = {
    "uv_mean_u": 0.4831,
    "uv_mean_v": 0.4801,
    "uv_tol": 0.010,
    "band0_w_over_h_max": 0.18,
    "band1_d_over_h_min": 0.14,
    "band1_vfrac_min": 0.035,
    "band2_w_over_h_min": 0.29,
    "band2_d_over_h_min": 0.17,
    "band9_w_over_h_max": 0.20,
    "band9_vfrac_min": 0.025,
    "band_l2_vs_class16_min": 0.25,
}

# Calibrated Opaque-Box Pass Criteria (TEST_INFRA.md)
THRESHOLDS = {
    # FA01 Front
    "hips_yaw_mean_max": 3.0,
    "spine2_yaw_mean_max": 3.0,
    "hips_x_mean_cm_max": 1.5,
    "head_x_mean_cm_max": 2.0,
    "hips_roll_mean_max": 2.5,
    "shoulder_roll_mean_max": 2.5,
    "foot_zmin_mm_min": -2.5,
    "foot_zmin_mm_max": 3.0,
    "stance_width_m_min": 0.20,
    "stance_width_m_max": 0.52,
    # FA01 Tier 2 Extrema
    "hips_yaw_worst_max": 5.5,
    "spine2_yaw_worst_max": 6.0,
    "hips_x_worst_cm_max": 3.0,
    "head_x_worst_cm_max": 4.0,
    "hips_roll_worst_max": 4.5,
    "shoulder_roll_worst_max": 5.0,
    "foot_zmin_worst_mm_min": -4.0,
    "foot_zmin_worst_mm_max": 4.5,
    "stance_width_worst_min": 0.18,
    "stance_width_worst_max": 0.56,
    # FA02 Side (Mixamo rest_lean = -3.83 deg, rest_s2_pitch = +3.83 deg)
    # Unified bounds pass 08_cibermonge (-2.43 deg), dead-vertical (+3.83 deg), and PROJECT.md [-3.5, +1.5] deg,
    # while rejecting -7 deg backward arches (<= -3.26 deg) and forward hunches (>= +5.83 deg).
    "torso_lean_delta_min": -3.0,
    "torso_lean_delta_max": 5.8,
    "torso_lean_delta_worst_min": -3.8,
    "torso_lean_delta_worst_max": 6.8,
    "spine2_pitch_delta_mean_min": -8.0,
    "spine2_pitch_delta_mean_max": 5.5,
    "spine2_pitch_delta_worst_min": -9.5,
    "spine2_pitch_delta_worst_max": 7.0,
    "head_pitch_mean_min": -1.5,
    "head_pitch_mean_max": 12.0,
    "head_pitch_worst_min": -5.0,
    "head_pitch_worst_max": 16.0,
    "knee_mean_min": 142.0,
    "knee_mean_max": 175.0,
    "knee_worst_min": 139.0,
    "knee_worst_max": 179.5,
    "sole_flatness_mean_mm_max": 6.0,
    "sole_flatness_worst_mm_max": 8.0,
    "ankle_z_min_m": 0.030,
    "ankle_z_worst_min_m": 0.025,
    # FA03 Back & Cloth
    "spine_twist_mean_max": 4.0,
    "spine_twist_worst_max": 6.5,
    "dual_leg_severe_max": 5,
    "back_cloak_leg_pull_max": 5,
    "back_y_spike_gap_max": 0.16,
    # FA04 Mesh & Scale (aligned with 08_cibermonge 8.32% / 2,712 NM edges)
    "nm_edges_target_max": 3500,
    "nm_ratio_target_max": 9.0,
    "nm_edges_ref_max": 4000,
    "nm_ratio_ref_max": 9.0,
    "tris_max": 50000,
    "verts_max": 27000,
    "file_kb_max": 2600.0,
    "height_m_min": 1.74,
    "height_m_max": 2.02,
    "arm_scale_min": 0.0080,
    "arm_scale_max": 0.0092,
    "rest_zmin_mm_max": 3.0,
    # FA05 Deformations
    "max_stretch_target": 3.5,
    "edges_gt_2_5x_target_max": 25,
    "edges_gt_4_0x_target_max": 0,
    "edges_lt_0_4x_target_max": 25,
    "p999_stretch_target_max": 2.30,
    "cross_frame_stretch_range_max": 1.25,
    "arm_torso_clip_max": 15,
    "head_arm_bleed_pct_target_max": 5.0,
    "tpose_arm_sym_deg_max": 2.5,
    "hand_verts_min": 40,
    # FA06 Weapons (Ymin >= -0.30m strictly catches baked front weapons like Class_11 -0.464m;
    # D <= 0.80m & Ymax <= 0.62m accommodate Class_07 sculpted back thruster-wings at +0.568m while failing Class_11 0.945m!)
    "bbox_d_max": 0.80,
    "ymin_min": -0.30,
    "ymax_max": 0.62,
    "back_arm_bleed_target_max": 20,
    "back_arm_hard_bleed_target_max": 5,
    # FA07 Loops
    "f0_tpose_diff_deg_max": 1.0,
    "f1_posed_diff_deg_min": 5.0,
    "f1_f2_pop_deg_max": 5.0,
    "f1_f2_hips_mm_max": 8.0,
    "hips_f1_f2_tight_mm_max": 3.0,
    "hips_max_step_mm_max": 4.0,
    "bind_vs_model_deg_max": 1.0,
    "bind_vs_tpose_core_deg_max": 25.0,
    "fps30_timing_err_s_max": 1e-4,
    "wrap_f1_f204_deg_max": 1.0,
    "wrap_f1_f204_hips_mm_max": 2.0,
    "max_single_step_deg_max": 6.0,
    # FA08 Living Motion & Foot-IK
    "active_bones_target_min": 8,
    "spine_mot_target_min": 1.8,
    "head_mot_target_min": 2.0,
    "arm_mot_target_min": 2.0,
    "hand_exc_mm_target_min": 20.0,
    "hips_exc_min_mm": 1.5,
    "hips_exc_max_mm": 45.0,
    "min_hand_exc_target_mm": 8.0,
    "hand_rel_motion_target_mm": 5.0,
    "foot_slide_mm_max": 2.0,
    "foot_step_mm_max": 1.0,
    "foot_z_ptp_mm_max": 3.0,
    "driver_target_hip_mm_max": 0.5,
    "driver_target_rot_deg_max": 0.1,
    "driver_ref_head_deg_min": 4.0,
    "driver_ref_chest_deg_min": 1.5,
    # FA09 Meta & C#
    "meta_sync_mm_max": 0.5,
    "meta_sync_tight_mm_max": 0.05,
    "hand_target_pos_mm_max": 15.0,
    "hand_target_up_deg_max": 4.0,
    "breath_period_min": 3.5,
    # FA10 Visual Cycles ORTHO
    "vis_fg_frac_min": 0.10,
    "vis_fg_frac_max": 0.45,
    "vis_rgb_std_min": 15.0,
    "vis_pink_frac_max": 0.005,
    "vis_cx_err_max": 0.04,
    "vis_foot_err_mm_max": 18.0,
    "vis_lr_iou_min": 0.70,
    "vis_spike_exc_max": 0.12,
    "vis_front_w_max": 1.15,
    "vis_side_w_max": 0.82,
    "vis_alpha_xor_min": 0.015,
}


def resolve_class_tokens(spec: str) -> Tuple[List[ClassSpec], bool]:
    """Parse --classes CLI argument into (list of ClassSpec, is_cibermonge_calibration).

    Raises ValueError on invalid class tokens.
    """
    raw = (spec or "all").strip().lower()
    if raw == "all":
        return list(TARGET_21_CLASSES), False
    if raw in ("cibermonge", "08", "08_cibermonge", "class_08_cibermonge"):
        return [CLASS_BY_ID[EXCLUDED_CLASS_ID]], True

    selected: List[ClassSpec] = []
    seen = set()
    for tok in [t.strip() for t in raw.split(",") if t.strip()]:
        found = None
        if tok in CLASS_BY_ID:
            found = CLASS_BY_ID[tok]
        elif tok in CLASS_BY_PREFIX:
            found = CLASS_BY_PREFIX[tok]
        elif len(tok) > 3 and tok[:2] in CLASS_BY_PREFIX and tok[2] in ("_", "-"):
            cand = CLASS_BY_PREFIX[tok[:2]]
            if cand.class_id == tok[3:]:
                found = cand
        else:
            for c in ALL_22_CLASSES:
                if c.model_stem.lower() == tok:
                    found = c
                    break
        if found is None:
            valid = ", ".join(c.class_id for c in ALL_22_CLASSES)
            raise ValueError(f"Unknown class token '{tok}'. Valid IDs: all, cibermonge, {valid}")
        if found.class_id not in seen:
            seen.add(found.class_id)
            selected.append(found)

    if not selected:
        raise ValueError("Empty --classes specification.")

    is_calib = len(selected) == 1 and selected[0].class_id == EXCLUDED_CLASS_ID
    return selected, is_calib
