using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Round 4 (locomoção): o Olho Abissal flutua — não tem passada nem trava de pé. Confirma que ele entra na arena
    /// com Float permanente (o renderer soma +1 m à altura todo quadro), que não há passada medida para o clip dele e que
    /// o controlador de monstro não põe IK/trava de pé nem marcha procedural de chão nele.
    /// </summary>
    public class AbyssalEyeHoverTests
    {
        [Test]
        public void AbyssalEye_FloatsPermanently_NoStride_NoFootLock()
        {
            var prof = MonsterBattleCatalog.Get("monster_abyssal_eye");
            Assert.IsNotNull(prof);
            Assert.IsTrue(prof.StartsFloatingPermanent, "olho deve flutuar sempre");

            var prefab = Resources.Load<GameObject>(prof.ModelResourcePath);
            Assert.IsNotNull(prefab);
            var go = Object.Instantiate(prefab);
            try
            {
                var clips = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(prefab)).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToList();
                foreach (var clip in clips)
                    Assert.IsFalse(MonsterStrideTable.TryGetNormPerHeight(clip, go.transform, out _), $"olho não tem passada ({clip.name})");
                var mac = go.AddComponent<MonsterAnimationController>();
                mac.Initialize();
                Assert.IsNull(go.GetComponentInChildren<HumanoidFootPlanting>(true), "sem trava de pé");
                Assert.IsNull(go.GetComponentInChildren<ProceduralQuadrupedRig>(true), "sem pernas procedurais");
                Assert.IsFalse(ProceduralRiglessGait.WantsGait(go, false), "sem marcha de saltos no chão");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
