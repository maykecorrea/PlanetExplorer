using System;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class New39ArsenalWeaponsIntegrationTests
    {
        [Test]
        public void All39ExpandedArsenalWeapons_HaveCatalogEntry_3DFbx_And2DThumbnails()
        {
            Assert.AreEqual(39, CharacterWeaponAttachmentController.All39ExpandedArsenalWeaponResourcePaths.Length);

            foreach (string modelPath in CharacterWeaponAttachmentController.All39ExpandedArsenalWeaponResourcePaths)
            {
                string id = modelPath.Substring(modelPath.LastIndexOf('/') + 1);
                var def = ItemCatalog.Get(id);
                Assert.IsNotNull(def, $"Item não encontrado no ItemCatalog: {id}");
                Assert.AreEqual(modelPath, def.ResourceModelPath, $"ResourceModelPath incorreto para {id}");
                Assert.AreEqual($"Textures/UI/Items/{id}", def.ThumbnailResourcePath, $"ThumbnailResourcePath incorreto para {id}");

                var prefab = Resources.Load<GameObject>(def.ResourceModelPath);
                Assert.IsNotNull(prefab, $"FBX 3D não encontrado em Resources: {def.ResourceModelPath}");
                Assert.Greater(prefab.GetComponentsInChildren<Renderer>(true).Length, 0,
                    $"FBX 3D sem Renderer válido: {def.ResourceModelPath}");

                var thumb = Resources.Load<Texture2D>(def.ThumbnailResourcePath);
                Assert.IsNotNull(thumb, $"Thumbnail 2D ausente: {def.ThumbnailResourcePath}.png");
                var resolvedThumb = SplitCharacterModalPanel.ResolveItemIconTexture(id);
                Assert.IsNotNull(resolvedThumb, $"ResolveItemIconTexture retornou nulo para {id}");
            }
        }

        [Test]
        public void New39ExpandedArsenalWeapons_ResolveExpectedMotionStyles_AndGridSizes()
        {
            foreach (string modelPath in CharacterWeaponAttachmentController.All39ExpandedArsenalWeaponResourcePaths)
            {
                string id = modelPath.Substring(modelPath.LastIndexOf('/') + 1);
                var def = ItemCatalog.Get(id);
                Assert.IsNotNull(def, id);

                if (id.StartsWith("w1m_", StringComparison.Ordinal))
                {
                    Assert.IsFalse(def.IsTwoHanded, id);
                    Assert.AreEqual(1, def.GridWidth, id);
                    Assert.AreEqual(1, def.GridHeight, id);
                    Assert.AreEqual(WeaponMotionStyle.OneHandBlade, WeaponMotionStyleCatalog.ResolveStyleForWeapon(modelPath, false), id);
                }
                else if (id.StartsWith("w2m_", StringComparison.Ordinal))
                {
                    Assert.IsTrue(def.IsTwoHanded, id);
                    Assert.AreEqual(1, def.GridWidth, id);
                    Assert.AreEqual(2, def.GridHeight, id);
                    Assert.AreEqual(WeaponMotionStyle.TwoHandHeavy, WeaponMotionStyleCatalog.ResolveStyleForWeapon(modelPath, false), id);
                }
                else if (id.StartsWith("w1r_", StringComparison.Ordinal))
                {
                    Assert.IsFalse(def.IsTwoHanded, id);
                    Assert.AreEqual(1, def.GridWidth, id);
                    Assert.AreEqual(1, def.GridHeight, id);
                    var expectedStyle = id.Contains("pistola")
                        ? WeaponMotionStyle.RangedRifleOrBow
                        : WeaponMotionStyle.ArcaneStaffOrOrb;
                    Assert.AreEqual(expectedStyle, WeaponMotionStyleCatalog.ResolveStyleForWeapon(modelPath, false), id);
                }
                else if (id.StartsWith("w2r_", StringComparison.Ordinal))
                {
                    Assert.IsTrue(def.IsTwoHanded, id);
                    Assert.AreEqual(1, def.GridWidth, id);
                    Assert.AreEqual(2, def.GridHeight, id);
                    var expectedStyle = id.Contains("cajado")
                        ? WeaponMotionStyle.ArcaneStaffOrOrb
                        : WeaponMotionStyle.RangedRifleOrBow;
                    Assert.AreEqual(expectedStyle, WeaponMotionStyleCatalog.ResolveStyleForWeapon(modelPath, false), id);
                }
                else if (id.StartsWith("esc_", StringComparison.Ordinal))
                {
                    Assert.AreEqual(EquipmentSlot.Shield, def.EquipSlot, id);
                    Assert.IsFalse(def.IsTwoHanded, id);
                    Assert.AreEqual(WeaponMotionStyle.SwordAndShield, WeaponMotionStyleCatalog.ResolveStyleForWeapon(modelPath, true), id);
                }
            }
        }
    }
}
