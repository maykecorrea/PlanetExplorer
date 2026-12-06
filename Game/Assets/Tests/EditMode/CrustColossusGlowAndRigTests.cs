using System.IO;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Colosso de Pedra da Crosta (Mayke t535u): "a luz desse monstro não existe, coloca luz no coração e nas ranhuras" +
    /// "ele está com o corpo todo deformado". Garante: malha original (braços não esticados) no rig Humanoid válido, emissivo HDR
    /// (fissuras + coração) no material, batimento e luz do peito leves (1 point light, sem sombra).
    /// </summary>
    public class CrustColossusGlowAndRigTests
    {
        private const string Species = "monster_colosso_pedra_general";
        private GameObject _go;

        [TearDown]
        public void Cleanup()
        {
            if (_go != null) Object.DestroyImmediate(_go);
            _go = null;
        }

        [Test]
        public void Batimento_lub_dub_fica_entre_0_e_1_e_e_periodico()
        {
            float period = 60f / MonsterEmberGlow.BeatsPerMinute;
            float max = 0f, min = 1f;
            for (float t = 0f; t < period; t += period / 400f)
            {
                float v = MonsterEmberGlow.Heartbeat(t);
                Assert.That(v, Is.InRange(0f, 1f));
                Assert.AreEqual(v, MonsterEmberGlow.Heartbeat(t + period * 3f), 1e-3f, "periódico");
                max = Mathf.Max(max, v); min = Mathf.Min(min, v);
            }
            Assert.Greater(max, 0.95f, "o lub chega ao pico");
            Assert.Less(min, 0.05f, "entre as batidas repousa");
            Assert.Greater(MonsterEmberGlow.Heartbeat(period * 0.27f), 0.5f, "dub existe (60%)");
            Assert.Less(MonsterEmberGlow.Heartbeat(period * 0.27f), MonsterEmberGlow.Heartbeat(period * 0.05f), "dub mais fraco que o lub");
        }

        [Test]
        public void Escalas_de_emissao_e_luz_sao_moderadas()
        {
            Assert.AreEqual(MonsterEmberGlow.EmissionMin, MonsterEmberGlow.EmissionScale(0f), 1e-4f);
            Assert.AreEqual(MonsterEmberGlow.EmissionMax, MonsterEmberGlow.EmissionScale(1f), 1e-4f);
            Assert.Less(MonsterEmberGlow.EmissionMax, 1.5f, "pulso suave, não pisca");
            Assert.Less(MonsterEmberGlow.LightIntensityMax, 3.5f, "intensidade moderada");
            Assert.Greater(MonsterEmberGlow.LightIntensity(0f), 0.5f);
        }

        [Test]
        public void So_o_Colosso_ganha_o_brilho()
        {
            Assert.IsTrue(MonsterEmberGlow.IsSupported(Species));
            Assert.IsFalse(MonsterEmberGlow.IsSupported("khardun_scout_strong"));
            Assert.IsFalse(MonsterEmberGlow.IsSupported(null));
            Assert.IsNull(MonsterEmberGlow.AttachIfSupported(new GameObject("x").transform, "khardun_scout_strong"));
        }

        [Test]
        public void Material_tem_emissivo_HDR_com_mapa_isolando_fissuras_e_coracao()
        {
            var mat = Resources.Load<Material>("Materials/KharDun/Prop_" + Species);
            Assert.IsNotNull(mat);
            Assert.IsTrue(mat.IsKeywordEnabled("_EMISSION"), "keyword _EMISSION");
            var map = mat.GetTexture("_EmissionMap") as Texture2D;
            Assert.IsNotNull(map, "mapa de emissão");
            Assert.AreEqual(2048, map.width);
            Assert.Greater(mat.GetColor("_EmissionColor").maxColorComponent, 1.5f, "HDR: o Bloom do URP (limiar ~1,1) precisa pegar");
            Assert.Less(mat.GetColor("_EmissionColor").maxColorComponent, 6f);
            Assert.AreEqual(MaterialGlobalIlluminationFlags.RealtimeEmissive, mat.globalIlluminationFlags & MaterialGlobalIlluminationFlags.AnyEmissive);

            // máscara: só uma fração pequena da textura brilha (fissuras), senão viraria lâmpada
            string path = "Assets/Resources/Textures/KharDun/monster_colosso_pedra_general_emission.png";
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
            Assert.IsTrue(ImageConversion.LoadImage(tex, File.ReadAllBytes(path)));
            var px = tex.GetPixels32();
            int lit = 0;
            for (int i = 0; i < px.Length; i++) if (Mathf.Max(px[i].r, Mathf.Max(px[i].g, px[i].b)) > 40) lit++;
            float frac = lit / (float)px.Length;
            Object.DestroyImmediate(tex);
            Assert.That(frac, Is.InRange(0.02f, 0.20f), "fissuras + coração cobrem 2–20% da textura");
        }

        [Test]
        public void Rig_Humanoid_valido_e_malha_nao_esticada()
        {
            var prefab = Resources.Load<GameObject>("Models/KharDun/" + Species);
            Assert.IsNotNull(prefab);
            var anim = prefab.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(anim);
            Assert.IsNotNull(anim.avatar);
            Assert.IsTrue(anim.avatar.isValid && anim.avatar.isHuman, "Avatar Humanoid válido (clipes Mixamo retargetam)");

            var smr = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(smr);
            var size = smr.sharedMesh.bounds.size; // espaço da malha: X largura, Y profundidade, Z altura (nó da malha gira -90° em X)
            Assert.That(size.z, Is.InRange(1.9f, 2.1f), "altura de ~2 m (unidade do FBX = a do original)");
            Assert.That(size.x, Is.InRange(2.8f, 4.0f), "T-pose com braços inteiros (antes: lâminas esticadas)");
            Assert.Less(size.y, 0.95f, "profundidade de corpo, não de lençol");
            Assert.Greater(smr.sharedMesh.vertexCount, 15000, "malha original completa (antes 8,9 mil vértices esmagados)");
            Assert.IsNotNull(smr.sharedMesh.uv);
            Assert.GreaterOrEqual(smr.bones.Length, 22);
        }

        [Test]
        public void Luz_do_peito_e_unica_leve_sem_sombra_e_dentro_do_peito()
        {
            var prefab = Resources.Load<GameObject>("Models/KharDun/" + Species);
            _go = Object.Instantiate(prefab);
            _go.name = Species;
            KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(_go, "Models/KharDun/" + Species);
            var glow = MonsterEmberGlow.AttachIfSupported(_go.transform, Species);
            Assert.IsNotNull(glow);
            Assert.AreSame(glow, MonsterEmberGlow.AttachIfSupported(_go.transform, Species), "idempotente");
            var lights = _go.GetComponentsInChildren<Light>(true);
            Assert.AreEqual(1, lights.Length, "uma luz só");
            var l = lights[0];
            Assert.AreEqual(LightType.Point, l.type);
            Assert.AreEqual(LightShadows.None, l.shadows, "sem sombra (custo baixo)");
            Assert.Less(l.intensity, 3.5f);
            Assert.Greater(l.range, 1f);

            // na pose de bind a luz fica no tronco: entre quadril e cabeça (30–80% do caminho), centrada no corpo
            var animator = _go.GetComponentInChildren<Animator>(true);
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            float span = head.position.y - hips.position.y;
            Assert.Greater(span, 0.1f);
            float rel = (l.transform.position.y - hips.position.y) / span;
            Assert.That(rel, Is.InRange(0.30f, 0.85f), "altura da luz = peito");
            Assert.That(Mathf.Abs(l.transform.position.x - hips.position.x), Is.LessThan(0.4f * span), "centrada no corpo");
            Assert.Less(Vector3.Distance(l.transform.position, hips.position), 1.2f * span);

            glow.EvaluateAt(0.05f);
            float peak = l.intensity;
            glow.EvaluateAt(0.62f);
            Assert.Greater(peak, l.intensity, "pico do batimento mais forte que o repouso");
            MonsterEmberGlow.NotifyDying(_go.transform);
            Assert.IsTrue(glow.IsDying);
        }
    }
}
