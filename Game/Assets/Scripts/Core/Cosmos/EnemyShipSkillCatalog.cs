using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Cosmos
{
    public enum EnemyShipVfxPattern
    {
        LineBeam = 0,
        SafePocketRing = 1,
        ClockRay360 = 2,
        ConeWedge = 3,
        MissileSalvo = 4,
        ShieldPulse = 5,
        EmpNova = 6
    }

    [Serializable]
    public sealed class EnemyShipSkillDef
    {
        public string SkillId;
        public string ShipArchetypeId;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public float TelegraphSec;
        public float DurationSec;
        public float CooldownSec;
        public float RangeMeters;
        public float RadiusMeters;
        public float DamageMultiplier;
        public float ShieldDrainFraction;
        public string PrimaryColorHex;
        public string SecondaryColorHex;
        public EnemyShipVfxPattern VfxPattern;
        public string IconResourcePath;
        public bool IsUltimate;

        public string GetDisplayName(bool en) => en ? DisplayNameEn : DisplayNamePt;
    }

    /// <summary>
    /// Catálogo puro-Core (zero UnityEngine) de habilidades ativas para todas as naves inimigas,
    /// chefes orbitais, classes de frota 3D, patrulhas de 4 camadas e pass-through das 5 naves
    /// da Armada Arconte em <see cref="ShipUniqueSkillCatalog"/>.
    /// </summary>
    public static class EnemyShipSkillCatalog
    {
        private const string IconBase = "Textures/UI/SpaceCombat/Skills/";

        private static readonly string[] ArchonShipIds =
        {
            "ship_archon_void_scythe",
            "ship_archon_lightning_lance",
            "ship_archon_siege_dreadnought",
            "ship_archon_singularity_leviathan",
            "ship_archon_world_eater"
        };

        private static readonly IReadOnlyList<EnemyShipSkillDef> AllSkills;
        private static readonly Dictionary<string, IReadOnlyList<EnemyShipSkillDef>> ByShipId;
        private static readonly Dictionary<string, EnemyShipSkillDef> BySkillId;

        static EnemyShipSkillCatalog()
        {
            var all = new List<EnemyShipSkillDef>(64);
            var byShip = new Dictionary<string, IReadOnlyList<EnemyShipSkillDef>>(StringComparer.OrdinalIgnoreCase);
            var byId = new Dictionary<string, EnemyShipSkillDef>(StringComparer.OrdinalIgnoreCase);

            // =========================================================================
            // 1. Guardas Espaciais Planetários & Corsários (Espaço Aberto)
            // =========================================================================
            AddGroup(all, byShip, byId, "enemy_space_fighter",
                Mk("esf_twin_vector_burst", "enemy_space_fighter",
                    "Rajada Vetorial", "Vector Twin Burst",
                    telegraph: 0.55f, duration: 0.60f, cooldown: 6.5f,
                    range: 420f, radius: 18f, dmg: 1.45f, shieldDrain: 0.00f,
                    primaryHex: "#FF4D6D", secondaryHex: "#FF9E44",
                    pattern: EnemyShipVfxPattern.LineBeam,
                    iconName: "skill_ship_cl_v1_burst", isUltimate: false),
                Mk("esf_flank_afterburn_sweep", "enemy_space_fighter",
                    "Varredura de Flanco", "Flank Sweep",
                    telegraph: 0.70f, duration: 0.80f, cooldown: 10.5f,
                    range: 280f, radius: 52f, dmg: 1.65f, shieldDrain: 0.08f,
                    primaryHex: "#FF3864", secondaryHex: "#C84BFF",
                    pattern: EnemyShipVfxPattern.ConeWedge,
                    iconName: "skill_ship_cl_v1_blink", isUltimate: false));

            AddGroup(all, byShip, byId, "enemy_space_heavy",
                Mk("esh_aegis_overcharge", "enemy_space_heavy",
                    "Sobrecarga de Escudo", "Aegis Overcharge",
                    telegraph: 0.75f, duration: 2.40f, cooldown: 12.0f,
                    range: 220f, radius: 140f, dmg: 0.55f, shieldDrain: 0.12f,
                    primaryHex: "#FF7A45", secondaryHex: "#FFD056",
                    pattern: EnemyShipVfxPattern.ShieldPulse,
                    iconName: "skill_ship_cl_t1_shield", isUltimate: false),
                Mk("esh_broadside_salvo", "enemy_space_heavy",
                    "Salva de Bordada", "Broadside Salvo",
                    telegraph: 0.90f, duration: 1.20f, cooldown: 9.0f,
                    range: 620f, radius: 68f, dmg: 1.95f, shieldDrain: 0.05f,
                    primaryHex: "#FF5238", secondaryHex: "#FFB444",
                    pattern: EnemyShipVfxPattern.MissileSalvo,
                    iconName: "skill_armada_missile_storm", isUltimate: false));

            AddGroup(all, byShip, byId, "enemy_space_sniper",
                Mk("ess_rail_lock_lance", "enemy_space_sniper",
                    "Lança de Trava Orbital", "Rail Lock Lance",
                    telegraph: 1.15f, duration: 0.90f, cooldown: 8.5f,
                    range: 980f, radius: 22f, dmg: 2.30f, shieldDrain: 0.15f,
                    primaryHex: "#FF3C78", secondaryHex: "#6CE8FF",
                    pattern: EnemyShipVfxPattern.LineBeam,
                    iconName: "skill_armada_railgun_beam", isUltimate: false),
                Mk("ess_disruptor_cone", "enemy_space_sniper",
                    "Cone Disruptor", "Disruptor Cone",
                    telegraph: 0.85f, duration: 0.75f, cooldown: 11.5f,
                    range: 540f, radius: 85f, dmg: 1.55f, shieldDrain: 0.22f,
                    primaryHex: "#D848FF", secondaryHex: "#FF3E6E",
                    pattern: EnemyShipVfxPattern.ConeWedge,
                    iconName: "skill_ship_cl_l1_pierce", isUltimate: false));

            AddGroup(all, byShip, byId, "enemy_dreadnought",
                Mk("edn_siege_barrage", "enemy_dreadnought",
                    "Barragem de Cerco", "Siege Missile Barrage",
                    telegraph: 1.00f, duration: 1.60f, cooldown: 9.5f,
                    range: 920f, radius: 95f, dmg: 2.35f, shieldDrain: 0.10f,
                    primaryHex: "#FF3856", secondaryHex: "#FFB248",
                    pattern: EnemyShipVfxPattern.MissileSalvo,
                    iconName: "skill_ship_arc_sd_barrage", isUltimate: false),
                Mk("edn_safe_pocket_nova", "enemy_dreadnought",
                    "Pulso de Anel Seguro", "Safe-Pocket Ring Pulse",
                    telegraph: 1.35f, duration: 1.80f, cooldown: 13.5f,
                    range: 680f, radius: 190f, dmg: 2.60f, shieldDrain: 0.20f,
                    primaryHex: "#FF2E70", secondaryHex: "#B648FF",
                    pattern: EnemyShipVfxPattern.SafePocketRing,
                    iconName: "skill_armada_gravity_crush", isUltimate: false),
                Mk("edn_clockwork_annihilation", "enemy_dreadnought",
                    "Raios de Aniquilação 360", "360 Annihilation Clock Rays",
                    telegraph: 1.60f, duration: 2.60f, cooldown: 18.0f,
                    range: 860f, radius: 260f, dmg: 3.25f, shieldDrain: 0.28f,
                    primaryHex: "#FF2255", secondaryHex: "#FFE066",
                    pattern: EnemyShipVfxPattern.ClockRay360,
                    iconName: "skill_ship_arc_we_omega", isUltimate: true));

            // =========================================================================
            // 2. Combate de Frota Orbital (Unidades, Boss Orbital & Sifão Quântico)
            // =========================================================================
            AddGroup(all, byShip, byId, "enemy_void_interceptor",
                Mk("evi_scythe_pass", "enemy_void_interceptor",
                    "Passagem da Foice", "Void Scythe Pass",
                    telegraph: 0.60f, duration: 0.70f, cooldown: 7.0f,
                    range: 360f, radius: 48f, dmg: 1.50f, shieldDrain: 0.06f,
                    primaryHex: "#FF3888", secondaryHex: "#A855FF",
                    pattern: EnemyShipVfxPattern.ConeWedge,
                    iconName: "skill_armada_void_scythe", isUltimate: false),
                Mk("evi_rift_lance", "enemy_void_interceptor",
                    "Agulha da Fenda", "Rift Needle Beam",
                    telegraph: 0.65f, duration: 0.55f, cooldown: 9.0f,
                    range: 520f, radius: 16f, dmg: 1.70f, shieldDrain: 0.10f,
                    primaryHex: "#C44AFF", secondaryHex: "#FF3878",
                    pattern: EnemyShipVfxPattern.LineBeam,
                    iconName: "skill_ship_arc_vs_blink", isUltimate: false));

            AddGroup(all, byShip, byId, "enemy_archon_cruiser",
                Mk("eac_cathedral_salvo", "enemy_archon_cruiser",
                    "Salva Catedral", "Cathedral Siege Salvo",
                    telegraph: 0.90f, duration: 1.30f, cooldown: 9.5f,
                    range: 760f, radius: 82f, dmg: 2.05f, shieldDrain: 0.12f,
                    primaryHex: "#FF365E", secondaryHex: "#FFB050",
                    pattern: EnemyShipVfxPattern.MissileSalvo,
                    iconName: "skill_armada_cathedral_siege", isUltimate: false),
                Mk("eac_static_aegis", "enemy_archon_cruiser",
                    "Égide Estática", "Static Bastion Pulse",
                    telegraph: 0.80f, duration: 2.80f, cooldown: 13.0f,
                    range: 260f, radius: 165f, dmg: 0.75f, shieldDrain: 0.15f,
                    primaryHex: "#B450FF", secondaryHex: "#FF4488",
                    pattern: EnemyShipVfxPattern.ShieldPulse,
                    iconName: "skill_ship_arc_ll_veil", isUltimate: false));

            AddGroup(all, byShip, byId, "enemy_leviathan_dreadnought",
                Mk("eld_abyss_jaw_beam", "enemy_leviathan_dreadnought",
                    "Feixe Mandíbula Abissal", "Abyssal Jaw Beam",
                    telegraph: 1.15f, duration: 1.40f, cooldown: 9.5f,
                    range: 960f, radius: 46f, dmg: 2.85f, shieldDrain: 0.22f,
                    primaryHex: "#FF265C", secondaryHex: "#B83BFF",
                    pattern: EnemyShipVfxPattern.LineBeam,
                    iconName: "skill_ship_arc_sl_jaw", isUltimate: false),
                Mk("eld_entropy_emp", "enemy_leviathan_dreadnought",
                    "Nova Entrópica PEM", "Entropic EMP Nova",
                    telegraph: 1.25f, duration: 1.20f, cooldown: 13.0f,
                    range: 520f, radius: 220f, dmg: 2.40f, shieldDrain: 0.35f,
                    primaryHex: "#FF42A8", secondaryHex: "#9D42FF",
                    pattern: EnemyShipVfxPattern.EmpNova,
                    iconName: "skill_ship_arc_sl_shock", isUltimate: false),
                Mk("eld_singularity_clock", "enemy_leviathan_dreadnought",
                    "Colapso em Raios Orbitais", "Singularity Clock Rays",
                    telegraph: 1.65f, duration: 2.80f, cooldown: 18.5f,
                    range: 880f, radius: 280f, dmg: 3.45f, shieldDrain: 0.30f,
                    primaryHex: "#E038FF", secondaryHex: "#FF2468",
                    pattern: EnemyShipVfxPattern.ClockRay360,
                    iconName: "skill_armada_singularity_vortex", isUltimate: true));

            AddGroup(all, byShip, byId, "orbital_boss",
                Mk("orb_boss_salvo_storm", "orbital_boss",
                    "Tempestade de Mísseis Orbitais", "Orbital Missile Storm",
                    telegraph: 1.00f, duration: 1.40f, cooldown: 8.5f,
                    range: 820f, radius: 90f, dmg: 2.25f, shieldDrain: 0.14f,
                    primaryHex: "#FF3C5E", secondaryHex: "#FFB848",
                    pattern: EnemyShipVfxPattern.MissileSalvo,
                    iconName: "skill_ship_arc_sd_barrage", isUltimate: false),
                Mk("orb_boss_safe_ring", "orbital_boss",
                    "Onda de Anel Seguro", "Orbital Safe-Pocket Ring",
                    telegraph: 1.35f, duration: 1.90f, cooldown: 12.0f,
                    range: 640f, radius: 185f, dmg: 2.65f, shieldDrain: 0.24f,
                    primaryHex: "#D852FF", secondaryHex: "#FF3E88",
                    pattern: EnemyShipVfxPattern.SafePocketRing,
                    iconName: "skill_ship_arc_we_rupture", isUltimate: false),
                Mk("orb_boss_omega_clock", "orbital_boss",
                    "Feixe Horário do Núcleo", "Core Clock-Ray Sweep",
                    telegraph: 1.55f, duration: 2.50f, cooldown: 16.0f,
                    range: 900f, radius: 250f, dmg: 3.30f, shieldDrain: 0.32f,
                    primaryHex: "#FF2460", secondaryHex: "#FFE066",
                    pattern: EnemyShipVfxPattern.ClockRay360,
                    iconName: "skill_ship_arc_we_core", isUltimate: true));

            AddGroup(all, byShip, byId, "quantum_siphon",
                Mk("qs_shield_drain_nova", "quantum_siphon",
                    "Nova de Dreno Quântico", "Quantum Drain Nova",
                    telegraph: 0.90f, duration: 1.10f, cooldown: 9.0f,
                    range: 420f, radius: 170f, dmg: 0.85f, shieldDrain: 0.45f,
                    primaryHex: "#C848FF", secondaryHex: "#46E8FF",
                    pattern: EnemyShipVfxPattern.EmpNova,
                    iconName: "skill_ship_arc_sl_siphon", isUltimate: false),
                Mk("qs_siphon_barrier", "quantum_siphon",
                    "Barreira de Sifão", "Siphon Barrier Pulse",
                    telegraph: 0.70f, duration: 2.50f, cooldown: 11.5f,
                    range: 240f, radius: 150f, dmg: 0.40f, shieldDrain: 0.30f,
                    primaryHex: "#9D54FF", secondaryHex: "#50E8FF",
                    pattern: EnemyShipVfxPattern.ShieldPulse,
                    iconName: "skill_ship_cl_t2_nanite", isUltimate: false));

            // =========================================================================
            // 3. Classes da Simulação de Frota 3D (SpaceFleetShipClass)
            // =========================================================================
            AddGroup(all, byShip, byId, nameof(SpaceFleetShipClass.Interceptor),
                Mk("sfc_int_strafe_cone", nameof(SpaceFleetShipClass.Interceptor),
                    "Rasante em Cone", "Interceptor Strafe Cone",
                    telegraph: 0.55f, duration: 0.70f, cooldown: 6.0f,
                    range: 440f, radius: 56f, dmg: 1.50f, shieldDrain: 0.05f,
                    primaryHex: "#FF4278", secondaryHex: "#A855FF",
                    pattern: EnemyShipVfxPattern.ConeWedge,
                    iconName: "skill_armada_void_scythe", isUltimate: false),
                Mk("sfc_int_micro_salvo", nameof(SpaceFleetShipClass.Interceptor),
                    "Micro-Salva de Interceptação", "Interceptor Micro-Salvo",
                    telegraph: 0.65f, duration: 0.90f, cooldown: 8.5f,
                    range: 680f, radius: 44f, dmg: 1.75f, shieldDrain: 0.08f,
                    primaryHex: "#FF6242", secondaryHex: "#FFD058",
                    pattern: EnemyShipVfxPattern.MissileSalvo,
                    iconName: "skill_ship_cl_v2_burst", isUltimate: false));

            AddGroup(all, byShip, byId, nameof(SpaceFleetShipClass.Frigate),
                Mk("sfc_frg_emp_pulse", nameof(SpaceFleetShipClass.Frigate),
                    "Pulso PEM de Fragata", "Frigate EMP Nova",
                    telegraph: 0.85f, duration: 1.00f, cooldown: 10.5f,
                    range: 540f, radius: 165f, dmg: 1.65f, shieldDrain: 0.25f,
                    primaryHex: "#E848FF", secondaryHex: "#FF4066",
                    pattern: EnemyShipVfxPattern.EmpNova,
                    iconName: "skill_ship_arc_ll_emp", isUltimate: false),
                Mk("sfc_frg_shield_matrix", nameof(SpaceFleetShipClass.Frigate),
                    "Matriz Defensiva de Fragata", "Frigate Shield Pulse",
                    telegraph: 0.75f, duration: 2.60f, cooldown: 12.0f,
                    range: 320f, radius: 190f, dmg: 0.65f, shieldDrain: 0.10f,
                    primaryHex: "#FF7852", secondaryHex: "#D4A056",
                    pattern: EnemyShipVfxPattern.ShieldPulse,
                    iconName: "skill_ship_arc_sd_bastion", isUltimate: false));

            AddGroup(all, byShip, byId, nameof(SpaceFleetShipClass.SiegeCruiser),
                Mk("sfc_sc_artillery_salvo", nameof(SpaceFleetShipClass.SiegeCruiser),
                    "Salva de Artilharia Pesada", "Siege Cruiser Artillery",
                    telegraph: 1.05f, duration: 1.50f, cooldown: 9.5f,
                    range: 1250f, radius: 105f, dmg: 2.40f, shieldDrain: 0.12f,
                    primaryHex: "#FF365E", secondaryHex: "#FFB050",
                    pattern: EnemyShipVfxPattern.MissileSalvo,
                    iconName: "skill_armada_cathedral_siege", isUltimate: false),
                Mk("sfc_sc_siege_beam", nameof(SpaceFleetShipClass.SiegeCruiser),
                    "Feixe Perfurante de Cerco", "Siege Piercing Beam",
                    telegraph: 1.25f, duration: 1.30f, cooldown: 11.5f,
                    range: 1450f, radius: 48f, dmg: 2.75f, shieldDrain: 0.20f,
                    primaryHex: "#FF2E63", secondaryHex: "#C842FF",
                    pattern: EnemyShipVfxPattern.LineBeam,
                    iconName: "skill_ship_arc_sd_jaw", isUltimate: false),
                Mk("sfc_sc_ring_cataclysm", nameof(SpaceFleetShipClass.SiegeCruiser),
                    "Anel Cataclísmico de Cerco", "Siege Safe-Pocket Ring",
                    telegraph: 1.50f, duration: 2.00f, cooldown: 16.5f,
                    range: 980f, radius: 240f, dmg: 3.15f, shieldDrain: 0.26f,
                    primaryHex: "#FF3850", secondaryHex: "#FFE066",
                    pattern: EnemyShipVfxPattern.SafePocketRing,
                    iconName: "skill_armada_world_eater", isUltimate: true));

            // =========================================================================
            // 4. Patrulhas Cósmicas 4 Camadas (CosmicWorldFourLayerBackend)
            // =========================================================================
            AddGroup(all, byShip, byId, "enemy_ship_01",
                Mk("es01_void_dive", "enemy_ship_01",
                    "Mergulho Foice do Vazio", "Void Scythe Dive",
                    telegraph: 0.65f, duration: 0.80f, cooldown: 7.5f,
                    range: 420f, radius: 58f, dmg: 1.65f, shieldDrain: 0.08f,
                    primaryHex: "#FF3888", secondaryHex: "#A855FF",
                    pattern: EnemyShipVfxPattern.ConeWedge,
                    iconName: "skill_armada_void_scythe", isUltimate: false),
                Mk("es01_crimson_arc", "enemy_ship_01",
                    "Arco Carmesim", "Crimson Slash Beam",
                    telegraph: 0.70f, duration: 0.65f, cooldown: 9.5f,
                    range: 580f, radius: 24f, dmg: 1.85f, shieldDrain: 0.12f,
                    primaryHex: "#C44AFF", secondaryHex: "#FF3878",
                    pattern: EnemyShipVfxPattern.LineBeam,
                    iconName: "skill_ship_arc_vs_blink", isUltimate: false));

            AddGroup(all, byShip, byId, "enemy_ship_02",
                Mk("es02_cathedral_volley", "enemy_ship_02",
                    "Bombardeio da Catedral", "Cathedral Volley",
                    telegraph: 0.95f, duration: 1.40f, cooldown: 9.0f,
                    range: 840f, radius: 88f, dmg: 2.25f, shieldDrain: 0.14f,
                    primaryHex: "#FF365E", secondaryHex: "#FFB050",
                    pattern: EnemyShipVfxPattern.MissileSalvo,
                    iconName: "skill_armada_cathedral_siege", isUltimate: false),
                Mk("es02_tesla_emp", "enemy_ship_02",
                    "Descarga PEM dos Arquitetos", "Architect EMP Discharge",
                    telegraph: 1.05f, duration: 1.10f, cooldown: 12.5f,
                    range: 620f, radius: 185f, dmg: 2.15f, shieldDrain: 0.30f,
                    primaryHex: "#E848FF", secondaryHex: "#FF4066",
                    pattern: EnemyShipVfxPattern.EmpNova,
                    iconName: "skill_armada_tesla_lance", isUltimate: false));

            AddGroup(all, byShip, byId, "enemy_ship_03",
                Mk("es03_leviathan_beam", "enemy_ship_03",
                    "Feixe Devorador de Órbitas", "Orbit-Eater Beam",
                    telegraph: 1.20f, duration: 1.50f, cooldown: 9.5f,
                    range: 1040f, radius: 52f, dmg: 2.95f, shieldDrain: 0.24f,
                    primaryHex: "#FF265C", secondaryHex: "#B83BFF",
                    pattern: EnemyShipVfxPattern.LineBeam,
                    iconName: "skill_ship_arc_sl_jaw", isUltimate: false),
                Mk("es03_gravity_ring", "enemy_ship_03",
                    "Anel Gravitacional Abissal", "Abyssal Gravity Ring",
                    telegraph: 1.35f, duration: 1.90f, cooldown: 13.5f,
                    range: 780f, radius: 225f, dmg: 2.80f, shieldDrain: 0.26f,
                    primaryHex: "#D84CFF", secondaryHex: "#FF9844",
                    pattern: EnemyShipVfxPattern.SafePocketRing,
                    iconName: "skill_armada_gravity_crush", isUltimate: false),
                Mk("es03_omega_ray", "enemy_ship_03",
                    "Raios do Abismo Estelar", "Abyssal Stellar Clock Rays",
                    telegraph: 1.65f, duration: 2.80f, cooldown: 18.0f,
                    range: 960f, radius: 290f, dmg: 3.55f, shieldDrain: 0.34f,
                    primaryHex: "#E038FF", secondaryHex: "#FF2468",
                    pattern: EnemyShipVfxPattern.ClockRay360,
                    iconName: "skill_armada_singularity_vortex", isUltimate: true));

            // =========================================================================
            // 5. Pass-through para as 5 naves da Armada Arconte (ShipUniqueSkillCatalog)
            //    Garante a skill assinatura de GetSignatureFleetAiSkill no índice 0 e
            //    preserva o restante do kit exclusivo para rotação de chefes.
            // =========================================================================
            for (int i = 0; i < ArchonShipIds.Length; i++)
            {
                string shipId = ArchonShipIds[i];
                var mappedList = new List<EnemyShipSkillDef>();
                var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                var signature = ShipUniqueSkillCatalog.GetSignatureFleetAiSkill(shipId);
                if (signature != null && string.Equals(signature.ShipId, shipId, StringComparison.OrdinalIgnoreCase))
                {
                    var mappedSig = MapFromShipUniqueSkill(signature, shipId);
                    mappedList.Add(mappedSig);
                    seenIds.Add(mappedSig.SkillId);
                }

                var shipSkills = ShipUniqueSkillCatalog.GetSkillsForShip(shipId);
                if (shipSkills != null)
                {
                    for (int j = 0; j < shipSkills.Count; j++)
                    {
                        var src = shipSkills[j];
                        if (src == null || !string.Equals(src.ShipId, shipId, StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (string.IsNullOrWhiteSpace(src.SkillId) || !seenIds.Add(src.SkillId))
                            continue;
                        mappedList.Add(MapFromShipUniqueSkill(src, shipId));
                    }
                }

                if (mappedList.Count > 0)
                    AddGroup(all, byShip, byId, shipId, mappedList.ToArray());
            }

            AllSkills = all.AsReadOnly();
            ByShipId = byShip;
            BySkillId = byId;
        }

        public static IReadOnlyList<EnemyShipSkillDef> All => AllSkills;

        public static IReadOnlyList<EnemyShipSkillDef> GetSkillsForShip(string shipOrClassId)
        {
            string normalized = NormalizeArchetypeId(shipOrClassId);
            if (normalized.Length == 0)
                return Array.Empty<EnemyShipSkillDef>();

            if (ByShipId.TryGetValue(normalized, out var list))
                return list;

            return Array.Empty<EnemyShipSkillDef>();
        }

        public static EnemyShipSkillDef SelectNextSkill(
            string shipOrClassId,
            int seedOrCycleIndex,
            float currentDistanceMeters,
            bool isBoss)
        {
            var skills = GetSkillsForShip(shipOrClassId);
            if (skills == null || skills.Count == 0)
                return null;
            if (skills.Count == 1)
                return skills[0];

            // Filtra ultimates para unidades comuns quando houver habilidades não-ultimate disponíveis
            var rolePool = new List<EnemyShipSkillDef>(skills.Count);
            for (int i = 0; i < skills.Count; i++)
            {
                var def = skills[i];
                if (def == null) continue;
                if (!isBoss && def.IsUltimate) continue;
                rolePool.Add(def);
            }

            if (rolePool.Count == 0)
            {
                for (int i = 0; i < skills.Count; i++)
                {
                    if (skills[i] != null) rolePool.Add(skills[i]);
                }
            }

            if (rolePool.Count == 0)
                return null;

            // Prioriza skills cujo alcance cobre a distância atual; se fora de alcance, prioriza o maior alcance disponível
            List<EnemyShipSkillDef> activePool = rolePool;
            if (currentDistanceMeters > 0f)
            {
                var inRange = new List<EnemyShipSkillDef>(rolePool.Count);
                float maxRange = 0f;
                for (int i = 0; i < rolePool.Count; i++)
                {
                    var def = rolePool[i];
                    if (def.RangeMeters > maxRange) maxRange = def.RangeMeters;
                    if (def.RangeMeters <= 0f || currentDistanceMeters <= def.RangeMeters)
                        inRange.Add(def);
                }

                if (inRange.Count > 0)
                {
                    activePool = inRange;
                }
                else if (maxRange > 0f)
                {
                    var longest = new List<EnemyShipSkillDef>(rolePool.Count);
                    float threshold = maxRange * 0.90f;
                    for (int i = 0; i < rolePool.Count; i++)
                    {
                        if (rolePool[i].RangeMeters >= threshold)
                            longest.Add(rolePool[i]);
                    }
                    if (longest.Count > 0)
                        activePool = longest;
                }
            }

            int count = activePool.Count;
            int index = ((seedOrCycleIndex % count) + count) % count;
            return activePool[index];
        }

        public static bool TryGetById(string skillId, out EnemyShipSkillDef def)
        {
            if (string.IsNullOrWhiteSpace(skillId))
            {
                def = null;
                return false;
            }
            return BySkillId.TryGetValue(skillId.Trim(), out def);
        }

        private static string NormalizeArchetypeId(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

            string id = raw.Trim();
            if (ByShipId != null && ByShipId.ContainsKey(id))
                return id;

            // Remove prefixos de pasta de modelo (ex.: "Enemies/enemy_void_interceptor")
            string slashNorm = id.Replace('\\', '/');
            int lastSlash = slashNorm.LastIndexOf('/');
            if (lastSlash >= 0 && lastSlash + 1 < slashNorm.Length)
                id = slashNorm.Substring(lastSlash + 1);

            if (string.Equals(id, "e_orbital_boss", StringComparison.OrdinalIgnoreCase))
                return "orbital_boss";

            if (string.Equals(id, "e_siphon", StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("e_siphon_", StringComparison.OrdinalIgnoreCase))
                return "quantum_siphon";

            return id;
        }

        private static void AddGroup(
            List<EnemyShipSkillDef> all,
            Dictionary<string, IReadOnlyList<EnemyShipSkillDef>> byShip,
            Dictionary<string, EnemyShipSkillDef> byId,
            string archetypeId,
            params EnemyShipSkillDef[] defs)
        {
            var group = new List<EnemyShipSkillDef>(defs.Length);
            for (int i = 0; i < defs.Length; i++)
            {
                var def = defs[i];
                if (def == null) continue;
                group.Add(def);
                all.Add(def);
                byId[def.SkillId] = def;
            }
            byShip[archetypeId] = group.AsReadOnly();
        }

        private static EnemyShipSkillDef Mk(
            string skillId,
            string archetypeId,
            string displayNamePt,
            string displayNameEn,
            float telegraph,
            float duration,
            float cooldown,
            float range,
            float radius,
            float dmg,
            float shieldDrain,
            string primaryHex,
            string secondaryHex,
            EnemyShipVfxPattern pattern,
            string iconName,
            bool isUltimate)
        {
            return new EnemyShipSkillDef
            {
                SkillId = skillId,
                ShipArchetypeId = archetypeId,
                DisplayNamePt = displayNamePt,
                DisplayNameEn = displayNameEn,
                TelegraphSec = telegraph,
                DurationSec = duration,
                CooldownSec = cooldown,
                RangeMeters = range,
                RadiusMeters = radius,
                DamageMultiplier = dmg,
                ShieldDrainFraction = Clamp01(shieldDrain),
                PrimaryColorHex = primaryHex,
                SecondaryColorHex = secondaryHex,
                VfxPattern = pattern,
                IconResourcePath = IconBase + iconName,
                IsUltimate = isUltimate
            };
        }

        private static EnemyShipSkillDef MapFromShipUniqueSkill(ShipUniqueSkillDefinition src, string archetypeId)
        {
            EnemyShipVfxPattern pattern = MapEffectToVfxPattern(src.EffectKind);
            float telegraph = ResolveTelegraphSeconds(pattern);
            float duration = src.DurationSeconds > 0.05f
                ? src.DurationSeconds
                : (pattern == EnemyShipVfxPattern.ClockRay360 ? 2.40f
                    : pattern == EnemyShipVfxPattern.SafePocketRing ? 1.80f
                    : 1.00f);
            float radius = src.RadiusMeters > 0f ? src.RadiusMeters : 140f;
            float range = src.RangeMeters > 0f ? src.RangeMeters : Math.Max(260f, radius);
            float shieldDrain = ResolveShieldDrain(src, pattern);
            bool isUltimate = src.EffectKind == ShipUniqueSkillEffectKind.OmegaStellarCollapse
                || src.DamageMultiplier >= 3.90f;

            return new EnemyShipSkillDef
            {
                SkillId = src.SkillId,
                ShipArchetypeId = archetypeId,
                DisplayNamePt = src.NamePt,
                DisplayNameEn = src.NameEn,
                TelegraphSec = telegraph,
                DurationSec = duration,
                CooldownSec = Math.Max(1.0f, src.CooldownSeconds),
                RangeMeters = range,
                RadiusMeters = radius,
                DamageMultiplier = Math.Max(0f, src.DamageMultiplier),
                ShieldDrainFraction = Clamp01(shieldDrain),
                PrimaryColorHex = !string.IsNullOrWhiteSpace(src.AccentHex) ? src.AccentHex : "#FF3888",
                SecondaryColorHex = !string.IsNullOrWhiteSpace(src.SecondaryHex) ? src.SecondaryHex : "#A855FF",
                VfxPattern = pattern,
                IconResourcePath = src.IconResourcePath,
                IsUltimate = isUltimate
            };
        }

        private static EnemyShipVfxPattern MapEffectToVfxPattern(ShipUniqueSkillEffectKind kind)
        {
            switch (kind)
            {
                case ShipUniqueSkillEffectKind.OmegaStellarCollapse:
                    return EnemyShipVfxPattern.ClockRay360;

                case ShipUniqueSkillEffectKind.SingularityBlackHoleVortex:
                case ShipUniqueSkillEffectKind.CrushingGravityRings:
                    return EnemyShipVfxPattern.SafePocketRing;

                case ShipUniqueSkillEffectKind.VoidScytheSlash:
                case ShipUniqueSkillEffectKind.AbyssalRiftBlink:
                    return EnemyShipVfxPattern.ConeWedge;

                case ShipUniqueSkillEffectKind.TwinCathedralArtillery:
                case ShipUniqueSkillEffectKind.ApocalypticMissileBarrage:
                case ShipUniqueSkillEffectKind.SummonVoidScytheSwarm:
                    return EnemyShipVfxPattern.MissileSalvo;

                case ShipUniqueSkillEffectKind.StaticCathedralVeil:
                case ShipUniqueSkillEffectKind.GothicBastionArmor:
                case ShipUniqueSkillEffectKind.GravityShieldSiphon:
                case ShipUniqueSkillEffectKind.AntimatterCoreShield:
                    return EnemyShipVfxPattern.ShieldPulse;

                case ShipUniqueSkillEffectKind.EmpProngDisruptor:
                case ShipUniqueSkillEffectKind.EntropicShockwave:
                case ShipUniqueSkillEffectKind.PlanetaryTectonicRupture:
                case ShipUniqueSkillEffectKind.AssaultWarpImpact:
                    return EnemyShipVfxPattern.EmpNova;

                case ShipUniqueSkillEffectKind.ArchonChainLightning:
                case ShipUniqueSkillEffectKind.DevourerJawBeam:
                case ShipUniqueSkillEffectKind.FiveAbyssalSpears:
                default:
                    return EnemyShipVfxPattern.LineBeam;
            }
        }

        private static float ResolveTelegraphSeconds(EnemyShipVfxPattern pattern)
        {
            switch (pattern)
            {
                case EnemyShipVfxPattern.ClockRay360:
                    return 1.55f;
                case EnemyShipVfxPattern.SafePocketRing:
                    return 1.30f;
                case EnemyShipVfxPattern.EmpNova:
                    return 1.05f;
                case EnemyShipVfxPattern.LineBeam:
                    return 1.00f;
                case EnemyShipVfxPattern.MissileSalvo:
                    return 0.90f;
                case EnemyShipVfxPattern.ShieldPulse:
                    return 0.75f;
                case EnemyShipVfxPattern.ConeWedge:
                default:
                    return 0.65f;
            }
        }

        private static float ResolveShieldDrain(ShipUniqueSkillDefinition src, EnemyShipVfxPattern pattern)
        {
            if (src.EffectKind == ShipUniqueSkillEffectKind.GravityShieldSiphon)
                return 0.30f;
            if (src.EffectKind == ShipUniqueSkillEffectKind.StaticCathedralVeil
                || src.EffectKind == ShipUniqueSkillEffectKind.GothicBastionArmor
                || src.EffectKind == ShipUniqueSkillEffectKind.AntimatterCoreShield
                || src.EffectKind == ShipUniqueSkillEffectKind.SummonVoidScytheSwarm)
                return 0.00f;
            if (src.IgnoresShield)
                return 0.35f;
            if (pattern == EnemyShipVfxPattern.EmpNova)
                return 0.28f;
            return 0.10f;
        }

        private static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }
    }
}
