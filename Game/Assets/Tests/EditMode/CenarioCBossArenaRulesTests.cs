using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    public class CenarioCBossArenaRulesTests
    {
        KharDunCenarioCGridData Grid() => KharDunCenarioCGridData.Build();

        [Test]
        public void Arena_ampliada_tem_pelo_menos_2_5_vezes_a_area_antiga()
        {
            var grid = Grid();
            int tiles = grid.CountTiles(KharDunCenarioCTileKind.BossArena);
            Assert.GreaterOrEqual(tiles, (int)(KharDunCenarioCGridData.LegacyBossArenaTileCount * 2.5f),
                $"Arena nova tem {tiles} tiles; esperado >= 2.5× {KharDunCenarioCGridData.LegacyBossArenaTileCount}.");
            Assert.LessOrEqual(tiles, KharDunCenarioCGridData.LegacyBossArenaTileCount * 4,
                "A expansão não deve engolir o mapa inteiro.");
        }

        [Test]
        public void Nenhum_checkpoint_fica_dentro_ou_colado_na_camara_do_Boss()
        {
            var grid = Grid();
            var checkpoints = grid.Sockets.Where(s => s.Category == KharDunCenarioCSocketCategory.Checkpoint).ToList();
            Assert.AreEqual(3, checkpoints.Count, "Cidade do Koor, Salão das Águas e entrada do Boss");
            Assert.IsTrue(checkpoints.Exists(s => s.Name == "Socket_Checkpoint_CidadeKoor"));
            Assert.IsTrue(checkpoints.Exists(s => s.Name == "Socket_Checkpoint_BossEntry"));
            Assert.IsTrue(checkpoints.Exists(s => s.Name == "Socket_Checkpoint_SalaoAguas"));

            foreach (var cp in checkpoints)
            {
                Assert.IsFalse(grid.IsBossFightCell(cp.GridX, cp.GridY),
                    $"{cp.Name} em ({cp.GridX},{cp.GridY}) não pode ficar no chão da luta.");
                Assert.IsFalse(grid.IsBossArenaTile(cp.GridX, cp.GridY));
                // Nem no tile imediatamente vizinho da câmara (o portão é a exceção permitida? não: o checkpoint fica no vestíbulo).
                bool adjacentFight = false;
                int[] dx = { 1, -1, 0, 0 };
                int[] dy = { 0, 0, 1, -1 };
                for (int i = 0; i < 4; i++)
                {
                    int nx = cp.GridX + dx[i], ny = cp.GridY + dy[i];
                    if (grid.IsBossArenaTile(nx, ny)) adjacentFight = true;
                }
                if (cp.Name == "Socket_Checkpoint_BossEntry")
                    Assert.IsFalse(adjacentFight, "o checkpoint da entrada deve ficar antes do portão, não colado no chão da câmara");
            }
        }

        [Test]
        public void Checkpoint_da_entrada_fica_no_vestibulo_alcancavel_antes_do_portao()
        {
            var grid = Grid();
            var spawn = grid.FindSocket("Socket_PlayerSpawn_CenarioC");
            var entry = grid.FindSocket("Socket_Checkpoint_BossEntry");
            var boss = grid.FindSocket("Socket_Boss_ColossoSubterraneo");
            var mini = grid.FindSocket("Socket_MiniBoss_C_Gate");
            Assert.NotNull(spawn);
            Assert.NotNull(entry);
            Assert.NotNull(boss);
            Assert.NotNull(mini);

            Assert.IsTrue(grid.Walkable[entry.GridX, entry.GridY]);
            Assert.AreEqual(KharDunCenarioCTileKind.MiniBossArena, grid.Kinds[entry.GridX, entry.GridY],
                "checkpoint no vestíbulo (MiniBossArena), nunca na câmara");
            Assert.IsTrue(grid.IsReachable(spawn.GridX, spawn.GridY, entry.GridX, entry.GridY));
            Assert.IsTrue(grid.IsReachable(entry.GridX, entry.GridY, KharDunCenarioCGridData.GateMinX, KharDunCenarioCGridData.GateMinY),
                "do checkpoint dá para chegar ao portão");
            Assert.IsFalse(grid.IsBossFightCell(mini.GridX, mini.GridY), "o Mini-Chefe também fica fora da câmara");
            Assert.IsTrue(grid.IsBossFightCell(boss.GridX, boss.GridY), "o Boss nasce no chão da câmara");
            Assert.IsTrue(grid.IsBossArenaGateTile(KharDunCenarioCGridData.GateMinX, KharDunCenarioCGridData.GateMinY));
        }

        [Test]
        public void Baus_e_galeria_continuam_fora_da_luta_e_alcancaveis()
        {
            var grid = Grid();
            var spawn = grid.FindSocket("Socket_PlayerSpawn_CenarioC");
            foreach (var name in new[] { "Socket_Chest_C_North", "Socket_Chest_C_South", "Socket_CollapsingGallery_Korr", "Socket_MagmaRift_CrystalDrop" })
            {
                var s = grid.FindSocket(name);
                Assert.NotNull(s, name);
                if (name != "Socket_MagmaRift_CrystalDrop")
                {
                    Assert.IsFalse(grid.IsBossArenaTile(s.GridX, s.GridY), name);
                    Assert.IsTrue(grid.IsReachable(spawn.GridX, spawn.GridY, s.GridX, s.GridY), name);
                }
            }
        }

        [Test]
        public void Barreira_fecha_ao_entrar_abre_na_morte_do_Boss_e_reseta_na_morte_do_jogador()
        {
            var lockd = new CenarioCBossArenaLockdown();
            Assert.IsFalse(lockd.BarrierActive);

            lockd.OnPlayerEnteredArena(bossAlreadyDefeated: false);
            Assert.IsTrue(lockd.BarrierActive);
            Assert.IsTrue(lockd.IntroPlayed);

            lockd.OnBossDefeated();
            Assert.IsFalse(lockd.BarrierActive);

            lockd.OnPlayerEnteredArena(bossAlreadyDefeated: true);
            Assert.IsFalse(lockd.BarrierActive, "Boss já morto: a barreira não fecha de novo");

            lockd.OnPlayerEnteredArena(bossAlreadyDefeated: false);
            Assert.IsTrue(lockd.BarrierActive);
            lockd.OnPlayerDeathOrRewind();
            Assert.IsFalse(lockd.BarrierActive);
            Assert.IsFalse(lockd.IntroPlayed);

            lockd.Reconcile(playerInsideArena: true, bossAlreadyDefeated: false);
            Assert.IsTrue(lockd.BarrierActive, "load no meio da luta: barreira permanece");
            lockd.Reconcile(playerInsideArena: false, bossAlreadyDefeated: false);
            Assert.IsFalse(lockd.BarrierActive, "load no checkpoint de fora: barreira desliga");
        }

        [Test]
        public void Aviso_de_acerto_de_combate_e_suprimido_e_outros_toasts_passam()
        {
            Assert.IsTrue(CombatHitAnnouncement.ShouldSuppressToast(
                "Colosso Caranguejo Cósmico das Espadas acertou Attack3_SwordCleave causando 15 de dano"));
            Assert.IsTrue(CombatHitAnnouncement.ShouldSuppressToast(
                "Colosso Caranguejo Cosmic das Espadas acertou Attack1_ClawSmash causando 13 de damage!"));
            Assert.IsTrue(CombatHitAnnouncement.ShouldSuppressToast(
                "Attack2_PincerStun desviado fora do alcance!"));
            Assert.IsFalse(CombatHitAnnouncement.ShouldSuppressToast("Checkpoint automático salvo na entrada do Colosso Subterrâneo!"));
            Assert.IsFalse(CombatHitAnnouncement.ShouldSuppressToast("★ SUPER BAÚ DO TESOURO DROPADO NA ARENA!"));
            Assert.IsFalse(CombatHitAnnouncement.ShouldSuppressToast("O Colosso desperta!"));
            Assert.IsFalse(CombatHitAnnouncement.ShouldSuppressToast("CRISTAL COLETADO! A porta da caverna à frente se abriu."));
        }

        [Test]
        public void Nome_do_Boss_em_PT_e_o_equivalente_EN_nao_misturam_idioma()
        {
            Assert.AreEqual("Colosso Caranguejo Cósmico das Espadas", CrabBossCombatBrain.BossDisplayName);
            Assert.AreEqual("Cosmic Sword Crab Colossus", CrabBossCombatBrain.BossDisplayNameEn);
            Assert.IsFalse(CrabBossCombatBrain.BossDisplayName.Contains("Cosmic"));
            Assert.IsFalse(CrabBossCombatBrain.BossDisplayNameEn.Contains("das Espadas"));
            Assert.AreEqual("Cosmic Sword Crab Colossus",
                PlanetDiscover.Core.EnglishTextCatalog.Translate("Colosso Caranguejo Cósmico das Espadas"));
        }
    }
}
