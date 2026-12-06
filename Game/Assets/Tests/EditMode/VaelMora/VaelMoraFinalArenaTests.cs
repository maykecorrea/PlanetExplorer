using NUnit.Framework;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode.VaelMora
{
    /// <summary>Arena do boss final (arte do Mayke): anel fechado de nichos, passagem sul, checkpoint fora da câmara, barreira.</summary>
    public class VaelMoraFinalArenaTests
    {
        [Test]
        public void ArenaFinal_AnelDeNichos_CheckpointForaDaCamara_BarreiraSoNaLuta()
        {
            var go = new GameObject("VM_FinalArena");
            try
            {
                var w = VaelMoraWorldBuilder.Build(go.transform);
                Assert.IsTrue(VaelMoraWorldBuilder.ArenaArtActive, "prefabs arena_* em Resources/Models/VaelMora");
                var root = w.GuardianArenaRoot; root.gameObject.SetActive(true);
                int niches = 0, crystals = 0;
                foreach (Transform t in root) { if (t.name.StartsWith("Arena_Niche_")) niches++; if (t.name.StartsWith("Arena_NicheCrystal_")) crystals++; }
                Assert.AreEqual(VaelMoraWorldBuilder.ArenaBays - 1, niches, "anel completo menos a passagem sul");
                Assert.AreEqual(niches, crystals, "um cristal por nicho");
                Assert.IsNotNull(root.Find("Arena_Gate_Arch")); Assert.IsNotNull(root.Find("Arena_CosmicSky")); Assert.IsNotNull(root.Find("Arena_GodRays")); Assert.IsNotNull(root.Find("ART_arena_piso_circulo"));
                Assert.IsNotNull(root.Find("Arena_Portal")); Assert.IsNotNull(root.Find("Arena_Dais"));
                // checkpoint/respawn no vestíbulo: fora do raio da muralha e longe do chão da luta
                var cp = VaelMoraWorldBuilder.ArenaCheckpointLocal;
                Assert.Greater(new Vector2(cp.x, cp.z).magnitude, VaelMoraWorldBuilder.ArenaWallRadius + VaelMoraWorldBuilder.ArenaNicheBack + 2f);
                Assert.IsNotNull(w.ArenaCheckpoint); Assert.IsNotNull(w.ArenaBarrier);
                Assert.IsFalse(w.ArenaBarrier.gameObject.activeSelf, "entrada aberta até a luta começar");
                Assert.IsNotNull(w.ArenaBarrier.GetComponent<Collider>(), "barreira sólida quando selada");
                // boss nasce no estrado, dentro da câmara
                var b = VaelMoraWorldBuilder.BossSpawnWorld - w.GuardianArenaCenter;
                Assert.Less(new Vector2(b.x, b.z).magnitude, VaelMoraWorldBuilder.ArenaDaisRadius);
                // ganchos para o boss: 8 anéis da mandala, um nicho endereçável por cristal, céu e raios
                var rig = w.ArenaRig; Assert.IsNotNull(rig);
                Assert.AreEqual(VaelMoraWorldBuilder.ArenaRingRadii.Length, rig.RingCount);
                Assert.AreEqual(niches, rig.NicheCount); Assert.IsNotNull(rig.Sky); Assert.IsNotNull(rig.GodRays); Assert.IsNotNull(rig.Mandala);
                rig.SetPalette(VaelArenaPalette.Ambar); rig.SetRingGlow(3, 5f); rig.SetNicheLit(0, 4f); rig.ResetRings(); rig.SetAllNichesLit(1f);
                Assert.AreEqual(VaelArenaPalette.Ambar, rig.Palette);
                Assert.AreEqual(4, rig.ActiveNiches.Length, "integração expõe só 4 nichos ao IVaelArena");
                for (int k = 0; k < 4; k++) { Assert.IsNotNull(rig.ActiveNicheCrystal(k)); rig.SetActiveNicheLit(k, 3f); }
                Assert.Greater(VaelMoraWorldBuilder.BossHeightMeters, VaelMoraWorldBuilder.ArenaNicheHeight + 3f, "cabeça e chifres acima dos arcos");
                Physics.SyncTransforms();
                var c = w.GuardianArenaCenter;
                bool Ground(Vector3 l) => Physics.Raycast(c + l + Vector3.up * 1.2f, Vector3.down, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool Blocked(Vector3 l) => Physics.CheckCapsule(c + l + Vector3.up * 0.9f, c + l + Vector3.up * 1.7f, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float R = VaelMoraWorldBuilder.ArenaWallRadius;
                foreach (var l in new[] { Vector3.zero, new Vector3(0, 0, -20f), VaelMoraWorldBuilder.ArenaGateLocal, new Vector3(0, 0, -R - 1.2f), cp }) Assert.IsTrue(Ground(l), "chão em " + l);
                Assert.IsTrue(Ground(VaelMoraWorldBuilder.BossSpawnWorld - c), "chão no spawn do boss");
                foreach (float ang in new[] { 0f, 60f, 95f, 250f }) Assert.IsTrue(Blocked(Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, R - 0.4f)), "parede de nichos a " + ang + "°");
                Assert.IsFalse(Blocked(new Vector3(0, 0, -R + 0.4f)), "passagem sul livre");
                Assert.IsFalse(Blocked(cp), "checkpoint livre");
                w.ArenaBarrier.gameObject.SetActive(true); Physics.SyncTransforms();
                Assert.IsTrue(Blocked(VaelMoraWorldBuilder.ArenaGateLocal), "barreira selada bloqueia a passagem");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
