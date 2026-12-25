using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Bloqueio invisível em rampa/rocha estratificada (Khar-Dûn): a cápsula não pode ser barrada por um collider de rampa
    /// ou de rocha em camadas só porque o AABB dele sobe até o ponto mais alto, se a superfície sob o herói é baixa.
    /// </summary>
    public class InvisibleBlockRockRampTests
    {
        private GameObject _go;

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
        }

        /// <summary>Cunha fechada: sobe de y=0 em z=0 até y=rise em z=run; largura width (x de -w/2 a w/2).</summary>
        private GameObject MakeWedge(float run, float rise, float width)
        {
            float w = width * 0.5f;
            var m = new Mesh { name = "TestWedge" };
            m.vertices = new[]
            {
                new Vector3(-w, 0f, 0f), new Vector3(w, 0f, 0f),       // 0,1 pé (alto 0)
                new Vector3(-w, rise, run), new Vector3(w, rise, run), // 2,3 topo
                new Vector3(-w, 0f, run), new Vector3(w, 0f, run)      // 4,5 base traseira
            };
            m.triangles = new[]
            {
                0, 2, 3, 0, 3, 1,   // rampa (normal para cima)
                4, 5, 3, 4, 3, 2,   // face traseira
                0, 1, 5, 0, 5, 4,   // fundo
                0, 4, 2,            // lado -x
                1, 3, 5             // lado +x
            };
            m.RecalculateNormals();
            m.RecalculateBounds();
            var go = new GameObject("prop_rock_ramp_test");
            go.AddComponent<MeshCollider>().sharedMesh = m;
            Physics.SyncTransforms();
            return go;
        }

        [Test]
        public void GentleRamp_DoesNotBlockCapsule_ThatStandsOnItsSurface()
        {
            _go = MakeWedge(run: 6f, rise: 2.4f, width: 4f); // ~22°; AABB sobe 2,4 m (> degrau de 0,6 m)
            var col = _go.GetComponent<MeshCollider>();
            // no pé e a meio da rampa o herói está sobre a superfície (groundY = altura da rampa no ponto)
            for (float z = 0.4f; z <= 3.7f; z += 0.8f)
            {
                float gy = z * (2.4f / 6f);
                var pos = new Vector3(0f, gy, z);
                Assert.IsTrue(CharacterCollisionSweep.ColliderBlocksStanding(col, gy, CharacterCollisionSweep.DefaultMaxStepUpMeters),
                    "pré-condição: pelo AABB o collider bloquearia");
                Assert.IsTrue(CharacterCollisionSweep.IsWalkableSurfaceUnder(col, pos, gy,
                    CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight, CharacterCollisionSweep.DefaultMaxStepUpMeters),
                    $"rampa suave tem de ser chão em z={z:F1}");
                Assert.IsFalse(CharacterCollisionSweep.IsBlockedAt(pos, gy), $"parede invisível em z={z:F1}");
            }
        }

        [Test]
        public void SteepFace_StillBlocks()
        {
            _go = MakeWedge(run: 1.0f, rise: 2.4f, width: 4f); // ~67°: paredão
            var col = _go.GetComponent<MeshCollider>();
            float gy = 0.5f * 2.4f;
            Assert.IsFalse(CharacterCollisionSweep.IsWalkableSurfaceUnder(col, new Vector3(0f, gy, 0.5f), gy,
                CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight, CharacterCollisionSweep.DefaultMaxStepUpMeters));
            Assert.IsTrue(CharacterCollisionSweep.IsBlockedAt(new Vector3(0f, 0f, 0.5f), 0f));
        }

        [Test]
        public void TallBox_StillBlocks()
        {
            _go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _go.transform.localScale = new Vector3(2f, 3f, 2f);
            _go.transform.position = new Vector3(0f, 1.5f, 0f);
            Physics.SyncTransforms();
            Assert.IsTrue(CharacterCollisionSweep.IsBlockedAt(new Vector3(0f, 0f, 1.1f), 0f), "encostado na parede");
            Assert.IsTrue(CharacterCollisionSweep.IsBlockedAt(new Vector3(0f, 0f, 0f), 0f), "dentro do bloco");
        }

        [Test]
        public void SideRayVerticalFace_DoesNotCountAsWalkableSurface()
        {
            // Parede quase vertical (run=0.05m, rise=2.4m -> normal.y ~ 0.02):
            // Em z=-0.05 o raio central (i=0) erra a rampa, mas o raio frontal +z (i=3) atinge a face
            // abaixo de limitY (0.62m). Nao pode liberar como chao caminhavel.
            _go = MakeWedge(run: 0.05f, rise: 2.4f, width: 4f);
            var col = _go.GetComponent<MeshCollider>();
            Assert.IsFalse(CharacterCollisionSweep.IsWalkableSurfaceUnder(
                col, new Vector3(0f, 0f, -0.05f), 0f,
                radius: 0.06f, height: CharacterCollisionSweep.DefaultHeight,
                maxStepUp: CharacterCollisionSweep.DefaultMaxStepUpMeters));
        }
    }
}
