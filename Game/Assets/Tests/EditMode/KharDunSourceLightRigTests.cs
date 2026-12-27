using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>06/12 (Mayke: "luz maior nos cristais ... ao ponto de iluminar os monstros, e nos fogos"): cristal e fogo iluminam de verdade.</summary>
    public class KharDunSourceLightRigTests
    {
        private readonly List<GameObject> _made = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            // Cena vazia: o editor pode ainda estar com Khar-Dûn aberto (capturas) e seus Light_FonteViva.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var g in _made) if (g != null) Object.DestroyImmediate(g);
            _made.Clear();
        }

        private GameObject Crystal(string name, Vector3 at)
        {
            var g = new GameObject(name);
            g.transform.position = at;
            var mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(mesh.GetComponent<Collider>());
            mesh.transform.SetParent(g.transform, false);
            mesh.transform.localPosition = Vector3.up * 0.6f;
            mesh.transform.localScale = new Vector3(0.8f, 1.2f, 0.8f);
            _made.Add(g);
            return g;
        }

        private static List<Light> RigLights()
        {
            var l = new List<Light>();
            foreach (var x in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (x.name == KharDunSourceLightRig.RigLightName) l.Add(x);
            return l;
        }

        [Test]
        public void Cristal_GanhaLuzQueAcendeMonstroA6e10m_SemSombra_ComPulso()
        {
            var c = Crystal("prop_crystal_cluster_07", new Vector3(5f, 0f, 5f));
            KharDunSourceLightRig.Apply(true);
            var lights = RigLights();
            Assert.AreEqual(1, lights.Count);
            var l = lights[0];
            Assert.AreEqual(LightType.Point, l.type);
            Assert.AreEqual(LightShadows.None, l.shadows, "cristal nunca faz sombra (orçamento)");
            Assert.Greater(l.color.b, l.color.r, "luz fria do cristal");
            Assert.GreaterOrEqual(l.transform.position.y, KharDunLightingProfile.CrystalLightHeight - 0.01f, "luz alta: poça larga");
            var el = l.GetComponent<KharDunEnvLight>();
            Assert.IsNotNull(el);
            Assert.AreEqual(KharDunEnvLight.Mode.CrystalPulse, el.LightMode);
            Assert.AreSame(c.transform, el.PulseAnchor, "pulso em fase com o material do cristal");
            Assert.IsFalse(el.AllowShadows);
            // monstro (peito a 1 m do chão) a 6 m e a 10 m da fonte: luz que se vê (inverso do quadrado + janela do URP)
            float h = l.transform.position.y - 1f;
            float e6 = KharDunEnvLight.IrradianceAt(el.BaseIntensity, el.BaseRange, Mathf.Sqrt(36f + h * h));
            float e10 = KharDunEnvLight.IrradianceAt(el.BaseIntensity, el.BaseRange, Mathf.Sqrt(100f + h * h));
            float e0 = KharDunEnvLight.IrradianceAt(el.BaseIntensity, el.BaseRange, l.transform.position.y);
            Assert.Greater(e6, 0.35f, "monstro a 6 m tem que acender");
            Assert.Greater(e10, 0.02f, "a 10 m ainda pega um pouco (alcance cobre)");
            Assert.Less(e0, 4.0f, "chão embaixo do cristal não estoura");
        }

        [Test]
        public void Rig_EIdempotente_ECristaisColadosDividemUmaLuz()
        {
            Crystal("prop_crystal_cluster_01", new Vector3(0f, 0f, 0f));
            Crystal("prop_crystal_cluster_02", new Vector3(1.8f, 0f, 0.6f));
            Crystal("ZA_prop_crystal_cluster_03", new Vector3(20f, 0f, 0f));
            KharDunSourceLightRig.Apply(true);
            KharDunSourceLightRig.Apply(true);
            Assert.AreEqual(2, RigLights().Count, "dois grupos = duas luzes, mesmo rodando duas vezes");
        }

        [Test]
        public void Cristal_ComLuzDaCena_SobeALuzEmVezDeDuplicar()
        {
            var c = Crystal("prop_crystal_pedestal_01", new Vector3(-8f, 0f, 3f));
            var lg = new GameObject("Light_Loop_00");
            _made.Add(lg);
            lg.transform.position = new Vector3(-8f, 2.9f, 3.2f);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(0.3f, 0.88f, 1f); l.intensity = 1f; l.range = 5.5f;
            var el = lg.AddComponent<KharDunEnvLight>();
            el.LightMode = KharDunEnvLight.Mode.CrystalPulse; el.BaseIntensity = 1f; el.BaseRange = 5.5f;
            KharDunSourceLightRig.Apply(true);
            Assert.AreEqual(0, RigLights().Count, "adota a luz que já existe");
            Assert.GreaterOrEqual(el.BaseIntensity, KharDunLightingProfile.Crystal.Intensity);
            Assert.GreaterOrEqual(el.BaseRange, KharDunLightingProfile.Crystal.Range);
            Assert.AreSame(c.transform, el.PulseAnchor);
        }

        [Test]
        public void FogoETocha_SobemParaOPiso_NuncaDescem_EFogoSemLuzGanhaUma()
        {
            var fire = new GameObject("ZA_Fogo_Nave_9"); _made.Add(fire);
            fire.transform.position = new Vector3(40f, 0f, 40f);
            var ch = new GameObject("Chamas"); ch.transform.SetParent(fire.transform, false); ch.AddComponent<ParticleSystem>();
            new GameObject("Brasas").transform.SetParent(fire.transform, false);

            var tg = new GameObject("Light_LuzAAA_Lanterna"); _made.Add(tg);
            tg.transform.position = new Vector3(-30f, 2.5f, 0f);
            var tl = tg.AddComponent<Light>(); tl.type = LightType.Point; tl.intensity = 12f; tl.range = 5f;
            var te = tg.AddComponent<KharDunEnvLight>(); te.LightMode = KharDunEnvLight.Mode.Torch; te.BaseIntensity = 12f; te.BaseRange = 5f;

            var big = new GameObject("Light_Big"); _made.Add(big);
            big.transform.position = new Vector3(-60f, 2.5f, 0f);
            var bl = big.AddComponent<Light>(); bl.type = LightType.Point; bl.intensity = 40f; bl.range = 20f;
            var be = big.AddComponent<KharDunEnvLight>(); be.LightMode = KharDunEnvLight.Mode.Torch; be.BaseIntensity = 40f; be.BaseRange = 20f;

            KharDunSourceLightRig.Apply(true);
            var fl = fire.transform.Find(KharDunSourceLightRig.RigLightName);
            Assert.IsNotNull(fl, "fogo sem luz ganha uma");
            var fe = fl.GetComponent<KharDunEnvLight>();
            Assert.AreEqual(KharDunEnvLight.Mode.Fire, fe.LightMode, "flicker de fogo");
            Assert.AreEqual(LightShadows.None, fl.GetComponent<Light>().shadows);
            Assert.GreaterOrEqual(te.BaseRange, KharDunLightingProfile.CaveLantern.Range);
            Assert.GreaterOrEqual(te.BaseIntensity, KharDunLightingProfile.CaveLantern.Intensity);
            Assert.AreEqual(40f, be.BaseIntensity, 1e-4f, "o que já é mais forte não desce");
            Assert.AreEqual(20f, be.BaseRange, 1e-4f);
        }

        [Test]
        public void NomesDeCristal_CobremTodosOsPropsDoCenario()
        {
            foreach (var n in new[] { "prop_crystal_cluster_3", "cristal_destino_01", "Cristal_Destino_02", "prop_crystal_pedestal", "prop_crystal_lantern_1", "ZA_prop_crystal_cluster_2", "ZA_Cristal_1" })
                Assert.IsTrue(KharDunSourceLightRig.IsCrystalPropName(n), n);
            Assert.IsFalse(KharDunSourceLightRig.IsCrystalPropName("cavern_crystal_bridge"), "ponte de cristal é estrutura de puzzle");
            Assert.IsFalse(KharDunSourceLightRig.IsCrystalPropName("rock_cluster"));
        }

        [Test]
        public void HueFrom_SaturaACorDaEmissao_ESemPistaUsaCiano()
        {
            var fb = KharDunLightingProfile.Crystal.Color;
            Assert.AreEqual(fb, KharDunSourceLightRig.HueFrom(Color.black, fb));
            var c = KharDunSourceLightRig.HueFrom(new Color(0.2f, 1.6f, 2.0f), fb);
            Assert.AreEqual(1f, c.maxColorComponent, 1e-4f);
            Assert.Greater(c.b, c.r);
        }

        [Test]
        public void Orcamento_ForwardPlus_MaisLuzesSemMaisSombra_EModoLeveContinua3()
        {
            Assert.GreaterOrEqual(KharDunEnvLight.MaxActiveDesktop, 16, "Forward+: cristais e fogos em volta do herói acesos juntos");
            Assert.LessOrEqual(KharDunEnvLight.MaxActiveDesktop, 24);
            Assert.LessOrEqual(KharDunLightingProfile.MaxShadowedDesktop, 2, "sombra só nas luzes-chave");
            Assert.AreEqual(3, PerformanceProfile.LowSpecMaxExtraLights, "modo leve segue com 3 pontuais");
            Assert.AreEqual(3, KharDunEnvLight.MaxActiveLowSpec);
        }

        [Test]
        public void Irradiancia_InversoDoQuadrado_ComJanelaDoURP()
        {
            Assert.AreEqual(10f / 16f, KharDunEnvLight.IrradianceAt(10f, 1000f, 4f), 1e-3f);
            Assert.AreEqual(0f, KharDunEnvLight.IrradianceAt(10f, 5f, 5f), 1e-5f, "fora do alcance = 0");
            Assert.AreEqual(KharDunEnvLight.IrradianceAt(10f, 20f, 0.2f), KharDunEnvLight.IrradianceAt(10f, 20f, KharDunEnvLight.MinLitDistance), 1e-5f);
        }
    }

    public class KharDunMonsterReadabilityTests
    {
        private const string RimShader = "Assets/Resources/Shaders/Monsters/PD_MonsterRimShell.shader";
        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var g in _made) if (g != null) Object.DestroyImmediate(g);
            _made.Clear();
        }

        [Test]
        public void PisoDeAlbedo_SoSobeOQueEEscuro_ComTeto()
        {
            Assert.AreEqual(1f, KharDunMonsterReadability.AlbedoLiftFor(0.5f));
            Assert.AreEqual(1f, KharDunMonsterReadability.AlbedoLiftFor(KharDunMonsterReadability.TargetAlbedoLuminance));
            Assert.AreEqual(KharDunMonsterReadability.MaxAlbedoLift, KharDunMonsterReadability.AlbedoLiftFor(0.005f), 1e-4f);
            Assert.AreEqual(KharDunMonsterReadability.TargetAlbedoLuminance / 0.05f, KharDunMonsterReadability.AlbedoLiftFor(0.05f), 1e-4f);
        }

        [Test]
        public void ShaderEMaterialDoContorno_ExistemECompilam()
        {
            var sh = AssetDatabase.LoadAssetAtPath<Shader>(RimShader);
            Assert.IsNotNull(sh);
            Assert.IsFalse(ShaderUtil.ShaderHasError(sh));
            const string matPath = "Assets/Resources/Materials/Monsters/Mat_MonsterRimShell.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(matPath) == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Resources/Materials/Monsters"))
                {
                    if (!AssetDatabase.IsValidFolder("Assets/Resources/Materials")) AssetDatabase.CreateFolder("Assets/Resources", "Materials");
                    AssetDatabase.CreateFolder("Assets/Resources/Materials", "Monsters");
                }
                var created = new Material(sh) { name = "Mat_MonsterRimShell" };
                created.SetColor("_RimColor", new Color(0.50f, 0.64f, 0.80f, 1f));
                created.SetFloat("_RimStrength", 0.42f);
                created.SetFloat("_RimPower", 2.6f);
                created.SetFloat("_TopBias", 0.45f);
                AssetDatabase.CreateAsset(created, matPath);
                AssetDatabase.SaveAssets();
            }
            var m = Resources.Load<Material>(KharDunMonsterReadability.RimMaterialResource);
            Assert.IsNotNull(m, "material em Resources (entra no build)");
            Assert.AreEqual(sh, m.shader);
            Color c = m.GetColor("_RimColor") * m.GetFloat("_RimStrength");
            Assert.Less(c.maxColorComponent, 0.8f, "contorno abaixo do limiar do bloom (≥ 0,95)");
        }

        [Test]
        public void Apply_ClareiaCopiaDoMaterial_NaoOAsset_EContornoUmaVez()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Assume.That(lit, Is.Not.Null);
            var mat = new Material(lit) { name = "Prop_teste_escuro" };
            mat.SetColor("_BaseColor", new Color(0.03f, 0.03f, 0.03f, 1f));
            _made.Add(mat);
            var mon = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            mon.name = "khardun_scout_teste";
            _made.Add(mon);
            var r = mon.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            var weapon = GameObject.CreatePrimitive(PrimitiveType.Cube);
            weapon.name = "MonsterWeapon_R";
            weapon.transform.SetParent(mon.transform, false);
            var wm = new Material(lit) { name = "wpn" }; wm.SetColor("_BaseColor", new Color(0.03f, 0.03f, 0.03f, 1f)); _made.Add(wm);
            weapon.GetComponent<MeshRenderer>().sharedMaterial = wm;

            KharDunMonsterReadability.Apply(mon);
            KharDunMonsterReadability.Apply(mon);

            Assert.AreEqual(new Color(0.03f, 0.03f, 0.03f, 1f), mat.GetColor("_BaseColor"), "asset original intacto");
            var mats = r.sharedMaterials;
            Assert.AreNotSame(mat, mats[0], "corpo usa cópia clareada");
            Assert.Greater(mats[0].GetColor("_BaseColor").r, 0.03f * 1.5f);
            foreach (var m in mats)
                Assert.AreNotSame(KharDunMonsterReadability.RimMaterial, m, "contorno não entra mais no renderer opaco");
            int rimCopies = 0;
            for (int i = 0; i < r.transform.childCount; i++)
                if (r.transform.GetChild(i).name == KharDunMonsterReadability.RimCopyName) rimCopies++;
            Assert.AreEqual(1, rimCopies, "um contorno só em filho separado, mesmo aplicando duas vezes");
            var rimChild = r.transform.Find(KharDunMonsterReadability.RimCopyName);
            Assert.IsNotNull(rimChild, "filho de contorno separado criado");
            var rimRenderer = rimChild.GetComponent<Renderer>();
            Assert.IsNotNull(rimRenderer, "filho de contorno possui Renderer");
            Assert.AreEqual(1, rimRenderer.sharedMaterials.Length, "cápsula tem 1 submalha no contorno");
            Assert.AreSame(KharDunMonsterReadability.RimMaterial, rimRenderer.sharedMaterials[0], "contorno usa RimMaterial");
            var rimFollow = rimChild.GetComponent<MonsterRimFollow>();
            Assert.IsNotNull(rimFollow, "filho de contorno possui MonsterRimFollow");
            Assert.AreSame(r, rimFollow.Source, "MonsterRimFollow acompanha o renderer fonte");
            Assert.AreSame(wm, weapon.GetComponent<MeshRenderer>().sharedMaterial, "arma fica com o material dela");
            Assert.IsNull(weapon.transform.Find(KharDunMonsterReadability.RimCopyName), "arma não ganha contorno");
        }
    }
}
