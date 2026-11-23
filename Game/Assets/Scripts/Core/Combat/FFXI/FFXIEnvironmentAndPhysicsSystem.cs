using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Combat.FFXI
{
    public enum ArenaTerrainZoneKind
    {
        FlatGround = 0,
        HighGroundPlateau = 1, // Terreno Alto (+2.0m..+3.5m): +Dano, +Alcance, +Acerto/Crítico/Evasão!
        AccessRamp = 2,        // Rampa suave ligando o solo ao Platô (qualquer JumpHeight consegue subir)
        LowGroundPit = 3,      // Fosso baixo (-1.0m): desvantagem vertical
        WaterPool = 4          // Poça/Riacho: corta Cheiro (Scent) e amplifica Raio (+30%)!
    }

    public sealed class ArenaTerrainZone
    {
        public string ZoneId;
        public string Label;
        public ArenaTerrainZoneKind Kind;
        public float CenterX;
        public float CenterZ;
        public float Radius;
        public bool IsBoxShape;
        public float HalfSizeX;
        public float HalfSizeZ;
        public float ElevationY;
        // Para rampas: interpola altura suavemente do início (StartX,Z,StartY) até o topo (EndX,Z,EndY)
        public float RampStartX;
        public float RampStartZ;
        public float RampStartY;
        public float RampEndX;
        public float RampEndZ;
        public float RampEndY;
        public float RampHalfWidth = 1.6f;

        public bool ContainsPoint2D(float x, float z)
        {
            if (IsBoxShape)
                return Math.Abs(x - CenterX) <= HalfSizeX && Math.Abs(z - CenterZ) <= HalfSizeZ;
            float dx = x - CenterX;
            float dz = z - CenterZ;
            return dx * dx + dz * dz <= Radius * Radius;
        }
    }

    public sealed class ArenaTerrainMap
    {
        public readonly List<ArenaTerrainZone> Zones = new List<ArenaTerrainZone>();
        public bool IsWhiteboxSandbox;

        /// <summary>
        /// Cenário Branco de Testes (Whitebox Room) com Colinas em Cubo (+1.2m, +1.8m, +3.0m, +4.5m),
        /// Rampas de acesso, Piscina d'Água e Fosso para testar Dano de Queda, Dano de Altura, Crítico/Monk e os 3 Monstros 3D!
        /// </summary>
        public static ArenaTerrainMap CreateWhiteboxCubeHillsArena()
        {
            var map = new ArenaTerrainMap { IsWhiteboxSandbox = true };

            // 1. Bloco Cubo Central (+1.2m) — degrau baixo (qualquer JumpHeight >= 1.4m sobe direto!)
            map.Zones.Add(new ArenaTerrainZone
            {
                ZoneId = "cube_hill_step", Label = "Cubo Central (+1.2m)",
                Kind = ArenaTerrainZoneKind.HighGroundPlateau,
                IsBoxShape = true, CenterX = 0.0f, CenterZ = -0.5f, HalfSizeX = 2.0f, HalfSizeZ = 2.0f, Radius = 2.2f,
                ElevationY = 1.2f
            });

            // 2. Colina Cubo Oeste (+1.8m) + Rampa Sul — testa bloqueio de JumpHeight (1.4m) e queda de 1.8m (~21.6% MaxHP)
            map.Zones.Add(new ArenaTerrainZone
            {
                ZoneId = "cube_hill_west", Label = "Colina Cubo Oeste (+1.8m)",
                Kind = ArenaTerrainZoneKind.HighGroundPlateau,
                IsBoxShape = true, CenterX = -7.0f, CenterZ = -2.0f, HalfSizeX = 3.0f, HalfSizeZ = 3.0f, Radius = 3.2f,
                ElevationY = 1.8f
            });
            map.Zones.Add(new ArenaTerrainZone
            {
                ZoneId = "ramp_cube_west", Label = "Rampa Cubo Oeste",
                Kind = ArenaTerrainZoneKind.AccessRamp,
                RampStartX = -7.0f, RampStartZ = -7.8f, RampStartY = 0f,
                RampEndX = -7.0f, RampEndZ = -4.9f, RampEndY = 1.8f, RampHalfWidth = 1.8f
            });

            // 3. Colina Cubo Leste (+3.0m) + Rampa Sul — Olho Abissal nasce aqui! Queda = 36% MaxHP + -250 TP!
            map.Zones.Add(new ArenaTerrainZone
            {
                ZoneId = "cube_hill_east", Label = "Colina Cubo Leste (+3.0m)",
                Kind = ArenaTerrainZoneKind.HighGroundPlateau,
                IsBoxShape = true, CenterX = 7.5f, CenterZ = 2.5f, HalfSizeX = 3.2f, HalfSizeZ = 3.2f, Radius = 3.4f,
                ElevationY = 3.0f
            });
            map.Zones.Add(new ArenaTerrainZone
            {
                ZoneId = "ramp_cube_east", Label = "Rampa Cubo Leste",
                Kind = ArenaTerrainZoneKind.AccessRamp,
                RampStartX = 7.5f, RampStartZ = -3.8f, RampStartY = 0f,
                RampEndX = 7.5f, RampEndZ = -0.6f, RampEndY = 3.0f, RampHalfWidth = 1.8f
            });

            // 4. Colina Cubo Pico Norte-Oeste (+4.5m) + Rampa Leste — Queda extrema = 54% MaxHP + alcance +5m!
            map.Zones.Add(new ArenaTerrainZone
            {
                ZoneId = "cube_hill_peak", Label = "Torre Cubo Alta (+4.5m)",
                Kind = ArenaTerrainZoneKind.HighGroundPlateau,
                IsBoxShape = true, CenterX = -7.5f, CenterZ = 6.5f, HalfSizeX = 2.8f, HalfSizeZ = 2.8f, Radius = 3.0f,
                ElevationY = 4.5f
            });
            map.Zones.Add(new ArenaTerrainZone
            {
                ZoneId = "ramp_cube_peak", Label = "Rampa Torre Alta",
                Kind = ArenaTerrainZoneKind.AccessRamp,
                RampStartX = -1.6f, RampStartZ = 6.5f, RampStartY = 0f,
                RampEndX = -4.7f, RampEndZ = 6.5f, RampEndY = 4.5f, RampHalfWidth = 1.6f
            });

            // 5. Piscina de Teste (Água -0.15m) — Sinergia Água + Raio (+30%)!
            map.Zones.Add(new ArenaTerrainZone
            {
                ZoneId = "whitebox_water", Label = "Piscina de Teste (+30% Raio)",
                Kind = ArenaTerrainZoneKind.WaterPool,
                IsBoxShape = true, CenterX = 2.5f, CenterZ = 3.2f, HalfSizeX = 2.3f, HalfSizeZ = 2.3f, Radius = 2.4f,
                ElevationY = -0.15f
            });

            // 6. Fosso Cubo Sul (-1.2m) — testa desvantagem de Terreno Baixo!
            map.Zones.Add(new ArenaTerrainZone
            {
                ZoneId = "whitebox_pit", Label = "Fosso Cubo Sul (-1.2m)",
                Kind = ArenaTerrainZoneKind.LowGroundPit,
                IsBoxShape = true, CenterX = 0.0f, CenterZ = -9.5f, HalfSizeX = 2.6f, HalfSizeZ = 2.4f, Radius = 2.6f,
                ElevationY = -1.2f
            });

            return map;
        }

        public static ArenaTerrainMap CreateDefaultTacticalArena()
        {
            var map = new ArenaTerrainMap();
            // Platô Elevado Oeste (+2.4m) — posição de sniper/mago com Rampa pelo Sul!
            map.Zones.Add(new ArenaTerrainZone
            {
                ZoneId = "plateau_west", Label = "Platô Cristalino Oeste (+2.4m)",
                Kind = ArenaTerrainZoneKind.HighGroundPlateau,
                CenterX = -7.5f, CenterZ = -2.0f, Radius = 3.8f, ElevationY = 2.4f
            });
            map.Zones.Add(new ArenaTerrainZone
            {
                ZoneId = "ramp_west", Label = "Rampa Oeste",
                Kind = ArenaTerrainZoneKind.AccessRamp,
                RampStartX = -7.5f, RampStartZ = -7.5f, RampStartY = 0f,
                RampEndX = -7.5f, RampEndZ = -5.2f, RampEndY = 2.4f, RampHalfWidth = 1.8f
            });

            // Platô Elevado Leste (+3.0m) — penhasco alto (+3.0m: exige Rampa ou classe de Salto Alto!)
            map.Zones.Add(new ArenaTerrainZone
            {
                ZoneId = "plateau_east", Label = "Bastião Elevado Leste (+3.0m)",
                Kind = ArenaTerrainZoneKind.HighGroundPlateau,
                CenterX = 8.0f, CenterZ = 2.5f, Radius = 3.5f, ElevationY = 3.0f
            });
            map.Zones.Add(new ArenaTerrainZone
            {
                ZoneId = "ramp_east", Label = "Rampa Leste",
                Kind = ArenaTerrainZoneKind.AccessRamp,
                RampStartX = 8.0f, RampStartZ = -3.2f, RampStartY = 0f,
                RampEndX = 8.0f, RampEndZ = -0.6f, RampEndY = 3.0f, RampHalfWidth = 1.8f
            });

            // Poça d'Água Central-Norte (corta Cheiro / Scent e amplifica Raio +30%!)
            map.Zones.Add(new ArenaTerrainZone
            {
                ZoneId = "water_center", Label = "Riacho Energético (Água: +30% Raio / Corta Cheiro)",
                Kind = ArenaTerrainZoneKind.WaterPool,
                CenterX = 0f, CenterZ = 2.5f, Radius = 3.0f, ElevationY = -0.15f
            });

            // Fosso Baixo Sul (-1.0m)
            map.Zones.Add(new ArenaTerrainZone
            {
                ZoneId = "pit_south", Label = "Depressão Sul (-1.0m)",
                Kind = ArenaTerrainZoneKind.LowGroundPit,
                CenterX = 0f, CenterZ = -9.5f, Radius = 2.8f, ElevationY = -1.0f
            });

            return map;
        }

        public float SampleElevation(float x, float z)
        {
            float best = 0f;
            bool hit = false;
            foreach (var zne in Zones)
            {
                if (zne.Kind == ArenaTerrainZoneKind.AccessRamp)
                {
                    if (TrySampleRamp(zne, x, z, out float ry))
                    {
                        if (!hit || ry > best) { best = ry; hit = true; }
                    }
                    continue;
                }

                if (zne.ContainsPoint2D(x, z))
                {
                    if (!hit || zne.ElevationY > best) { best = zne.ElevationY; hit = true; }
                }
            }
            return hit ? best : 0f;
        }

        public bool IsInWater(float x, float z)
        {
            foreach (var zne in Zones)
            {
                if (zne.Kind != ArenaTerrainZoneKind.WaterPool) continue;
                if (zne.ContainsPoint2D(x, z)) return true;
            }
            return false;
        }

        private static bool TrySampleRamp(ArenaTerrainZone r, float x, float z, out float elevation)
        {
            elevation = 0f;
            float ax = r.RampEndX - r.RampStartX;
            float az = r.RampEndZ - r.RampStartZ;
            float lenSq = ax * ax + az * az;
            if (lenSq < 0.001f) return false;

            float t = ((x - r.RampStartX) * ax + (z - r.RampStartZ) * az) / lenSq;
            if (t < -0.05f || t > 1.05f) return false;
            float clampedT = Math.Max(0f, Math.Min(1f, t));
            float projX = r.RampStartX + ax * clampedT;
            float projZ = r.RampStartZ + az * clampedT;
            float perpDist = (float)Math.Sqrt((x - projX) * (x - projX) + (z - projZ) * (z - projZ));
            if (perpDist > r.RampHalfWidth) return false;

            elevation = r.RampStartY + (r.RampEndY - r.RampStartY) * clampedT;
            return true;
        }
    }

    public enum CombatHitZone
    {
        Body = 0, // Tronco / corpo (multiplicador padrão 1.0x)
        Head = 1  // DANO NA CABEÇA (Headshot: 140%–185% randômico + -100 TP de concussão!)
    }

    public struct CombatImpactRollParams
    {
        public RelativeArc AttackArc;
        public float HeightDelta;
        public bool IsFlankingPincer;
        public bool IsRangedOrPrecision;
        public bool IsSneakBackGuaranteedCrit;
        public bool IsMonkOrMartialArtist;
        public bool IsHeavyWeapon;
        public bool IsGiantBossTarget;
        public int AttackerStr;
        public int AttackerDex;
        public int TargetVit;
        public float BonusCritChance;
        public float BonusCritDamage;
        public float BonusHeadshotChance;
        public float BonusArcMultiplier;
        public bool TargetInWater;
        public bool IsLightningAttack;
        public bool IsMagicalSpell;
    }

    public struct CombatImpactRollResult
    {
        public RelativeArc AttackArc;
        public CombatHitZone HitZone;
        public float HeightMultiplier;
        public float ArcMinMultiplier;
        public float ArcMaxMultiplier;
        public float ArcRolledMultiplier;
        public float PincerMultiplier;
        public float CritChance;
        public bool IsCritical;
        public float CritRolledMultiplier;
        public float HeadshotChance;
        public bool IsHeadshot;
        public float HeadshotRolledMultiplier;
        public float CombinedCritHeadMultiplier;
        public int HeadshotTpDrain;
        public float CriticalKnockbackMeters; // Empurrão automático de Crítico (Base 1.5m Padrão | Base 3.5m+ Monk!)
        public float WaterLightningMultiplier;
        public float TotalMultiplier;
        public string BreakdownTag;
    }

    public struct TacticalPositioningAdvantage
    {
        public float HeightDelta;               // AttackerY - TargetY (em metros)
        public RelativeArc AttackArc;           // Front / Flank / Back
        public bool IsHighGround;               // HeightDelta >= +1.0m
        public bool IsLowGround;                // HeightDelta <= -1.0m
        public bool IsFlankingPincer;           // 2+ aliados cercando o alvo em lados opostos (>= 120°)
        public bool TargetInWater;
        public bool CanMeleeReachVertically;    // |HeightDelta| <= MaxMeleeVerticalReach
        public float EffectiveRangeBonusMeters; // +1.25m por metro alto (até +5m) | -0.8m por metro baixo
        public float DamageMultiplier;          // Média esperada de Altura + Arco + Pinça (preview tático)
        public float ArcMinMultiplier;          // Faixa mínima randômica do Arco (Frente 0.90 / Lateral 1.12+ / Costas 1.30+)
        public float ArcMaxMultiplier;          // Faixa máxima randômica do Arco (Frente 1.08 / Lateral ..1.36 / Costas ..1.65)
        public float HitChanceBonus;            // +Acerto no alto / costas; -Acerto de baixo para cima
        public float CritChanceBonus;           // +Crítico no alto / costas / pinça
        public float EstimatedCritChance;       // Chance real % de Crítico nessa posição (5%..85%)
        public float EstimatedHeadshotChance;   // Chance real % de Dano na Cabeça nessa posição (2%..45%)
        public float TargetEvasionBonus;        // Defensor no terreno alto ganha esquiva real!
        public string SummaryTag;
    }

    public enum PhysicalDamageType
    {
        Slashing = 0, // Corte (Espadas, Katanas, Machados)
        Piercing = 1, // Perfuração (Lanças, Adagas, Arcos, Rifles)
        Blunt = 2     // Concussão (Punhos, Martelos, Cajados, Maças)
    }

    public enum MonsterFamilyKind
    {
        Beast = 0,
        Skeleton = 1,      // +25% Concussão (Blunt), -50% Perfuração (Piercing)
        BirdOrInsect = 2,  // +25% Perfuração (Piercing), -15% Concussão
        DragonOrWyrm = 3,  // Possui Spike Flail nas costas!
        SlimeOrAmorph = 4, // +20% Concussão / Magia, -25% Corte
        ArcaneConstruct = 5,
        Humanoid = 6
    }

    public enum ElementalWeekday
    {
        Firesday = 0,
        Earthsday = 1,
        Watersday = 2,
        Windsday = 3,
        Iceday = 4,
        Lightningday = 5,
        Lightsday = 6,
        Darksday = 7
    }

    public enum ArenaWeatherKind
    {
        Clear = 0,
        HeatWave = 1,       // +10% Fogo
        DoubleHeat = 2,     // +25% Fogo
        Rain = 3,           // +10% Água
        DoubleRain = 4,     // +25% Água
        Thunderstorm = 5,   // +10% Trovão
        DoubleThunder = 6,  // +25% Trovão
        DustStorm = 7,      // +10% Terra
        Sandstorm = 8,      // +25% Terra
        Wind = 9,           // +10% Vento
        Gale = 10,          // +25% Vento
        Snow = 11,          // +10% Gelo
        Blizzard = 12,      // +25% Gelo
        Auroras = 13,       // +10% Luz
        StellarGlare = 14,  // +25% Luz
        Gloom = 15,         // +10% Trevas
        Darkness = 16       // +25% Trevas
    }

    [Flags]
    public enum MonsterSenseFlags
    {
        None = 0,
        Sight = 1 << 0,      // Visão frontal (cone 120° — passar atrás não chama aggro!)
        Sound = 1 << 1,      // Som (detecta passos no raio, exceto com Sneak ativo)
        Magic = 1 << 2,      // Magia (detecta qualquer magia conjurada por perto)
        BloodLowHp = 1 << 3, // Sangue (mortos-vivos/predadores caçam alvos < 75% HP)
        Scent = 1 << 4       // Cheiro (persegue 2.5x mais longe a menos que cruze água)
    }

    /// <summary>
    /// Leis Físicas e Ambientais Híbridas (FFXI + FFT):
    /// - Tipos de dano físico (Slashing / Piercing / Blunt) vs Família do Monstro
    /// - Roda dos 8 Dias Elementais + Clima Simples/Duplo (até +35% ou -25% no elemento oposto)
    /// - Posicionamento real 360° (Frente / Flanco / Costas + Elevação FFT + Trick Attack atrás de aliado)
    /// - Os 5 Sentidos dos Monstros (Visão, Som, Magia, Sangue <75% HP e Cheiro/Água)
    /// </summary>
    public static class FFXIEnvironmentAndPhysicsSystem
    {
        public static float ComputePhysicalTypeMultiplier(PhysicalDamageType weaponType, MonsterFamilyKind family)
        {
            switch (family)
            {
                case MonsterFamilyKind.Skeleton:
                    if (weaponType == PhysicalDamageType.Blunt) return 1.25f;
                    if (weaponType == PhysicalDamageType.Piercing) return 0.50f;
                    return 1.0f;
                case MonsterFamilyKind.BirdOrInsect:
                    if (weaponType == PhysicalDamageType.Piercing) return 1.25f;
                    if (weaponType == PhysicalDamageType.Blunt) return 0.85f;
                    return 1.0f;
                case MonsterFamilyKind.SlimeOrAmorph:
                    if (weaponType == PhysicalDamageType.Blunt) return 1.20f;
                    if (weaponType == PhysicalDamageType.Slashing) return 0.75f;
                    return 1.0f;
                case MonsterFamilyKind.ArcaneConstruct:
                    if (weaponType == PhysicalDamageType.Blunt) return 1.15f;
                    if (weaponType == PhysicalDamageType.Piercing) return 0.85f;
                    return 1.0f;
                default:
                    return 1.0f;
            }
        }

        public static ElementType GetDayElement(ElementalWeekday day)
        {
            switch (day)
            {
                case ElementalWeekday.Firesday: return ElementType.Fire;
                case ElementalWeekday.Earthsday: return ElementType.Earth;
                case ElementalWeekday.Watersday: return ElementType.Water;
                case ElementalWeekday.Windsday: return ElementType.Wind;
                case ElementalWeekday.Iceday: return ElementType.Ice;
                case ElementalWeekday.Lightningday: return ElementType.Lightning;
                case ElementalWeekday.Lightsday: return ElementType.Light;
                case ElementalWeekday.Darksday: return ElementType.Dark;
                default: return ElementType.Physical;
            }
        }

        public static (ElementType element, bool isDouble) GetWeatherElement(ArenaWeatherKind weather)
        {
            switch (weather)
            {
                case ArenaWeatherKind.HeatWave: return (ElementType.Fire, false);
                case ArenaWeatherKind.DoubleHeat: return (ElementType.Fire, true);
                case ArenaWeatherKind.Rain: return (ElementType.Water, false);
                case ArenaWeatherKind.DoubleRain: return (ElementType.Water, true);
                case ArenaWeatherKind.Thunderstorm: return (ElementType.Lightning, false);
                case ArenaWeatherKind.DoubleThunder: return (ElementType.Lightning, true);
                case ArenaWeatherKind.DustStorm: return (ElementType.Earth, false);
                case ArenaWeatherKind.Sandstorm: return (ElementType.Earth, true);
                case ArenaWeatherKind.Wind: return (ElementType.Wind, false);
                case ArenaWeatherKind.Gale: return (ElementType.Wind, true);
                case ArenaWeatherKind.Snow: return (ElementType.Ice, false);
                case ArenaWeatherKind.Blizzard: return (ElementType.Ice, true);
                case ArenaWeatherKind.Auroras: return (ElementType.Light, false);
                case ArenaWeatherKind.StellarGlare: return (ElementType.Light, true);
                case ArenaWeatherKind.Gloom: return (ElementType.Dark, false);
                case ArenaWeatherKind.Darkness: return (ElementType.Dark, true);
                default: return (ElementType.Physical, false);
            }
        }

        public static ElementType GetOppositeElement(ElementType elem)
        {
            switch (elem)
            {
                case ElementType.Fire: return ElementType.Water;
                case ElementType.Water: return ElementType.Lightning;
                case ElementType.Lightning: return ElementType.Earth;
                case ElementType.Earth: return ElementType.Wind;
                case ElementType.Wind: return ElementType.Ice;
                case ElementType.Ice: return ElementType.Fire;
                case ElementType.Light: return ElementType.Dark;
                case ElementType.Dark: return ElementType.Light;
                default: return ElementType.Physical;
            }
        }

        /// <summary>
        /// Calcula bônus/penalidade combinada do Dia da Semana Elemental (+10% / -10%) e Clima (+10% simples / +25% duplo).
        /// </summary>
        public static float ComputeDayAndWeatherBonus(ElementType spellElement, ElementalWeekday day, ArenaWeatherKind weather)
        {
            if (spellElement == ElementType.Physical || spellElement == ElementType.Cosmic)
                return 0f;

            float bonus = 0f;
            ElementType dayEl = GetDayElement(day);
            if (spellElement == dayEl) bonus += 0.10f;
            else if (spellElement == GetOppositeElement(dayEl)) bonus -= 0.10f;

            var (wEl, isDouble) = GetWeatherElement(weather);
            if (wEl != ElementType.Physical)
            {
                float wMag = isDouble ? 0.25f : 0.10f;
                if (spellElement == wEl) bonus += wMag;
                else if (spellElement == GetOppositeElement(wEl)) bonus -= wMag;
            }
            return Math.Max(-0.25f, Math.Min(0.35f, bonus));
        }

        /// <summary>
        /// Posicionamento real 360° (Front / Flank / Back) baseado no vetor atacante->alvo e no FacingYawDeg do alvo.
        /// Convenção: Yaw 0° = +Z (Norte), 90° = +X (Leste).
        /// </summary>
        public static RelativeArc ComputeFreeRoamArc(
            float attackerX, float attackerZ,
            float targetX, float targetZ,
            float targetFacingYawDeg)
        {
            float dx = attackerX - targetX;
            float dz = attackerZ - targetZ;
            float lenSq = dx * dx + dz * dz;
            if (lenSq < 0.0001f) return RelativeArc.Front;

            float invLen = 1f / (float)Math.Sqrt(lenSq);
            float dirToAttackerX = dx * invLen;
            float dirToAttackerZ = dz * invLen;

            float rad = targetFacingYawDeg * (float)(Math.PI / 180.0);
            float forwardX = (float)Math.Sin(rad);
            float forwardZ = (float)Math.Cos(rad);

            float dot = forwardX * dirToAttackerX + forwardZ * dirToAttackerZ;
            if (dot >= 0.45f) return RelativeArc.Front;
            if (dot <= -0.45f) return RelativeArc.Back;
            return RelativeArc.Flank;
        }

        /// <summary>
        /// Verifica se o atacante está posicionado atrás de um aliado (em linha com o inimigo) para Trick Attack!
        /// </summary>
        public static bool IsBehindAllyForTrickAttack(
            float attackerX, float attackerZ,
            float allyX, float allyZ,
            float enemyX, float enemyZ,
            float maxAllyDist = 3.2f)
        {
            float dAllyX = allyX - attackerX;
            float dAllyZ = allyZ - attackerZ;
            float distAlly = (float)Math.Sqrt(dAllyX * dAllyX + dAllyZ * dAllyZ);
            if (distAlly > maxAllyDist || distAlly < 0.1f) return false;

            float dEnemyX = enemyX - allyX;
            float dEnemyZ = enemyZ - allyZ;
            float distEnemy = (float)Math.Sqrt(dEnemyX * dEnemyX + dEnemyZ * dEnemyZ);
            if (distEnemy < 0.1f) return false;

            float dot = (dAllyX / distAlly) * (dEnemyX / distEnemy) + (dAllyZ / distAlly) * (dEnemyZ / distEnemy);
            return dot >= 0.50f;
        }

        /// <summary>
        /// Avalia os 5 Sentidos dos Monstros (Visão, Som, Magia, Sangue <75% HP, Cheiro) na Arena/Exploração.
        /// </summary>
        public static (bool detected, string senseName) CheckMonsterAggroDetection(
            MonsterSenseFlags senses,
            float monsterX, float monsterZ, float monsterFacingYawDeg,
            float heroX, float heroZ,
            float heroHpFraction,
            bool heroIsSneaking,
            bool heroJustCastMagic,
            bool heroInWater,
            float senseRadius = 9.0f)
        {
            float dx = heroX - monsterX;
            float dz = heroZ - monsterZ;
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);

            // 1. Magia (raio estendido)
            if ((senses & MonsterSenseFlags.Magic) != 0 && heroJustCastMagic && dist <= senseRadius * 1.4f)
                return (true, "Magia");

            // 2. Sangue (alvos abaixo de 75% HP)
            if ((senses & MonsterSenseFlags.BloodLowHp) != 0 && heroHpFraction < 0.75f && dist <= senseRadius * 1.35f)
                return (true, "Sangue (<75% HP)");

            // 3. Visão (cone frontal 120° — passar pelas costas NÃO aciona!)
            if ((senses & MonsterSenseFlags.Sight) != 0 && dist <= senseRadius)
            {
                var arc = ComputeFreeRoamArc(heroX, heroZ, monsterX, monsterZ, monsterFacingYawDeg);
                if (arc == RelativeArc.Front)
                    return (true, "Visão");
            }

            // 4. Som (detecta em 360° se não estiver em Sneak)
            if ((senses & MonsterSenseFlags.Sound) != 0 && !heroIsSneaking && dist <= senseRadius * 0.85f)
                return (true, "Som");

            // 5. Cheiro (detecta próximo salvo se cruzar água)
            if ((senses & MonsterSenseFlags.Scent) != 0 && !heroInWater && dist <= senseRadius * 0.65f)
                return (true, "Cheiro");

            return (false, "");
        }

        /// <summary>
        /// Calcula TODAS as vantagens reais de Altura &amp; Posicionamento Estratégico (Leis do FFT na Arena Livre 360°):
        /// - Terreno Alto: +12% Dano/m (até +40%), +1.25m Alcance/m (até +5m), +10% Acerto, +8% Crítico, +12% Evasão defensiva
        /// - Terreno Baixo: -10% Dano/m (até -25%), -0.8m Alcance/m, -12% Acerto
        /// - Alcance Vertical Melee: bloqueado se desnível > 1.8m (precisa subir pela rampa ou pular!)
        /// - Arco Real 360°: Costas (+45% Dano, +25% Acerto, +18% Crítico), Flanco (+20% Dano, +10% Acerto)
        /// - Pinça Tática (2+ aliados em lados opostos >= 120°): +15% Dano e +10% Crítico!
        /// </summary>
        public static TacticalPositioningAdvantage EvaluateTacticalAdvantage(
            float attackerX, float attackerZ, float attackerY,
            float targetX, float targetZ, float targetY, float targetFacingYawDeg,
            bool isFlankingPincer,
            bool targetInWater,
            float maxMeleeVerticalReach = 1.8f)
        {
            float heightDelta = attackerY - targetY;
            var arc = ComputeFreeRoamArc(attackerX, attackerZ, targetX, targetZ, targetFacingYawDeg);

            bool high = heightDelta >= 1.0f;
            bool low = heightDelta <= -1.0f;
            bool canMeleeVert = Math.Abs(heightDelta) <= maxMeleeVerticalReach;

            // 1. Multiplicador real de Altura (+12%/m até +40%; -10%/m até -25%)
            float heightDmgMult = heightDelta >= 0f
                ? Math.Min(1.40f, 1.0f + heightDelta * 0.12f)
                : Math.Max(0.75f, 1.0f + heightDelta * 0.10f);

            // 2. Bônus/penalidade real de Alcance (+1.25m por metro acima até +5.0m; -0.8m por metro abaixo)
            float rangeBonus = heightDelta >= 0f
                ? Math.Min(5.0f, heightDelta * 1.25f)
                : Math.Max(-3.0f, heightDelta * 0.80f);

            // 3. Arco Direcional 360° (Costas +45%, Flanco +20%)
            float arcDmgMult = arc == RelativeArc.Back ? 1.45f : (arc == RelativeArc.Flank ? 1.20f : 1.0f);
            float hitBonus = arc == RelativeArc.Back ? 0.25f : (arc == RelativeArc.Flank ? 0.10f : 0f);
            float critBonus = arc == RelativeArc.Back ? 0.18f : (arc == RelativeArc.Flank ? 0.06f : 0f);

            if (high)
            {
                hitBonus += 0.10f;
                if (heightDelta >= 1.5f) critBonus += 0.08f;
            }
            else if (low)
            {
                hitBonus -= 0.12f;
            }

            // Defensor em Terreno Alto ganha Evasão real (+12%) contra quem está embaixo!
            float defenderEvadeBonus = low ? 0.12f : 0f;

            // 4. Bônus de Pinça Tática (cerco em lados opostos)
            float pincerMult = isFlankingPincer ? 1.15f : 1.0f;
            if (isFlankingPincer) critBonus += 0.10f;

            float totalDmgMult = heightDmgMult * arcDmgMult * pincerMult;
            var (arcMin, arcMax) = ComputeDirectionalBounds(arc, attackerDex: 90, bonusArcMult: 0f);
            float estCrit = ComputeCritChance(arc, heightDelta, isFlankingPincer, attackerDex: 90, targetVit: 80, bonusCritChance: 0f, sneakBackGuaranteed: false);
            float estHead = ComputeHeadshotChance(arc, heightDelta, isRangedOrPrecision: false, attackerDex: 90, bonusHeadshotChance: 0f, sneakBack: false);

            var tags = new List<string>(4);
            if (high) tags.Add($"TERRENO ALTO (+{heightDelta:0.1}m · +{rangeBonus:0.1}m Alc)");
            else if (low) tags.Add($"DESVANTAGEM ALTURA ({heightDelta:0.1}m)");
            if (arc == RelativeArc.Back) tags.Add($"COSTAS (+{(arcMin - 1f) * 100f:0}..+{(arcMax - 1f) * 100f:0}%)");
            else if (arc == RelativeArc.Flank) tags.Add($"LATERAL (+{(arcMin - 1f) * 100f:0}..+{(arcMax - 1f) * 100f:0}%)");
            if (isFlankingPincer) tags.Add("PINÇA TÁTICA (+15%)");
            if (targetInWater) tags.Add("ALVO NA ÁGUA (+30% Raio)");

            return new TacticalPositioningAdvantage
            {
                HeightDelta = heightDelta,
                AttackArc = arc,
                IsHighGround = high,
                IsLowGround = low,
                IsFlankingPincer = isFlankingPincer,
                TargetInWater = targetInWater,
                CanMeleeReachVertically = canMeleeVert,
                EffectiveRangeBonusMeters = rangeBonus,
                DamageMultiplier = totalDmgMult,
                ArcMinMultiplier = arcMin,
                ArcMaxMultiplier = arcMax,
                HitChanceBonus = hitBonus,
                CritChanceBonus = critBonus,
                EstimatedCritChance = estCrit,
                EstimatedHeadshotChance = estHead,
                TargetEvasionBonus = defenderEvadeBonus,
                SummaryTag = tags.Count > 0 ? string.Join(" · ", tags) : "Frontal (-10..+8%)"
            };
        }

        // ==================== REGRAS E BASE DE CÁLCULO RANDÔMICA: FRENTE / LATERAL / COSTAS / CRÍTICO / CABEÇA ====================
        public const float FrontMinMult = 0.90f;       // Frente: -10% a +8% (0.90x .. 1.08x)
        public const float FrontMaxMult = 1.08f;
        public const float FlankBaseMinMult = 1.12f;   // Lateral: +12% base + até +6% DEX + [0%..+18%] rand => 1.12x .. 1.36x
        public const float FlankRandSpan = 0.18f;
        public const float FlankMaxDexBonus = 0.06f;
        public const float BackBaseMinMult = 1.30f;    // Costas: +30% base + até +8% DEX + [0%..+27%] rand => 1.30x .. 1.65x
        public const float BackRandSpan = 0.27f;
        public const float BackMaxDexBonus = 0.08f;

        public const float CritMinMult = 1.35f;        // Crítico: +35% a +75% randômico (1.35x .. 1.75x) + bônus de poção/equip
        public const float CritMaxMult = 1.75f;
        public const float HeadshotMinMult = 1.40f;    // Dano na Cabeça: +40% a +85% randômico (1.40x .. 1.85x) + -100 TP!
        public const float HeadshotMaxMult = 1.85f;
        public const float CombinedCritHeadCap = 2.60f; // Teto de segurança quando Crítico + Cabeça rolam juntos!
        public const int HeadshotTpConcussion = 100;

        public const float StandardCritKnockbackBaseMeters = 1.50f; // Golpe Crítico padrão joga para trás (base 1.5m!)
        public const float MonkCritKnockbackBaseMeters = 3.50f;     // Monk / Cibermonge (Artes Marciais) joga muito mais longe (base 3.5m+!)

        public static bool IsMonkClassId(string arcanaClassId)
        {
            if (string.IsNullOrEmpty(arcanaClassId)) return false;
            return arcanaClassId.IndexOf("monge", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   arcanaClassId.IndexOf("monk", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Regra &amp; Base de Cálculo do Arremesso por Golpe Crítico (Critical Knockback):
        /// - Classe Padrão: Base 1.50m + (STR - VIT) * 0.015m [-0.30..+0.60m] + Crítico Brutal (>=1.55x: +0.35m) + Cabeça (+0.30m) + Arma Pesada (+0.25m) -> [1.20m .. 2.70m]
        /// - Monk / Cibermonge: Base 3.50m + (STR - VIT) * 0.025m [-0.40..+1.20m] + Crítico Brutal (>=1.55x: +0.60m) + Cabeça (+0.30m) -> [3.10m .. 5.50m]
        /// - Chefe Gigante (Dragão/Wyrm): reduz distância para 65% (ainda pode cair de platôs!).
        /// </summary>
        public static float ComputeCriticalKnockbackMeters(
            bool isMonk,
            int attackerStr,
            int targetVit,
            float critRolledMultiplier,
            bool isHeadshot,
            bool isHeavyWeapon,
            bool isGiantBossTarget)
        {
            int effectiveStr = attackerStr > 0 ? attackerStr : 85;
            int effectiveVit = targetVit > 0 ? targetVit : 85;
            int strDiff = effectiveStr - effectiveVit;

            float meters;
            if (isMonk)
            {
                float strTerm = Math.Max(-0.40f, Math.Min(1.20f, strDiff * 0.025f));
                float critPowerBonus = critRolledMultiplier >= 1.55f ? 0.60f : 0f;
                float headBonus = isHeadshot ? 0.30f : 0f;
                meters = Math.Max(3.10f, Math.Min(5.50f, MonkCritKnockbackBaseMeters + strTerm + critPowerBonus + headBonus));
            }
            else
            {
                float strTerm = Math.Max(-0.30f, Math.Min(0.60f, strDiff * 0.015f));
                float critPowerBonus = critRolledMultiplier >= 1.55f ? 0.35f : 0f;
                float headBonus = isHeadshot ? 0.30f : 0f;
                float heavyBonus = isHeavyWeapon ? 0.25f : 0f;
                meters = Math.Max(1.20f, Math.Min(2.70f, StandardCritKnockbackBaseMeters + strTerm + critPowerBonus + headBonus + heavyBonus));
            }

            if (isGiantBossTarget)
                meters *= 0.65f;

            return (float)Math.Round(meters, 2);
        }

        /// <summary>
        /// Base de cálculo dos limites randômicos de Dano de Frente, Lateral (Flanco) e Traseiro (Costas).
        /// </summary>
        public static (float minMult, float maxMult) ComputeDirectionalBounds(RelativeArc arc, int attackerDex, float bonusArcMult = 0f)
        {
            float dexExcess = Math.Max(0f, attackerDex - 50f);
            switch (arc)
            {
                case RelativeArc.Back:
                {
                    float dexBonus = Math.Min(BackMaxDexBonus, dexExcess * 0.0010f);
                    float min = BackBaseMinMult + dexBonus + Math.Max(0f, bonusArcMult);
                    return (min, min + BackRandSpan);
                }
                case RelativeArc.Flank:
                {
                    float dexBonus = Math.Min(FlankMaxDexBonus, dexExcess * 0.0008f);
                    float min = FlankBaseMinMult + dexBonus + Math.Max(0f, bonusArcMult);
                    return (min, min + FlankRandSpan);
                }
                default:
                    return (FrontMinMult, FrontMaxMult);
            }
        }

        /// <summary>
        /// Regra oficial da Chance de Crítico (%):
        /// Base 6% + (DEX - AlvoVIT)/4 * 0.4% (até +12%) + Arco (Lateral +8% / Costas +18%) + Altura (+8% >=1.5m / -4% <=-1m) + Pinça (+10%) + Buffs.
        /// Travada em [5% .. 85%] (ou 100% em Sneak Attack nas costas).
        /// </summary>
        public static float ComputeCritChance(
            RelativeArc arc,
            float heightDelta,
            bool isFlankingPincer,
            int attackerDex,
            int targetVit,
            float bonusCritChance,
            bool sneakBackGuaranteed)
        {
            if (sneakBackGuaranteed && arc == RelativeArc.Back)
                return 1.0f;

            float dexFactor = Math.Max(-0.04f, Math.Min(0.12f, ((attackerDex - targetVit) * 0.25f) * 0.004f));
            float arcBonus = arc == RelativeArc.Back ? 0.18f : (arc == RelativeArc.Flank ? 0.08f : 0f);
            float heightBonus = heightDelta >= 1.5f ? 0.08f : (heightDelta <= -1.0f ? -0.04f : 0f);
            float pincerBonus = isFlankingPincer ? 0.10f : 0f;

            float raw = 0.06f + dexFactor + arcBonus + heightBonus + pincerBonus + bonusCritChance;
            return Math.Max(0.05f, Math.Min(0.85f, raw));
        }

        /// <summary>
        /// Regra oficial da Chance de Dano na Cabeça / Headshot (%):
        /// Base 5% + Ranged/Precisão (+7%) + Altura (+6%/m alto até +18%; -3%/m baixo) + Arco (Lateral +3% / Costas +6%) + Precisão DEX (até +8%) + Buffs.
        /// Travada em [2% .. 45%] (ou até 60% com Sneak Attack nas costas!).
        /// </summary>
        public static float ComputeHeadshotChance(
            RelativeArc arc,
            float heightDelta,
            bool isRangedOrPrecision,
            int attackerDex,
            float bonusHeadshotChance,
            bool sneakBack)
        {
            float rangedBonus = isRangedOrPrecision ? 0.07f : 0f;
            float heightBonus = heightDelta >= 0f
                ? Math.Min(0.18f, heightDelta * 0.06f)
                : Math.Max(-0.10f, heightDelta * 0.03f);
            float arcBonus = arc == RelativeArc.Back ? 0.06f : (arc == RelativeArc.Flank ? 0.03f : 0f);
            float dexBonus = Math.Max(0f, Math.Min(0.08f, (attackerDex - 60f) * 0.0012f));
            float sneakBonus = (sneakBack && arc == RelativeArc.Back) ? 0.15f : 0f;

            float maxCap = (sneakBack && arc == RelativeArc.Back) ? 0.60f : 0.45f;
            float raw = 0.05f + rangedBonus + heightBonus + arcBonus + dexBonus + bonusHeadshotChance + sneakBonus;
            return Math.Max(0.02f, Math.Min(maxCap, raw));
        }

        /// <summary>
        /// Executa a rolagem randômica completa e auditável de:
        /// (1) Altura, (2) Dano de Frente / Lateral / Traseiro (%), (3) Pinça Tática,
        /// (4) Critical Hit (chance % + multiplicador 135%–175% randômico) e
        /// (5) Dano na Cabeça / Headshot (chance % + multiplicador 140%–185% randômico + -100 TP, com hard cap 2.60x se acumular com Crítico!).
        /// </summary>
        public static CombatImpactRollResult RollCombatImpact(CombatImpactRollParams p, Random rng)
        {
            float NextRoll() => rng != null ? (float)rng.NextDouble() : 0.5f;

            // 1. Altura (físico: +12%/m até +40%, -10%/m até -25% | mágico: +8%/m até +30%, -8%/m até -20%)
            float heightMult;
            if (p.IsMagicalSpell)
            {
                heightMult = Math.Max(0.80f, Math.Min(1.30f, 1.0f + p.HeightDelta * 0.08f));
            }
            else
            {
                heightMult = p.HeightDelta >= 0f
                    ? Math.Min(1.40f, 1.0f + p.HeightDelta * 0.12f)
                    : Math.Max(0.75f, 1.0f + p.HeightDelta * 0.10f);
            }

            // 2. Dano Direcional Randômico (Frente 90–108% | Lateral 112–136% | Costas 130–165%)
            var (arcMin, arcMax) = ComputeDirectionalBounds(p.AttackArc, p.AttackerDex, p.BonusArcMultiplier);
            float arcRolled = arcMin + (arcMax - arcMin) * NextRoll();

            // 3. Pinça Tática (+15%)
            float pincerMult = p.IsFlankingPincer ? 1.15f : 1.0f;

            // 4. Critical Hit (Chance % pela regra + Multiplicador Randômico 135%–175% + bônus de poção!)
            float critChance = ComputeCritChance(
                p.AttackArc, p.HeightDelta, p.IsFlankingPincer,
                p.AttackerDex, p.TargetVit, p.BonusCritChance, p.IsSneakBackGuaranteedCrit);
            bool isCrit = p.IsSneakBackGuaranteedCrit && p.AttackArc == RelativeArc.Back
                ? true
                : (NextRoll() < critChance);
            float critMult = isCrit
                ? (CritMinMult + (CritMaxMult - CritMinMult) * NextRoll() + Math.Max(0f, p.BonusCritDamage))
                : 1.0f;

            // 5. Dano na Cabeça / Headshot (Chance % pela regra + Multiplicador Randômico 140%–185% + -100 TP!)
            float headshotChance = ComputeHeadshotChance(
                p.AttackArc, p.HeightDelta, p.IsRangedOrPrecision,
                p.AttackerDex, p.BonusHeadshotChance, p.IsSneakBackGuaranteedCrit);
            bool isHeadshot = NextRoll() < headshotChance;
            float headMult = isHeadshot
                ? (HeadshotMinMult + (HeadshotMaxMult - HeadshotMinMult) * NextRoll())
                : 1.0f;

            // Combinação Crítico × Cabeça respeita teto de segurança (Hard Cap 2.60x + bônus de poção)
            float effectiveCap = CombinedCritHeadCap + Math.Max(0f, p.BonusCritDamage);
            float combinedCritHead = Math.Min(effectiveCap, critMult * headMult);

            // 6. Sinergia Água + Raio (+30%) + Empurrão por Golpe Crítico (1.5m Padrão | 3.5m+ Monk!)
            float waterMult = (p.IsLightningAttack && p.TargetInWater) ? 1.30f : 1.0f;
            float critKnockbackMeters = (isCrit && !p.IsMagicalSpell)
                ? ComputeCriticalKnockbackMeters(
                    p.IsMonkOrMartialArtist,
                    p.AttackerStr,
                    p.TargetVit,
                    critMult,
                    isHeadshot,
                    p.IsHeavyWeapon,
                    p.IsGiantBossTarget)
                : 0f;

            float totalMult = heightMult * arcRolled * pincerMult * combinedCritHead * waterMult;

            // Tag clara de auditoria do golpe
            var parts = new List<string>(6);
            string arcName = p.AttackArc == RelativeArc.Back ? "COSTAS" : (p.AttackArc == RelativeArc.Flank ? "LATERAL" : "FRENTE");
            int arcPct = (int)Math.Round((arcRolled - 1f) * 100f);
            parts.Add($"{arcName} {(arcPct >= 0 ? "+" : "")}{arcPct}%");
            if (p.HeightDelta >= 1.0f) parts.Add($"ALTO +{(int)Math.Round((heightMult - 1f) * 100f)}%");
            else if (p.HeightDelta <= -1.0f) parts.Add($"BAIXO {(int)Math.Round((heightMult - 1f) * 100f)}%");
            if (p.IsFlankingPincer) parts.Add("PINÇA +15%");
            if (isHeadshot && isCrit) parts.Add($"🎯💀 CRÍTICO NA CABEÇA ({combinedCritHead:0.00}x · -{HeadshotTpConcussion} TP!)");
            else if (isHeadshot) parts.Add($"🎯 CABEÇA +{(int)Math.Round((headMult - 1f) * 100f)}% (-{HeadshotTpConcussion} TP!)");
            else if (isCrit) parts.Add($"★ CRÍTICO +{(int)Math.Round((critMult - 1f) * 100f)}%");
            if (critKnockbackMeters > 0.01f)
                parts.Add(p.IsMonkOrMartialArtist ? $"🥋 MONK ARREMESSO {critKnockbackMeters:0.1}m!" : $"💥 ARREMESSO {critKnockbackMeters:0.1}m!");
            if (waterMult > 1.01f) parts.Add("⚡ ÁGUA+RAIO +30%");

            return new CombatImpactRollResult
            {
                AttackArc = p.AttackArc,
                HitZone = isHeadshot ? CombatHitZone.Head : CombatHitZone.Body,
                HeightMultiplier = heightMult,
                ArcMinMultiplier = arcMin,
                ArcMaxMultiplier = arcMax,
                ArcRolledMultiplier = arcRolled,
                PincerMultiplier = pincerMult,
                CritChance = critChance,
                IsCritical = isCrit,
                CritRolledMultiplier = critMult,
                HeadshotChance = headshotChance,
                IsHeadshot = isHeadshot,
                HeadshotRolledMultiplier = headMult,
                CombinedCritHeadMultiplier = combinedCritHead,
                HeadshotTpDrain = isHeadshot ? HeadshotTpConcussion : 0,
                CriticalKnockbackMeters = critKnockbackMeters,
                WaterLightningMultiplier = waterMult,
                TotalMultiplier = totalMult,
                BreakdownTag = string.Join(" · ", parts)
            };
        }

        /// <summary>
        /// Verifica se há outro aliado posicionado do lado oposto do alvo (ângulo >= 120°) formando Pinça Tática!
        /// </summary>
        public static bool IsFlankingPincerFormed(
            float attackerX, float attackerZ,
            float targetX, float targetZ,
            IEnumerable<(float x, float z)> otherAlliesNearTarget,
            float maxPincerRadius = 4.5f)
        {
            float ax = attackerX - targetX;
            float az = attackerZ - targetZ;
            float aLen = (float)Math.Sqrt(ax * ax + az * az);
            if (aLen < 0.05f || otherAlliesNearTarget == null) return false;
            ax /= aLen; az /= aLen;

            foreach (var ally in otherAlliesNearTarget)
            {
                float bx = ally.x - targetX;
                float bz = ally.z - targetZ;
                float bLen = (float)Math.Sqrt(bx * bx + bz * bz);
                if (bLen < 0.05f || bLen > maxPincerRadius) continue;
                float dot = ax * (bx / bLen) + az * (bz / bLen);
                // cos(120°) = -0.5 -> aliados estão em lados opostos do inimigo!
                if (dot <= -0.50f) return true;
            }
            return false;
        }
    }
}
