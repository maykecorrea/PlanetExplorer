using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Combat.FFXI
{
    public enum WeaponSkillDamageType
    {
        Physical = 0,
        Magical = 1,
        Hybrid = 2
    }

    public enum SkillchainProperty
    {
        None = 0,
        // Nível 1 (8 elementos básicos)
        Liquefaction = 1,   // Fogo
        Induration = 2,     // Gelo
        Detonation = 3,     // Vento
        Scission = 4,       // Terra
        Impaction = 5,      // Trovão
        Reverberation = 6,  // Água
        Transfixion = 7,    // Luz
        Compression = 8,    // Trevas
        // Nível 2 (4 polos intermediários)
        Fusion = 11,        // Fogo + Luz
        Distortion = 12,    // Gelo + Água
        Fragmentation = 13, // Vento + Trovão
        Gravitation = 14,   // Terra + Trevas
        // Nível 3 (2 polos supremos)
        Light = 21,         // Fogo, Vento, Trovão, Luz
        Darkness = 22,      // Gelo, Água, Terra, Trevas
        // Nível 4 (Ultimate — Aeonic Aftermath)
        Radiance = 31,      // Light Lv.4
        Umbra = 32          // Darkness Lv.4
    }

    public sealed class WeaponSkillDefinition
    {
        public string Id;
        public string Name;
        public WeaponKind WeaponCategory;
        public WeaponSkillDamageType DamageType;
        public ElementType ElementalTag = ElementType.Physical;
        public int HitCount = 1;
        public bool ReplicateFtpOnAllHits;
        public float Ftp1000 = 1.5f;
        public float Ftp2000 = 2.0f;
        public float Ftp3000 = 2.5f;
        public float StrMod;
        public float DexMod;
        public float VitMod;
        public float AgiMod;
        public float IntMod;
        public float MndMod;
        public SkillchainProperty PrimaryProperty = SkillchainProperty.None;
        public SkillchainProperty SecondaryProperty = SkillchainProperty.None;
        public SkillchainProperty TertiaryProperty = SkillchainProperty.None;

        public float EvaluateFtp(int tp)
        {
            int clamped = Math.Max(1000, Math.Min(3000, tp));
            if (clamped <= 2000)
            {
                float t = (clamped - 1000) / 1000f;
                return Ftp1000 + (Ftp2000 - Ftp1000) * t;
            }
            float t2 = (clamped - 2000) / 1000f;
            return Ftp2000 + (Ftp3000 - Ftp2000) * t2;
        }

        public int ComputeWsc(int str, int dex, int vit, int agi, int intel, int mnd)
        {
            float raw = str * StrMod + dex * DexMod + vit * VitMod + agi * AgiMod + intel * IntMod + mnd * MndMod;
            return (int)Math.Floor(raw);
        }

        public IEnumerable<SkillchainProperty> EnumerateProperties()
        {
            if (PrimaryProperty != SkillchainProperty.None) yield return PrimaryProperty;
            if (SecondaryProperty != SkillchainProperty.None) yield return SecondaryProperty;
            if (TertiaryProperty != SkillchainProperty.None) yield return TertiaryProperty;
        }
    }

    /// <summary>
    /// Catálogo de Weapon Skills (WS) estilo FFXI com WSC, fTP (1000/2000/3000), tipologia e propriedades de Skillchain.
    /// </summary>
    public static class WeaponSkillCatalog
    {
        private static readonly Dictionary<string, WeaponSkillDefinition> _byId = new Dictionary<string, WeaponSkillDefinition>();

        static WeaponSkillCatalog()
        {
            Register(new WeaponSkillDefinition
            {
                Id = "ws_savage_blade",
                Name = "Lâmina Selvagem (Savage Blade)",
                WeaponCategory = WeaponKind.Sword,
                DamageType = WeaponSkillDamageType.Physical,
                HitCount = 2,
                Ftp1000 = 4.0f,
                Ftp2000 = 10.25f,
                Ftp3000 = 13.75f,
                StrMod = 0.50f,
                MndMod = 0.50f,
                PrimaryProperty = SkillchainProperty.Fragmentation,
                SecondaryProperty = SkillchainProperty.Scission
            });

            Register(new WeaponSkillDefinition
            {
                Id = "ws_requiescat",
                Name = "Réquiem Astral (Requiescat)",
                WeaponCategory = WeaponKind.Sword,
                DamageType = WeaponSkillDamageType.Physical,
                HitCount = 5,
                ReplicateFtpOnAllHits = true,
                Ftp1000 = 1.0f,
                Ftp2000 = 1.0f,
                Ftp3000 = 1.0f,
                MndMod = 0.85f,
                PrimaryProperty = SkillchainProperty.Gravitation,
                SecondaryProperty = SkillchainProperty.Scission
            });

            Register(new WeaponSkillDefinition
            {
                Id = "ws_solar_cleave",
                Name = "Corte Solar (Burning Blade)",
                WeaponCategory = WeaponKind.Sword,
                DamageType = WeaponSkillDamageType.Magical,
                ElementalTag = ElementType.Fire,
                HitCount = 1,
                Ftp1000 = 1.5f,
                Ftp2000 = 2.5f,
                Ftp3000 = 3.5f,
                StrMod = 0.40f,
                IntMod = 0.40f,
                PrimaryProperty = SkillchainProperty.Liquefaction
            });

            Register(new WeaponSkillDefinition
            {
                Id = "ws_void_torcleaver",
                Name = "Fenda do Vazio (Torcleaver)",
                WeaponCategory = WeaponKind.Axe,
                DamageType = WeaponSkillDamageType.Physical,
                HitCount = 1,
                Ftp1000 = 4.75f,
                Ftp2000 = 7.50f,
                Ftp3000 = 9.76f,
                VitMod = 0.80f,
                PrimaryProperty = SkillchainProperty.Light,
                SecondaryProperty = SkillchainProperty.Distortion
            });

            Register(new WeaponSkillDefinition
            {
                Id = "ws_photon_apex",
                Name = "Disparo Ápice (Apex Arrow)",
                WeaponCategory = WeaponKind.Bow,
                DamageType = WeaponSkillDamageType.Physical,
                HitCount = 1,
                Ftp1000 = 3.0f,
                Ftp2000 = 3.0f,
                Ftp3000 = 3.0f,
                AgiMod = 0.85f,
                PrimaryProperty = SkillchainProperty.Fragmentation,
                SecondaryProperty = SkillchainProperty.Transfixion
            });

            Register(new WeaponSkillDefinition
            {
                Id = "ws_leaden_salute",
                Name = "Saudação de Chumbo (Leaden Salute)",
                WeaponCategory = WeaponKind.Rifle,
                DamageType = WeaponSkillDamageType.Magical,
                ElementalTag = ElementType.Dark,
                HitCount = 1,
                Ftp1000 = 4.0f,
                Ftp2000 = 6.7f,
                Ftp3000 = 10.0f,
                AgiMod = 1.00f,
                PrimaryProperty = SkillchainProperty.Gravitation,
                SecondaryProperty = SkillchainProperty.Transfixion
            });

            Register(new WeaponSkillDefinition
            {
                Id = "ws_cataclysm",
                Name = "Cataclismo Etéreo (Cataclysm)",
                WeaponCategory = WeaponKind.Staff,
                DamageType = WeaponSkillDamageType.Magical,
                ElementalTag = ElementType.Dark,
                HitCount = 1,
                Ftp1000 = 2.75f,
                Ftp2000 = 4.0f,
                Ftp3000 = 5.0f,
                StrMod = 0.30f,
                IntMod = 0.30f,
                PrimaryProperty = SkillchainProperty.Compression,
                SecondaryProperty = SkillchainProperty.Reverberation
            });

            Register(new WeaponSkillDefinition
            {
                Id = "ws_blade_shun",
                Name = "Lâmina Relâmpago (Hybrid)",
                WeaponCategory = WeaponKind.DualPistols,
                DamageType = WeaponSkillDamageType.Hybrid,
                ElementalTag = ElementType.Lightning,
                HitCount = 3,
                ReplicateFtpOnAllHits = true,
                Ftp1000 = 1.5f,
                Ftp2000 = 2.25f,
                Ftp3000 = 3.0f,
                DexMod = 0.85f,
                PrimaryProperty = SkillchainProperty.Fusion,
                SecondaryProperty = SkillchainProperty.Impaction
            });

            Register(new WeaponSkillDefinition
            {
                Id = "ws_victory_smite",
                Name = "Punho da Vitória (Victory Smite)",
                WeaponCategory = WeaponKind.HiddenBlade,
                DamageType = WeaponSkillDamageType.Physical,
                ElementalTag = ElementType.Light,
                HitCount = 4,
                ReplicateFtpOnAllHits = false,
                Ftp1000 = 2.25f,
                Ftp2000 = 3.50f,
                Ftp3000 = 5.00f,
                StrMod = 0.80f,
                PrimaryProperty = SkillchainProperty.Light,
                SecondaryProperty = SkillchainProperty.Fragmentation
            });

            // Distinct from ws_void_torcleaver (Light/Distortion): canonical Dark-pole Torcleaver variant.
            Register(new WeaponSkillDefinition
            {
                Id = "ws_torcleaver",
                Name = "Fenda Torcleaver (Torcleaver)",
                WeaponCategory = WeaponKind.Axe,
                DamageType = WeaponSkillDamageType.Physical,
                ElementalTag = ElementType.Dark,
                HitCount = 1,
                Ftp1000 = 4.75f,
                Ftp2000 = 7.50f,
                Ftp3000 = 9.76f,
                VitMod = 0.80f,
                PrimaryProperty = SkillchainProperty.Darkness,
                SecondaryProperty = SkillchainProperty.Distortion
            });
        }

        public static void Register(WeaponSkillDefinition ws)
        {
            if (ws != null && !string.IsNullOrEmpty(ws.Id))
                _byId[ws.Id] = ws;
        }

        public static WeaponSkillDefinition Get(string id) =>
            id != null && _byId.TryGetValue(id, out var ws) ? ws : null;

        public static IReadOnlyCollection<WeaponSkillDefinition> All => _byId.Values;
    }
}
