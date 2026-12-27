using System;
using System.Collections.Generic;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Estilo biomecânico de movimentação e combate baseado na arma equipada na mão do personagem.
    /// Adapta postura de combate, locomoção 8-direções, pulo, agachar, sacar/guardar arma,
    /// bloqueio, reações direcionais de impacto e combo 3-hits para bater 100% com a arma 3D!
    /// </summary>
    public enum WeaponMotionStyle
    {
        UnarmedOrFist = 0,
        SwordAndShield = 1,
        OneHandBlade = 2,
        TwoHandHeavy = 3,
        RangedRifleOrBow = 4,
        DualFansOrChakram = 5,
        ArcaneStaffOrOrb = 6,
        TridentOrPolearm = 7
    }

    public sealed class WeaponMotionPreset
    {
        public WeaponMotionStyle Style;
        public string DisplayName;

        // Posturas & Locomoção 8-Direções
        public string RelaxedIdleClip = CharacterIdlePersonalityCatalog.IdleParadoMasculino;
        public string CombatIdleClip = "Sword_and_Shield_Pack_sword and shield idle";
        public string WalkForwardClip = "ANDARDOHEROI1";
        public string WalkBackClip = "Pro_Melee_Axe_Pack_unarmed walk back";
        public string WalkLeftClip = "Pro_Melee_Axe_Pack_standing walk left";
        public string WalkRightClip = "Pro_Melee_Axe_Pack_standing walk right";
        public string RunForwardClip = "Running";
        public string RunBackClip = "homem Running Backward";
        public string RunLeftClip = "correndodelado";
        public string RunRightClip = "correndodelado";
        public string RunStopClip = "masculinocorreepara";

        // Giros, Pulo, Agachar & Sacar/Guardar
        public string TurnLeftClip = "Pro_Melee_Axe_Pack_standing turn left 90";
        public string TurnRightClip = "Pro_Melee_Axe_Pack_standing turn right 90";
        public string Turn180Clip = "Sword_and_Shield_Pack_sword and shield 180 turn";
        public string JumpClip = "Pro_Melee_Axe_Pack_unarmed jump";
        public string RunningJumpClip = "Pro_Melee_Axe_Pack_unarmed jump running";
        public string CrouchIdleClip = "Pro_Melee_Axe_Pack_crouch idle";
        public string CrouchWalkClip = "Sword_and_Shield_Pack_sword and shield crouching";
        public string CrouchBlockClip = "Sword_and_Shield_Pack_sword and shield crouch block idle";
        public string EquipClip = "Pro_Melee_Axe_Pack_unarmed equip over shoulder";
        public string SheathClip = "Sword_and_Shield_Pack_sheath sword 1";

        // Combate: Combo 3-Hits + Esquiva + Bloqueio + Impactos Direcionais + Morte/Vitória
        public string ComboHit1Clip = "Sword_and_Shield_Pack_sword and shield slash";
        public string ComboHit2Clip = "Sword_and_Shield_Pack_sword and shield slash (3)";
        public string ComboHit3Clip = "Sword_and_Shield_Pack_sword and shield slash (5)";
        public string KickOrFinisherClip = "Sword_and_Shield_Pack_sword and shield kick";
        public string DodgeClip = "Capoeira_Pack_esquiva 1";
        public string BlockIdleClip = "Sword_and_Shield_Pack_sword and shield block idle";
        public string BlockReactClip = "Standing Block React Large";
        public string HitLeftClip = "Pro_Melee_Axe_Pack_standing react large from left";
        public string HitRightClip = "Pro_Melee_Axe_Pack_standing react large from right";
        public string HitGutClip = "Pro_Melee_Axe_Pack_standing react large gut";
        public string DeathClip = "Dying";
        public string VictoryClip = "COMEMORACAO";
    }

    /// <summary>
    /// Catálogo oficial que conecta 100% dos 23 modelos 3D em Resources/Models/Weapons/
    /// aos 8 conjuntos biomecânicos de animações reais em Resources/Animations/Hero/ (ZERO clipe inexistente!).
    /// </summary>
    public static class WeaponMotionStyleCatalog
    {
        private static readonly Dictionary<WeaponMotionStyle, WeaponMotionPreset> _presets =
            new Dictionary<WeaponMotionStyle, WeaponMotionPreset>();
        private static bool _initialized;

        public static IReadOnlyDictionary<WeaponMotionStyle, WeaponMotionPreset> AllPresets
        {
            get { EnsureInitialized(); return _presets; }
        }

        public static WeaponMotionPreset GetPreset(WeaponMotionStyle style)
        {
            EnsureInitialized();
            return _presets.TryGetValue(style, out var p) ? p : _presets[WeaponMotionStyle.OneHandBlade];
        }

        /// <summary>
        /// Determina automaticamente o estilo de movimento exato para qualquer uma das 23 armas 3D equipadas!
        /// </summary>
        public static WeaponMotionStyle ResolveStyleForWeapon(string weaponResourcePath, bool hasOffhandShield)
        {
            if (string.IsNullOrWhiteSpace(weaponResourcePath))
                return hasOffhandShield ? WeaponMotionStyle.SwordAndShield : WeaponMotionStyle.UnarmedOrFist;

            string p = weaponResourcePath.ToLowerInvariant();

            if (p.Contains("luva"))
                return WeaponMotionStyle.UnarmedOrFist;

            if (p.Contains("rifle") || p.Contains("engenheiro") || p.Contains("arco") || p.Contains("bow") || p.Contains("pistol") || p.Contains("canhao"))
                return WeaponMotionStyle.RangedRifleOrBow;

            if (p.Contains("leques") || p.Contains("meialua") || p.Contains("hibrida") || p.Contains("chakram") || p.Contains("chicot") || p.Contains("whip"))
                return WeaponMotionStyle.DualFansOrChakram;

            if (p.Contains("cajado") || p.Contains("staff") || p.Contains("gemeos") || p.Contains("orbe") ||
                (p.Contains("orb") && !p.Contains("orbital")) ||
                p.Contains("grimorio") || p.Contains("grimo") || p.Contains("spellbook") || p.Contains("livro") || p.Contains("varinha") || p.Contains("wand"))
                return WeaponMotionStyle.ArcaneStaffOrOrb;

            if (p.Contains("corsario") || p.Contains("lanca") || p.Contains("trident") || p.Contains("paladina_solar"))
                return WeaponMotionStyle.TridentOrPolearm;

            if (p.Contains("foice") || p.Contains("espada_2m") || p.Contains("void_greatsword") ||
                p.Contains("grao_arquiteto") || p.Contains("quebradora") || p.Contains("mercenario") ||
                p.Contains("machado") || p.Contains("axe") || p.Contains("w2m_"))
                return WeaponMotionStyle.TwoHandHeavy;

            if (hasOffhandShield || p.Contains("escudo") || p.Contains("esc_") ||
                p.Contains("broquel") || p.Contains("egide") || p.Contains("baluarte"))
                return WeaponMotionStyle.SwordAndShield;

            // Espada 1M, Rapieira Neural (inquisidor), Espada-Lira, Lâmina Cinética, Sabre de Fótons, Katana de Prisma
            return WeaponMotionStyle.OneHandBlade;
        }

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            // 1. Punhos / Luvas / Cibermonge (Capoeira + Monk + Unarmed)
            _presets[WeaponMotionStyle.UnarmedOrFist] = new WeaponMotionPreset
            {
                Style = WeaponMotionStyle.UnarmedOrFist,
                DisplayName = "Punhos & Artes Marciais",
                RelaxedIdleClip = "Pro_Melee_Axe_Pack_unarmed idle",
                CombatIdleClip = "Capoeira_Pack_ginga variation 1",
                WalkForwardClip = "Pro_Melee_Axe_Pack_unarmed walk forward",
                WalkBackClip = "Pro_Melee_Axe_Pack_unarmed walk back",
                WalkLeftClip = "Capoeira_Pack_ginga sideways 1",
                WalkRightClip = "Capoeira_Pack_ginga sideways 2",
                RunForwardClip = "Running",
                RunBackClip = "Pro_Melee_Axe_Pack_unarmed run back",
                RunLeftClip = "Capoeira_Pack_ginga sideways to au",
                RunRightClip = "Capoeira_Pack_ginga sideways 2",
                RunStopClip = "masculinocorreepara",
                TurnLeftClip = "Pro_Melee_Axe_Pack_unarmed turn left 90",
                TurnRightClip = "Pro_Melee_Axe_Pack_unarmed turn right 90",
                Turn180Clip = "Capoeira_Pack_troca 1",
                JumpClip = "Pro_Melee_Axe_Pack_unarmed jump",
                RunningJumpClip = "Pro_Melee_Axe_Pack_unarmed jump running",
                CrouchIdleClip = "Pro_Melee_Axe_Pack_crouch idle",
                CrouchWalkClip = "Capoeira_Pack_ginga backward",
                CrouchBlockClip = "Capoeira_Pack_esquiva 4",
                EquipClip = "Pro_Melee_Axe_Pack_unarmed equip underarm",
                SheathClip = "Pro_Melee_Axe_Pack_standing disarm underarm",
                ComboHit1Clip = "golpedaclassemonk",
                ComboHit2Clip = "Capoeira_Pack_martelo 2",
                ComboHit3Clip = "Capoeira_Pack_chapa-giratoria",
                KickOrFinisherClip = "Capoeira_Pack_queshada 2",
                DodgeClip = "Capoeira_Pack_au to role",
                BlockIdleClip = "Capoeira_Pack_esquiva 1",
                BlockReactClip = "Capoeira_Pack_esquiva 5",
                HitLeftClip = "Pro_Melee_Axe_Pack_standing react large from left",
                HitRightClip = "Pro_Melee_Axe_Pack_standing react large from right",
                HitGutClip = "Pro_Melee_Axe_Pack_standing react large gut",
                DeathClip = "Dying",
                VictoryClip = "Capoeira_Pack_capoeira (2)"
            };

            // 2. Espada 1M + Escudo (Sword & Shield Pack completo!)
            _presets[WeaponMotionStyle.SwordAndShield] = new WeaponMotionPreset
            {
                Style = WeaponMotionStyle.SwordAndShield,
                DisplayName = "Espada & Escudo",
                RelaxedIdleClip = "Sword_and_Shield_Pack_sword and shield idle",
                CombatIdleClip = "Sword_and_Shield_Pack_sword and shield idle",
                // Andar/corrida retos (fix/hero-run-collision): "sword and shield walk/run" tinham o tronco girado 24°/25° (pico 60°).
                // O sprint deste estilo já era "Running" (maior passada), então continua igual.
                WalkForwardClip = "ANDARDOHEROI1",
                WalkBackClip = "Sword_and_Shield_Pack_sword and shield walk (2)",
                WalkLeftClip = "Sword_and_Shield_Pack_sword and shield strafe",
                WalkRightClip = "Sword_and_Shield_Pack_sword and shield strafe (2)",
                RunForwardClip = "Running",
                RunBackClip = "Sword_and_Shield_Pack_sword and shield strafe (3)",
                RunLeftClip = "Sword_and_Shield_Pack_sword and shield strafe (4)",
                RunRightClip = "Sword_and_Shield_Pack_sword and shield strafe (2)",
                RunStopClip = "masculinocorreepara",
                TurnLeftClip = "Sword_and_Shield_Pack_sword and shield turn",
                TurnRightClip = "Sword_and_Shield_Pack_sword and shield turn (2)",
                Turn180Clip = "Sword_and_Shield_Pack_sword and shield 180 turn (2)",
                JumpClip = "Sword_and_Shield_Pack_sword and shield jump",
                RunningJumpClip = "Sword_and_Shield_Pack_sword and shield jump (2)",
                CrouchIdleClip = "Sword_and_Shield_Pack_sword and shield crouch idle",
                CrouchWalkClip = "Sword_and_Shield_Pack_sword and shield crouching (2)",
                CrouchBlockClip = "Sword_and_Shield_Pack_sword and shield crouch block idle",
                EquipClip = "Sword_and_Shield_Pack_sheath sword 2",
                SheathClip = "Sword_and_Shield_Pack_sheath sword 1",
                ComboHit1Clip = "Sword_and_Shield_Pack_sword and shield slash",
                ComboHit2Clip = "Sword_and_Shield_Pack_sword and shield attack (2)",
                ComboHit3Clip = "Sword_and_Shield_Pack_sword and shield slash (5)",
                KickOrFinisherClip = "Sword_and_Shield_Pack_sword and shield kick",
                DodgeClip = "Sword_and_Shield_Pack_sword and shield crouch block",
                BlockIdleClip = "Sword_and_Shield_Pack_sword and shield block idle",
                BlockReactClip = "Sword_and_Shield_Pack_sword and shield block (2)",
                HitLeftClip = "Sword_and_Shield_Pack_sword and shield impact",
                HitRightClip = "Sword_and_Shield_Pack_sword and shield impact (2)",
                HitGutClip = "Sword_and_Shield_Pack_sword and shield impact (3)",
                DeathClip = "Sword_and_Shield_Pack_sword and shield death",
                VictoryClip = "ENDBATLEESPADAXIM"
            };

            // 3. Lâmina 1 Mão Ágil (Espada 1M, Rapieira, Espada-Lira, Excalibur Solar)
            _presets[WeaponMotionStyle.OneHandBlade] = new WeaponMotionPreset
            {
                Style = WeaponMotionStyle.OneHandBlade,
                DisplayName = "Lâmina Ágil 1 Mão",
                RelaxedIdleClip = "Sword_and_Shield_Pack_sword and shield idle (4)",
                CombatIdleClip = "Sword_and_Shield_Pack_sword and shield idle (4)",
                WalkForwardClip = "ANDARDOHEROI1",
                WalkBackClip = "Sword_and_Shield_Pack_sword and shield walk (2)",
                WalkLeftClip = "Sword_and_Shield_Pack_sword and shield strafe",
                WalkRightClip = "Sword_and_Shield_Pack_sword and shield strafe (2)",
                RunForwardClip = "Running",
                RunBackClip = "homem Running Backward",
                RunLeftClip = "correndodelado",
                RunRightClip = "Sword_and_Shield_Pack_sword and shield strafe (4)",
                RunStopClip = "masculinocorreepara",
                TurnLeftClip = "Sword_and_Shield_Pack_sword and shield turn",
                TurnRightClip = "Sword_and_Shield_Pack_sword and shield turn (2)",
                Turn180Clip = "Sword_and_Shield_Pack_sword and shield 180 turn",
                JumpClip = "Sword_and_Shield_Pack_sword and shield jump",
                RunningJumpClip = "Sword_and_Shield_Pack_sword and shield jump (2)",
                CrouchIdleClip = "Sword_and_Shield_Pack_sword and shield crouch idle",
                CrouchWalkClip = "Sword_and_Shield_Pack_sword and shield crouching",
                CrouchBlockClip = "Sword_and_Shield_Pack_sword and shield crouch block (2)",
                EquipClip = "Sword_and_Shield_Pack_sheath sword 2",
                SheathClip = "Sword_and_Shield_Pack_sheath sword 1",
                ComboHit1Clip = "Sword_and_Shield_Pack_sword and shield slash (2)",
                ComboHit2Clip = "Sword_and_Shield_Pack_sword and shield slash (3)",
                ComboHit3Clip = "Sword_and_Shield_Pack_sword and shield attack (3)",
                KickOrFinisherClip = "Sword_and_Shield_Pack_sword and shield slash (4)",
                DodgeClip = "Capoeira_Pack_esquiva 1",
                BlockIdleClip = "Sword_and_Shield_Pack_sword and shield block idle",
                BlockReactClip = "Standing Block React Large",
                HitLeftClip = "Sword_and_Shield_Pack_sword and shield impact",
                HitRightClip = "Sword_and_Shield_Pack_sword and shield impact (2)",
                HitGutClip = "Sword_and_Shield_Pack_sword and shield impact (3)",
                DeathClip = "Sword_and_Shield_Pack_sword and shield death (2)",
                VictoryClip = "ENDBATLEESPADAXIM"
            };

            // 4. Arma Pesada 2 Mãos (Espadão 2M, Foice Ampulheta/Abissal, Âncora, Desmontadora, Void Greatsword)
            _presets[WeaponMotionStyle.TwoHandHeavy] = new WeaponMotionPreset
            {
                Style = WeaponMotionStyle.TwoHandHeavy,
                DisplayName = "Arma Pesada 2 Mãos",
                RelaxedIdleClip = "Pro_Melee_Axe_Pack_standing idle",
                CombatIdleClip = "Pro_Melee_Axe_Pack_standing idle looking ver. 1",
                WalkForwardClip = "Pro_Melee_Axe_Pack_standing walk forward",
                WalkBackClip = "Pro_Melee_Axe_Pack_standing walk back",
                WalkLeftClip = "Pro_Melee_Axe_Pack_standing walk left",
                WalkRightClip = "Pro_Melee_Axe_Pack_standing walk right",
                RunForwardClip = "Pro_Melee_Axe_Pack_standing run forward",
                RunBackClip = "Pro_Melee_Axe_Pack_standing run back",
                RunLeftClip = "correndodelado",
                RunRightClip = "correndodelado",
                RunStopClip = "masculinocorreepara",
                TurnLeftClip = "Pro_Melee_Axe_Pack_standing turn left 90",
                TurnRightClip = "Pro_Melee_Axe_Pack_standing turn right 90",
                Turn180Clip = "Sword_and_Shield_Pack_sword and shield 180 turn",
                JumpClip = "Pro_Melee_Axe_Pack_standing jump",
                RunningJumpClip = "Pro_Melee_Axe_Pack_standing melee run jump attack",
                CrouchIdleClip = "Pro_Melee_Axe_Pack_crouch idle",
                CrouchWalkClip = "Sword_and_Shield_Pack_sword and shield crouching (3)",
                CrouchBlockClip = "Pro_Melee_Axe_Pack_standing block idle",
                EquipClip = "Pro_Melee_Axe_Pack_unarmed equip over shoulder",
                SheathClip = "Pro_Melee_Axe_Pack_standing disarm over shoulder",
                ComboHit1Clip = "Pro_Melee_Axe_Pack_standing melee attack horizontal",
                ComboHit2Clip = "Pro_Melee_Axe_Pack_standing melee attack downward",
                ComboHit3Clip = "Pro_Melee_Axe_Pack_standing melee combo attack ver. 3",
                KickOrFinisherClip = "Pro_Melee_Axe_Pack_standing melee attack 360 high",
                DodgeClip = "Pro_Melee_Axe_Pack_standing turn left 90",
                BlockIdleClip = "Pro_Melee_Axe_Pack_standing block idle",
                BlockReactClip = "Pro_Melee_Axe_Pack_standing block react large",
                HitLeftClip = "Pro_Melee_Axe_Pack_standing react large from left",
                HitRightClip = "Pro_Melee_Axe_Pack_standing react large from right",
                HitGutClip = "Pro_Melee_Axe_Pack_standing react large gut",
                DeathClip = "Dying",
                VictoryClip = "Pro_Melee_Axe_Pack_standing taunt battlecry"
            };

            // 5. Rifle / Canhão / Arco Longo (Longbow Locomotion 8-Direções completo!)
            _presets[WeaponMotionStyle.RangedRifleOrBow] = new WeaponMotionPreset
            {
                Style = WeaponMotionStyle.RangedRifleOrBow,
                DisplayName = "Rifle & Atirador Longo Alcance",
                RelaxedIdleClip = "Rifle_Idle_Espingarda",
                CombatIdleClip = "Bow_Idle_Combate", // arco em pé; o idle Longbow segura o arco deitado atravessando o corpo
                WalkForwardClip = "Longbow_Locomotion_Pack_standing walk forward",
                WalkBackClip = "Longbow_Locomotion_Pack_standing walk back",
                WalkLeftClip = "Longbow_Locomotion_Pack_standing walk left",
                WalkRightClip = "Longbow_Locomotion_Pack_standing walk right",
                RunForwardClip = "Longbow_Locomotion_Pack_standing run forward",
                RunBackClip = "Longbow_Locomotion_Pack_standing run back",
                RunLeftClip = "Longbow_Locomotion_Pack_standing run left",
                RunRightClip = "Longbow_Locomotion_Pack_standing run right",
                RunStopClip = "Longbow_Locomotion_Pack_standing run forward stop",
                TurnLeftClip = "Longbow_Locomotion_Pack_standing turn 90 left",
                TurnRightClip = "Longbow_Locomotion_Pack_standing turn 90 right",
                Turn180Clip = "Sword_and_Shield_Pack_sword and shield 180 turn",
                JumpClip = "Pro_Melee_Axe_Pack_unarmed jump",
                RunningJumpClip = "Pro_Melee_Axe_Pack_unarmed jump running",
                CrouchIdleClip = "Pro_Melee_Axe_Pack_crouch idle",
                CrouchWalkClip = "Longbow_Locomotion_Pack_standing walk forward",
                CrouchBlockClip = "Pro_Melee_Axe_Pack_crouch to standing idle",
                EquipClip = "Grab And Put Back Rifle",
                SheathClip = "Grab And Put Back Rifle",
                // Arco: 3 disparos distintos — tiro do Mayke (Bow_Shoot), rajada rápida e tiro carregado (WeaponAnim_Bow_*,
                // autorados no Blender). Antes os 3 golpes repetiam Bow_Shoot.
                ComboHit1Clip = "Bow_Shoot",
                ComboHit2Clip = "WeaponAnim_Bow_RapidShot_M",
                ComboHit3Clip = "WeaponAnim_Bow_PowerShot_M",
                KickOrFinisherClip = "Pro_Melee_Axe_Pack_standing melee attack kick ver. 2",
                DodgeClip = "ESQUIVA ESPECIAL - HABILIDADE UNICA DE ARQUEIRO QUE PRECISA SER APRENDIDA",
                BlockIdleClip = "IdleSOLDADOPARADO",
                BlockReactClip = "Reaction",
                HitLeftClip = "Pro_Melee_Axe_Pack_standing react large from left",
                HitRightClip = "Pro_Melee_Axe_Pack_standing react large from right",
                HitGutClip = "recebendodano",
                DeathClip = "Dying",
                VictoryClip = "COMEMORACAO"
            };

            // 6. Leques Gêmeos / Meia-Lua Rúnica / Chicote Acrobático
            _presets[WeaponMotionStyle.DualFansOrChakram] = new WeaponMotionPreset
            {
                Style = WeaponMotionStyle.DualFansOrChakram,
                DisplayName = "Leques, Chakram & Chicote Acrobático",
                RelaxedIdleClip = "Capoeira_Pack_ginga variation 3",
                CombatIdleClip = "Capoeira_Pack_ginga variation 2",
                WalkForwardClip = "Capoeira_Pack_ginga forward",
                WalkBackClip = "Capoeira_Pack_ginga backward",
                WalkLeftClip = "Capoeira_Pack_ginga sideways 1",
                WalkRightClip = "Capoeira_Pack_ginga sideways 2",
                RunForwardClip = "Running",
                RunBackClip = "homem Running Backward",
                RunLeftClip = "Capoeira_Pack_ginga sideways to au",
                RunRightClip = "correndodelado",
                RunStopClip = "masculinocorreepara",
                TurnLeftClip = "Pro_Melee_Axe_Pack_unarmed turn left 90",
                TurnRightClip = "Pro_Melee_Axe_Pack_unarmed turn right 90",
                Turn180Clip = "Capoeira_Pack_troca 1",
                JumpClip = "Capoeira_Pack_au",
                RunningJumpClip = "Capoeira_Pack_macaco side",
                CrouchIdleClip = "Capoeira_Pack_esquiva 3",
                CrouchWalkClip = "Capoeira_Pack_ginga backward",
                CrouchBlockClip = "Capoeira_Pack_esquiva 5",
                EquipClip = "Pro_Melee_Axe_Pack_unarmed equip underarm",
                SheathClip = "Pro_Melee_Axe_Pack_standing disarm underarm",
                ComboHit1Clip = "Capoeira_Pack_meia lua de compasso",
                ComboHit2Clip = "Capoeira_Pack_armada",
                ComboHit3Clip = "Capoeira_Pack_chapa giratoria 2",
                KickOrFinisherClip = "Capoeira_Pack_meia lua de compasso back",
                DodgeClip = "Capoeira_Pack_armada to esquiva",
                BlockIdleClip = "Capoeira_Pack_esquiva 2",
                BlockReactClip = "Capoeira_Pack_esquiva 4",
                HitLeftClip = "Pro_Melee_Axe_Pack_standing react large from left",
                HitRightClip = "Pro_Melee_Axe_Pack_standing react large from right",
                HitGutClip = "recebendodano",
                DeathClip = "Dying",
                VictoryClip = "Capoeira_Pack_capoeira (3)"
            };

            // 7. Cajado Arcano / Orbe Astrolábio / Grimório
            _presets[WeaponMotionStyle.ArcaneStaffOrOrb] = new WeaponMotionPreset
            {
                Style = WeaponMotionStyle.ArcaneStaffOrOrb,
                DisplayName = "Cajado Arcano & Orbe Cósmico",
                RelaxedIdleClip = "parado",
                CombatIdleClip = "IdleSOLDADOPARADO",
                WalkForwardClip = "ANDARDOHEROI1",
                WalkBackClip = "Pro_Melee_Axe_Pack_unarmed walk back",
                WalkLeftClip = "Pro_Melee_Axe_Pack_standing walk left",
                WalkRightClip = "Pro_Melee_Axe_Pack_standing walk right",
                RunForwardClip = "Running",
                RunBackClip = "homem Running Backward",
                RunLeftClip = "correndodelado",
                RunRightClip = "correndodelado",
                RunStopClip = "masculinocorreepara",
                TurnLeftClip = "Pro_Melee_Axe_Pack_unarmed turn left 90",
                TurnRightClip = "Pro_Melee_Axe_Pack_unarmed turn right 90",
                Turn180Clip = "Sword_and_Shield_Pack_sword and shield 180 turn",
                JumpClip = "Pro_Melee_Axe_Pack_unarmed jump",
                RunningJumpClip = "Pro_Melee_Axe_Pack_unarmed jump running",
                CrouchIdleClip = "Pro_Melee_Axe_Pack_crouch idle",
                CrouchWalkClip = "ANDARDOHEROI1",
                CrouchBlockClip = "Pro_Melee_Axe_Pack_crouch idle",
                EquipClip = "Pro_Melee_Axe_Pack_unarmed equip underarm",
                SheathClip = "Sword_and_Shield_Pack_sheath sword 1",
                ComboHit1Clip = "magic cast 1",
                ComboHit2Clip = "MAGIADEDEBUFF",
                ComboHit3Clip = "MAGONEGRO",
                KickOrFinisherClip = "magiasummoner",
                DodgeClip = "Capoeira_Pack_esquiva 2",
                BlockIdleClip = "IdleSOLDADOPARADO",
                BlockReactClip = "Reaction",
                HitLeftClip = "Pro_Melee_Axe_Pack_standing react large from left",
                HitRightClip = "Pro_Melee_Axe_Pack_standing react large from right",
                HitGutClip = "recebendodano",
                DeathClip = "Dying",
                VictoryClip = "COMEMORACAO"
            };

            // 8. Tridente & Lança Orbital
            _presets[WeaponMotionStyle.TridentOrPolearm] = new WeaponMotionPreset
            {
                Style = WeaponMotionStyle.TridentOrPolearm,
                DisplayName = "Tridente & Lança Orbital",
                RelaxedIdleClip = "Pro_Melee_Axe_Pack_standing idle looking ver. 2",
                CombatIdleClip = "Pro_Melee_Axe_Pack_standing idle",
                WalkForwardClip = "Pro_Melee_Axe_Pack_standing walk forward",
                WalkBackClip = "Pro_Melee_Axe_Pack_standing walk back",
                WalkLeftClip = "Pro_Melee_Axe_Pack_standing walk left",
                WalkRightClip = "Pro_Melee_Axe_Pack_standing walk right",
                RunForwardClip = "Pro_Melee_Axe_Pack_standing run forward",
                RunBackClip = "Pro_Melee_Axe_Pack_standing run back",
                RunLeftClip = "correndodelado",
                RunRightClip = "correndodelado",
                RunStopClip = "masculinocorreepara",
                TurnLeftClip = "Pro_Melee_Axe_Pack_standing turn left 90",
                TurnRightClip = "Pro_Melee_Axe_Pack_standing turn right 90",
                Turn180Clip = "Sword_and_Shield_Pack_sword and shield 180 turn",
                JumpClip = "Pro_Melee_Axe_Pack_standing jump",
                RunningJumpClip = "Pro_Melee_Axe_Pack_standing melee run jump attack",
                CrouchIdleClip = "Pro_Melee_Axe_Pack_crouch idle",
                CrouchWalkClip = "Pro_Melee_Axe_Pack_standing walk forward",
                CrouchBlockClip = "Pro_Melee_Axe_Pack_standing block idle",
                EquipClip = "Pro_Melee_Axe_Pack_unarmed equip over shoulder",
                SheathClip = "Pro_Melee_Axe_Pack_standing disarm over shoulder",
                ComboHit1Clip = "Pro_Melee_Axe_Pack_standing melee attack backhand",
                ComboHit2Clip = "Pro_Melee_Axe_Pack_standing melee attack 360 low",
                ComboHit3Clip = "Pro_Melee_Axe_Pack_standing melee run jump attack",
                KickOrFinisherClip = "Pro_Melee_Axe_Pack_standing melee attack 360 high",
                DodgeClip = "Capoeira_Pack_troca 1",
                BlockIdleClip = "Pro_Melee_Axe_Pack_standing block idle",
                BlockReactClip = "Pro_Melee_Axe_Pack_standing block react large",
                HitLeftClip = "Pro_Melee_Axe_Pack_standing react large from left",
                HitRightClip = "Pro_Melee_Axe_Pack_standing react large from right",
                HitGutClip = "Pro_Melee_Axe_Pack_standing react large gut",
                DeathClip = "Dying",
                VictoryClip = "Pro_Melee_Axe_Pack_standing taunt chest thump"
            };

            // Cada estilo de arma mantém seu próprio RelaxedIdleClip único (sem sobrescrever com idle genérico);
            // garante apenas fallback limpo caso algum preset venha vazio.
            foreach (var preset in _presets.Values)
            {
                if (string.IsNullOrWhiteSpace(preset.RelaxedIdleClip))
                    preset.RelaxedIdleClip = CharacterIdlePersonalityCatalog.IdleParadoMasculino;
            }
        }

        // =====================================================================================
        // Golpe básico por TIPO de arma: ≥3 animações distintas (M e F) — o herói alterna
        // golpe 1 → 2 → 3 → 1 (AttackTimingRules.NextVisualComboStep) mesmo com combo de dano 1.
        // Todos os clips existem em Resources/Animations/Hero e têm antecipação medida ≥0,12 s
        // (ClipMotionTable) ou são autorados (ClassAnim_/WeaponAnim_). Variante feminina = outra
        // escolha de golpes da mesma arma (mais giro/leveza), nunca o mesmo clip na mesma posição.
        // =====================================================================================

        private static readonly string[] UnarmedComboClips = new string[] { "golpedaclassemonk", "Capoeira_Pack_martelo 2", "Capoeira_Pack_chapa-giratoria", "Capoeira_Pack_queshada 2" };
        private static readonly string[] UnarmedFemaleComboClips = new string[] { "Capoeira_Pack_pontera", "Capoeira_Pack_meia lua de frente", "Capoeira_Pack_queshada 1", "Capoeira_Pack_armada" };

        private static readonly string[] OneHandSwordComboClips = new string[] { "Sword_and_Shield_Pack_sword and shield slash (2)", "Sword_and_Shield_Pack_sword and shield slash (3)", "Sword_and_Shield_Pack_sword and shield slash (4)", "Sword_and_Shield_Pack_sword and shield attack (3)" };
        private static readonly string[] OneHandSwordFemaleComboClips = new string[] { "Sword_and_Shield_Pack_sword and shield slash", "Sword_and_Shield_Pack_sword and shield attack (3)", "Sword_and_Shield_Pack_sword and shield slash (5)", "Sword_and_Shield_Pack_sword and shield attack (4)" };

        private static readonly string[] GreatswordComboClips = new string[] { "Pro_Melee_Axe_Pack_standing melee attack horizontal", "Pro_Melee_Axe_Pack_standing melee attack downward", "Pro_Melee_Axe_Pack_standing melee combo attack ver. 1", "Pro_Melee_Axe_Pack_standing melee attack 360 high" };
        private static readonly string[] GreatswordFemaleComboClips = new string[] { "Pro_Melee_Axe_Pack_standing melee attack backhand", "Pro_Melee_Axe_Pack_standing melee attack 360 high", "Pro_Melee_Axe_Pack_standing melee combo attack ver. 2", "Pro_Melee_Axe_Pack_standing melee attack downward" };

        private static readonly string[] AxeComboClips = new string[] { "Pro_Melee_Axe_Pack_standing melee attack downward", "Pro_Melee_Axe_Pack_standing melee attack 360 low", "Pro_Melee_Axe_Pack_standing melee combo attack ver. 3", "Pro_Melee_Axe_Pack_standing melee attack 360 high" };
        private static readonly string[] AxeFemaleComboClips = new string[] { "Pro_Melee_Axe_Pack_standing melee attack horizontal", "Standing Melee Attack Downward", "Pro_Melee_Axe_Pack_standing melee combo attack ver. 1", "Pro_Melee_Axe_Pack_standing melee attack backhand" };

        private static readonly string[] Shield1HComboClips = new string[] { "Sword_and_Shield_Pack_sword and shield attack", "Sword_and_Shield_Pack_sword and shield attack (2)", "Sword_and_Shield_Pack_sword and shield slash (5)", "Sword_and_Shield_Pack_sword and shield kick" };
        private static readonly string[] Shield1HFemaleComboClips = new string[] { "Sword_and_Shield_Pack_sword and shield attack (3)", "Sword_and_Shield_Pack_sword and shield attack (4)", "Sword_and_Shield_Pack_sword and shield slash (2)", "Sword_and_Shield_Pack_sword and shield kick" };

        // Escudo de torre (2 mãos): pancada de escudo, esmagamento, corte e investida — peso de muralha, distinto do escudo 1M.
        private static readonly string[] TwoHandShieldComboClips = new string[] { "Sword_and_Shield_Pack_sword and shield kick", "Pro_Melee_Axe_Pack_standing melee attack downward", "Sword_and_Shield_Pack_sword and shield attack (4)", "Pro_Melee_Axe_Pack_standing melee attack kick ver. 2" };
        private static readonly string[] TwoHandShieldFemaleComboClips = new string[] { "Pro_Melee_Axe_Pack_standing melee attack kick ver. 1", "Pro_Melee_Axe_Pack_standing melee attack horizontal", "Sword_and_Shield_Pack_sword and shield attack (3)", "Sword_and_Shield_Pack_sword and shield power up" };

        private static readonly string[] StaffComboClips = new string[] { "ClassAnim_Combo_StaffArcane_1", "ClassAnim_Combo_StaffArcane_2", "ClassAnim_Combo_StaffArcane_3", "CastAnim_PlasmaNova_Release_M" };
        private static readonly string[] StaffFemaleComboClips = new string[] { "magic cast 1", "ClassAnim_Combo_StaffArcane_2", "MAGIADEDEBUFF", "CastAnim_PlasmaNova_Release_F" };

        private static readonly string[] SpellbookComboClips = new string[] { "magic cast 1", "MAGIADEDEBUFF", "Sword_and_Shield_Pack_sword and shield casting", "CastAnim_ChronoAstrolabe_Release_M" };
        private static readonly string[] SpellbookFemaleComboClips = new string[] { "Sword_and_Shield_Pack_sword and shield casting (2)", "MAGONEGRO", "magiasummoner", "CastAnim_ChronoAstrolabe_Release_F" };

        private static readonly string[] AntimatterOrbComboClips = new string[] { "ClassAnim_Combo_PsionicWave_3", "MAGONEGRO", "magiasummoner", "CastAnim_PsionicDominion_Release_M" };
        private static readonly string[] AntimatterOrbFemaleComboClips = new string[] { "MAGIADEDEBUFF", "ClassAnim_Combo_PsionicWave_3", "magic cast 1", "CastAnim_PsionicDominion_Release_F" };

        private static readonly string[] DaggerComboClips = new string[] { "WeaponAnim_Dagger_Slash1_M", "WeaponAnim_Dagger_Backhand2_M", "WeaponAnim_Dagger_LungeStab3_M", "ClassAnim_Combo_DaggerFlurry_3" };
        private static readonly string[] DaggerFemaleComboClips = new string[] { "WeaponAnim_Dagger_Slash1_F", "WeaponAnim_Dagger_Backhand2_F", "WeaponAnim_Dagger_LungeStab3_F", "Sword_and_Shield_Pack_sword and shield slash (3)" };

        private static readonly string[] HiddenBladeComboClips = new string[] { "WeaponAnim_Dagger_Slash1_M", "WeaponAnim_Dagger_Backhand2_M", "ClassAnim_Combo_DaggerFlurry_3", "WeaponAnim_Dagger_LungeStab3_M" };
        private static readonly string[] HiddenBladeFemaleComboClips = new string[] { "WeaponAnim_Dagger_Slash1_F", "WeaponAnim_Dagger_Backhand2_F", "Capoeira_Pack_chapa 2", "WeaponAnim_Dagger_LungeStab3_F" };

        private static readonly string[] ScytheComboClips = new string[] { "Pro_Melee_Axe_Pack_standing melee attack 360 low", "Pro_Melee_Axe_Pack_standing melee attack backhand", "Pro_Melee_Axe_Pack_standing melee combo attack ver. 2", "Pro_Melee_Axe_Pack_standing melee attack 360 high" };
        private static readonly string[] ScytheFemaleComboClips = new string[] { "Pro_Melee_Axe_Pack_standing melee attack 360 high", "Pro_Melee_Axe_Pack_standing melee combo attack ver. 2", "Pro_Melee_Axe_Pack_standing melee attack downward", "Pro_Melee_Axe_Pack_standing melee attack horizontal" };

        private static readonly string[] WhipComboClips = new string[] { "Capoeira_Pack_armada", "Capoeira_Pack_meia lua de compasso", "Capoeira_Pack_chapa 2", "Capoeira_Pack_bencao" };
        private static readonly string[] WhipFemaleComboClips = new string[] { "Capoeira_Pack_meia lua de frente", "Capoeira_Pack_armada", "Capoeira_Pack_martelo do chau sem mao", "Capoeira_Pack_chapaeu de couro" };

        private static readonly string[] TridentComboClips = new string[] { "ClassAnim_Combo_OrbitalLance_3", "Pro_Melee_Axe_Pack_standing melee attack backhand", "Pro_Melee_Axe_Pack_standing melee attack 360 low", "Pro_Melee_Axe_Pack_standing melee run jump attack" };
        private static readonly string[] TridentFemaleComboClips = new string[] { "Pro_Melee_Axe_Pack_standing melee attack horizontal", "ClassAnim_Combo_OrbitalLance_3", "Pro_Melee_Axe_Pack_standing melee run jump attack", "Pro_Melee_Axe_Pack_standing melee attack 360 high" };

        private static readonly string[] WarFansComboClips = new string[] { "Capoeira_Pack_meia lua de compasso", "Capoeira_Pack_chapa giratoria 2", "Capoeira_Pack_armada", "Capoeira_Pack_martelo 3" };
        private static readonly string[] WarFansFemaleComboClips = new string[] { "Capoeira_Pack_queshada 1", "Capoeira_Pack_meia lua de frente", "Capoeira_Pack_chapa giratoria 2", "Capoeira_Pack_bencao" };

        private static readonly string[] ChakramComboClips = new string[] { "Capoeira_Pack_armada", "Capoeira_Pack_meia lua de compasso back", "Capoeira_Pack_chapa-giratoria", "Capoeira_Pack_martelo do chau" };
        private static readonly string[] ChakramFemaleComboClips = new string[] { "Capoeira_Pack_queshada 2", "Capoeira_Pack_meia lua de compasso", "Capoeira_Pack_chapa 2", "Capoeira_Pack_chapaeu de couro" };

        private static readonly string[] RapierComboClips = new string[] { "ClassAnim_Combo_KatanaIaido_3", "Sword_and_Shield_Pack_sword and shield slash (2)", "Sword_and_Shield_Pack_sword and shield slash (3)", "Sword_and_Shield_Pack_sword and shield attack (3)" };
        private static readonly string[] RapierFemaleComboClips = new string[] { "Sword_and_Shield_Pack_sword and shield slash (3)", "ClassAnim_Combo_KatanaIaido_3", "Sword_and_Shield_Pack_sword and shield slash (4)", "Sword_and_Shield_Pack_sword and shield attack (4)" };

        private static readonly string[] AnchorBladeComboClips = new string[] { "Pro_Melee_Axe_Pack_standing melee combo attack ver. 3", "Pro_Melee_Axe_Pack_standing melee attack downward", "Pro_Melee_Axe_Pack_standing melee attack backhand", "Pro_Melee_Axe_Pack_standing melee attack 360 high" };
        private static readonly string[] AnchorBladeFemaleComboClips = new string[] { "Pro_Melee_Axe_Pack_standing melee combo attack ver. 1", "Standing Melee Attack Downward", "Pro_Melee_Axe_Pack_standing melee attack 360 low", "Pro_Melee_Axe_Pack_standing melee attack horizontal" };

        /// <summary>Categoria de golpe básico (desambigua 1M×2M, adaga/faca e escudo 1M×torre; armas de fogo/arco delegam a GunAnimationRules).</summary>
        public enum WeaponComboCategory
        {
            Unarmed = 0, OneHandSword, Greatsword, Axe, Shield1H, TowerShield, Staff, Bow, Rifle, Pistol1H, DualPistols,
            Spellbook, AntimatterOrb, HiddenBlade, Scythe, Whip, Trident, WarFans, Chakram, Rapier, AnchorBlade, Dagger
        }

        public static bool IsDaggerModelOrItemPath(string pathOrId)
        {
            if (string.IsNullOrWhiteSpace(pathOrId)) return false;
            string low = pathOrId.ToLowerInvariant();
            return low.Contains("adaga") || low.Contains("dagger") || low.Contains("faca")
                || low.Contains("kunai") || low.Contains("knife") || low.Contains("punhal");
        }

        /// <summary>Categoria pelo WeaponKind (Core), 2 mãos, família de arma de fogo e caminho/ID opcional (detecta adagas/facas).</summary>
        public static WeaponComboCategory CategoryFor(PlanetDiscover.Core.Items.WeaponKind kind, bool twoHanded, GunFamily gun = GunFamily.None, string weaponPathOrId = null)
        {
            if (!twoHanded && IsDaggerModelOrItemPath(weaponPathOrId))
                return WeaponComboCategory.Dagger;

            switch (kind)
            {
                case PlanetDiscover.Core.Items.WeaponKind.Sword: return twoHanded ? WeaponComboCategory.Greatsword : WeaponComboCategory.OneHandSword;
                case PlanetDiscover.Core.Items.WeaponKind.Axe: return WeaponComboCategory.Axe;
                case PlanetDiscover.Core.Items.WeaponKind.Shield: return twoHanded ? WeaponComboCategory.TowerShield : WeaponComboCategory.Shield1H;
                case PlanetDiscover.Core.Items.WeaponKind.Staff: return WeaponComboCategory.Staff;
                case PlanetDiscover.Core.Items.WeaponKind.Bow: return WeaponComboCategory.Bow;
                case PlanetDiscover.Core.Items.WeaponKind.Rifle: return WeaponComboCategory.Rifle;
                case PlanetDiscover.Core.Items.WeaponKind.DualPistols: return gun == GunFamily.Pistol ? WeaponComboCategory.Pistol1H : WeaponComboCategory.DualPistols;
                case PlanetDiscover.Core.Items.WeaponKind.Spellbook: return WeaponComboCategory.Spellbook;
                case PlanetDiscover.Core.Items.WeaponKind.AntimatterOrb: return WeaponComboCategory.AntimatterOrb;
                case PlanetDiscover.Core.Items.WeaponKind.HiddenBlade: return WeaponComboCategory.HiddenBlade;
                case PlanetDiscover.Core.Items.WeaponKind.Scythe: return WeaponComboCategory.Scythe;
                case PlanetDiscover.Core.Items.WeaponKind.Whip: return WeaponComboCategory.Whip;
                case PlanetDiscover.Core.Items.WeaponKind.Trident: return WeaponComboCategory.Trident;
                case PlanetDiscover.Core.Items.WeaponKind.WarFans: return WeaponComboCategory.WarFans;
                case PlanetDiscover.Core.Items.WeaponKind.Chakram: return WeaponComboCategory.Chakram;
                case PlanetDiscover.Core.Items.WeaponKind.Rapier: return WeaponComboCategory.Rapier;
                case PlanetDiscover.Core.Items.WeaponKind.AnchorBlade: return WeaponComboCategory.AnchorBlade;
                default: return WeaponComboCategory.Unarmed;
            }
        }

        /// <summary>Os ≥4 golpes básicos distintos da categoria para o sexo do personagem (isFemale).</summary>
        public static IReadOnlyList<string> GetWeaponComboClips(WeaponComboCategory category, bool isFemale)
        {
            switch (category)
            {
                case WeaponComboCategory.Dagger: return isFemale ? DaggerFemaleComboClips : DaggerComboClips;
                case WeaponComboCategory.OneHandSword: return isFemale ? OneHandSwordFemaleComboClips : OneHandSwordComboClips;
                case WeaponComboCategory.Greatsword: return isFemale ? GreatswordFemaleComboClips : GreatswordComboClips;
                case WeaponComboCategory.Axe: return isFemale ? AxeFemaleComboClips : AxeComboClips;
                case WeaponComboCategory.Shield1H: return isFemale ? Shield1HFemaleComboClips : Shield1HComboClips;
                case WeaponComboCategory.TowerShield: return isFemale ? TwoHandShieldFemaleComboClips : TwoHandShieldComboClips;
                case WeaponComboCategory.Staff: return isFemale ? StaffFemaleComboClips : StaffComboClips;
                case WeaponComboCategory.Bow: return GunAnimationRules.GetFireComboClips(GunFamily.Bow, isFemale);
                case WeaponComboCategory.Rifle: return GunAnimationRules.GetFireComboClips(GunFamily.Rifle, isFemale);
                case WeaponComboCategory.Pistol1H: return GunAnimationRules.GetFireComboClips(GunFamily.Pistol, isFemale);
                case WeaponComboCategory.DualPistols: return GunAnimationRules.GetFireComboClips(GunFamily.DualPistol, isFemale);
                case WeaponComboCategory.Spellbook: return isFemale ? SpellbookFemaleComboClips : SpellbookComboClips;
                case WeaponComboCategory.AntimatterOrb: return isFemale ? AntimatterOrbFemaleComboClips : AntimatterOrbComboClips;
                case WeaponComboCategory.HiddenBlade: return isFemale ? HiddenBladeFemaleComboClips : HiddenBladeComboClips;
                case WeaponComboCategory.Scythe: return isFemale ? ScytheFemaleComboClips : ScytheComboClips;
                case WeaponComboCategory.Whip: return isFemale ? WhipFemaleComboClips : WhipComboClips;
                case WeaponComboCategory.Trident: return isFemale ? TridentFemaleComboClips : TridentComboClips;
                case WeaponComboCategory.WarFans: return isFemale ? WarFansFemaleComboClips : WarFansComboClips;
                case WeaponComboCategory.Chakram: return isFemale ? ChakramFemaleComboClips : ChakramComboClips;
                case WeaponComboCategory.Rapier: return isFemale ? RapierFemaleComboClips : RapierComboClips;
                case WeaponComboCategory.AnchorBlade: return isFemale ? AnchorBladeFemaleComboClips : AnchorBladeComboClips;
                default: return isFemale ? UnarmedFemaleComboClips : UnarmedComboClips;
            }
        }

        /// <summary>Clip do golpe visual N (cíclico) da categoria × sexo.</summary>
        public static string ResolveWeaponComboClip(WeaponComboCategory category, int visualStep, bool isFemale)
        {
            var clips = GetWeaponComboClips(category, isFemale);
            if (clips == null || clips.Count == 0) return null;
            int i = ((visualStep % clips.Count) + clips.Count) % clips.Count;
            return clips[i];
        }

        /// <summary>Todas as categorias (para testes/auditoria).</summary>
        public static IReadOnlyList<WeaponComboCategory> AllComboCategories =>
            (WeaponComboCategory[])Enum.GetValues(typeof(WeaponComboCategory));
    }
}
