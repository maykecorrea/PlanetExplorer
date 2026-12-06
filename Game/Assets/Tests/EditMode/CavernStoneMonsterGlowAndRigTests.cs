using System.IO;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Monstro de Pedra da Caverna (mesmo defeito do Colosso: malha em A-pose sobre esqueleto em T, antebraços/lâminas
    /// pesados em perna/cabeça). Garante: rig Humanoid válido recomposto em T, braços estendidos, brilho ciano próprio
    /// (cor e ritmo diferentes do Colosso) com 1 luz leve sem sombra.
    /// </summary>
    public class CavernStoneMonsterGlowAndRigTests
    {
        private const string Species = "cavern_stone_monster";
        private const string ColossusSpecies = "monster_colosso_pedra_general";
        private GameObject _go;

        [TearDown]
        public void Cleanup()
        {
            if (_go != null) Object.DestroyImmediate(_go);
            _go = null;
        }

        [Test]
        public void Respiracao_e_lenta_periodica_entre_0_e_1_e_nao_e_o_batimento_do_Colosso()
        {
            float period = MonsterEmberGlow.CavernBreathSeconds;
            Assert.Greater(period, 3f, "respiração lenta");
            Assert.Greater(Mathf.Abs(60f / MonsterEmberGlow.BeatsPerMinute - period), 0.5f, "ritmo diferente do Colosso");
            float max = 0f, min = 1f;
            for (float t = 0f; t < period; t += period / 500f)
            {
                float v = MonsterEmberGlow.Breath(t);
                Assert.That(v, Is.InRange(0f, 1f));
                max = Mathf.Max(max, v); min = Mathf.Min(min, v);
            }
            Assert.Greater(max, 0.85f, "chega a um pico");
            Assert.Less(min, 0.05f, "repousa no vale");
            // suave: sem salto entre amostras vizinhas (diferente do lub-dub, que é pontudo)
            float maxStep = 0f;
            for (float t = 0f; t < period; t += 0.02f) maxStep = Mathf.Max(maxStep, Mathf.Abs(MonsterEmberGlow.Breath(t + 0.02f) - MonsterEmberGlow.Breath(t)));
            Assert.Less(maxStep, 0.12f, "pulso suave, não pisca");
        }

        [Test]
        public void Perfil_da_Caverna_e_diferente_do_Colosso_em_cor_e_ritmo()
        {
            var cav = MonsterEmberGlow.ProfileFor(Species);
            var col = MonsterEmberGlow.ProfileFor(ColossusSpecies);
            Assert.IsNotNull(cav); Assert.IsNotNull(col);
            Assert.IsTrue(cav.Breath); Assert.IsFalse(col.Breath);
            Assert.Greater(cav.LightColor.b, cav.LightColor.r, "ciano/azulado");
            Assert.Greater(col.LightColor.r, col.LightColor.b, "Colosso segue carmesim");
            Assert.Greater(Mathf.Abs(cav.PeriodSeconds - col.PeriodSeconds), 1f);
            Assert.AreEqual(cav.EmissionMin, cav.EmissionScale(0f), 1e-4f);
            Assert.AreEqual(cav.EmissionMax, cav.EmissionScale(1f), 1e-4f);
            Assert.Less(cav.EmissionMax, 1.5f);
            Assert.Less(cav.LightIntensityMax, 3.5f);
            Assert.Greater(cav.LightIntensity(0f), 0.5f);
            Assert.IsTrue(MonsterEmberGlow.IsSupported(Species));
        }

        [Test]
        public void Material_tem_emissivo_ciano_HDR_com_mapa_nos_veios()
        {
            var mat = Resources.Load<Material>("Materials/KharDun/Prop_" + Species);
            Assert.IsNotNull(mat);
            Assert.IsTrue(mat.IsKeywordEnabled("_EMISSION"));
            var map = mat.GetTexture("_EmissionMap") as Texture2D;
            Assert.IsNotNull(map, "mapa de emissão");
            Assert.AreEqual(2048, map.width);
            var c = mat.GetColor("_EmissionColor");
            Assert.Greater(c.maxColorComponent, 1.5f, "HDR: o Bloom precisa pegar");
            Assert.Less(c.maxColorComponent, 6f);
            Assert.Greater(c.b, c.r, "tinta ciano");
            Assert.AreEqual(MaterialGlobalIlluminationFlags.RealtimeEmissive, mat.globalIlluminationFlags & MaterialGlobalIlluminationFlags.AnyEmissive);

            string path = "Assets/Resources/Textures/KharDun/cavern_stone_monster_emission.png";
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
            Assert.IsTrue(ImageConversion.LoadImage(tex, File.ReadAllBytes(path)));
            var px = tex.GetPixels32();
            int lit = 0; long r = 0, b = 0;
            for (int i = 0; i < px.Length; i++)
                if (Mathf.Max(px[i].r, Mathf.Max(px[i].g, px[i].b)) > 40) { lit++; r += px[i].r; b += px[i].b; }
            float frac = lit / (float)px.Length;
            Object.DestroyImmediate(tex);
            Assert.That(frac, Is.InRange(0.04f, 0.25f), "só os veios de cristal brilham");
            Assert.Greater(b, r * 2, "veios ciano");
        }

        [Test]
        public void Rig_Humanoid_valido_T_pose_com_bracos_estendidos()
        {
            var prefab = Resources.Load<GameObject>("Models/KharDun/" + Species);
            Assert.IsNotNull(prefab);
            var anim = prefab.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(anim);
            Assert.IsNotNull(anim.avatar);
            Assert.IsTrue(anim.avatar.isValid && anim.avatar.isHuman, "Avatar Humanoid válido");

            var smr = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(smr);
            var size = smr.sharedMesh.bounds.size; // espaço da malha: X largura, Y profundidade, Z altura
            Assert.That(size.z, Is.InRange(1.8f, 2.2f), "altura de ~2 m (unidade do FBX preservada)");
            Assert.That(size.x, Is.InRange(5.0f, 6.5f), "T-pose com braços inteiros");
            Assert.Less(size.y, 0.9f);
            Assert.Greater(smr.sharedMesh.vertexCount, 6000);
            Assert.GreaterOrEqual(smr.bones.Length, 22);

            // braços horizontais (T) no bind: mãos na altura do ombro e longe do tronco
            foreach (var pair in new[] { (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftHand), (HumanBodyBones.RightUpperArm, HumanBodyBones.RightHand) })
            {
                var sh = anim.GetBoneTransform(pair.Item1); var hand = anim.GetBoneTransform(pair.Item2);
                Assert.IsNotNull(sh); Assert.IsNotNull(hand);
                Vector3 d = hand.position - sh.position;
                Assert.Greater(Mathf.Abs(d.x), 1.0f, "braço estendido para o lado");
                Assert.Less(Mathf.Abs(d.y), 0.35f * Mathf.Abs(d.x), "braço na horizontal (T)");
            }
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
            Assert.AreEqual(LightShadows.None, l.shadows);
            Assert.Less(l.intensity, 3.5f);
            Assert.Greater(l.range, 1f);
            Assert.Greater(l.color.b, l.color.r, "luz ciano, não carmesim");

            var animator = _go.GetComponentInChildren<Animator>(true);
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            float span = head.position.y - hips.position.y;
            Assert.Greater(span, 0.1f);
            float rel = (l.transform.position.y - hips.position.y) / span;
            Assert.That(rel, Is.InRange(0.30f, 0.90f), "altura da luz = peito");
            Assert.That(Mathf.Abs(l.transform.position.x - hips.position.x), Is.LessThan(0.4f * span));

            glow.EvaluateAt(0.5f * MonsterEmberGlow.CavernBreathSeconds);
            float peak = l.intensity;
            glow.EvaluateAt(0f);
            Assert.Greater(peak, l.intensity, "pico da respiração mais forte que o vale");
            MonsterEmberGlow.NotifyDying(_go.transform);
            Assert.IsTrue(glow.IsDying);
        }
    }
}
