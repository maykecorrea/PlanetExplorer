using System;
using System.Globalization;
using System.Text;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Arquétipo biológico / físico do fluido interno de cada inimigo em Planet Discover:
    /// - <see cref="HumanoidOrganic"/>: Humanoides, soldados e bestas orgânicas — sangue vermelho arterial realista.
    /// - <see cref="MechanicalRobot"/>: Robôs, drones, mecas e autômatos — líquido azul elétrico/hidráulico + faíscas na morte.
    /// - <see cref="CrystalAndAlien"/>: Cristais, aracnídeos, slimes, caranguejos cósmicos e flora/alien — sangue verde fluorescente HDR.
    /// </summary>
    public enum EnemyBloodArchetype
    {
        HumanoidOrganic = 0,
        MechanicalRobot = 1,
        CrystalAndAlien = 2
    }

    /// <summary>Cor linear/sRGB pura (sem dependência de UnityEngine) para paletas de fluidos e faíscas.</summary>
    public readonly struct FluidColorRgba
    {
        public readonly float R;
        public readonly float G;
        public readonly float B;
        public readonly float A;

        public FluidColorRgba(float r, float g, float b, float a = 1f)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }
    }

    /// <summary>Paleta completa de cores, emissivo HDR, viscosidade e faíscas para um arquétipo de fluido inimigo.</summary>
    public readonly struct EnemyFluidPalette
    {
        public readonly EnemyBloodArchetype Archetype;
        public readonly FluidColorRgba PuddleCoreColor;
        public readonly FluidColorRgba PuddleEdgeColor;
        public readonly FluidColorRgba DropletBrightColor;
        public readonly FluidColorRgba DropletDarkColor;
        public readonly FluidColorRgba MistColor;
        public readonly FluidColorRgba EmissionColor;
        public readonly float EmissionStrength;
        public readonly float Wetness;
        public readonly float SpreadSpeedMultiplier;
        public readonly bool EmitsDeathSparks;
        public readonly FluidColorRgba SparkCoreColor;
        public readonly FluidColorRgba SparkOuterColor;
        public readonly FluidColorRgba FlashLightColor;
        public readonly float FlashLightIntensity;

        public EnemyFluidPalette(
            EnemyBloodArchetype archetype,
            FluidColorRgba puddleCoreColor,
            FluidColorRgba puddleEdgeColor,
            FluidColorRgba dropletBrightColor,
            FluidColorRgba dropletDarkColor,
            FluidColorRgba mistColor,
            FluidColorRgba emissionColor,
            float emissionStrength,
            float wetness,
            float spreadSpeedMultiplier,
            bool emitsDeathSparks,
            FluidColorRgba sparkCoreColor,
            FluidColorRgba sparkOuterColor,
            FluidColorRgba flashLightColor,
            float flashLightIntensity)
        {
            Archetype = archetype;
            PuddleCoreColor = puddleCoreColor;
            PuddleEdgeColor = puddleEdgeColor;
            DropletBrightColor = dropletBrightColor;
            DropletDarkColor = dropletDarkColor;
            MistColor = mistColor;
            EmissionColor = emissionColor;
            EmissionStrength = emissionStrength;
            Wetness = wetness;
            SpreadSpeedMultiplier = spreadSpeedMultiplier;
            EmitsDeathSparks = emitsDeathSparks;
            SparkCoreColor = sparkCoreColor;
            SparkOuterColor = sparkOuterColor;
            FlashLightColor = flashLightColor;
            FlashLightIntensity = flashLightIntensity;
        }
    }

    /// <summary>Especificação determinística de uma poça/respingo de chão calculada pela balística da explosão interna.</summary>
    public readonly struct PlannedFluidPuddle
    {
        public readonly float OffsetX;
        public readonly float OffsetZ;
        public readonly float LandingDelaySeconds;
        public readonly float StartRadiusMeters;
        public readonly float FinalRadiusMeters;
        public readonly float SpreadDurationSeconds;
        public readonly float HoldDurationSeconds;
        public readonly float DissolveDurationSeconds;
        public readonly float YawDegrees;
        public readonly float CreepDirX;
        public readonly float CreepDirZ;
        public readonly float CreepDistanceUv;
        public readonly int TextureVariant;
        public readonly bool IsMainCorePool;

        public PlannedFluidPuddle(
            float offsetX,
            float offsetZ,
            float landingDelaySeconds,
            float startRadiusMeters,
            float finalRadiusMeters,
            float spreadDurationSeconds,
            float holdDurationSeconds,
            float dissolveDurationSeconds,
            float yawDegrees,
            float creepDirX,
            float creepDirZ,
            float creepDistanceUv,
            int textureVariant,
            bool isMainCorePool)
        {
            OffsetX = offsetX;
            OffsetZ = offsetZ;
            LandingDelaySeconds = landingDelaySeconds;
            StartRadiusMeters = startRadiusMeters;
            FinalRadiusMeters = finalRadiusMeters;
            SpreadDurationSeconds = spreadDurationSeconds;
            HoldDurationSeconds = holdDurationSeconds;
            DissolveDurationSeconds = dissolveDurationSeconds;
            YawDegrees = yawDegrees;
            CreepDirX = creepDirX;
            CreepDirZ = creepDirZ;
            CreepDistanceUv = creepDistanceUv;
            TextureVariant = textureVariant;
            IsMainCorePool = isMainCorePool;
        }

        public float TotalLifetimeSeconds =>
            LandingDelaySeconds + SpreadDurationSeconds + HoldDurationSeconds + DissolveDurationSeconds;
    }

    /// <summary>Plano completo da coreografia física da explosão de fluido (erupção interna → queda balística → escorrimento → evaporação).</summary>
    public sealed class EnemyFluidBurstPlan
    {
        public EnemyBloodArchetype Archetype;
        public EnemyFluidPalette Palette;
        public float OriginHeightOffsetMeters;
        public int DropletParticleCount;
        public int MistParticleCount;
        public int RobotSparkCount;
        public int RobotArcCount;
        public float DropletSpeedMin;
        public float DropletSpeedMax;
        public float GravityMetersPerSecondSq;
        public PlannedFluidPuddle[] Puddles;
    }

    /// <summary>
    /// Regras puras C# (zero UnityEngine) do Sistema AAA de Sangue / Fluido Interno e Faíscas dos Inimigos.
    /// Garante:
    /// 1) Classificação determinística de 100% dos monstros e chefes em 3 arquétipos (Humanoide Vermelho, Robô Azul+Faíscas, Cristal/Alien Verde Fluorescente);
    /// 2) Balística real de queda (<c>y(t) = y0 + vy*t - 0.5*g*t²</c>) sincronizando gotas aéreas com o instante exato em que cada poça surge no chão;
    /// 3) Escorrimento viscoso (<c>Spread</c>) e evaporação orgânica das bordas para o centro (<c>Dissolve</c>) até sumir completamente.
    /// </summary>
    public static class EnemyBloodFluidRules
    {
        public const float DefaultGravityMetersPerSecondSq = 20.5f;
        public const float TorsoHeightRatio = 0.54f;

        // Palavras-chave normalizadas (sem acentos, minúsculas) — ordem avaliada com precedência explícita!
        private static readonly string[] MechanicalRobotTokens =
        {
            "mecha", "robo", "robot", "drone", "automato", "automa",
            "mechanical", "mecanica", "mecanico", "cyborg", "cibern",
            "android", "turret", "torreta", "construto", "construct",
            "sentinela_elite", "sentinelaelitedeanu", "sentinelaprisma", "prism_architect",
            "sentinela_prismatica", "sentinela prismatica", "omega_sentinel", "sentinela_omega",
            "sentinela omega", "relojoeiro", "relojoaria", "slag_hound", "escória industrial",
            "escoria industrial", "smog_drone", "chrono_golem", "destrocos estelares",
            "void_dreadnought", "leviata-casco", "leviata casco", "biomecanico"
        };

        private static readonly string[] HumanoidOrganicTokens =
        {
            "scout", "batedor", "trooper", "soldado", "soldier", "raider", "corsario",
            "knight", "cavaleiro", "inquisitor", "inquisidor", "paladin", "paladino",
            "warden", "guardiao umbral", "umbral_warden", "herald", "arauto",
            "malakor", "iron_general", "kargos", "human", "humanoid", "bandit",
            "pirata", "guerreiro", "warrior", "wolf", "lobo", "lava_wolf", "horda"
        };

        private static readonly string[] CrystalAndAlienTokens =
        {
            "cristal", "crystal", "slime", "glob", "aracnideo", "arachnid", "spider", "aranha",
            "matriarca", "crab", "caranguejo", "scarab", "escaravelho", "devorador",
            "serpent", "serpente", "vidro", "glass", "broto", "tronco", "arvore", "tree",
            "flor", "esporo", "spore", "micelio", "shroom", "fungo", "planta", "bloom",
            "bio_sovereign", "bioluminescente", "genesis", "nodulo", "vital_node",
            "besouro", "beetle", "escorpiao", "scorpion", "void", "vazio", "olho", "eye",
            "abissal", "abyss", "fossa", "criaturadafossa", "espectro", "wraith", "reaper",
            "ceifador", "tecelao", "tide_weaver", "magma", "pedra", "stone", "colosso",
            "obsidian", "obsidiana", "basalto", "elemental", "seraph", "serafim",
            "anomalia", "sphinx", "esfinge", "wyvern", "serpe", "titan", "tita",
            "leviata", "hydra", "hidra", "vael", "alien", "xeno", "venom", "veneno"
        };

        /// <summary>
        /// Classifica qualquer inimigo/chefe pelo <paramref name="speciesId"/>, <paramref name="displayName"/>
        /// e opcionalmente <paramref name="assetOrObjectName"/> (ex.: nome do prefab ou VaelMoraMobKind).
        /// </summary>
        public static EnemyBloodArchetype ClassifyEnemy(
            string speciesId,
            string displayName = null,
            string assetOrObjectName = null)
        {
            string combined = NormalizeForMatch(speciesId, displayName, assetOrObjectName);
            if (string.IsNullOrEmpty(combined))
                return EnemyBloodArchetype.HumanoidOrganic;

            // 1. Exceções nominais exatas onde termos de cristal e sentinela/mecha poderiam colidir:
            if (combined.Contains("mecha_flamingo") || combined.Contains("mecha_frog") ||
                combined.Contains("mecha_raccoon") || combined.Contains("mecha_bee") ||
                combined.Contains("mechanical_dragon") || combined.Contains("hidra mecanica"))
                return EnemyBloodArchetype.MechanicalRobot;

            if (combined.Contains("sentineladecristal") || combined.Contains("sentinela de cristal") ||
                combined.Contains("guardiaocristal") || combined.Contains("crystalguardian") ||
                combined.Contains("crystal_guardian") || combined.Contains("vaelmora_crystal"))
                return EnemyBloodArchetype.CrystalAndAlien;

            // 2. Robôs, drones, mecas, autômatos e sentinelas mecânicas -> Líquido Azul + Faíscas!
            if (ContainsAny(combined, MechanicalRobotTokens))
                return EnemyBloodArchetype.MechanicalRobot;

            // 3. Humanoides explícitos que tenham adjetivo "abissal" ou "eclipse" (ex.: Paladino Abissal, Guardião Umbral, Cavaleiro Oco)
            if (combined.Contains("paladin") || combined.Contains("paladino") ||
                combined.Contains("knight") || combined.Contains("cavaleiro") ||
                combined.Contains("inquisitor") || combined.Contains("inquisidor") ||
                combined.Contains("umbral_warden") || combined.Contains("guardiao umbral") ||
                combined.Contains("twilight_herald") || combined.Contains("malakor") ||
                combined.Contains("iron_general") || combined.Contains("kargos") ||
                combined.Contains("rail_trooper") || combined.Contains("corsair") || combined.Contains("corsario") ||
                combined.Contains("scout") || combined.Contains("batedor") ||
                combined.Contains("lava_wolf") || combined.Contains("lobo"))
            {
                // Exceto TreeSoldier / Soldado de Vidro da Árvore Ancestral de Vael-Mora (feito de vidro/cristal!)
                if (combined.Contains("vidro") || combined.Contains("glass") || combined.Contains("treesoldier"))
                    return EnemyBloodArchetype.CrystalAndAlien;
                return EnemyBloodArchetype.HumanoidOrganic;
            }

            // 4. Cristais, aracnídeos, slimes, caranguejos, flora, criaturas cósmicas/abissais -> Sangue Verde Fluorescente!
            if (ContainsAny(combined, CrystalAndAlienTokens))
                return EnemyBloodArchetype.CrystalAndAlien;

            // 5. Demais humanoides / orgânicos (incluindo fallback seguro) -> Sangue Vermelho Realista!
            if (ContainsAny(combined, HumanoidOrganicTokens))
                return EnemyBloodArchetype.HumanoidOrganic;

            return EnemyBloodArchetype.HumanoidOrganic;
        }

        /// <summary>Retorna a paleta visual AAA calibrada para o arquétipo informado.</summary>
        public static EnemyFluidPalette GetPalette(EnemyBloodArchetype archetype)
        {
            switch (archetype)
            {
                case EnemyBloodArchetype.MechanicalRobot:
                    // Fluido hidráulico / plasma azul elétrico + explosão intensa de faíscas incandescentes!
                    return new EnemyFluidPalette(
                        archetype: EnemyBloodArchetype.MechanicalRobot,
                        puddleCoreColor: new FluidColorRgba(0.015f, 0.16f, 0.62f, 0.97f),
                        puddleEdgeColor: new FluidColorRgba(0.08f, 0.56f, 1.00f, 0.90f),
                        dropletBrightColor: new FluidColorRgba(0.22f, 0.78f, 1.00f, 0.97f),
                        dropletDarkColor: new FluidColorRgba(0.02f, 0.16f, 0.58f, 0.94f),
                        mistColor: new FluidColorRgba(0.14f, 0.60f, 1.00f, 0.64f),
                        emissionColor: new FluidColorRgba(0.12f, 0.68f, 1.00f, 1.00f),
                        emissionStrength: 1.15f,
                        wetness: 1.45f,
                        spreadSpeedMultiplier: 1.15f,
                        emitsDeathSparks: true,
                        sparkCoreColor: new FluidColorRgba(1.00f, 0.96f, 0.78f, 1.00f),
                        sparkOuterColor: new FluidColorRgba(0.32f, 0.84f, 1.00f, 1.00f),
                        flashLightColor: new FluidColorRgba(0.22f, 0.74f, 1.00f, 1.00f),
                        flashLightIntensity: 13.5f);

                case EnemyBloodArchetype.CrystalAndAlien:
                    // Sangue verde fluorescente bioluminescente HDR (cristais, aracnídeos, slimes, monstros cósmicos)!
                    return new EnemyFluidPalette(
                        archetype: EnemyBloodArchetype.CrystalAndAlien,
                        puddleCoreColor: new FluidColorRgba(0.015f, 0.36f, 0.08f, 0.96f),
                        puddleEdgeColor: new FluidColorRgba(0.14f, 0.94f, 0.24f, 0.90f),
                        dropletBrightColor: new FluidColorRgba(0.24f, 1.00f, 0.34f, 0.98f),
                        dropletDarkColor: new FluidColorRgba(0.02f, 0.36f, 0.08f, 0.94f),
                        mistColor: new FluidColorRgba(0.16f, 0.98f, 0.30f, 0.66f),
                        emissionColor: new FluidColorRgba(0.18f, 1.00f, 0.30f, 1.00f),
                        emissionStrength: 2.15f,
                        wetness: 1.40f,
                        spreadSpeedMultiplier: 0.92f,
                        emitsDeathSparks: false,
                        sparkCoreColor: new FluidColorRgba(0.75f, 1.00f, 0.68f, 1.00f),
                        sparkOuterColor: new FluidColorRgba(0.14f, 1.00f, 0.32f, 1.00f),
                        flashLightColor: new FluidColorRgba(0.20f, 1.00f, 0.34f, 1.00f),
                        flashLightIntensity: 10.5f);

                default:
                    // Sangue vermelho arterial realista AAA (escuro e brilhante no centro, carmesim vivo nas bordas finas)
                    return new EnemyFluidPalette(
                        archetype: EnemyBloodArchetype.HumanoidOrganic,
                        puddleCoreColor: new FluidColorRgba(0.22f, 0.003f, 0.005f, 0.98f),
                        puddleEdgeColor: new FluidColorRgba(0.56f, 0.014f, 0.018f, 0.92f),
                        dropletBrightColor: new FluidColorRgba(0.68f, 0.018f, 0.024f, 0.98f),
                        dropletDarkColor: new FluidColorRgba(0.18f, 0.003f, 0.005f, 0.95f),
                        mistColor: new FluidColorRgba(0.48f, 0.014f, 0.018f, 0.56f),
                        emissionColor: new FluidColorRgba(0.32f, 0.008f, 0.010f, 1.00f),
                        emissionStrength: 0.03f,
                        wetness: 1.55f,
                        spreadSpeedMultiplier: 1.00f,
                        emitsDeathSparks: false,
                        sparkCoreColor: new FluidColorRgba(0.90f, 0.25f, 0.18f, 1.00f),
                        sparkOuterColor: new FluidColorRgba(0.55f, 0.04f, 0.05f, 1.00f),
                        flashLightColor: new FluidColorRgba(0.65f, 0.04f, 0.04f, 1.00f),
                        flashLightIntensity: 4.0f);
            }
        }

        /// <summary>
        /// Calcula o tempo balístico exato (segundos) para uma gota disparada de altura <paramref name="startHeightMeters"/>
        /// com velocidade vertical inicial <paramref name="initialVy"/> atingir o solo (<c>y = 0</c>) sob gravidade <paramref name="gravity"/>.
        /// </summary>
        public static float ComputeBallisticFlightTime(float startHeightMeters, float initialVy, float gravity = DefaultGravityMetersPerSecondSq)
        {
            float h = Math.Max(0.05f, startHeightMeters);
            float g = Math.Max(1.0f, gravity);
            float disc = initialVy * initialVy + 2f * g * h;
            float t = (initialVy + (float)Math.Sqrt(disc)) / g;
            return Math.Max(0.08f, Math.Min(1.25f, t));
        }

        /// <summary>
        /// Curva viscosa de escorrimento no chão (<c>0 → 1</c>): rápida no impacto inicial e desacelera suavemente
        /// conforme a tensão superficial do fluido vence a inércia.
        /// </summary>
        public static float EvaluateViscousSpread(float normalizedTime01)
        {
            float t = Clamp01(normalizedTime01);
            float inv = 1f - t;
            return 1f - inv * inv * inv; // cubic ease-out: rápido no splash, desliza devagar até assentar
        }

        /// <summary>
        /// Curva suave de evaporação / desaparecimento das bordas para o centro (<c>0 → 1</c>).
        /// </summary>
        public static float EvaluateDissolveCurve(float normalizedTime01)
        {
            float t = Clamp01(normalizedTime01);
            return t * t * (3f - 2f * t); // smoothstep orgânico
        }

        /// <summary>
        /// Gera o plano completo determinístico de explosão interna + queda balística + poças escorrendo no chão + evaporação.
        /// </summary>
        public static EnemyFluidBurstPlan BuildDeathExplosionPlan(
            EnemyBloodArchetype archetype,
            float bodyHeightMeters,
            bool isBoss,
            bool isElite,
            float hitDirX,
            float hitDirZ,
            int seed)
        {
            var palette = GetPalette(archetype);
            float clampedH = Math.Max(0.9f, Math.Min(8.5f, bodyHeightMeters));
            float originH = Math.Max(0.55f, Math.Min(3.4f, clampedH * TorsoHeightRatio));
            float scaleMult = isBoss ? 1.85f : (isElite ? 1.32f : 1.0f);

            // Normaliza direção do golpe (usada para lançar respingos extras na direção do impacto)
            float hLen = (float)Math.Sqrt(hitDirX * hitDirX + hitDirZ * hitDirZ);
            float dirX = hLen > 0.001f ? hitDirX / hLen : 0f;
            float dirZ = hLen > 0.001f ? hitDirZ / hLen : 1f;

            int satelliteCount = isBoss ? 9 : (isElite ? 6 : 4);
            var puddles = new PlannedFluidPuddle[1 + satelliteCount];

            // 1. Poça principal bem abaixo do corpo que explode e escorre amplamente no chão
            float mainDelay = ComputeBallisticFlightTime(originH, -0.6f, DefaultGravityMetersPerSecondSq) * 0.72f;
            float mainFinalRadius = (1.18f + Math.Min(0.85f, clampedH * 0.22f)) * scaleMult;
            float spreadBase = (isBoss ? 1.75f : (isElite ? 1.48f : 1.28f)) / Math.Max(0.6f, palette.SpreadSpeedMultiplier);
            float holdBase = isBoss ? 6.8f : (isElite ? 5.4f : 4.3f);
            float dissolveBase = isBoss ? 2.8f : 2.2f;

            puddles[0] = new PlannedFluidPuddle(
                offsetX: dirX * (0.18f * scaleMult),
                offsetZ: dirZ * (0.18f * scaleMult),
                landingDelaySeconds: mainDelay,
                startRadiusMeters: mainFinalRadius * 0.34f,
                finalRadiusMeters: mainFinalRadius,
                spreadDurationSeconds: spreadBase,
                holdDurationSeconds: holdBase,
                dissolveDurationSeconds: dissolveBase,
                yawDegrees: Hash01(seed, 11) * 360f,
                creepDirX: dirX,
                creepDirZ: dirZ,
                creepDistanceUv: 0.065f,
                textureVariant: (seed & 1),
                isMainCorePool: true);

            // 2. Respingos / poças satélites que saem voando do corpo e aterrissam ao redor em tempos balísticos escalonados!
            for (int i = 0; i < satelliteCount; i++)
            {
                float angleNorm = (i + Hash01(seed, 30 + i) * 0.75f) / satelliteCount;
                float angleRad = angleNorm * 6.2831853f;
                float rx = (float)Math.Cos(angleRad);
                float rz = (float)Math.Sin(angleRad);

                // Viés sutil (35%) para acompanhar o vetor do golpe fatal
                float bx = rx * 0.78f + dirX * 0.35f;
                float bz = rz * 0.78f + dirZ * 0.35f;
                float blen = (float)Math.Sqrt(bx * bx + bz * bz);
                if (blen > 0.001f) { bx /= blen; bz /= blen; }

                float launchVy = 1.6f + Hash01(seed, 70 + i) * (isBoss ? 4.4f : 2.8f);
                float flightT = ComputeBallisticFlightTime(originH, launchVy, DefaultGravityMetersPerSecondSq);
                float horizSpeed = (2.1f + Hash01(seed, 110 + i) * 3.8f) * (isBoss ? 1.45f : (isElite ? 1.18f : 1.0f));
                float dist = Math.Min(isBoss ? 4.6f : 2.95f, horizSpeed * flightT * 0.78f);

                float satFinalR = (0.46f + Hash01(seed, 150 + i) * 0.58f) * (isBoss ? 1.42f : (isElite ? 1.15f : 1.0f));
                float satSpread = (0.78f + Hash01(seed, 190 + i) * 0.45f) / Math.Max(0.6f, palette.SpreadSpeedMultiplier);
                float satHold = holdBase * (0.76f + Hash01(seed, 230 + i) * 0.32f);
                float satDissolve = dissolveBase * (0.85f + Hash01(seed, 270 + i) * 0.30f);

                puddles[1 + i] = new PlannedFluidPuddle(
                    offsetX: bx * dist,
                    offsetZ: bz * dist,
                    landingDelaySeconds: flightT,
                    startRadiusMeters: satFinalR * 0.30f,
                    finalRadiusMeters: satFinalR,
                    spreadDurationSeconds: satSpread,
                    holdDurationSeconds: satHold,
                    dissolveDurationSeconds: satDissolve,
                    yawDegrees: (float)(Math.Atan2(bx, bz) * 57.29578) + (Hash01(seed, 310 + i) - 0.5f) * 38f,
                    creepDirX: bx,
                    creepDirZ: bz,
                    creepDistanceUv: 0.085f,
                    textureVariant: ((seed + i + 1) & 1),
                    isMainCorePool: false);
            }

            return new EnemyFluidBurstPlan
            {
                Archetype = archetype,
                Palette = palette,
                OriginHeightOffsetMeters = originH,
                DropletParticleCount = isBoss ? 68 : (isElite ? 48 : 34),
                MistParticleCount = isBoss ? 16 : (isElite ? 11 : 8),
                RobotSparkCount = palette.EmitsDeathSparks ? (isBoss ? 96 : (isElite ? 72 : 56)) : 0,
                RobotArcCount = palette.EmitsDeathSparks ? (isBoss ? 12 : (isElite ? 8 : 6)) : 0,
                DropletSpeedMin = 3.2f * (isBoss ? 1.35f : 1.0f),
                DropletSpeedMax = 8.4f * (isBoss ? 1.45f : (isElite ? 1.18f : 1.0f)),
                GravityMetersPerSecondSq = DefaultGravityMetersPerSecondSq,
                Puddles = puddles
            };
        }

        /// <summary>Plano compacto para respingo de golpe (antes da morte), deixando 1 pequena gota/mancha que seca rápido.</summary>
        public static EnemyFluidBurstPlan BuildHitSprayPlan(
            EnemyBloodArchetype archetype,
            float bodyHeightMeters,
            bool isCritical,
            float hitDirX,
            float hitDirZ,
            int seed)
        {
            var palette = GetPalette(archetype);
            float originH = Math.Max(0.55f, Math.Min(2.8f, bodyHeightMeters * TorsoHeightRatio));
            float hLen = (float)Math.Sqrt(hitDirX * hitDirX + hitDirZ * hitDirZ);
            float dirX = hLen > 0.001f ? hitDirX / hLen : 0f;
            float dirZ = hLen > 0.001f ? hitDirZ / hLen : 1f;

            float flightT = ComputeBallisticFlightTime(originH, 0.9f, DefaultGravityMetersPerSecondSq);
            float dist = (0.75f + Hash01(seed, 5) * 0.75f) * (isCritical ? 1.25f : 1.0f);
            float finalR = isCritical ? 0.68f : 0.46f;

            var puddles = new[]
            {
                new PlannedFluidPuddle(
                    offsetX: dirX * dist,
                    offsetZ: dirZ * dist,
                    landingDelaySeconds: flightT,
                    startRadiusMeters: finalR * 0.35f,
                    finalRadiusMeters: finalR,
                    spreadDurationSeconds: 0.72f,
                    holdDurationSeconds: isCritical ? 3.2f : 2.4f,
                    dissolveDurationSeconds: 1.65f,
                    yawDegrees: (float)(Math.Atan2(dirX, dirZ) * 57.29578),
                    creepDirX: dirX,
                    creepDirZ: dirZ,
                    creepDistanceUv: 0.075f,
                    textureVariant: 1,
                    isMainCorePool: false)
            };

            return new EnemyFluidBurstPlan
            {
                Archetype = archetype,
                Palette = palette,
                OriginHeightOffsetMeters = originH,
                DropletParticleCount = isCritical ? 20 : 12,
                MistParticleCount = isCritical ? 4 : 2,
                RobotSparkCount = palette.EmitsDeathSparks ? (isCritical ? 24 : 14) : 0,
                RobotArcCount = palette.EmitsDeathSparks && isCritical ? 3 : 0,
                DropletSpeedMin = 2.8f,
                DropletSpeedMax = isCritical ? 7.2f : 5.4f,
                GravityMetersPerSecondSq = DefaultGravityMetersPerSecondSq,
                Puddles = puddles
            };
        }

        private static bool ContainsAny(string haystack, string[] tokens)
        {
            for (int i = 0; i < tokens.Length; i++)
            {
                if (haystack.IndexOf(tokens[i], StringComparison.Ordinal) >= 0)
                    return true;
            }
            return false;
        }

        private static string NormalizeForMatch(string a, string b, string c)
        {
            var sb = new StringBuilder(96);
            AppendNormalized(sb, a);
            if (sb.Length > 0 && !string.IsNullOrEmpty(b)) sb.Append(' ');
            AppendNormalized(sb, b);
            if (sb.Length > 0 && !string.IsNullOrEmpty(c)) sb.Append(' ');
            AppendNormalized(sb, c);
            return sb.ToString();
        }

        private static void AppendNormalized(StringBuilder sb, string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            string decomposed = raw.Normalize(NormalizationForm.FormD);
            for (int i = 0; i < decomposed.Length; i++)
            {
                char ch = decomposed[i];
                var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (cat == UnicodeCategory.NonSpacingMark) continue;
                sb.Append(char.ToLowerInvariant(ch));
            }
        }

        private static float Hash01(int seed, int salt)
        {
            unchecked
            {
                uint h = (uint)(seed * 73856093 ^ salt * 19349663 ^ 0x27D4EB2D);
                h ^= h >> 15;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777215f;
            }
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
