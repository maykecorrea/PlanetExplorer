using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Idles autorados no Blender por personagem (pipeline docs/hero_pose_pipeline): cada perfil da lista toca o SEU clip Humanoid em loop,
    /// com a personalidade procedural de antes como fallback, e o IK de mão leva mão/arma aos alvos medidos no Blender.
    /// Acrescente o id aqui a cada lote.
    /// </summary>
    public class HeroAuthoredBatchTests
    {
        // hero_princess_anu (Hero_Female_Base V2 em T-pose) usa idle vivo em loop (UnarmedLook1) em vez do antigo Idle_Authored A-pose congelado.
        public static readonly string[] AuthoredIds = { "hero_prince_anu", "paladina_solar", "grao_arquiteto_lamina", "engenheiro_balistico", "inquisidor_psionico", "hibrida_draconica", "quebradora_sistemas", "mercenario_dimensional", "gemea_celeste", "gemeo_abissal", "corsario_estelar",
            "sucateiro", "bio_alquimista", "luminar", "terraformador", "vanguarda", "emissario",
            "sintetizador", "lancador_orbital", "cibermonge", "psionico", "cronomante_estelar", "ronin_cristal",
            "saqueador", "cavaleiro_vazio", "oraculo_quantico", "arcanista_plasma", "atirador_fotons", "tecela_neon",
            "espectro_fase", "invocador_cosmico", "holografico", "nucleo_primordial" };

        static GameObject Spawn(string id, out HeroAnimationController anim, out CharacterIdlePersonalityDriver driver)
        {
            var prof = CharacterActionProfileCatalog.GetProfile(id);
            var prefab = Resources.Load<GameObject>(prof.ModelResourcePath);
            Assert.IsNotNull(prefab, prof.ModelResourcePath);
            var go = Object.Instantiate(prefab);
            go.transform.position = new Vector3(3f, 0f, -2f);
            go.transform.rotation = Quaternion.Euler(0f, 25f, 0f);
            var wc = go.GetComponent<CharacterWeaponAttachmentController>() ?? go.AddComponent<CharacterWeaponAttachmentController>();
            wc.ApplyLoadoutForProfile(id);
            anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
            anim.LoadAllClipsFromResources();
            anim.ApplyProfile(id, combatStance: false);
            anim.BypassStanceYawCorrection = true;
            Assert.IsTrue(anim.PlayPersonalityIdle(id, 0.25f, true));
            driver = anim.IdlePersonalityDriver;
            Assert.IsNotNull(driver);
            for (int i = 0; i < 20; i++) anim.EvaluateGraphStepForBatch(1f / 30f);
            return go;
        }

        [TestCaseSource(nameof(AuthoredIds))]
        public void AuthoredClip_IsHumanLoop_AndWiredWithFallback(string id)
        {
            var p = CharacterIdlePersonalityCatalog.Get(id);
            Assert.IsTrue(p.AuthoredPose, id + " autorado");
            var clip = HeroAnimationController.LoadClipByResourceName(p.ClipName);
            Assert.IsNotNull(clip, p.ClipName + ".fbx em Resources/Animations/Hero");
            Assert.IsTrue(clip.humanMotion); Assert.IsTrue(clip.isLooping);
            Assert.IsNotNull(p.Fallback); Assert.IsFalse(p.Fallback.AuthoredPose);
            Assert.IsNotNull(HeroAnimationController.LoadClipByResourceName(p.Fallback.ClipName), "fallback procedural existe");
            var prof = CharacterActionProfileCatalog.GetProfile(id);
            Assert.AreEqual(p.ClipName, prof.IdleClip, "idle de gameplay = clip autorado");
            Assert.IsFalse(string.IsNullOrEmpty(prof.IdleClipFallback));
            Assert.IsNotNull(HeroAnimationController.LoadClipByResourceName(prof.IdleClipFallback));
        }

        [Test]
        public void EveryAuthoredCharacter_HasItsOwnClip()
        {
            var clips = AuthoredIds.Select(i => CharacterIdlePersonalityCatalog.Get(i).ClipName).ToList();
            Assert.AreEqual(clips.Count, clips.Distinct().Count(), "proibido o mesmo idle para dois personagens: " + string.Join(",", clips));
        }

        [TestCaseSource(nameof(AuthoredIds))]
        public void AuthoredIdle_HandIK_MatchesBlender(string id)
        {
            var go = Spawn(id, out var anim, out var driver);
            try
            {
                var p = driver.Personality; Assert.IsTrue(p.AuthoredPose); Assert.IsTrue(p.AuthoredHandIK);
                Assert.AreEqual(p.ClipName, anim.ActiveClipResourceName);
                var a = anim.UnityAnimator; var root = go.transform;
                var rh = a.GetBoneTransform(HumanBodyBones.RightHand); var lh = a.GetBoneTransform(HumanBodyBones.LeftHand);
                Assert.Less(Vector3.Distance(root.InverseTransformPoint(rh.position), p.AuthoredRHandPos), 0.015f, id + ": mão direita no alvo do Blender");
                Assert.Less(Vector3.Distance(root.InverseTransformPoint(lh.position), p.AuthoredLHandPos), 0.015f, id + ": mão esquerda no alvo do Blender");
                Assert.Less(Vector3.Angle(root.InverseTransformDirection(rh.up), p.AuthoredRHandUp), 4f, id + ": orientação da mão");
                var w = go.GetComponent<CharacterWeaponAttachmentController>().RightHandWeapon;
                if (w != null && p.AuthoredBladeDir != Vector3.zero)
                    Assert.Less(Vector3.Angle(root.InverseTransformDirection(w.transform.up), p.AuthoredBladeDir), 8f, id + ": arma na direção posada");
                // pés no chão (nada afundado/flutuando)
                float lf = root.InverseTransformPoint(a.GetBoneTransform(HumanBodyBones.LeftFoot).position).y;
                float rf = root.InverseTransformPoint(a.GetBoneTransform(HumanBodyBones.RightFoot).position).y;
                Assert.Less(Mathf.Abs(lf - rf), 0.06f, id + ": pés nivelados");
                Assert.Greater(Mathf.Min(lf, rf), 0.03f, id + ": tornozelo acima do chão (pé não afunda; retarget com o avatar do próprio modelo)");
            }
            finally { Object.DestroyImmediate(go); }
        }

        // Referência do Blender (work/<id>/blref.json do pipeline, coords Unity relativas à raiz do personagem):
        // origem da arma direita (pega do encaixe) e o vértice mais distante no +Y local da arma (ponta).
        static Dictionary<string, (Vector3 grip, Vector3 tip)> _weaponRefs;
        static Dictionary<string, (Vector3 grip, Vector3 tip)> WeaponRefs()
        {
            if (_weaponRefs != null) return _weaponRefs;
            _weaponRefs = new Dictionary<string, (Vector3, Vector3)>();
            string path = Path.Combine(Application.dataPath, "Tests/EditMode/Data/authored_weapon_refs.txt");
            foreach (var line in File.ReadAllLines(path))
            {
                if (line.StartsWith("#") || string.IsNullOrWhiteSpace(line)) continue;
                var t = line.Split(' '); float F(int i) => float.Parse(t[i], CultureInfo.InvariantCulture);
                _weaponRefs[t[0]] = (new Vector3(F(1), F(2), F(3)), new Vector3(F(4), F(5), F(6)));
            }
            return _weaponRefs;
        }

        public static IEnumerable<string> AuthoredIdsWithWeapon() =>
            AuthoredIds.Where(i => i != "hero_prince_anu" && CharacterIdlePersonalityCatalog.Get(i).AuthoredBladeDir != Vector3.zero);

                /// <summary>
        /// Vértices (mundo) só das malhas do MODELO da arma (FBX em Resources/Models/Weapons): ficam de fora a bainha/anel de aura
        /// (WeaponBladeAuraController), o rastro de golpe e outros efeitos gerados em runtime ou primitivas, que não existem no Blender.
        /// </summary>
        static readonly List<string> Skipped = new List<string>(), Used = new List<string>();
        static List<Vector3> WeaponModelVerts(Transform w)
        {
            Skipped.Clear(); Used.Clear();
            var ws = new List<Vector3>();
            foreach (var mf in w.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                string path = UnityEditor.AssetDatabase.GetAssetPath(mf.sharedMesh);
                if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/Resources/Models/Weapons/")) { Skipped.Add(mf.name + "@" + path); continue; }
                Used.Add($"{mf.name}({mf.sharedMesh.vertexCount})");
                foreach (var v in mf.sharedMesh.vertices) ws.Add(mf.transform.TransformPoint(v));
            }
            return ws;
        }

        static Dictionary<string, List<Vector3>> WeaponShapes() => PointSets("authored_weapon_shape.txt");
        static Dictionary<string, List<Vector3>> WeaponTips() => PointSets("authored_weapon_tips.txt");

        static Dictionary<string, List<Vector3>> PointSets(string file)
        {
            var d = new Dictionary<string, List<Vector3>>();
            foreach (var line in File.ReadAllLines(Path.Combine(Application.dataPath, "Tests/EditMode/Data/" + file)))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                var t = line.Split(' ');
                if (!d.TryGetValue(t[0], out var l)) d[t[0]] = l = new List<Vector3>();
                l.Add(new Vector3(float.Parse(t[1], CultureInfo.InvariantCulture), float.Parse(t[2], CultureInfo.InvariantCulture), float.Parse(t[3], CultureInfo.InvariantCulture)));
            }
            return d;
        }

        /// <summary>
        /// Forma da arma inteira (não só pega e ponta): cada vértice amostrado da arma no Blender tem um vértice da arma no Unity a até 3 cm.
        /// Vale para armas sem ponta definida (orbe/astrolábio, leques) e pega erros de giro que a pega não vê.
        /// </summary>
        [TestCaseSource(nameof(AuthoredIdsWithWeapon))]
        public void AuthoredIdle_WeaponShape_MatchBlender(string id)
        {
            Assert.IsTrue(WeaponShapes().TryGetValue(id, out var shape), id + ": sem amostra da arma em authored_weapon_shape.txt");
            var go = Spawn(id, out var anim, out var driver);
            try
            {
                var root = go.transform;
                var w = go.GetComponent<CharacterWeaponAttachmentController>().RightHandWeapon;
                Assert.IsNotNull(w, id + ": arma direita equipada");
                var ws = WeaponModelVerts(w.transform).Select(q => root.InverseTransformPoint(q)).ToList();
                Assert.Greater(ws.Count, 0, id + ": arma sem malha de modelo");
                float worst = 0f; Vector3 at = Vector3.zero;
                foreach (var b in shape)
                {
                    float best = float.PositiveInfinity;
                    foreach (var u in ws) { float d = (u - b).sqrMagnitude; if (d < best) best = d; }
                    best = Mathf.Sqrt(best); if (best > worst) { worst = best; at = b; }
                }
                Assert.Less(worst, 0.03f, $"{id}: arma fora da forma do Blender: ponto {at} a {worst * 100f:F1} cm do vértice mais próximo no Unity");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCaseSource(nameof(AuthoredIdsWithWeapon))]
        public void AuthoredIdle_WeaponGripAndTip_MatchBlender(string id)
        {
            Assert.IsTrue(WeaponRefs().TryGetValue(id, out var r), id + ": sem referência do Blender em authored_weapon_refs.txt");
            var go = Spawn(id, out var anim, out var driver);
            try
            {
                var root = go.transform;
                var w = go.GetComponent<CharacterWeaponAttachmentController>().RightHandWeapon;
                Assert.IsNotNull(w, id + ": arma direita equipada");
                // pontas = vértices a até 3 cm da distância máxima à pega (no mundo; o referencial local da arma difere entre Blender e Unity).
                // Arma de ponta única (espada, lança): é a ponta. Várias pontas (chifres da meia-lua, varetas do leque, orbe/astrolábio):
                // cada ponta do Blender tem uma ponta no Unity a até 3 cm, e o comprimento até a ponta mais longe bate a 3 cm.
                Assert.IsTrue(WeaponTips().TryGetValue(id, out var refTips), id + ": sem pontas do Blender em authored_weapon_tips.txt");
                var gp = root.InverseTransformPoint(w.transform.position);
                var ws = WeaponModelVerts(w.transform).Select(q => root.InverseTransformPoint(q)).ToList(); float far = 0f;
                foreach (var wp in ws) far = Mathf.Max(far, (wp - gp).magnitude);
                var ext = ws.Where(wp => (wp - gp).magnitude >= far - 0.03f).ToList();
                float farB = refTips.Max(t => (t - r.grip).magnitude);
                float dt = 0f; Vector3 worstTip = Vector3.zero;
                foreach (var t in refTips)
                {
                    float best = float.PositiveInfinity;
                    foreach (var e in ext) best = Mathf.Min(best, (e - t).sqrMagnitude);
                    best = Mathf.Sqrt(best); if (best > dt) { dt = best; worstTip = t; }
                }
                TestContext.WriteLine($"WPN {id} pega->ponta Unity {far * 100f:F1} cm, Blender {farB * 100f:F1} cm; malhas medidas: {string.Join(", ", Used)}; fora: {string.Join(", ", Skipped)}");
                float dg = Vector3.Distance(root.InverseTransformPoint(w.transform.position), r.grip);
                Assert.Less(dg, 0.03f, $"{id}: pega da arma a {dg * 100f:F1} cm da referência do Blender");
                Assert.Less(Mathf.Abs(far - farB), 0.03f, $"{id}: comprimento até a ponta {far * 100f:F1} cm no Unity, {farB * 100f:F1} cm no Blender (medidas: {string.Join(", ", Used)}; fora: {string.Join(", ", Skipped)})");
                Assert.Less(dt, 0.03f, $"{id}: ponta da arma a {dt * 100f:F1} cm da referência do Blender (ponta {worstTip}, {refTips.Count} pontas)");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
