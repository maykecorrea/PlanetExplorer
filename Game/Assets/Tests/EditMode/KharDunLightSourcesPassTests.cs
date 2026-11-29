using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Passe AAA das fontes de luz (fogo, cristal, luz poluída) — 29/11.</summary>
    public class KharDunLightSourcesPassTests
    {
        private const string CrystalShader = "Assets/Resources/Shaders/Environment/PD_KharDunCrystalFaceted.shader";

        [Test]
        public void CrystalPulse_FicaEntre0e1_EUsaAMesmaFaseDoShader()
        {
            var p = new Vector3(228f, 3.4f, 107f);
            float phase = Mathf.Abs(p.x * 12.9898f + p.z * 78.233f) % 97f; // fmod(abs(x*12.9898 + z*78.233), 97) no HLSL
            Assert.AreEqual(phase, KharDunEnvLight.CrystalPhase(p), 1e-4f);
            for (float t = 0f; t < 20f; t += 0.37f)
            {
                float v = KharDunEnvLight.CrystalPulse01(t, p);
                Assert.That(v, Is.InRange(0f, 1f));
                Assert.AreEqual(0.5f + 0.5f * Mathf.Sin(t * KharDunEnvLight.CrystalPulseSpeed + phase), v, 1e-4f);
            }
        }

        [Test]
        public void OrcamentoPorArea_SoCortaAcimaDoTeto_ENaoApagaTudo()
        {
            Assert.AreEqual(1f, KharDunEnvLight.AreaScaleFor(0f));
            Assert.AreEqual(1f, KharDunEnvLight.AreaScaleFor(KharDunEnvLight.MaxLitAtFocus));
            Assert.AreEqual(KharDunEnvLight.MaxLitAtFocus / 10f, KharDunEnvLight.AreaScaleFor(10f), 1e-4f);
            Assert.AreEqual(0.45f, KharDunEnvLight.AreaScaleFor(1000f), 1e-4f);
        }

        [Test]
        public void ShaderDoCristalFacetado_ExisteECompila()
        {
            var sh = AssetDatabase.LoadAssetAtPath<Shader>(CrystalShader);
            Assert.IsNotNull(sh, "shader do cristal ausente");
            Assert.IsFalse(ShaderUtil.ShaderHasError(sh), "shader do cristal com erro de compilação");
        }

        [Test]
        public void CenaA_FogueiraTemChamaEmFlipbook_LuzQuente_ECristaisFacetados()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Scene_KharDun_CenarioA.unity", OpenSceneMode.Single);
            var fire = GameObject.Find("ZA_Fogueira_Acampamento");
            Assert.IsNotNull(fire, "fogueira do acampamento ausente");
            var flames = fire.transform.Find("Chamas")?.GetComponent<ParticleSystem>();
            Assert.IsNotNull(flames, "chama ausente");
            Assert.IsTrue(flames.textureSheetAnimation.enabled, "chama tem de ser flipbook (não sprite chapado)");
            Assert.IsNotNull(fire.transform.Find("Brasas"), "sem brasas subindo");
            Assert.IsNotNull(fire.transform.Find("Fumaca"), "sem fumaça");
            Assert.IsNotNull(fire.transform.Find("LS_Lenha"), "fogueira sem lenha");

            // luz quente ≈2000K com flicker perto da fogueira, com sombra (é uma das importantes)
            Light warm = null;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type != LightType.Point) continue;
                var d = l.transform.position - fire.transform.position; d.y = 0f;
                if (d.magnitude < 1.0f && l.GetComponent<KharDunEnvLight>()?.LightMode == KharDunEnvLight.Mode.Fire) warm = l;
            }
            Assert.IsNotNull(warm, "fogueira sem luz de fogo");
            Assert.Greater(warm.color.r, warm.color.g);
            Assert.Greater(warm.color.g, warm.color.b);
            Assert.AreNotEqual(LightShadows.None, warm.shadows);

            int faceted = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.shader != null && m.shader.name == "PlanetDiscover/KharDun/CrystalFaceted") faceted++;
            Assert.Greater(faceted, 0, "nenhum cristal com o material facetado");
        }

        [TestCase("Assets/Scenes/Scene_KharDun_CenarioA.unity")]
        [TestCase("Assets/Scenes/Scene_KharDun_CenarioB.unity")]
        [TestCase("Assets/Scenes/Scene_KharDun_CenarioC.unity")]
        public void Cenas_NoMaximo3PontuaisComSombra_ENenhumaLuzGigante(string scene)
        {
            EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            int shadowed = 0;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (!l.enabled || l.type == LightType.Directional) continue;
                if (l.shadows != LightShadows.None) shadowed++;
                if (l.GetComponent<KharDunEnvLight>() != null)
                    Assert.LessOrEqual(l.range, 22f, $"{l.name}: alcance {l.range} lava a cena (luz poluída)");
            }
            Assert.LessOrEqual(shadowed, 3, "sombra de luz pontual só nas fontes importantes");
        }
    }
}
