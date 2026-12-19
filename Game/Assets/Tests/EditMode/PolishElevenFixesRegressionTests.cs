using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class PolishElevenFixesRegressionTests
    {
        [Test]
        public void CenarioBFloatingCrystal_GrantsGreenGenesisRelic_AndNeverGrantsMatterCrystal()
        {
            var session = new GameSession(9941);
            try
            {
                session.Chapter01Trilogy.EnterCenarioB();
                session.Chapter01Trilogy.CenarioBPillarPuzzleSolved = true;
                session.Chapter01Trilogy.CenarioBCrystalBridgeMaterialized = true;
                session.RecordCenarioBFloatingCrystalCollected();

                string matterId = DestinyCrystalCatalog.GetByNumber(1).CrystalId;
                Assert.AreEqual(1, session.Inventory.GetCount(GenesisRootsSkill.RelicItemId),
                    "Pedestal do Cenário B deve conceder o Cristal da Gênese Viva (verde)");
                Assert.IsTrue(GenesisRootsSkill.IsUnlocked(session.PlayerSquad[0]),
                    "Pedestal do Cenário B deve liberar Raízes da Gênese");
                Assert.AreEqual(0, session.Inventory.GetCount(matterId),
                    "Cenário B não deve conceder crystal_01_materia");

                // Re-sincronizar permanece idempotente e sem crystal_01_materia
                session.SyncDestinyCrystalGems();
                Assert.AreEqual(0, session.Inventory.GetCount(matterId));
                Assert.AreEqual(1, session.Inventory.GetCount(GenesisRootsSkill.RelicItemId));
            }
            finally
            {
                session.Dispose();
            }
        }

        [Test]
        public void DaggerWeapon_ResolvesDedicatedDaggerCategory_With3UniqueMaleAnd3UniqueFemaleFbxClips()
        {
            Assert.IsTrue(WeaponMotionStyleCatalog.IsDaggerModelOrItemPath("w1m_t2_adaga_veneno"));
            Assert.IsTrue(WeaponMotionStyleCatalog.IsDaggerModelOrItemPath("Models/Weapons/w1m_t1_adaga_obsidiana"));
            Assert.IsFalse(WeaponMotionStyleCatalog.IsDaggerModelOrItemPath("Models/Weapons/w1m_t1_lamina_titanio"));

            var cat = WeaponMotionStyleCatalog.CategoryFor(WeaponKind.Sword, false, GunFamily.None, "w1m_t2_adaga_veneno");
            Assert.AreEqual(WeaponMotionStyleCatalog.WeaponComboCategory.Dagger, cat);

            var maleClips = new HashSet<string>();
            var femaleClips = new HashSet<string>();
            string animDir = Path.Combine(Application.dataPath, "Resources/Animations/Hero");

            for (int step = 0; step < 3; step++)
            {
                string mClip = WeaponMotionStyleCatalog.ResolveWeaponComboClip(cat, step, isFemale: false);
                string fClip = WeaponMotionStyleCatalog.ResolveWeaponComboClip(cat, step, isFemale: true);
                Assert.IsFalse(string.IsNullOrEmpty(mClip));
                Assert.IsFalse(string.IsNullOrEmpty(fClip));
                Assert.IsTrue(maleClips.Add(mClip), $"Clip masculino repetido no passo {step}: {mClip}");
                Assert.IsTrue(femaleClips.Add(fClip), $"Clip feminino repetido no passo {step}: {fClip}");
                Assert.IsTrue(ClipMotionTable.TryGet(mClip, out _), $"Clip ausente em ClipMotionTable: {mClip}");
                Assert.IsTrue(ClipMotionTable.TryGet(fClip, out _), $"Clip ausente em ClipMotionTable: {fClip}");
                Assert.IsTrue(File.Exists(Path.Combine(animDir, mClip + ".fbx")), $"FBX ausente: {mClip}.fbx");
                Assert.IsTrue(File.Exists(Path.Combine(animDir, fClip + ".fbx")), $"FBX ausente: {fClip}.fbx");
            }
        }

        [Test]
        public void WeaponAttachmentHolster_ClassifiesHipVsBack_AndTogglesCleanly()
        {
            Assert.IsFalse(CharacterWeaponAttachmentController.IsTwoHandedOrBackHolsterWeaponPath("Models/Weapons/w1m_t2_adaga_veneno"));
            Assert.IsFalse(CharacterWeaponAttachmentController.IsTwoHandedOrBackHolsterWeaponPath("Models/Weapons/w1m_t1_lamina_titanio"));
            Assert.IsTrue(CharacterWeaponAttachmentController.IsTwoHandedOrBackHolsterWeaponPath("Models/Weapons/wpn_t4_espada_2m"));
            Assert.IsTrue(CharacterWeaponAttachmentController.IsTwoHandedOrBackHolsterWeaponPath("Models/Weapons/wpn_t4_cajado_lendario"));

            var go = new GameObject("HolsterToggleTestHero");
            try
            {
                var ctrl = go.AddComponent<CharacterWeaponAttachmentController>();
                Assert.IsFalse(ctrl.AreWeaponsHolstered, "estado inicial deve permanecer sacado para compatibilidade de testes/vitrines");
                Assert.IsTrue(ctrl.AllowAutoHolster);
                ctrl.SetWeaponsHolstered(true);
                Assert.IsTrue(ctrl.AreWeaponsHolstered);
                ctrl.SetWeaponsHolstered(false);
                Assert.IsFalse(ctrl.AreWeaponsHolstered);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void BagFullEquipmentBlockedModal_BuildsClearAlertPayloadWithTelemetry()
        {
            var inv = new InventorySystem();
            var unit = new CombatUnitState { UnitId = "hero", Name = "Kael" };
            var def = ItemCatalog.Get("w1m_t2_adaga_veneno");

            var payload = PotionActivationAlertModal.BuildEquipmentActionBlockedPayload(
                def, unit, inv, "Sem espaço na grade da mochila para desequipar o item atual.", isUnequip: false);

            Assert.AreEqual(PotionAlertStatus.Unavailable, payload.Status);
            Assert.IsFalse(string.IsNullOrEmpty(payload.Title));
            Assert.IsFalse(string.IsNullOrEmpty(payload.Message));
            Assert.IsFalse(string.IsNullOrEmpty(payload.TimerOrDurationLine));
        }

        [Test]
        public void RebuiltArchVaultAndStabilizedPartyVideo_ExistAndAreNonEmpty()
        {
            string archFbx = Path.Combine(Application.dataPath, "Resources/Models/AureaNexo/Architecture/arch_bridge_vault_gate.fbx");
            string archAlb = Path.Combine(Application.dataPath, "Resources/Textures/AureaNexo/Assets/arch_bridge_vault_gate_albedo.jpg");
            string archNrm = Path.Combine(Application.dataPath, "Resources/Textures/AureaNexo/Assets/arch_bridge_vault_gate_normal.png");
            string partyVid = Path.Combine(Application.streamingAssetsPath, "Videos/party_formation_bg.mp4");

            Assert.IsTrue(File.Exists(archFbx) && new FileInfo(archFbx).Length > 1024, "arch_bridge_vault_gate.fbx inválido");
            Assert.IsTrue(File.Exists(archAlb) && new FileInfo(archAlb).Length > 1024, "arch_bridge_vault_gate_albedo.jpg inválido");
            Assert.IsTrue(File.Exists(archNrm) && new FileInfo(archNrm).Length > 1024, "arch_bridge_vault_gate_normal.png inválido");
            Assert.IsTrue(File.Exists(partyVid) && new FileInfo(partyVid).Length > 100000, "party_formation_bg.mp4 inválido");
        }
    }
}
