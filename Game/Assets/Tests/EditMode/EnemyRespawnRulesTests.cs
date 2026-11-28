using NUnit.Framework;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Renascimento dos monstros comuns: tempo FIXO (60 s / 300 s, sem sorteio), relógio, adiamento opcional (desligado) e ponto de nascimento no grid.</summary>
    public class EnemyRespawnRulesTests
    {
        private const float Tile = 1.6f;

        private static WalkGridNavGraph Grid(params string[] rows)
        {
            int h = rows.Length, w = rows[0].Length;
            return new WalkGridNavGraph(w, h, Tile, 0.45f, (x, y) => rows[y][x] == '1', (x, y) => 0);
        }

        // ===== Duração =====

        [Test]
        public void Tempos_sao_fixos_comum_60_e_general_300()
        {
            Assert.AreEqual(60f, EnemyRespawnRules.RespawnSeconds(MonsterCombatRank.Soldier));
            Assert.AreEqual(300f, EnemyRespawnRules.RespawnSeconds(MonsterCombatRank.General));
            Assert.AreEqual(60f, EnemyRespawnRules.RegularRespawnSeconds);
            Assert.AreEqual(300f, EnemyRespawnRules.GeneralRespawnSeconds);
        }

        [Test]
        public void Boss_nao_renasce_por_aqui()
        {
            Assert.IsFalse(EnemyRespawnRules.CanRespawn(MonsterCombatRank.UniqueBoss));
            Assert.Less(EnemyRespawnRules.RespawnSeconds(MonsterCombatRank.UniqueBoss), 0f);
            var c = new EnemyRespawnClock();
            c.Begin(EnemyRespawnRules.RespawnSeconds(MonsterCombatRank.UniqueBoss));
            Assert.IsFalse(c.Active);
            Assert.IsFalse(c.Advance(1000f));
        }

        [Test]
        public void Sem_jitter_toda_morte_leva_exatamente_o_mesmo_tempo()
        {
            var c = new EnemyRespawnClock();
            for (int death = 0; death < 20; death++)
            {
                c.Begin(EnemyRespawnRules.RespawnSeconds(MonsterCombatRank.Soldier));
                Assert.AreEqual(60f, c.Remaining, 0f, $"morte {death}");
                Assert.IsFalse(c.Advance(59f), "nunca vence antes de 60 s");
                c.Cancel();
            }
            Assert.AreEqual(20, c.Deaths);
        }

        // ===== Relógio =====

        [Test]
        public void Relogio_comum_so_vence_aos_60_segundos()
        {
            var c = new EnemyRespawnClock();
            c.Begin(60f);
            for (int i = 0; i < 59; i++) Assert.IsFalse(c.Advance(1f), $"não pode vencer em {i + 1} s");
            Assert.IsTrue(c.Advance(1f), "vence em 60 s");
            Assert.IsTrue(c.Resolve(false));
            Assert.IsFalse(c.Active);
            Assert.IsFalse(c.Advance(1f), "depois de renascer o relógio para");
        }

        [Test]
        public void Relogio_general_so_vence_aos_300_segundos()
        {
            var c = new EnemyRespawnClock();
            c.Begin(EnemyRespawnRules.RespawnSeconds(MonsterCombatRank.General));
            Assert.IsFalse(c.Advance(299f));
            Assert.IsTrue(c.Advance(1f));
            Assert.IsTrue(c.Resolve(false));
        }

        [Test]
        public void Relogio_vence_com_dt_grande_e_continua_vencido_ate_resolver()
        {
            var c = new EnemyRespawnClock();
            c.Begin(60f);
            Assert.IsTrue(c.Advance(500f));
            Assert.IsTrue(c.Advance(0.016f));
            Assert.IsTrue(c.Resolve(false));
        }

        [Test]
        public void Relogio_adiado_reavalia_a_cada_2_segundos_e_renasce_quando_liberado()
        {
            var c = new EnemyRespawnClock();
            c.Begin(60f);
            Assert.IsTrue(c.Advance(60f));
            Assert.IsFalse(c.Resolve(true));       // herói perto → adia
            Assert.AreEqual(1, c.Postpones);
            Assert.IsFalse(c.Advance(1f));
            Assert.IsTrue(c.Advance(1f));           // 2 s depois: checa de novo
            Assert.IsFalse(c.Resolve(true));
            Assert.AreEqual(2, c.Postpones);
            Assert.IsTrue(c.Advance(2f));
            Assert.IsTrue(c.Resolve(false));        // herói saiu → nasce
            Assert.IsFalse(c.Active);
        }

        [Test]
        public void Nova_morte_zera_o_estado_do_relogio()
        {
            var c = new EnemyRespawnClock();
            c.Begin(60f);
            c.Advance(60f); c.Resolve(true);
            c.Begin(60f);
            Assert.AreEqual(60f, c.Remaining);
            Assert.AreEqual(0f, c.RecheckIn);
            Assert.AreEqual(0, c.Postpones);
            Assert.IsTrue(c.Active);
            Assert.AreEqual(2, c.Deaths);
        }

        // ===== Adiamento (opcional, desligado por padrão) =====

        [Test]
        public void Adiamento_vem_desligado_por_padrao_e_nasce_no_tempo_mesmo_com_heroi_em_cima()
        {
            Assert.IsFalse(EnemyRespawnRules.PostponeNearHeroDefault);
            Assert.IsFalse(EnemyRespawnRules.ShouldPostpone(EnemyRespawnRules.PostponeNearHeroDefault, 0, 0, true, 0.5f, 0.5f, true, 1, 1, true));
        }

        [Test]
        public void Adiamento_ligado_adia_se_heroi_ou_parceiro_a_menos_de_15m()
        {
            Assert.IsTrue(EnemyRespawnRules.ShouldPostpone(true, 0, 0, true, 14f, 0, false, 0, 0, false));
            Assert.IsTrue(EnemyRespawnRules.ShouldPostpone(true, 0, 0, true, 40f, 0, true, 0, 14f, false), "parceiro perto");
            Assert.IsFalse(EnemyRespawnRules.ShouldPostpone(true, 0, 0, true, 15.5f, 0, true, 0, 30f, false), "longe e fora da tela");
        }

        [Test]
        public void Adiamento_ligado_considera_casa_a_vista_ate_28m()
        {
            Assert.IsTrue(EnemyRespawnRules.ShouldPostpone(true, 0, 0, true, 20f, 0, false, 0, 0, true));
            Assert.IsFalse(EnemyRespawnRules.ShouldPostpone(true, 0, 0, true, 20f, 0, false, 0, 0, false));
            Assert.IsFalse(EnemyRespawnRules.ShouldPostpone(true, 0, 0, true, 30f, 0, false, 0, 0, true), "à vista mas bem longe");
        }

        [Test]
        public void Adiamento_ignora_heroi_ou_parceiro_invalido()
        {
            Assert.IsFalse(EnemyRespawnRules.ShouldPostpone(true, 0, 0, false, 0, 0, false, 0, 0, false));
            Assert.IsFalse(EnemyRespawnRules.ShouldPostpone(true, 0, 0, true, 50f, 0, false, 0, 0, false), "parceiro inválido em (0,0) não conta");
        }

        // ===== Ponto de nascimento (grid) =====

        [Test]
        public void Casa_andavel_nasce_na_propria_casa()
        {
            var g = Grid("11111", "11111", "11111");
            float hx = g.CellCenterX(2) + 0.3f, hz = g.CellCenterZ(1) - 0.2f;
            Assert.IsTrue(EnemyRespawnRules.TryResolveSpawnPoint(g, hx, hz, out float x, out float z));
            Assert.AreEqual(hx, x, 1e-5f);
            Assert.AreEqual(hz, z, 1e-5f);
        }

        [Test]
        public void Casa_em_celula_0_nasce_na_celula_andavel_mais_proxima()
        {
            var g = Grid("11111", "11011", "11111");
            float hx = g.CellCenterX(2), hz = g.CellCenterZ(1);
            Assert.IsTrue(EnemyRespawnRules.TryResolveSpawnPoint(g, hx, hz, out float x, out float z));
            Assert.IsTrue(g.WorldToCell(x, z, out int cx, out int cy));
            Assert.IsTrue(g.IsWalkable(cx, cy), "nunca nasce em célula 0");
            Assert.LessOrEqual(System.Math.Abs(cx - 2), 1);
            Assert.LessOrEqual(System.Math.Abs(cy - 1), 1);
        }

        [Test]
        public void Sem_chao_andavel_por_perto_nao_resolve()
        {
            var rows = new string[20];
            for (int i = 0; i < 20; i++) rows[i] = new string('0', 20);
            rows[0] = "1" + new string('0', 19);
            var g = Grid(rows);
            Assert.IsFalse(EnemyRespawnRules.TryResolveSpawnPoint(g, g.CellCenterX(15), g.CellCenterZ(15), out _, out _));
        }

        [Test]
        public void Casa_fora_do_grid_nao_resolve_e_sem_grid_usa_a_casa()
        {
            var g = Grid("111", "111");
            Assert.IsFalse(EnemyRespawnRules.TryResolveSpawnPoint(g, -50f, -50f, out _, out _));
            Assert.IsTrue(EnemyRespawnRules.TryResolveSpawnPoint(null, 3f, 4f, out float x, out float z));
            Assert.AreEqual(3f, x); Assert.AreEqual(4f, z);
        }

        // ===== Carregamento do mapa =====

        [Test]
        public void Comuns_e_generais_sempre_nascem_no_load_o_boss_nao()
        {
            Assert.IsTrue(EnemyRespawnRules.AlwaysSpawnOnMapLoad("Socket_Encounter_M1"));
            Assert.IsTrue(EnemyRespawnRules.AlwaysSpawnOnMapLoad("Socket_Encounter_C1"));
            Assert.IsTrue(EnemyRespawnRules.AlwaysSpawnOnMapLoad("Socket_MiniBoss_C_Gate"));
            Assert.IsTrue(EnemyRespawnRules.AlwaysSpawnOnMapLoad("Socket_MiniBoss_M"));
            Assert.IsFalse(EnemyRespawnRules.AlwaysSpawnOnMapLoad("Socket_Boss_ColossoSubterraneo"), "Boss fica de fora");
            Assert.IsFalse(EnemyRespawnRules.AlwaysSpawnOnMapLoad("Socket_Chest_C_North"));
            Assert.IsFalse(EnemyRespawnRules.AlwaysSpawnOnMapLoad("Socket_Checkpoint_CidadeKoor"));
            Assert.IsFalse(EnemyRespawnRules.AlwaysSpawnOnMapLoad(null));
            Assert.IsFalse(EnemyRespawnRules.AlwaysSpawnOnMapLoad(""));
        }

        [Test]
        public void Primeira_derrota_grava_progresso_uma_vez_e_nao_impede_o_spawn_no_load()
        {
            var p = new Chapter01TrilogyProgressState();
            Assert.IsTrue(p.MarkEncounterCleared("Socket_Encounter_M1"));
            Assert.IsFalse(p.MarkEncounterCleared("Socket_Encounter_M1"), "recompensa/objetivo só na 1ª vez");
            Assert.IsTrue(p.IsEncounterCleared("Socket_Encounter_M1"));
            Assert.IsTrue(EnemyRespawnRules.AlwaysSpawnOnMapLoad("Socket_Encounter_M1"));

            Assert.IsTrue(p.MarkMiniBossDefeated("Socket_MiniBoss_C_Gate"));
            Assert.IsFalse(p.MarkMiniBossDefeated("Socket_MiniBoss_C_Gate"), "recompensa/objetivo só na 1ª vez");
            Assert.IsTrue(p.IsMiniBossDefeated("Socket_MiniBoss_C_Gate"));
            Assert.IsTrue(EnemyRespawnRules.AlwaysSpawnOnMapLoad("Socket_MiniBoss_C_Gate"), "General derrotado ainda nasce no load");
        }
    }
}
