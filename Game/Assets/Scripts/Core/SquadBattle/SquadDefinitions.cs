using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>Vetor 2D (plano XZ do mundo) sem depender da UnityEngine: o Core é puro.</summary>
    [Serializable]
    public struct Vec2 : IEquatable<Vec2>
    {
        public float X;
        public float Z;
        public Vec2(float x, float z) { X = x; Z = z; }
        public static readonly Vec2 Zero = new Vec2(0f, 0f);
        public float Length => (float)Math.Sqrt(X * X + Z * Z);
        public float SqrLength => X * X + Z * Z;
        public Vec2 Normalized { get { float l = Length; return l > 1e-5f ? new Vec2(X / l, Z / l) : Zero; } }
        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Z + b.Z);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Z - b.Z);
        public static Vec2 operator *(Vec2 a, float s) => new Vec2(a.X * s, a.Z * s);
        public static float Distance(Vec2 a, Vec2 b) => (a - b).Length;
        public static float SqrDistance(Vec2 a, Vec2 b) => (a - b).SqrLength;
        public static Vec2 Lerp(Vec2 a, Vec2 b, float t) => new Vec2(a.X + (b.X - a.X) * t, a.Z + (b.Z - a.Z) * t);
        public static Vec2 MoveTowards(Vec2 a, Vec2 b, float maxStep)
        {
            var d = b - a; float l = d.Length;
            return l <= maxStep || l < 1e-5f ? b : a + d * (maxStep / l);
        }
        public bool Equals(Vec2 o)
        {
            float ax = X == 0f ? 0f : X, az = Z == 0f ? 0f : Z;
            float bx = o.X == 0f ? 0f : o.X, bz = o.Z == 0f ? 0f : o.Z;
            return ax.Equals(bx) && az.Equals(bz);
        }
        public override bool Equals(object obj) => obj is Vec2 v && Equals(v);
        public override int GetHashCode()
        {
            float nx = X == 0f ? 0f : X;
            float nz = Z == 0f ? 0f : Z;
            return nx.GetHashCode() * 397 ^ nz.GetHashCode();
        }
        public override string ToString() => "(" + X.ToString("0.0") + ", " + Z.ToString("0.0") + ")";
    }

    public enum SquadFaction { Neutral = 0, Expedition = 1, Void = 2 }
    public enum SquadEntityKind { Unit = 0, Hero = 1, Building = 2, Resource = 3 }
    public enum SquadUnitRole { Worker, Melee, Ranged, Caster, Siege, Elite, Creep, Hero }
    /// <summary>3 ramos oficiais de tropas da Conquista Planetária + coletores e generais.</summary>
    public enum SquadTroopBranch { None = 0, GroundClass = 1, Monster = 2, AirShip = 3, Worker = 4, General = 5 }
    /// <summary>Rotas estilo LoL ligando a Base ANU à Base Arconde.</summary>
    public enum SquadLaneId { All = 0, Top = 1, Mid = 2, Bot = 3 }
    /// <summary>Módulos estruturais evoluíveis (Nv.1→Nv.5) de cada base na Conquista Planetária.</summary>
    public enum SquadStructureBranch
    {
        None = 0,
        Citadel = 1,
        Tower = 2,
        GroundBarracks = 3,
        MonsterDen = 4,
        ShipHangar = 5,
        MineRefinery = 6,
        GeneralAltar = 7,
        Forge = 8,
        SupplyPylon = 9,
        Sanctum = 10
    }
    /// <summary>Tipos de ataque e armadura ao estilo Warcraft 3 (tabela em <see cref="SquadCombatRules"/>).</summary>
    public enum SquadAttackType { Normal, Pierce, Siege, Magic, Chaos, Hero, Spell }
    public enum SquadArmorType { Light, Medium, Heavy, Fortified, Hero, Unarmored, Divine }
    public enum SquadUpgradeEffect
    {
        MeleeDamage = 0,
        RangedDamage = 1,
        UnitArmor = 2,
        WorkerCarry = 3,
        CasterPower = 4,
        AirShipDamage = 5,
        MonsterDamage = 6,
        SiegeDamage = 7,
        ShieldCapacity = 8
    }
    public enum SquadAbilityKind
    {
        Damage, AreaDamage, Heal, Rally, Stun,
        Slow, ArmorShred, Silence, Shield, Taunt, Ensnare, Reveal, Dispel,
        ManaBurn, Summon, BlinkStrike, SuicideDetonate, SiegeToggle, PoisonDoT, Stimpack,
        GravityPull
    }

    /// <summary>Camada vertical de combate RTS em 3 niveis: Solo, Ar e Orbita/Cosmica.</summary>
    [Flags]
    public enum SquadAltitudeLayer
    {
        None = 0,
        Ground = 1,
        Air = 2,
        Cosmic = 4,
    }

    /// <summary>Atributos/tags taticos ao estilo StarCraft 2 para bonus de dano, filtros e IA.</summary>
    [Flags]
    public enum SquadUnitTags
    {
        None = 0,
        Biological = 1 << 0,
        Mechanical = 1 << 1,
        Psionic = 1 << 2,
        Massive = 1 << 3,
        LightTag = 1 << 4,
        ArmoredTag = 1 << 5,
        Structure = 1 << 6,
        Heroic = 1 << 7,
        Summoned = 1 << 8,
        Detector = 1 << 9,
        Cloaked = 1 << 10,
        MagicImmune = 1 << 11,
        Suicide = 1 << 12,
        /// <summary>Tag tática reservada para transporte aéreo (atualmente usada em rótulos/filtros de UI; embarque e desembarque ainda não estão implementados na simulação).</summary>
        AirTransport = 1 << 13,
        Hover = 1 << 14,
    }

    public sealed class SquadUnitDef
    {
        public string Id;
        public string NamePt;
        public string DescriptionPt;
        public SquadFaction Faction;
        public SquadUnitRole Role;
        public SquadTroopBranch Branch = SquadTroopBranch.GroundClass;
        public string Hotkey = "";
        public int MaxHp;
        public int MaxMana;
        public float HpRegen = 0.25f;
        public float ManaRegen = 0.6f;
        public int Armor;
        public SquadArmorType ArmorType = SquadArmorType.Medium;
        public int Damage;
        public int DamageSpread = 2;
        public SquadAttackType AttackType = SquadAttackType.Normal;
        public float AttackRange = 1.6f;
        public float AttackCooldown = 1.4f;
        public float SplashRadius;
        public float MoveSpeed = 4.2f;
        public float SightRange = 12f;
        public float Radius = 0.55f;
        public int Supply = 1;
        public int CostMinerals;
        public int CostMetals;
        /// <summary>Custo em biomassa orgânica (padrão 0; unidades mecânicas, naves e estruturas permanecem em 0).</summary>
        public int CostOrganic;
        public float TrainSeconds = 15f;
        public string RequiresBuilding;
        public int RequiredStructureLevel = 1;
        public string ModelPath;
        public string FallbackModelPath;
        public float ModelHeight = 1.8f;
        public string IconKey;
        public string PortraitPath;
        public string SourceClassOrSpeciesId;
        /// <summary>Metadado que identifica Classes Únicas (<c>anu_uniq_*</c>) no catálogo da Conquista Planetária; distinto das 22 classes base e sem limite automático de treinamento na simulação.</summary>
        public bool IsUniqueHeroClass;
        public bool IsFlying;
        public float FlightAltitude;
        public SquadAltitudeLayer AltitudeLayer = SquadAltitudeLayer.Ground;
        public SquadAltitudeLayer TargetLayers = SquadAltitudeLayer.None;
        public bool CanTargetAir = true;
        public bool CanTargetGround = true;
        public int Level = 1;
        public int XpValue = 25;
        public int BountyMinerals;
        public int HealPower;
        public float HealCooldown = 2.5f;
        public int HealManaCost = 5;
        public SquadUnitTags Tags = SquadUnitTags.None;
        public int BonusDamageAmount;
        public SquadUnitTags BonusVsTags = SquadUnitTags.None;
        public bool IsDetector;
        public float DetectionRadius;
        public bool StartsCloaked;
        public float SpellResistanceFactor = 1f;
        public SquadUnitTags PreferredTargetTags = SquadUnitTags.None;
        /// <summary>Skills reais do jogo que esta tropa / monstro / nave conjura automaticamente em combate.</summary>
        public SquadAbilityDef[] UnitAbilities = Array.Empty<SquadAbilityDef>();
        public bool IsRanged => AttackRange > 3f;

        /// <summary>Resolve a camada vertical base da unidade mantendo compatibilidade com <see cref="IsFlying"/>.</summary>
        public SquadAltitudeLayer ResolveAltitudeLayer()
        {
            if (AltitudeLayer == SquadAltitudeLayer.Cosmic) return SquadAltitudeLayer.Cosmic;
            if (AltitudeLayer == SquadAltitudeLayer.Air || IsFlying) return SquadAltitudeLayer.Air;
            return SquadAltitudeLayer.Ground;
        }

        /// <summary>Resolve as camadas atingiveis (usa <see cref="TargetLayers"/> se definido; senao deriva de dominio).</summary>
        public SquadAltitudeLayer ResolveDefaultTargetLayers()
        {
            if (TargetLayers != SquadAltitudeLayer.None) return TargetLayers;
            var layers = SquadAltitudeLayer.None;
            if (CanTargetGround) layers |= SquadAltitudeLayer.Ground;
            if (CanTargetAir && (IsFlying || (Role == SquadUnitRole.Hero ? AttackRange >= 4.0f : IsRanged)))
                layers |= SquadAltitudeLayer.Air;
            if (ResolveAltitudeLayer() == SquadAltitudeLayer.Cosmic && CanTargetAir)
                layers |= SquadAltitudeLayer.Cosmic;
            return layers;
        }
    }

    public sealed class SquadBuildingDef
    {
        public string Id;
        public string NamePt;
        public string DescriptionPt;
        public SquadFaction Faction;
        public SquadStructureBranch StructureBranch = SquadStructureBranch.None;
        public int MaxUpgradeLevel = 5;
        public string Hotkey = "";
        public int MaxHp;
        public int Armor = 5;
        public int FootprintTiles = 3;
        public int CostMinerals;
        public int CostMetals;
        public float BuildSeconds = 30f;
        public int SupplyProvided;
        public bool IsMain;
        public bool IsDropoff;
        public bool RevivesHeroes;
        /// <summary>Indica se a estrutura gera ondas automáticas de rota (respeitado por <see cref="SquadLaneWaveSystem"/>; deve permanecer false em Santuários, Forjas, Pilares de Suprimento e Altares).</summary>
        public bool SpawnsAutoWaves;
        public bool CanAttackAir = true;
        public SquadAltitudeLayer TargetLayers = SquadAltitudeLayer.None;
        public string RequiresBuilding;
        public string[] Trains = Array.Empty<string>();
        public string[] Researches = Array.Empty<string>();
        public int AttackDamage;
        public float AttackRange;
        public float AttackCooldown = 1.2f;
        public float AttackSplashRadius;
        public SquadAttackType AttackType = SquadAttackType.Pierce;
        public float SightRange = 11f;
        /// <summary>Indica se a estrutura revela unidades furtivas (<see cref="SquadUnitTags.Cloaked"/>) dentro de <see cref="DetectionRadius"/> (padrão false).</summary>
        public bool IsDetector;
        /// <summary>Raio de detecção de unidades furtivas quando <see cref="IsDetector"/> é verdadeiro (padrão 0f).</summary>
        public float DetectionRadius;
        public string ModelPath;
        public string FallbackModelPath;
        public float ModelHeight = 6f;
        public string IconKey;
        public string ThumbnailPath;
        public int XpValue = 80;

        /// <summary>Resolve as camadas atingiveis pela estrutura (torres Nv.4+ ganham alcance Orbital/Cosmic).</summary>
        public SquadAltitudeLayer ResolveDefaultTargetLayers(int structureLevel = 1)
        {
            var layers = TargetLayers;
            if (layers == SquadAltitudeLayer.None)
            {
                if (AttackDamage <= 0) return SquadAltitudeLayer.None;
                layers = SquadAltitudeLayer.Ground;
                if (CanAttackAir) layers |= SquadAltitudeLayer.Air;
            }
            if (CanAttackAir && AttackDamage > 0 && structureLevel >= SquadStructureUpgradeRules.TowerAntiCosmicLevel)
                layers |= SquadAltitudeLayer.Cosmic;
            return layers;
        }
    }

    public sealed class SquadUpgradeDef
    {
        public string Id;
        public string NamePt;
        public string DescriptionPt;
        public SquadFaction Faction;
        public string Hotkey = "";
        public SquadUpgradeEffect Effect;
        public int AmountPerLevel = 1;
        public int MaxLevel = 3;
        public int CostMinerals = 100;
        public int CostMetals = 100;
        public int CostStepPerLevel = 50;
        public float ResearchSeconds = 40f;
        public string IconKey;
        public int CostMineralsAt(int nextLevel) => CostMinerals + CostStepPerLevel * Math.Max(0, nextLevel - 1);
        public int CostMetalsAt(int nextLevel) => CostMetals + CostStepPerLevel * Math.Max(0, nextLevel - 1);
    }

    /// <summary>Efeitos explícitos de habilidades SuicideDetonate (substitui heurísticas por substring).</summary>
    [Flags]
    public enum SquadSuicideEffectFlags
    {
        None = 0,
        Emp = 1 << 0,
        AcidShred = 1 << 1,
        Stun = 1 << 2,
    }

    /// <summary>Habilidade de campeão ou tropa: nasce de uma skill real do jogo (22 Classes, Únicas, Monstros ou Naves).</summary>
    public sealed class SquadAbilityDef
    {
        public string SkillId;
        public string NamePt;
        public string IconKey;
        public SquadAbilityKind Kind;
        public int ManaCost;
        public float Cooldown;
        public float Range;
        public float Radius;
        public int Power;
        /// <summary>Campo legado mantido por compatibilidade; prefira <see cref="DurationSeconds"/> em novos catálogos e leia via <see cref="GetDurationSeconds"/>.</summary>
        public float Duration;
        /// <summary>Duração oficial da habilidade em segundos. Novos chamadores devem preencher este campo (e ler via <see cref="GetDurationSeconds"/>).</summary>
        public float DurationSeconds;
        public float EffectValue;
        public int RequiredHeroLevel = 1;
        public bool IsUltimate;
        public bool AutocastEnabled = true;
        public int AutocastMinEnemies = 1;
        public float AutocastHpThreshold = 0.68f;
        public float AutocastManaReserve = 0f;
        public int AutocastPriority = 0;
        public SquadUnitTags TargetTags = SquadUnitTags.None;
        public string SummonUnitId;
        public int SummonCount = 1;
        public bool IsAura;
        public SquadUnitTags BonusVsTags = SquadUnitTags.None;
        public SquadSuicideEffectFlags SuicideEffects = SquadSuicideEffectFlags.None;
        /// <summary>Retorna <see cref="DurationSeconds"/> quando maior que zero; caso contrário recua para o campo legado <see cref="Duration"/>.</summary>
        public float GetDurationSeconds() => DurationSeconds > 0f ? DurationSeconds : Duration;
        public bool NeedsTarget =>
            Kind == SquadAbilityKind.Damage || Kind == SquadAbilityKind.Stun
            || Kind == SquadAbilityKind.Slow || Kind == SquadAbilityKind.ArmorShred
            || Kind == SquadAbilityKind.Silence || Kind == SquadAbilityKind.Ensnare
            || Kind == SquadAbilityKind.ManaBurn || Kind == SquadAbilityKind.BlinkStrike
            || Kind == SquadAbilityKind.PoisonDoT || Kind == SquadAbilityKind.GravityPull;
        public bool NeedsPoint =>
            Kind == SquadAbilityKind.AreaDamage || Kind == SquadAbilityKind.Reveal
            || Kind == SquadAbilityKind.Dispel || Kind == SquadAbilityKind.Summon;
    }

    public sealed class SquadHeroDef
    {
        public string HeroId;
        public string NamePt;
        public string TitlePt;
        public string ClassId;
        public string PortraitPath;
        public SquadFaction Faction;
        public SquadUnitDef Body;
        public readonly List<SquadAbilityDef> Abilities = new List<SquadAbilityDef>();
    }

    /// <summary>General Especial da Força Contrária (Império Arconde) invocado na Base de Criação Arconde.</summary>
    public sealed class SquadArchonGeneralDef
    {
        public string GeneralId;
        public string NamePt;
        public string TitlePt;
        public string RolePt;
        public string LorePt;
        public int MinPlanetTier = 1;
        public SquadLaneId PreferredLane = SquadLaneId.Mid;
        public string PortraitPath;
        public string ModelPath;
        public string FallbackModelPath;
        public SquadHeroDef HeroDef;
    }
}
