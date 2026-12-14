using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Área Segura da base + checkpoint inicial (t673u): regras puras.</summary>
    public class SafeAreaRulesTests
    {
        // Âncoras reais do Cenário A (Scene_KharDun_CenarioA.unity): nave e spawn do herói, em metros (XZ).
        private static readonly Vector2 Ship = new Vector2(20.8f, 88.0f);
        private static readonly Vector2 Spawn = new Vector2(36.8f, 72.0f);

        // Casas dos monstros mais próximos do spawn (Socket_Encounter_*): ZS1_02, ZS1_01, ZS1_03, ZL1_01, B1_01, M1_01.
        private static readonly Vector2[] NearestEnemyHomes =
        {
            new Vector2(52.8f, 62.4f), new Vector2(56.0f, 59.2f), new Vector2(59.2f, 62.4f),
            new Vector2(62.4f, 78.4f), new Vector2(56.0f, 43.2f), new Vector2(75.2f, 78.4f)
        };

        [Test]
        public void IsInside_BoundaryInclusive_AndOutside()
        {
            Assert.IsTrue(SafeAreaRules.IsInside(0f, 0f, 0f, 0f, 18f));
            Assert.IsTrue(SafeAreaRules.IsInside(18f, 0f, 0f, 0f, 18f));
            Assert.IsFalse(SafeAreaRules.IsInside(18.01f, 0f, 0f, 0f, 18f));
            Assert.IsFalse(SafeAreaRules.IsInside(13f, 13f, 0f, 0f, 18f)); // diagonal ~18,4
        }

        [Test]
        public void HeroInside_HasExitHysteresis()
        {
            float r = 18f;
            Assert.IsTrue(SafeAreaRules.NextHeroInside(false, 17.9f, r));
            Assert.IsFalse(SafeAreaRules.NextHeroInside(false, 18.5f, r));      // fora: precisa entrar de verdade
            Assert.IsTrue(SafeAreaRules.NextHeroInside(true, 18.5f, r));        // dentro: não pisca na borda
            Assert.IsFalse(SafeAreaRules.NextHeroInside(true, r + SafeAreaRules.ExitHysteresisMeters + 0.01f, r));
        }

        [Test]
        public void Leash_WhenHeroInsideOrEnemyInside_OnlyForHuntingEnemies()
        {
            Assert.IsTrue(SafeAreaRules.ShouldLeashEnemy(heroInside: true, enemyInside: false, enemyHunting: true));
            Assert.IsTrue(SafeAreaRules.ShouldLeashEnemy(false, true, true));      // monstro não entra
            Assert.IsFalse(SafeAreaRules.ShouldLeashEnemy(false, false, true));    // perseguição normal fora da área
            Assert.IsFalse(SafeAreaRules.ShouldLeashEnemy(true, true, false));     // quem não caça não é tocado
        }

        [Test]
        public void NoAggroAndNoDamage_InsideOnly()
        {
            Assert.IsTrue(SafeAreaRules.BlocksAggro(true));
            Assert.IsFalse(SafeAreaRules.BlocksAggro(false));
            Assert.IsTrue(SafeAreaRules.BlocksIncomingDamage(true));
            Assert.IsFalse(SafeAreaRules.BlocksIncomingDamage(false));
        }

        [Test]
        public void TryPushOutside_MovesInsideSpawnsRadiallyBeyondRadiusPlusClearance()
        {
            Assert.IsFalse(SafeAreaRules.TryPushOutside(40f, 0f, 0f, 0f, 18f, 4f, out float ox, out float oz));
            Assert.AreEqual(40f, ox, 1e-4f); Assert.AreEqual(0f, oz, 1e-4f);

            Assert.IsTrue(SafeAreaRules.TryPushOutside(6f, 8f, 0f, 0f, 18f, 4f, out float nx, out float nz));
            Assert.AreEqual(22f, Mathf.Sqrt(nx * nx + nz * nz), 1e-3f);
            Assert.AreEqual(0.6f, nx / 22f, 1e-3f); // mesma direção (6,8)/10
            Assert.IsTrue(SafeAreaRules.IsSpawnAllowed(nx, nz, 0f, 0f, 18f));

            Assert.IsTrue(SafeAreaRules.TryPushOutside(0f, 0f, 0f, 0f, 18f, 4f, out nx, out nz)); // exatamente no centro
            Assert.AreEqual(22f, Mathf.Sqrt(nx * nx + nz * nz), 1e-3f);
        }

        [Test]
        public void Regen_AccumulatesFractionsAndReturnsWholePoints()
        {
            float acc = 0f;
            Assert.AreEqual(2, SafeAreaRules.ConsumeRegen(ref acc, 100, SafeAreaRules.HpRegenFractionPerSecond, 1f), "1 s a 2%/s de 100 HP = 2 pontos.");
            Assert.AreEqual(0, SafeAreaRules.ConsumeRegen(ref acc, 100, SafeAreaRules.HpRegenFractionPerSecond, 0.1f), "0,2 ponto: ainda acumulando.");
            Assert.AreEqual(1, SafeAreaRules.ConsumeRegen(ref acc, 100, SafeAreaRules.HpRegenFractionPerSecond, 0.45f), "0,2 + 0,9 = 1,1 → 1 ponto, sobra 0,1.");
            Assert.AreEqual(0, SafeAreaRules.ConsumeRegen(ref acc, 0, 0.02f, 1f));
            float acc2 = 0f;
            Assert.AreEqual(0, SafeAreaRules.ConsumeRegen(ref acc2, 20, 0.02f, 0.1f), "pouco HP máx: fração só vira ponto depois de acumular.");
        }

        [Test]
        public void BaseCenter_CoversShipAndSpawn_AndNoExistingEnemyHomeIsInside()
        {
            Vector2 c = SafeAreaRules.ComputeCenter(Ship, Spawn);
            float r = SafeAreaRules.DefaultRadiusMeters;
            Assert.IsTrue(SafeAreaRules.IsInside(Ship.x, Ship.y, c.x, c.y, r), "nave dentro da área");
            Assert.IsTrue(SafeAreaRules.IsInside(Spawn.x, Spawn.y, c.x, c.y, r), "spawn do herói dentro da área");
            foreach (var h in NearestEnemyHomes)
                Assert.IsTrue(SafeAreaRules.IsSpawnAllowed(h.x, h.y, c.x, c.y, r), $"casa de monstro ({h.x},{h.y}) fora da área");
        }

        [Test]
        public void StartCheckpoint_IsNearSpawnTowardShip_InsideSafeArea_AndNotInstantlyTriggered()
        {
            Vector2 cp = SafeAreaRules.ComputeStartCheckpoint(Spawn, Ship, SafeAreaRules.StartCheckpointOffsetMeters);
            Assert.AreEqual(SafeAreaRules.StartCheckpointOffsetMeters, Vector2.Distance(cp, Spawn), 1e-3f);
            Assert.Less(Vector2.Distance(cp, Ship), Vector2.Distance(Spawn, Ship), "fica entre o spawn e a nave");
            Vector2 c = SafeAreaRules.ComputeCenter(Ship, Spawn);
            Assert.IsTrue(SafeAreaRules.IsInside(cp.x, cp.y, c.x, c.y, SafeAreaRules.DefaultRadiusMeters));
            // O herói nasce fora do raio de ativação automática: ativa ao andar até o checkpoint, não no frame 0.
            Assert.Greater(SafeAreaRules.StartCheckpointOffsetMeters, KharDunSceneRuntimeController.CheckpointAutoTriggerRadiusMeters);
            Assert.AreEqual("Socket_Checkpoint_A", KharDunSceneRuntimeController.StartCheckpointSocketName);
        }

        [Test]
        public void Radius_IsConfigurable_WithFloor()
        {
            float old = SafeAreaRules.RadiusMeters;
            try
            {
                SafeAreaRules.RadiusMeters = 20f;
                Assert.AreEqual(20f, SafeAreaRules.RadiusMeters, 1e-4f);
                SafeAreaRules.RadiusMeters = 0f;
                Assert.AreEqual(3f, SafeAreaRules.RadiusMeters, 1e-4f);
            }
            finally { SafeAreaRules.RadiusMeters = old; }
        }
    }
}
