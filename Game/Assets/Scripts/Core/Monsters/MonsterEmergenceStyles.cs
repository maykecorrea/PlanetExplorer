using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>Como o corpo do monstro sai da terra no "nascimento das trevas" (sigilo roxo + desenterrar).</summary>
    public enum MonsterEmergenceBody
    {
        /// <summary>Desconhecido: sobe reto com leve balanço.</summary>
        GenericRise = 0,
        /// <summary>Humanoide/bípede: mão-garra, cabeça e depois o tronco se puxa para fora.</summary>
        HumanoidClaw = 1,
        /// <summary>Quadrúpede/fera: focinho primeiro, ombros arfando, patas escavando.</summary>
        QuadrupedScramble = 2,
        /// <summary>Caranguejo/inseto: estoura para cima com a carapaça primeiro, chacoalha e espirra terra.</summary>
        CrabBurst = 3,
        /// <summary>Serpente/verme/planta: sobe girando em espiral pelo buraco.</summary>
        SerpentCoil = 4,
        /// <summary>Voador/flutuante: sai de um portal escuro no centro do sigilo (sem terra).</summary>
        FlyingPortal = 5
    }

    /// <summary>Perfil do nascimento: corpo + se é chefe (versão maior e mais longa).</summary>
    public readonly struct MonsterEmergenceProfile
    {
        public readonly MonsterEmergenceBody Body;
        public readonly bool IsBoss;
        public readonly bool IsExplicit;

        public MonsterEmergenceProfile(MonsterEmergenceBody body, bool isBoss, bool isExplicit)
        {
            Body = body;
            IsBoss = isBoss;
            IsExplicit = isExplicit;
        }

        /// <summary>Tempo total até o monstro estar 100% fora (IA ligada depois do rugido).</summary>
        public float EmergeSeconds => MonsterEmergenceStyleCatalog.EmergeSecondsFor(Body, IsBoss);
        public float SigilRadiusMeters => IsBoss ? 4.6f : (Body == MonsterEmergenceBody.CrabBurst || Body == MonsterEmergenceBody.QuadrupedScramble ? 1.9f : 1.6f);
        public bool UsesDirt => Body != MonsterEmergenceBody.FlyingPortal;
        public string StyleLabel => IsBoss ? "Boss/" + Body : Body.ToString();
    }

    /// <summary>
    /// Tabela única espécie/modelo → estilo de nascimento. Cobre todas as espécies do Bestiário e os modelos
    /// de monstro das cenas de Khar-Dûn (inclusive os que não são espécie: devorador/besta da crosta, Bosses).
    /// Sem entrada: GenericRise (sobe reto).
    /// </summary>
    public static class MonsterEmergenceStyleCatalog
    {
        public const float SigilDrawSeconds = 0.45f;   // linhas do sigilo se desenham antes de a terra rachar
        public const float RoarBeatSeconds = 0.40f;    // pausa de rugido/idle depois de sair (ainda sem IA)

        private static readonly Dictionary<string, MonsterEmergenceProfile> Table =
            new Dictionary<string, MonsterEmergenceProfile>(StringComparer.OrdinalIgnoreCase);

        static MonsterEmergenceStyleCatalog()
        {
            // ---- Terra Nova
            Put("slime_sprout", MonsterEmergenceBody.GenericRise);
            Put("mecha_raccoon_scrapper", MonsterEmergenceBody.QuadrupedScramble);
            Put("mecha_bee_sentinel", MonsterEmergenceBody.FlyingPortal);
            Put("shroom_warden_alpha", MonsterEmergenceBody.HumanoidClaw, boss: true);
            // ---- Khar-Dûn (cenas A/B/C)
            Put("khardun_scout_weak", MonsterEmergenceBody.HumanoidClaw);
            Put("khardun_scout_strong", MonsterEmergenceBody.HumanoidClaw);
            Put("cavern_stone_monster", MonsterEmergenceBody.HumanoidClaw);
            Put("monster_colosso_pedra_general", MonsterEmergenceBody.HumanoidClaw);
            Put("khardun_crust_devourer", MonsterEmergenceBody.CrabBurst, boss: true);
            Put("khardun_lava_crab", MonsterEmergenceBody.CrabBurst);            // fix/crab-alive (sem rig)
            Put("monster_devorador_crosta", MonsterEmergenceBody.CrabBurst);     // modelo do caranguejo comum
            Put("monster_besta_crosta", MonsterEmergenceBody.QuadrupedScramble); // modelo da Besta da Crosta
            Put("boss_colosso_caranguejo_cosmico", MonsterEmergenceBody.CrabBurst, boss: true);
            Put("boss_colosso_subterraneo", MonsterEmergenceBody.HumanoidClaw, boss: true);
            // ---- Vael-Mora / Oceania
            Put("tide_weaver", MonsterEmergenceBody.HumanoidClaw);
            Put("mecha_frog_marsh", MonsterEmergenceBody.QuadrupedScramble);
            Put("mecha_flamingo_prism", MonsterEmergenceBody.FlyingPortal);
            Put("vaelmora_glass_hydra", MonsterEmergenceBody.SerpentCoil, boss: true);
            // ---- Ferrum-IX
            Put("ferrum_slag_hound", MonsterEmergenceBody.QuadrupedScramble);
            Put("ferrum_smog_drone", MonsterEmergenceBody.FlyingPortal);
            Put("ferrum_rail_trooper", MonsterEmergenceBody.HumanoidClaw);
            Put("ferrum_iron_general", MonsterEmergenceBody.HumanoidClaw, boss: true);
            // ---- Aetherion / Nó-Zero
            Put("crystal_crab", MonsterEmergenceBody.CrabBurst);
            Put("nozero_loop_wraith", MonsterEmergenceBody.FlyingPortal);
            Put("monster_abyssal_paladin", MonsterEmergenceBody.FlyingPortal);
            Put("nozero_prism_architect", MonsterEmergenceBody.FlyingPortal, boss: true);
            // ---- Pyros IV
            Put("magma_stalker", MonsterEmergenceBody.QuadrupedScramble);
            Put("pyros_obsidian_hound", MonsterEmergenceBody.QuadrupedScramble);
            Put("pyros_ember_seraph", MonsterEmergenceBody.FlyingPortal);
            Put("monster_mechanical_dragon", MonsterEmergenceBody.SerpentCoil, boss: true);
            // ---- Kharak Duna / Miragem
            Put("void_beetle", MonsterEmergenceBody.CrabBurst);
            Put("dune_photon_scorpion", MonsterEmergenceBody.CrabBurst);
            Put("monster_abyssal_eye", MonsterEmergenceBody.FlyingPortal);
            Put("mirage_oracle_sphinx", MonsterEmergenceBody.QuadrupedScramble, boss: true);
            // ---- Selva de Vyr
            Put("vyr_carnivore_bloom", MonsterEmergenceBody.SerpentCoil);
            Put("vyr_venom_stalker", MonsterEmergenceBody.QuadrupedScramble);
            Put("vyr_crystal_wyvern", MonsterEmergenceBody.FlyingPortal);
            Put("vyr_bio_sovereign", MonsterEmergenceBody.FlyingPortal, boss: true);
            // ---- Fenda Dimensional
            Put("rift_corsair_raider", MonsterEmergenceBody.HumanoidClaw);
            Put("rift_chrono_golem", MonsterEmergenceBody.HumanoidClaw);
            Put("rift_dimensional_reaper", MonsterEmergenceBody.FlyingPortal);
            Put("rift_void_dreadnought", MonsterEmergenceBody.SerpentCoil, boss: true);
            // ---- Eclipse
            Put("eclipse_hollow_knight", MonsterEmergenceBody.HumanoidClaw);
            Put("eclipse_shadow_inquisitor", MonsterEmergenceBody.HumanoidClaw);
            Put("eclipse_twin_seraph", MonsterEmergenceBody.FlyingPortal);
            Put("eclipse_umbral_warden", MonsterEmergenceBody.HumanoidClaw, boss: true);
            // ---- ANU
            Put("anu_omega_sentinel", MonsterEmergenceBody.FlyingPortal);
            Put("anu_fractured_titan", MonsterEmergenceBody.HumanoidClaw);
            Put("anu_twilight_herald", MonsterEmergenceBody.HumanoidClaw);
            Put("malakor_sovereign_eclipse", MonsterEmergenceBody.FlyingPortal, boss: true);
        }

        private static void Put(string id, MonsterEmergenceBody body, bool boss = false) =>
            Table[id] = new MonsterEmergenceProfile(body, boss, true);

        public static IEnumerable<KeyValuePair<string, MonsterEmergenceProfile>> Entries => Table;
        public static bool HasExplicit(string id) => !string.IsNullOrEmpty(id) && Table.ContainsKey(id);

        /// <summary>Espécie primeiro; senão o nome do modelo/objeto (ex.: "monster_devorador_crosta(Clone)"); senão GenericRise.</summary>
        public static MonsterEmergenceProfile Resolve(string speciesId, string modelOrObjectName = null, bool forceBoss = false)
        {
            if (!string.IsNullOrEmpty(speciesId) && Table.TryGetValue(speciesId, out var p))
                return forceBoss && !p.IsBoss ? new MonsterEmergenceProfile(p.Body, true, true) : p;
            if (!string.IsNullOrEmpty(modelOrObjectName))
            {
                string n = modelOrObjectName.ToLowerInvariant();
                foreach (var kv in Table)
                {
                    if (n.Contains(kv.Key.ToLowerInvariant()))
                        return forceBoss && !kv.Value.IsBoss ? new MonsterEmergenceProfile(kv.Value.Body, true, true) : kv.Value;
                }
                MonsterEmergenceBody guess = GuessBodyFromName(n);
                return new MonsterEmergenceProfile(guess, forceBoss, false);
            }
            return new MonsterEmergenceProfile(MonsterEmergenceBody.GenericRise, forceBoss, false);
        }

        /// <summary>Palpite por palavra-chave para modelos novos ainda fora da tabela.</summary>
        public static MonsterEmergenceBody GuessBodyFromName(string lowerName)
        {
            if (string.IsNullOrEmpty(lowerName)) return MonsterEmergenceBody.GenericRise;
            if (lowerName.Contains("crab") || lowerName.Contains("carangue") || lowerName.Contains("beetle") || lowerName.Contains("scorpion") || lowerName.Contains("devorador")) return MonsterEmergenceBody.CrabBurst;
            if (lowerName.Contains("serpent") || lowerName.Contains("worm") || lowerName.Contains("verme") || lowerName.Contains("hydra") || lowerName.Contains("snake")) return MonsterEmergenceBody.SerpentCoil;
            if (lowerName.Contains("drone") || lowerName.Contains("eye") || lowerName.Contains("wraith") || lowerName.Contains("seraph") || lowerName.Contains("wyvern") || lowerName.Contains("bee")) return MonsterEmergenceBody.FlyingPortal;
            if (lowerName.Contains("hound") || lowerName.Contains("besta") || lowerName.Contains("beast") || lowerName.Contains("stalker") || lowerName.Contains("wolf")) return MonsterEmergenceBody.QuadrupedScramble;
            if (lowerName.Contains("scout") || lowerName.Contains("knight") || lowerName.Contains("golem") || lowerName.Contains("colosso") || lowerName.Contains("stone_monster")) return MonsterEmergenceBody.HumanoidClaw;
            return MonsterEmergenceBody.GenericRise;
        }

        /// <summary>Subida 0,6–1,0 s para comuns (Mayke t410u: sai da terra rápido); chefe = versão longa (3,2 s).</summary>
        public static float EmergeSecondsFor(MonsterEmergenceBody body, bool boss)
        {
            if (boss) return 3.2f;
            switch (body)
            {
                case MonsterEmergenceBody.HumanoidClaw: return 0.95f;
                case MonsterEmergenceBody.QuadrupedScramble: return 0.85f;
                case MonsterEmergenceBody.CrabBurst: return 0.7f;
                case MonsterEmergenceBody.SerpentCoil: return 0.9f;
                case MonsterEmergenceBody.FlyingPortal: return 0.8f;
                default: return 0.8f;
            }
        }
    }

    public enum MonsterEmergencePhase { None = 0, SigilDraw = 1, Rising = 2, RoarBeat = 3, Done = 4 }

    /// <summary>
    /// Relógio puro do nascimento: sigilo se desenha → corpo sobe → rugido → IA ligada.
    /// Enquanto Active: invulnerável e sem IA. Sem alocação (struct-like class reaproveitada por inimigo).
    /// </summary>
    public sealed class MonsterEmergenceClock
    {
        public MonsterEmergenceProfile Profile { get; private set; }
        public float Elapsed { get; private set; }
        public bool Active { get; private set; }

        public float RiseSeconds => Profile.EmergeSeconds;
        public float TotalSeconds => MonsterEmergenceStyleCatalog.SigilDrawSeconds + RiseSeconds + MonsterEmergenceStyleCatalog.RoarBeatSeconds * (Profile.IsBoss ? 2f : 1f);

        public bool IsInvulnerable => Active;
        public bool AiEnabled => !Active;
        public bool CanTakeDamage => !Active;

        public void Begin(MonsterEmergenceProfile profile)
        {
            Profile = profile;
            Elapsed = 0f;
            Active = true;
        }

        public void Cancel() { Active = false; Elapsed = 0f; }

        /// <summary>Avança; true no frame em que termina (IA pode ligar).</summary>
        public bool Advance(float dt)
        {
            if (!Active) return false;
            Elapsed += dt < 0f ? 0f : dt;
            if (Elapsed >= TotalSeconds) { Active = false; return true; }
            return false;
        }

        public MonsterEmergencePhase Phase
        {
            get
            {
                if (!Active) return Elapsed > 0f ? MonsterEmergencePhase.Done : MonsterEmergencePhase.None;
                float s = MonsterEmergenceStyleCatalog.SigilDrawSeconds;
                if (Elapsed < s) return MonsterEmergencePhase.SigilDraw;
                if (Elapsed < s + RiseSeconds) return MonsterEmergencePhase.Rising;
                return MonsterEmergencePhase.RoarBeat;
            }
        }

        /// <summary>0..1 do sigilo se desenhando.</summary>
        public float SigilDraw01 => Clamp01(Elapsed / MonsterEmergenceStyleCatalog.SigilDrawSeconds);

        /// <summary>0..1 da subida do corpo (0 = todo enterrado, 1 = de pé no chão).</summary>
        public float Rise01
        {
            get
            {
                if (!Active && Elapsed > 0f) return 1f;
                return Clamp01((Elapsed - MonsterEmergenceStyleCatalog.SigilDrawSeconds) / RiseSeconds);
            }
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
