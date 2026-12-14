using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Characters;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Regras de encaixe de equipamento modular: mapeamento de ossos entre rigs, cadeia de sockets,
    /// encaixe rígido por bounds e pesos dos peitorais (_M/_F) no MasterSkeleton dos 14 avatares.
    /// </summary>
    public class EquipmentFitRulesTests
    {
        private static readonly string[] ArmorModelKeys =
        {
            "eq_t1_hv_bastiao", "eq_t1_lt_arcano", "eq_t1_lt_espectro", "eq_t1_md_explorador", "eq_t1_md_sentinela",
            "eq_t2_hv_aegis", "eq_t2_hv_colosso", "eq_t2_lt_plasma", "eq_t2_md_cronos", "eq_t2_md_vanguarda",
            "eq_t3_hv_basalto", "eq_t3_lt_lamina_luz", "eq_t3_md_arconte", "eq_t3_md_horizonte",
            "eq_t4_hv_tita_solar", "eq_t4_lt_eclipse", "eq_t4_lt_supernova", "eq_t4_md_equilibrio"
        };

        [TestCase("mixamorig:Spine2", "Spine2")]
        [TestCase("Armature|mixamorig:LeftArm", "LeftArm")]
        [TestCase("spine_03", "Spine2")]
        [TestCase("Chest", "Spine2")]
        [TestCase("UpperChest", "Spine2")]
        [TestCase("Bip01 Spine2", "Spine2")]
        [TestCase("pelvis", "Hips")]
        [TestCase("clavicle_l", "LeftShoulder")]
        [TestCase("shoulder.R", "RightShoulder")]
        [TestCase("upperarm_r", "RightArm")]
        [TestCase("Bip01 L UpperArm", "LeftArm")]
        [TestCase("lowerarm_l", "LeftForeArm")]
        [TestCase("thigh_r", "RightUpLeg")]
        [TestCase("calf_l", "LeftLeg")]
        [TestCase("ball_r", "RightToeBase")]
        [TestCase("mixamorig:Spine1", "Spine1")]
        [TestCase("mixamorig:Spine", "Spine")]
        [TestCase("LeftHandIndex2", "LeftHandIndex2")]
        public void CanonicalBoneName_MapsCommonRigsToMixamoShortNames(string raw, string expected)
        {
            Assert.AreEqual(expected, EquipmentFitRules.CanonicalBoneName(raw));
        }

        [Test]
        public void SocketFallbackChain_StartsAtAnatomicalBone_AndRespectsSide()
        {
            CollectionAssert.AreEqual(new[] { "Spine2", "Spine1", "Spine", "Hips" },
                EquipmentFitRules.GetSocketFallbackChain(EquipmentSlot.Armor, false));
            Assert.AreEqual("LeftShoulder", EquipmentFitRules.GetSocketFallbackChain(EquipmentSlot.Shoulder, false)[0]);
            Assert.AreEqual("RightShoulder", EquipmentFitRules.GetSocketFallbackChain(EquipmentSlot.Shoulder, true)[0]);
            Assert.AreEqual("RightFoot", EquipmentFitRules.GetSocketFallbackChain(EquipmentSlot.Feet, true)[0]);
            Assert.AreEqual("LeftArm", EquipmentFitRules.GetChildBoneName("LeftShoulder"));
            Assert.AreEqual("Neck", EquipmentFitRules.GetChildBoneName("Spine2"));
        }

        [Test]
        public void RigidPlacement_IsDerivedFromBoneLengthAndMeshBounds_NotMagicNumbers()
        {
            // Ombreira na junta do ombro (fim da clavícula), largura proporcional à clavícula.
            var a = EquipmentFitRules.ComputeRigidPlacement(EquipmentSlot.Shoulder, 0.14f, 0.147f, 0.10f, 0.12f);
            Assert.AreEqual(1f, a.AlongBone, 1e-5f);
            Assert.AreEqual(1f, a.UniformScale, 0.02f, "Malha já do tamanho do deltoide não deve ser reescalada.");
            Assert.Greater(a.UpOffset, 0f, "Ombreira deve assentar acima do deltoide.");
            Assert.Greater(a.OutwardOffset, 0f);

            // Mesma malha num corpo menor (clavícula 0.12) encolhe proporcionalmente.
            var b = EquipmentFitRules.ComputeRigidPlacement(EquipmentSlot.Shoulder, 0.12f, 0.147f, 0.10f, 0.12f);
            Assert.AreEqual(0.12f / 0.14f, b.UniformScale / a.UniformScale, 0.02f);

            // Malha exportada 100x menor/maior (erro de UnitScale) é limitada, nunca some nem vira gigante.
            var tiny = EquipmentFitRules.ComputeRigidPlacement(EquipmentSlot.Shoulder, 0.14f, 0.0015f, 0.001f, 0.001f);
            var huge = EquipmentFitRules.ComputeRigidPlacement(EquipmentSlot.Shoulder, 0.14f, 14.7f, 10f, 12f);
            Assert.AreEqual(EquipmentFitRules.MaxRigidScale, tiny.UniformScale, 1e-5f);
            Assert.AreEqual(EquipmentFitRules.MinRigidScale, huge.UniformScale, 1e-5f);

            // Braçadeira no meio do braço; coroa sobre o crânio.
            Assert.AreEqual(0.45f, EquipmentFitRules.ComputeRigidPlacement(EquipmentSlot.Arm, 0.28f, 0.11f, 0.1f, 0.11f).AlongBone, 1e-5f);
            Assert.Greater(EquipmentFitRules.ComputeRigidPlacement(EquipmentSlot.Headpiece, 0.2f, 0.19f, 0.08f, 0.2f).AlongBone, 0.3f);
        }

        [Test]
        public void ArmorVisualSpec_IsSkinnedOnSpine2_AndCoversTorso()
        {
            var spec = AvatarCoverageRules.ResolveVisualSpec(EquipmentSlot.Armor, "arm_t1_traje_orbital");
            Assert.IsNotNull(spec);
            Assert.AreEqual(ModularArmorAttachmentKind.SkinnedModular, spec.AttachmentKind);
            Assert.AreEqual("Spine2", spec.SocketBoneName);
            Assert.IsTrue((spec.CoverageMask & BodyCoverageMask.Torso) != 0);
            Assert.AreEqual(100f, AvatarCoverageRules.GetBlendShapeWeight(spec.CoverageMask, "Shrink_Torso"), 1e-4f);
        }

        [Test]
        public void ArmorChestpieces_AreSkinnedToMasterSkeleton_WithShoulderCapsFollowingTheArm()
        {
            var missing = new List<string>();
            foreach (string key in ArmorModelKeys)
            {
                foreach (string suffix in new[] { "_M", "_F" })
                {
                    string path = "Models/Equipment/" + key + suffix;
                    var prefab = Resources.Load<GameObject>(path);
                    if (prefab == null) { missing.Add(path); continue; }
                    var smr = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    Assert.IsNotNull(smr, path + " precisa ser SkinnedMeshRenderer (skinning no esqueleto do corpo).");

                    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var b in smr.bones)
                        if (b != null) names.Add(EquipmentFitRules.CanonicalBoneName(b.name));

                    Assert.IsTrue(names.Contains("Spine2"), path + ": peitoral precisa de peso no Spine2.");
                    Assert.IsTrue(names.Contains("LeftArm") && names.Contains("RightArm"),
                        path + ": ombreiras precisam de peso no braço (senão ficam em T-pose soltas fora do ombro no idle).");
                    Assert.IsFalse(names.Contains("Head") || names.Contains("Neck"),
                        path + ": gola não pode girar com a cabeça.");
                    Assert.IsFalse(names.Contains("LeftForeArm") || names.Contains("RightForeArm"),
                        path + ": peitoral não pode puxar antebraço.");
                }
            }
            Assert.IsEmpty(missing, "Peitorais sem FBX _M/_F: " + string.Join(", ", missing));
        }

        [Test]
        public void ModularAssembler_RemapsEveryArmorBoneIntoTheAvatarSkeleton_OnMaleAndFemaleBodies()
        {
            foreach (var body in new[] { ("M05", AvatarGenderArchetype.Male, "_M"), ("F03", AvatarGenderArchetype.Female, "_F") })
            {
                var avatarPrefab = Resources.Load<GameObject>("Models/Characters/Avatars/Avatar_" + body.Item1);
                Assert.IsNotNull(avatarPrefab, body.Item1);
                var go = UnityEngine.Object.Instantiate(avatarPrefab);
                try
                {
                    go.AddComponent<CharacterWeaponAttachmentController>();
                    var assembler = go.AddComponent<ModularAvatarEquipmentAssembler>();
                    assembler.IndexSkeletonIfNeeded(force: true);
                    assembler.PrefabLoaderOverride = p =>
                        p != null && p.EndsWith(body.Item3, StringComparison.OrdinalIgnoreCase)
                            ? Resources.Load<GameObject>("Models/Equipment/eq_t1_md_sentinela" + body.Item3)
                            : null;
                    var unit = new CombatUnitState { UnitId = "fit_test", BodyPresetId = body.Item1, EquippedArmorId = "arm_t1_traje_orbital" };
                    assembler.ApplyLoadout(unit, body.Item2, force: true);

                    var pieces = assembler.GetSpawnedObjectsForSlot(EquipmentSlot.Armor);
                    Assert.GreaterOrEqual(pieces.Count, 1, body.Item1 + ": peitoral deve montar.");
                    var smr = pieces[0].GetComponent<SkinnedMeshRenderer>();
                    Assert.IsNotNull(smr);
                    Assert.AreEqual(assembler.ResolveBone("Hips"), smr.rootBone);
                    foreach (var b in smr.bones)
                    {
                        Assert.IsNotNull(b);
                        Assert.IsTrue(b.IsChildOf(go.transform), body.Item1 + ": osso " + b.name + " precisa ser do esqueleto do avatar.");
                        Assert.IsFalse(b.IsChildOf(assembler.EquippedRoot), body.Item1 + ": osso duplicado da peça vazou para a cena.");
                    }
                    Assert.AreEqual(assembler.ResolveBone("LeftArm"), assembler.ResolveSocketForSlot(EquipmentSlot.Arm, "LeftArm", false));
                    Assert.AreEqual(assembler.ResolveBone("Spine2"), assembler.ResolveSocketForSlot(EquipmentSlot.Armor, "Chest", false),
                        "Alias 'Chest' deve resolver para o Spine2 do rig Mixamo.");
                    Assert.IsTrue((assembler.ActiveCoverageMask & BodyCoverageMask.Torso) != 0);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }
    }
}
