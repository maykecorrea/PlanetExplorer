using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Party;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Serviço único de acompanhantes: transições de mapa, teleporte, load, nave (posto fixo) e
    /// morte (mesmo caminho, não exclusivo).
    /// </summary>
    public class CompanionEscortRulesTests
    {
        [Test]
        public void FollowsEverywhere_ExceptInsideTheMotherShip()
        {
            Assert.IsTrue(CompanionEscortRules.ShouldFollow(CompanionEscortLocation.Exploration));
            Assert.IsFalse(CompanionEscortRules.ShouldFollow(CompanionEscortLocation.MotherShipInterior),
                "na nave cada personagem fica no próprio posto");
            Assert.IsTrue(CompanionEscortRules.PetFollowsOn(CompanionEscortLocation.MotherShipInterior),
                "o pet continua seguindo na nave (já era o contrato)");
        }

        [Test]
        public void SoftTeleport_WhenFartherThan25m_OrWhenNoPathBeyond2m()
        {
            Assert.IsFalse(CompanionEscortRules.ShouldSoftTeleport(8f, hasNavigablePath: true));
            Assert.IsFalse(CompanionEscortRules.ShouldSoftTeleport(25f, hasNavigablePath: true));
            Assert.IsTrue(CompanionEscortRules.ShouldSoftTeleport(25.01f, hasNavigablePath: true));
            Assert.IsTrue(CompanionEscortRules.ShouldSoftTeleport(26f, hasNavigablePath: true));

            Assert.IsFalse(CompanionEscortRules.ShouldSoftTeleport(1.5f, hasNavigablePath: false),
                "perto demais: não pisca no peito do herói");
            Assert.IsTrue(CompanionEscortRules.ShouldSoftTeleport(2.01f, hasNavigablePath: false),
                "sem caminho (barreira da arena / porta da caverna) puxa na hora");
        }

        [Test]
        public void EscortSlot_IsBehindTheHero_NotInsideThem()
        {
            CompanionEscortRules.ComputeEscortSlot(10f, 20f, 0f, 1f, out float x, out float z);
            Assert.AreEqual(10f + CompanionEscortRules.LateralOffsetMeters, x, 1e-3f);
            Assert.AreEqual(20f - CompanionEscortRules.BehindHeroMeters, z, 1e-3f);
            Assert.Greater(CompanionEscortRules.FlatDistance(10f, 20f, x, z), 1.4f);
        }

        [Test]
        public void EveryRelocateReason_SharesTheSameEscortService_DeathIsNotUnique()
        {
            foreach (CompanionRelocateReason reason in System.Enum.GetValues(typeof(CompanionRelocateReason)))
                Assert.IsTrue(CompanionEscortRules.SharesEscortService(reason), reason.ToString());
        }

        [Test]
        public void MapTransition_Teleport_SaveLoad_AndDeath_AllPlacePartnerBesideHero()
        {
            var reasons = new[]
            {
                CompanionRelocateReason.MapTransition,
                CompanionRelocateReason.Teleport,
                CompanionRelocateReason.SaveLoad,
                CompanionRelocateReason.DeathRespawn,
                CompanionRelocateReason.SceneInit,
                CompanionRelocateReason.CutsceneEnd,
                CompanionRelocateReason.LeaveShip,
                CompanionRelocateReason.StuckOrNoPath
            };

            foreach (var reason in reasons)
            {
                var hero = new GameObject("EscortHero_" + reason);
                var partner = new GameObject("EscortPartner_" + reason);
                try
                {
                    hero.transform.position = new Vector3(40f, 1f, -8f);
                    hero.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
                    // Começa longe (como o NPC do morro / placeholder da cena anterior).
                    partner.transform.position = new Vector3(-80f, 4f, 90f);

                    Assert.IsTrue(CompanionEscortRules.ShouldFollow(CompanionEscortLocation.Exploration));
                    Assert.IsTrue(CompanionEscortService.PlacePartnerBesideHero(
                        hero.transform, partner.transform, 0f,
                        walkable: (Vector3 p, out float y) => { y = 1f; return true; },
                        sampleGroundY: (p, fallback) => fallback));

                    float dist = CompanionEscortRules.FlatDistance(
                        hero.transform.position.x, hero.transform.position.z,
                        partner.transform.position.x, partner.transform.position.z);
                    Assert.Less(dist, 4f, reason + " deveria colocar o parceiro ao lado, não só a morte");
                    Assert.Greater(dist, 1f, reason + " não deve nascer dentro do herói");
                }
                finally
                {
                    Object.DestroyImmediate(hero);
                    Object.DestroyImmediate(partner);
                }
            }
        }

        [Test]
        public void MotherShip_PolicyKeepsPartnerAtStation_EvenIfHeroMoves()
        {
            Assert.IsFalse(CompanionEscortRules.ShouldFollow(CompanionEscortLocation.MotherShipInterior));
            var hero = new GameObject("ShipHero");
            var partner = new GameObject("ShipValeriusStation");
            try
            {
                var station = new Vector3(12f, 0.2f, 3f);
                partner.transform.position = station;
                hero.transform.position = new Vector3(0f, 0.2f, 0f);
                // A apresentação só chama PlacePartnerBesideHero quando ShouldFollow é true.
                if (CompanionEscortRules.ShouldFollow(CompanionEscortLocation.MotherShipInterior))
                    CompanionEscortService.PlacePartnerBesideHero(hero.transform, partner.transform, 0f, null, null);
                Assert.AreEqual(station.x, partner.transform.position.x, 1e-4f);
                Assert.AreEqual(station.z, partner.transform.position.z, 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(hero);
                Object.DestroyImmediate(partner);
            }
        }

        [Test]
        public void MissingPlaceholder_SpawnsRuntimePartner_BesideHero()
        {
            var hero = new GameObject("SpawnHero");
            Transform spawned = null;
            try
            {
                hero.transform.position = new Vector3(5f, 0f, 5f);
                hero.transform.rotation = Quaternion.identity;
                Assert.IsNull(CompanionEscortService.FindExistingPartnerActor(null));

                var go = CompanionEscortService.SpawnRuntimeValerius(
                    hero.transform.position, 90f, null, 0f, out float foot, hero.transform);
                Assert.IsNotNull(go);
                spawned = go.transform;
                Assert.AreEqual(HeroRuntimeSpawnAndLocomotion.RuntimeValeriusPartnerName, go.name);
                Assert.IsNotNull(CompanionEscortService.FindExistingPartnerActor(null));

                CompanionEscortService.PlacePartnerBesideHero(
                    hero.transform, spawned, foot,
                    (Vector3 p, out float y) => { y = 0f; return true; },
                    (p, fallback) => fallback);
                float dist = CompanionEscortRules.FlatDistance(
                    hero.transform.position.x, hero.transform.position.z,
                    spawned.position.x, spawned.position.z);
                Assert.Less(dist, 4f);
            }
            finally
            {
                if (spawned != null) Object.DestroyImmediate(spawned.gameObject);
                Object.DestroyImmediate(hero);
            }
        }

        [Test]
        public void KnownPartnerNames_CoverCaveScenesAndRuntimeFallback()
        {
            CollectionAssert.Contains(CompanionEscortService.KnownPartnerActorNames, "NPC_ValeriusKorr_Leste");
            CollectionAssert.Contains(CompanionEscortService.KnownPartnerActorNames, "Preview_Korr_Partner_B");
            CollectionAssert.Contains(CompanionEscortService.KnownPartnerActorNames, "Preview_Korr_C");
            CollectionAssert.Contains(CompanionEscortService.KnownPartnerActorNames, HeroRuntimeSpawnAndLocomotion.RuntimeValeriusPartnerName);
        }
    }
}
