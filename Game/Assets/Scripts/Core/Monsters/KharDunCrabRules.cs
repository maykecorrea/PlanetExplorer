using System;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>Pose procedural do caranguejo comum (metros / graus), aplicada no pivô visual filho.</summary>
    public struct CrabGaitPose
    {
        public float BobY;        // sobe/desce do corpo
        public float SideSway;    // balanço lateral (m) do passo de lado
        public float RollDeg;     // inclinação lateral (Z)
        public float PitchDeg;    // inclinação frente/trás (X) — ataque e hit
        public float YawWobbleDeg;// "tesourada" do corpo andando
        public float ForwardOffset; // avanço do bote / recuo do hit (m)
        public float SinkY;       // afundamento na morte (m, negativo)
    }

    /// <summary>
    /// Regras puras (sem Unity) dos caranguejos de Khar-Dûn:
    /// - Quem é visual de inimigo comum (o caranguejo de lava "monster_devorador_crosta" não tem esqueleto nem Animator
    ///   com controller: antes o registro só aceitava Animator + nome scout/monster/colosso/crosta).
    /// - Espécie/drops do caranguejo comum por socket.
    /// - O Boss (Colosso Caranguejo Cósmico) só existe dentro da arena do Socket_Boss_ColossoSubterraneo.
    /// - Matemática da animação procedural (andar de lado, bote, hit, morte) — o FBX do caranguejo comum é malha estática.
    /// </summary>
    public static class KharDunCrabRules
    {
        public const string CommonCrabAssetId = "monster_devorador_crosta";
        public const string CommonCrabSpeciesId = "khardun_lava_crab";
        public const string CommonCrabDisplayName = "Caranguejo de Lava da Crosta";
        public const string ScarabGeneralAssetId = "monster_escaravelho_general";
        public const string ScarabGeneralSpeciesId = "monster_escaravelho_general";
        public const string ScarabGeneralDisplayName = "Escaravelho Ósseo da Crosta";
        public const string ScarabGeneralSocketName = "Socket_MiniBoss_C_Scarab";

        // Besouro de Cristal (fundo da caverna de Khar-Dûn Cenário C, antes do Boss) + Mini-Chefe Alfa (+1 nível, Lv. 14 < Colosso 15, bem maior, dropa Baú)
        public const string CrystalBeetleAssetId = "monster_besouro_cristal";
        public const string CrystalBeetleSpeciesId = "monster_besouro_cristal";
        public const string CrystalBeetleDisplayName = "Besouro de Cristal";
        public const string CrystalBeetleAlphaSpeciesId = "monster_besouro_cristal_alfa";
        public const string CrystalBeetleAlphaDisplayName = "Besouro de Cristal Alfa";
        public const string CrystalBeetleAlphaSocketName = "Socket_MiniBoss_C_CrystalBeetleAlpha";
        public const int CrystalBeetleMiniBossLevelBonus = 1;
        public const float CrystalBeetleCommonHeightMeters = 1.55f;
        public const float CrystalBeetleAlphaHeightMeters = 3.25f;
        public const string CrystalBeetleBroodSpeciesId = "monster_besouro_cristal_filhote";
        public const string CrystalBeetleBroodDisplayName = "Besouro de Cristal Filhote";
        public const string CrystalBeetleBroodSocketPrefix = "Socket_Encounter_BeetleBrood_";
        public const int CrystalBeetleBroodCount = 23;
        public const int CrystalBeetleBroodMinLevel = MapDepthLevelRules.CenarioCMaxNormalLevel - 1; // 12
        public const int CrystalBeetleBroodMaxLevel = MapDepthLevelRules.CenarioCMaxNormalLevel;     // 13
        public const float CrystalBeetleBroodHeightMeters = 0.68f;
        public const float CrystalBeetleBroodRadiusMeters = 0.44f;
        public const float CrystalBeetleBroodHpMultiplier = 0.30f;
        public const float CrystalBeetleBroodAtkMultiplier = 0.38f;
        public const float CrystalBeetleBroodDefMultiplier = 0.45f;
        public const float CrystalBeetleBroodMoveSpeed = 3.65f;

        // Escorpião de Cristal das Dunas (área externa da 1ª fase — Khar-Dûn Cenário A, modelo 8.zip otimizado)
        public const string CrystalScorpionAssetId = "monster_escorpiao_cristal";
        public const string CrystalScorpionSpeciesId = "khardun_crystal_scorpion";
        public const string CrystalScorpionDisplayName = "Escorpião de Cristal das Dunas";
        public const float CrystalScorpionHeightMeters = 1.35f;
        public const float CrystalScorpionMoveSpeed = 4.65f;

        public const string BossAssetId = "boss_colosso_caranguejo_cosmico";
        public const string BossObjectName = "Boss_Colosso_Caranguejo_Cosmico";
        /// <summary>Prefab Variant do FBX sem a coroa de espadas (gerada em editor pelo KharDunBossCrownMeshBaker).</summary>
        public const string BossCleanPrefabResource = "Prefabs/KharDun/boss_colosso_caranguejo_cosmico_clean";
        public const string BossSocketName = "Socket_Boss_ColossoSubterraneo";

        /// <summary>Meia-largura (m) da arena do Boss em volta do socket — igual ao BoundsHalfExtent do cérebro do Boss.</summary>
        public const float BossArenaHalfExtentMeters = 14f;

        // Tempo da animação procedural
        public const float AttackWindupSeconds = 0.30f;
        public const float AttackLungeSeconds = 0.15f;
        public const float AttackRecoverSeconds = 0.35f;
        public const float HitReactSeconds = 0.28f;
        public const float DeathSeconds = 1.2f;

        // Velocidade de perseguição (m/s). O caranguejo comum rigado é mais lento que os outros comuns:
        // a 3,2 m/s o clipe walk roda a ~2,1x na escala das cenas e o pé nunca patina (teto do walk = 3x).
        // Comum 5,4 m/s (era 4,8) e General 4,6 (era 4,2): perseguição responsiva, ainda abaixo do herói andando na zona A (6,5).
        public const float DefaultEnemyMoveSpeed = 5.4f;
        public const float GeneralEnemyMoveSpeed = 4.6f;
        public const float CommonCrabMoveSpeed = 3.2f;
        public const float ScarabGeneralMoveSpeed = 4.4f;
        public const float CrystalBeetleMoveSpeed = 4.35f;
        public const float CrystalBeetleAlphaMoveSpeed = 4.05f;

        /// <summary>Velocidade de perseguição do inimigo do mundo: override só para o caranguejo comum (monster_devorador_crosta).</summary>
        public static float EnemyMoveSpeed(bool isCommonCrab, bool isGeneral)
        {
            if (isCommonCrab) return CommonCrabMoveSpeed;
            return isGeneral ? GeneralEnemyMoveSpeed : DefaultEnemyMoveSpeed;
        }

        private static bool Has(string s, string part) => s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>Nome é do Boss caranguejo (objeto da cena, instância do FBX ou clone).</summary>
        public static bool IsBossCrabName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return Has(name, BossAssetId) || Has(name, BossObjectName) || Has(name, "caranguejo_cosmico");
        }

        /// <summary>Caranguejo comum (não o Boss).</summary>
        public static bool IsCommonCrabName(string name)
        {
            if (string.IsNullOrEmpty(name) || IsBossCrabName(name)) return false;
            return Has(name, "devorador_crosta") || Has(name, "caranguejo") || Has(name, "crab");
        }

        /// <summary>General Escaravelho Ósseo da Crosta (caverna).</summary>
        public static bool IsScarabGeneralName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return Has(name, ScarabGeneralAssetId) || Has(name, "escaravelho") || Has(name, "scarab");
        }

        /// <summary>Besouro de Cristal (comum ou Mini-Chefe Alfa do fundo da caverna antes do Boss).</summary>
        public static bool IsCrystalBeetleName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return Has(name, CrystalBeetleAssetId) || Has(name, "besouro_cristal") || Has(name, "crystal_beetle") || Has(name, "crystalbeetle");
        }

        /// <summary>Escorpião de Cristal das Dunas (área externa da 1ª fase, Khar-Dûn Cenário A).</summary>
        public static bool IsCrystalScorpionName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return Has(name, CrystalScorpionAssetId) || Has(name, "escorpiao_cristal") || Has(name, "crystal_scorpion") || Has(name, "crystalscorpion");
        }

        /// <summary>Socket ou espécie do Mini-Chefe gigante Besouro de Cristal Alfa (+1 nível, Lv. 14 &lt; Colosso 15, drop garantido de Baú).</summary>
        public static bool IsCrystalBeetleAlphaSocketOrSpecies(string socketOrSpecies)
        {
            if (string.IsNullOrEmpty(socketOrSpecies)) return false;
            return string.Equals(socketOrSpecies, CrystalBeetleAlphaSocketName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(socketOrSpecies, CrystalBeetleAlphaSpeciesId, StringComparison.OrdinalIgnoreCase)
                || Has(socketOrSpecies, "CrystalBeetleAlpha")
                || Has(socketOrSpecies, "besouro_cristal_alfa");
        }

        /// <summary>Socket ou espécie dos filhotes menores do Besouro de Cristal Alfa (Lv. 12–13, bem mais fracos).</summary>
        public static bool IsCrystalBeetleBroodSocketOrSpecies(string socketOrSpecies)
        {
            if (string.IsNullOrEmpty(socketOrSpecies)) return false;
            return socketOrSpecies.StartsWith(CrystalBeetleBroodSocketPrefix, StringComparison.OrdinalIgnoreCase)
                || string.Equals(socketOrSpecies, CrystalBeetleBroodSpeciesId, StringComparison.OrdinalIgnoreCase)
                || Has(socketOrSpecies, "BeetleBrood")
                || Has(socketOrSpecies, "besouro_cristal_filhote");
        }

        /// <summary>
        /// Visual que pode virar inimigo de socket. Aceita caranguejos, escaravelho general, besouros de cristal e monstros da Horda;
        /// recusa Boss, NPCs, props, placeholders, luzes e sockets.
        /// </summary>
        public static bool IsEnemyVisualName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (IsBossCrabName(name)) return false;
            if (name.StartsWith("Socket_", StringComparison.Ordinal) || name.StartsWith("Light_", StringComparison.Ordinal)) return false;
            if (Has(name, "npc_") || Has(name, "prop_") || Has(name, "placeholder") || Has(name, "PlugAndPlay")) return false;
            return IsCommonCrabName(name) || IsScarabGeneralName(name) || IsCrystalBeetleName(name) || IsCrystalScorpionName(name) || Has(name, "scout") || Has(name, "monster") || Has(name, "colosso") || Has(name, "crosta");
        }

        /// <summary>Espécie do inimigo comum de um socket a partir do asset sugerido no grid (caranguejo, escaravelho e besouro de cristal têm espécie e drops próprios).</summary>
        public static string ResolveEncounterSpecies(string suggestedAssetId, string sceneDefaultSpecies)
        {
            if (IsCrystalBeetleAlphaSocketOrSpecies(suggestedAssetId)) return CrystalBeetleAlphaSpeciesId;
            if (IsCrystalBeetleBroodSocketOrSpecies(suggestedAssetId)) return CrystalBeetleBroodSpeciesId;
            if (IsCrystalBeetleName(suggestedAssetId)) return CrystalBeetleSpeciesId;
            if (IsCrystalScorpionName(suggestedAssetId)) return CrystalScorpionSpeciesId;
            if (IsScarabGeneralName(suggestedAssetId)) return ScarabGeneralSpeciesId;
            if (IsCommonCrabName(suggestedAssetId)) return CommonCrabSpeciesId;
            if (KharDunLavaWolfRules.IsLavaWolfName(suggestedAssetId)) return KharDunLavaWolfRules.WolfSpeciesId;
            return sceneDefaultSpecies;
        }

        /// <summary>Ponto (x,z) está dentro da arena quadrada do Boss.</summary>
        public static bool IsInsideBossArena(float x, float z, float arenaCenterX, float arenaCenterZ, float halfExtent = BossArenaHalfExtentMeters)
        {
            return Math.Abs(x - arenaCenterX) <= halfExtent && Math.Abs(z - arenaCenterZ) <= halfExtent;
        }

        /// <summary>
        /// O visual do Boss pode ficar ativo? Só no Cenário C, com o Boss vivo, e dentro da arena.
        /// Fora disso é "prop" congelado (o que aparecia parado e sem barra) e deve ser desligado.
        /// </summary>
        public static bool ShouldKeepBossVisual(bool isCenarioC, bool bossAlreadyDefeated, bool hasArenaSocket,
            float x, float z, float arenaCenterX, float arenaCenterZ)
        {
            if (!isCenarioC || bossAlreadyDefeated || !hasArenaSocket) return false;
            return IsInsideBossArena(x, z, arenaCenterX, arenaCenterZ);
        }

        /// <summary>A luta começa quando o herói entra na arena (antes: raio de 16 m, que atravessava parede).</summary>
        public static bool ShouldEngageBoss(float heroX, float heroZ, float arenaCenterX, float arenaCenterZ)
        {
            return IsInsideBossArena(heroX, heroZ, arenaCenterX, arenaCenterZ, BossArenaHalfExtentMeters - 2f);
        }

        public static float AttackTotalSeconds => AttackWindupSeconds + AttackLungeSeconds + AttackRecoverSeconds;

        /// <summary>
        /// Pose procedural. time = relógio contínuo; speed = m/s real; attackT/hitT/deathT = segundos desde o início
        /// (negativo = inativo); size = altura do caranguejo (escala as amplitudes).
        /// </summary>
        public static CrabGaitPose EvaluatePose(float time, float speed, float attackT, float hitT, float deathT, float size)
        {
            var p = new CrabGaitPose();
            float s = Math.Max(0.3f, size);
            float move = Clamp01(speed / CommonCrabMoveSpeed); // passo cheio na velocidade máxima do caranguejo

            // Respiração parada (sempre um pouco vivo) + passo rápido de lado quando anda
            float idleBreath = (float)Math.Sin(time * 2.2f) * 0.015f * s;
            float stepFreq = 9f + 5f * move;
            float step = (float)Math.Sin(time * stepFreq);
            p.BobY = idleBreath + Math.Abs(step) * 0.06f * s * move;
            p.SideSway = step * 0.035f * s * move;
            p.RollDeg = step * 6f * move + (float)Math.Sin(time * 1.3f) * 1.2f;
            p.YawWobbleDeg = (float)Math.Sin(time * stepFreq * 0.5f) * 7f * move;

            if (attackT >= 0f && attackT < AttackTotalSeconds)
            {
                if (attackT < AttackWindupSeconds)
                {
                    float k = attackT / AttackWindupSeconds;          // empina e recua
                    p.PitchDeg = -14f * k;
                    p.ForwardOffset = -0.12f * s * k;
                    p.BobY += 0.08f * s * k;
                }
                else if (attackT < AttackWindupSeconds + AttackLungeSeconds)
                {
                    float k = (attackT - AttackWindupSeconds) / AttackLungeSeconds; // bote com as pinças
                    p.PitchDeg = -14f + 30f * k;
                    p.ForwardOffset = (-0.12f + 0.42f * k) * s;
                }
                else
                {
                    float k = (attackT - AttackWindupSeconds - AttackLungeSeconds) / AttackRecoverSeconds;
                    p.PitchDeg = 16f * (1f - k);
                    p.ForwardOffset = 0.30f * s * (1f - k);
                }
            }

            if (hitT >= 0f && hitT < HitReactSeconds)
            {
                float k = 1f - hitT / HitReactSeconds;
                p.PitchDeg -= 10f * k;
                p.ForwardOffset -= 0.10f * s * k;
                p.RollDeg += (float)Math.Sin(hitT * 60f) * 5f * k;
            }

            if (deathT >= 0f)
            {
                float k = Clamp01(deathT / DeathSeconds);
                p.RollDeg = 160f * EaseOut(Math.Min(1f, k * 1.6f)); // vira de barriga para cima
                p.SinkY = -0.5f * s * Clamp01((k - 0.55f) / 0.45f);
                p.BobY = 0.25f * s * (float)Math.Sin(Math.Min(1f, k * 1.6f) * Math.PI);
                p.SideSway = 0f; p.YawWobbleDeg = 0f; p.PitchDeg = 0f; p.ForwardOffset = 0f;
            }
            return p;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float EaseOut(float k) => 1f - (1f - k) * (1f - k);
    }
}
