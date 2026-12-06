using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Ícones de status sobre a cabeça: todo StatusEffectType tem arte própria mapeada (sem placeholder repetido) e a textura existe;
    /// a fileira adiciona / remove / empilha / limita a 5 e ordena debuffs antes de buffs.
    /// </summary>
    public class StatusHeadIconTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private AetherStatusVfx3DController NewHost(out CombatUnitState unit)
        {
            var go = new GameObject("StatusHeadIconHost");
            _spawned.Add(go);
            var ctrl = go.AddComponent<AetherStatusVfx3DController>();
            unit = new CombatUnitState { UnitId = "icon_test", Name = "Alvo", BaseMaxHp = 500, CurrentHp = 500 };
            ctrl.BindUnit(unit);
            return ctrl;
        }

        [Test]
        public void EveryStatusEffectType_HasAnIconMapped_AndTheTextureExists()
        {
            var files = new HashSet<string>();
            Assert.GreaterOrEqual(StatusEffectIconCatalog.AllTypes.Count, 29, "enum de status encolheu?");
            foreach (var type in StatusEffectIconCatalog.AllTypes)
            {
                Assert.IsTrue(StatusEffectIconCatalog.IsMapped(type), $"{type} sem ícone no catálogo");
                var info = StatusEffectIconCatalog.Get(type);
                Assert.IsFalse(string.IsNullOrEmpty(info.IconFile), $"{type}: arquivo de ícone vazio");
                Assert.IsTrue(files.Add(info.IconFile), $"{type}: ícone repetido ({info.IconFile}); cada efeito tem arte própria");
                Assert.IsFalse(string.IsNullOrEmpty(info.Reason), $"{type}: falta o motivo do mapeamento");

                var tex = Resources.Load<Texture2D>(info.ResourcePath);
                Assert.IsNotNull(tex, $"{type}: textura ausente em Resources/{info.ResourcePath}");
                Assert.AreEqual(128, tex.width, $"{type}: ícone deve ter 128 px");
                Assert.IsNotNull(StatusEffectIconCatalog.LoadTexture(type), $"{type}: LoadTexture falhou");
            }
        }

        [Test]
        public void TrayAndTargetHud_UseTheSameOfficialIcons()
        {
            foreach (var type in StatusEffectIconCatalog.AllTypes)
            {
                bool debuff = !StatusEffectIconCatalog.IsBuff(type);
                Assert.AreEqual(StatusEffectIconCatalog.ResourcePath(type), HeroStatusEffectsTray.ResolveStatusIconResourcePath(type, debuff));
                Assert.IsNotNull(CombatTargetHeaderHud.LoadDebuffSigilTexture(type), $"HUD do alvo sem ícone para {type}");
            }
        }

        [Test]
        public void RimColors_FollowElementPalette_WhiteOnlyForPhysical()
        {
            foreach (StatusRimKind kind in System.Enum.GetValues(typeof(StatusRimKind)))
            {
                bool white = StatusEffectIconCatalog.RimColor(kind) == Color.white;
                Assert.AreEqual(kind == StatusRimKind.Physical, white, $"{kind}: branco só para dano físico");
            }
            Assert.AreEqual(StatusRimKind.Fire, StatusEffectIconCatalog.Get(StatusEffectType.Burn).Rim);
            Assert.AreEqual(StatusRimKind.Poison, StatusEffectIconCatalog.Get(StatusEffectType.Poison).Rim);
            Assert.AreEqual(StatusRimKind.Ice, StatusEffectIconCatalog.Get(StatusEffectType.Slow).Rim);
            Assert.AreEqual(StatusRimKind.Lightning, StatusEffectIconCatalog.Get(StatusEffectType.Stun).Rim);
        }

        [Test]
        public void HeadRow_EveryStatus_SpawnsExactlyOneIcon_AndClears()
        {
            var ctrl = NewHost(out var unit);
            foreach (var type in StatusEffectIconCatalog.AllTypes)
            {
                unit.Statuses.Clear();
                unit.Statuses.Add(new ActiveStatusEffect { Type = type, RemainingSeconds = 8f });
                ctrl.SyncActiveStatuses();
                Assert.AreEqual(1, ctrl.ActiveHeadIconCount, $"{type}: ícone sobre a cabeça não nasceu");
                Assert.IsTrue(ctrl.HeadIconRow.Has(type));
                Assert.AreEqual(StatusEffectIconCatalog.IsBuff(type) ? 0 : 1, ctrl.ActiveOverheadDebuffSigilCount, $"{type}: contagem de debuff");
            }
            unit.Statuses.Clear();
            ctrl.SyncActiveStatuses();
            Assert.AreEqual(0, ctrl.ActiveHeadIconCount, "ícones devem sair ao expirar");
        }

        [Test]
        public void HeadRow_AddRemoveAndStack()
        {
            var ctrl = NewHost(out var unit);
            unit.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Poison, RemainingSeconds = 10f });
            unit.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Haste, RemainingSeconds = 10f });
            ctrl.SyncActiveStatuses();
            Assert.AreEqual(2, ctrl.ActiveHeadIconCount);
            Assert.AreEqual(1, ctrl.ActiveOverheadDebuffSigilCount, "só Poison é debuff");
            Assert.AreEqual(StatusEffectType.Poison, ctrl.HeadIconRow.TypeAt(0), "debuff vem antes do buff");
            Assert.AreEqual(StatusEffectType.Haste, ctrl.HeadIconRow.TypeAt(1));
            Assert.AreEqual(1, ctrl.HeadIconRow.StackOf(StatusEffectType.Poison));

            // stack: segunda aplicação do mesmo tipo
            unit.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Poison, RemainingSeconds = 6f });
            ctrl.SyncActiveStatuses();
            Assert.AreEqual(2, ctrl.ActiveHeadIconCount, "mesmo tipo não cria segundo ícone");
            Assert.AreEqual(2, ctrl.HeadIconRow.StackOf(StatusEffectType.Poison));

            // remove um tipo
            unit.Statuses.RemoveAll(s => s.Type == StatusEffectType.Poison);
            ctrl.SyncActiveStatuses();
            Assert.AreEqual(1, ctrl.ActiveHeadIconCount);
            Assert.IsFalse(ctrl.HeadIconRow.Has(StatusEffectType.Poison));
            Assert.AreEqual(0, ctrl.ActiveOverheadDebuffSigilCount);

            // expirado (<= 0 s) não conta
            unit.Statuses[0].RemainingSeconds = 0f;
            ctrl.SyncActiveStatuses();
            Assert.AreEqual(0, ctrl.ActiveHeadIconCount);
        }

        [Test]
        public void HeadRow_LimitsToFiveIcons_KeepingDebuffsFirst()
        {
            var ctrl = NewHost(out var unit);
            var all = new[]
            {
                StatusEffectType.Haste, StatusEffectType.Regen, StatusEffectType.Protect,
                StatusEffectType.Poison, StatusEffectType.Burn, StatusEffectType.Slow, StatusEffectType.Stun, StatusEffectType.Doom
            };
            foreach (var t in all) unit.Statuses.Add(new ActiveStatusEffect { Type = t, RemainingSeconds = 9f });
            ctrl.SyncActiveStatuses();
            Assert.AreEqual(StatusHeadIconRow.MaxIcons, ctrl.ActiveHeadIconCount);
            Assert.AreEqual(5, ctrl.ActiveOverheadDebuffSigilCount, "os 5 slots vão para os debuffs; buffs só se sobrar espaço");
        }

        [Test]
        public void WorldSize_StaysInReadableRange()
        {
            Assert.That(StatusHeadIconRow.ComputeWorldSize(null, 10f), Is.InRange(0.30f, 1.80f));
            var camGo = new GameObject("StatusIconTestCam", typeof(Camera));
            _spawned.Add(camGo);
            var cam = camGo.GetComponent<Camera>();
            cam.fieldOfView = 50f;
            foreach (float d in new[] { 2f, 10f, 20f, 40f, 90f })
                Assert.That(StatusHeadIconRow.ComputeWorldSize(cam, d), Is.InRange(0.30f, 1.80f), $"dist {d}");
            Assert.LessOrEqual(StatusHeadIconRow.ComputeWorldSize(cam, 90f) / 90f, StatusHeadIconRow.ComputeWorldSize(cam, 10f) / 10f,
                "perspectiva: bem longe o ícone ocupa menos tela do que perto");
        }

        [Test]
        public void DigitAtlas_HasTenCells()
        {
            var tex = StatusHeadIconRow.GetDigitAtlas();
            Assert.IsNotNull(tex);
            Assert.AreEqual(200, tex.width);
            Assert.AreEqual(28, tex.height);
        }
    }
}
