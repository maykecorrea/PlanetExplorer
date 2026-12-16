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
        public bool Equals(Vec2 o) => Math.Abs(X - o.X) < 1e-4f && Math.Abs(Z - o.Z) < 1e-4f;
        public override bool Equals(object obj) => obj is Vec2 v && Equals(v);
        public override int GetHashCode() => X.GetHashCode() * 397 ^ Z.GetHashCode();
        public override string ToString() => "(" + X.ToString("0.0") + ", " + Z.ToString("0.0") + ")";
    }

    public enum SquadFaction { Neutral = 0, Expedition = 1, Void = 2 }
    public enum SquadEntityKind { Unit = 0, Hero = 1, Building = 2, Resource = 3 }
    public enum SquadUnitRole { Worker, Melee, Ranged, Caster, Siege, Elite, Creep, Hero }
    /// <summary>Tipos de ataque e armadura ao estilo Warcraft 3 (tabela em <see cref="SquadCombatRules"/>).</summary>
    public enum SquadAttackType { Normal, Pierce, Siege, Magic, Chaos, Hero }
    public enum SquadArmorType { Light, Medium, Heavy, Fortified, Hero, Unarmored }
    public enum SquadUpgradeEffect { MeleeDamage, RangedDamage, UnitArmor, WorkerCarry, CasterPower }
    public enum SquadAbilityKind { Damage, AreaDamage, Heal, Rally, Stun }

    public sealed class SquadUnitDef
    {
        public string Id;
        public string NamePt;
        public string DescriptionPt;
        public SquadFaction Faction;
        public SquadUnitRole Role;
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
        public float TrainSeconds = 15f;
        public string RequiresBuilding;
        public string ModelPath;
        public float ModelHeight = 1.8f;
        public string IconKey;
        public int Level = 1;
        public int XpValue = 25;
        public int BountyMinerals;
        public int HealPower;
        public float HealCooldown = 2.5f;
        public int HealManaCost = 5;
        public bool IsRanged => AttackRange > 3f;
    }

    public sealed class SquadBuildingDef
    {
        public string Id;
        public string NamePt;
        public string DescriptionPt;
        public SquadFaction Faction;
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
        public string RequiresBuilding;
        public string[] Trains = Array.Empty<string>();
        public string[] Researches = Array.Empty<string>();
        public int AttackDamage;
        public float AttackRange;
        public float AttackCooldown = 1.2f;
        public SquadAttackType AttackType = SquadAttackType.Pierce;
        public float SightRange = 11f;
        public string ModelPath;
        public float ModelHeight = 6f;
        public string IconKey;
        public int XpValue = 80;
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

    /// <summary>Habilidade de campeão: nasce de uma skill real da classe do herói (barra de classe).</summary>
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
        public float Duration;
        public int RequiredHeroLevel = 1;
        public bool IsUltimate;
        public bool NeedsTarget => Kind == SquadAbilityKind.Damage || Kind == SquadAbilityKind.Stun;
        public bool NeedsPoint => Kind == SquadAbilityKind.AreaDamage;
    }

    public sealed class SquadHeroDef
    {
        public string HeroId;
        public string NamePt;
        public string ClassId;
        public SquadFaction Faction;
        public SquadUnitDef Body;
        public readonly List<SquadAbilityDef> Abilities = new List<SquadAbilityDef>();
    }
}
