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
    /// Suíte de auditoria AAA de Armaduras Conformais (Prints 33.png + 33.txt):
    /// valida tabela anatômica dos 14 corpos (M01..M07 / F01..F07), motor ArmorBodyConformalFitter,
    /// eliminação do vazamento preto serrilhado no shader PD_ModularBodyPBR (ArmorShaderCoveragePolicy),
    /// calibração PBR forjada multi-slot (ArmorPbrProfileCatalog) e catálogo completo de 55 peças (110 FBXs M/F).
    /// </summary>
    public sealed class ArmorConformalFitAaaTests
    {
        [Test]
        public void AvatarBodyProportionTable_CoversAll14Bodies_WithValidAnatomicalBounds()
        {
            Assert.AreEqual(14, AvatarBodyProportionTable.AllProfiles.Length,
                "Tabela anatômica precisa cobrir exatamente os 14 corpos (7M + 7F).");

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int males = 0, females = 0;

            for (int i = 0; i < AvatarBodyProportionTable.AllProfiles.Length; i++)
            {
                var p = AvatarBodyProportionTable.AllProfiles[i];
                Assert.IsTrue(seen.Add(p.PresetId), "Preset duplicado: " + p.PresetId);
                Assert.Greater(p.HeightMeters, 1.65f, p.PresetId);
                Assert.Less(p.HeightMeters, 1.90f, p.PresetId);
                Assert.Greater(p.ShoulderSpanMeters, 0.32f, p.PresetId);
                Assert.Greater(p.DeltoidWidthMeters, p.ChestWidthMeters, p.PresetId);
                Assert.Greater(p.ChestWidthMeters, 0.28f, p.PresetId);
                Assert.Greater(p.ChestDepthMeters, 0.18f, p.PresetId);
                Assert.Greater(p.WaistWidthMeters, 0.22f, p.PresetId);
                Assert.Greater(p.HipsWidthMeters, 0.30f, p.PresetId);
                Assert.Greater(p.TorsoHeightMeters, 0.45f, p.PresetId);

                if (p.Gender == AvatarGenderArchetype.Male) males++;
                else females++;
            }

            Assert.AreEqual(7, males);
            Assert.AreEqual(7, females);
            Assert.AreEqual("M01", AvatarBodyProportionTable.GetCanonicalForGender(AvatarGenderArchetype.Male).PresetId);
            Assert.AreEqual("F01", AvatarBodyProportionTable.GetCanonicalForGender(AvatarGenderArchetype.Female).PresetId);
            Assert.AreEqual("M04", AvatarBodyProportionTable.TryExtractPresetId("Models/Characters/Avatars/Avatar_M04"));
            Assert.AreEqual("F07", AvatarBodyProportionTable.TryExtractPresetId("Avatar_F07(Clone)"));
        }

        [Test]
        public void ArmorBodyConformalFitter_AdaptsToAll14Bodies_WithinSafeAnatomicalBounds()
        {
            // Corpos canônicos M01 e F01 devem resultar em identidade exata
            var m01Fit = ArmorBodyConformalFitter.ComputeForPreset("M01", AvatarGenderArchetype.Male, EquipmentSlot.Armor, "eq_t1_md_explorador");
            Assert.IsTrue(m01Fit.IsIdentity, "Corpo canônico M01 deve ter ajuste identidade.");
            var f01Fit = ArmorBodyConformalFitter.ComputeForPreset("F01", AvatarGenderArchetype.Female, EquipmentSlot.Armor, "eq_t1_md_explorador");
            Assert.IsTrue(f01Fit.IsIdentity, "Corpo canônico F01 deve ter ajuste identidade.");

            // M04 (cintura +5.5cm mais larga que M01) expande lateralmente; M07 (mais esguio) ajusta mais justo
            var m04Fit = ArmorBodyConformalFitter.ComputeForPreset("M04", AvatarGenderArchetype.Male, EquipmentSlot.Armor, "eq_t1_md_explorador");
            var m07Fit = ArmorBodyConformalFitter.ComputeForPreset("M07", AvatarGenderArchetype.Male, EquipmentSlot.Armor, "eq_t1_md_explorador");
            Assert.Greater(m04Fit.ScaleX, m07Fit.ScaleX, "M04 mais largo deve receber escala conformal X maior que M07 esguio.");

            // F03 (tórax/busto mais profundo que F01) expande suavemente em Z; F02 (mais esguia) ajusta mais justa em quadris/cintura
            var f03Fit = ArmorBodyConformalFitter.ComputeForPreset("F03", AvatarGenderArchetype.Female, EquipmentSlot.Armor, "eq_t1_md_explorador");
            var f02Pants = ArmorBodyConformalFitter.ComputeForPreset("F02", AvatarGenderArchetype.Female, EquipmentSlot.LegShinKnee, "cal_t1_md_explorador");
            Assert.Greater(f03Fit.ScaleZ, 1.005f, "F03 com maior profundidade torácica deve receber compensação Z positiva.");
            Assert.Less(f02Pants.ScaleX, 0.99f, "F02 com quadril mais estreito que F01 deve ajustar calça mais rente.");

            // Todos os 14 corpos x 5 slots precisam respeitar os limites fisiológicos [0.91, 1.11] e folga 8-18mm
            EquipmentSlot[] slots = { EquipmentSlot.Armor, EquipmentSlot.LegShinKnee, EquipmentSlot.Gloves, EquipmentSlot.Feet, EquipmentSlot.Headpiece };
            string[] sampleModels = { "eq_t1_hv_bastiao", "eq_t1_md_explorador", "eq_t1_lt_espectro" };
            foreach (var profile in AvatarBodyProportionTable.AllProfiles)
            {
                foreach (var slot in slots)
                {
                    foreach (var mdl in sampleModels)
                    {
                        var fit = ArmorBodyConformalFitter.ComputeForPreset(profile.PresetId, profile.Gender, slot, mdl);
                        Assert.GreaterOrEqual(fit.ScaleX, ArmorBodyConformalFitter.MinConformalScale, profile.PresetId);
                        Assert.LessOrEqual(fit.ScaleX, ArmorBodyConformalFitter.MaxConformalScale, profile.PresetId);
                        Assert.GreaterOrEqual(fit.ScaleY, ArmorBodyConformalFitter.MinConformalScale, profile.PresetId);
                        Assert.LessOrEqual(fit.ScaleY, ArmorBodyConformalFitter.MaxConformalScale, profile.PresetId);
                        Assert.GreaterOrEqual(fit.ScaleZ, ArmorBodyConformalFitter.MinConformalScale, profile.PresetId);
                        Assert.LessOrEqual(fit.ScaleZ, ArmorBodyConformalFitter.MaxConformalScale, profile.PresetId);
                        Assert.GreaterOrEqual(fit.TargetClearanceMeters, 0.008f, "Folga mínima de placa >= 8mm.");
                        Assert.LessOrEqual(fit.TargetClearanceMeters, 0.018f, "Folga máxima de placa <= 18mm (sem flutuar!).");
                    }
                }
            }

            // Telemetria inválida (zero/absurda) é ignorada com segurança sem produzir NaN nem escalas fora da faixa
            var safeLive = ArmorBodyConformalFitter.ComputeFromLiveMeasurements(
                "M03", AvatarGenderArchetype.Male, EquipmentSlot.Armor, "eq_t1_md_explorador",
                liveShoulderSpanMeters: 0f, liveTorsoHeightMeters: 99f, liveBoundsWidthMeters: -1f, liveBoundsDepthMeters: 0f);
            Assert.IsFalse(float.IsNaN(safeLive.ScaleX));
            Assert.GreaterOrEqual(safeLive.ScaleX, ArmorBodyConformalFitter.MinConformalScale);
            Assert.LessOrEqual(safeLive.ScaleX, ArmorBodyConformalFitter.MaxConformalScale);
        }

        [Test]
        public void ArmorShaderCoveragePolicy_EliminatesJaggedBlackBleed_WhilePreservingTorsoShrink()
        {
            var fullArmorMask = BodyCoverageMask.Torso | BodyCoverageMask.Shoulders | BodyCoverageMask.Legs | BodyCoverageMask.Hands | BodyCoverageMask.Feet;

            // Com armadura + calça conformais fechadas: _CoveredZones.X/.Z/.W permanecem 0 (evita faixa preta
            // serrilhada #101218 na clavícula, ombro, cintura e tornozelo), enquanto Shrink_Torso=100 evita clipping!
            var safeZones = ArmorShaderCoveragePolicy.ComputeSafeShaderCoveredZones(
                fullArmorMask, "Models/Equipment/eq_t1_md_explorador", AvatarGenderArchetype.Male,
                hasConformalClosedArmor: true, hasConformalClosedPants: true);
            Assert.AreEqual(0f, safeZones.X, 1e-5f, "Armadura conformal fechada deve suprimir pintura preta no tronco/clavícula!");
            Assert.AreEqual(0f, safeZones.W, 1e-5f, "Deltoide não pode pintar mancha preta rasgada no ombro!");
            Assert.AreEqual(0f, safeZones.Z, 1e-5f, "Calça conformal fechada deve suprimir serrilhado preto nas pernas!");
            Assert.AreEqual(0f, safeZones.Y, 1e-5f, "Sem manga explícita, braços ficam limpos.");

            // Manga explícita continua suportada no canal Y
            var withArms = ArmorShaderCoveragePolicy.ComputeSafeShaderCoveredZones(
                fullArmorMask | BodyCoverageMask.Arms, "Models/Equipment/eq_t1_md_explorador", AvatarGenderArchetype.Male,
                hasConformalClosedArmor: true, hasConformalClosedPants: true);
            Assert.AreEqual(1f, withArms.Y, 1e-5f);

            // BlendShapes: Shrink_Torso permanece 100 (zero clipping interno), Shrink_Shoulders extremo (50mm) é substituído pelo Lite (<=12mm)
            Assert.AreEqual(100f, ArmorShaderCoveragePolicy.ComputeSafeBlendShapeWeight(fullArmorMask, "Shrink_Torso", true), 0.01f);
            Assert.AreEqual(0f, ArmorShaderCoveragePolicy.ComputeSafeBlendShapeWeight(fullArmorMask, "Shrink_Shoulders", true), 0.01f,
                "Shrink_Shoulders agressivo de 50mm deve ser suprimido para não vincar o ombro em picos pretos!");
            Assert.AreEqual(100f, ArmorShaderCoveragePolicy.ComputeSafeBlendShapeWeight(fullArmorMask, "Shrink_ShouldersLite", true), 0.01f);
        }

        [Test]
        public void ArmorPbrProfileCatalog_SeparatesForgedMetalPlatesFromMatteUndersuit()
        {
            var heavy = ArmorPbrProfileCatalog.ResolveProfile("eq_t1_hv_bastiao", ArmorSurfaceSubRole.ArmorPlate);
            var medium = ArmorPbrProfileCatalog.ResolveProfile("eq_t1_md_explorador", ArmorSurfaceSubRole.ArmorPlate);
            var light = ArmorPbrProfileCatalog.ResolveProfile("eq_t1_lt_espectro", ArmorSurfaceSubRole.ArmorPlate);
            var suit = ArmorPbrProfileCatalog.ResolveProfile("eq_t1_md_explorador", ArmorSurfaceSubRole.UnderSuit);
            var trim = ArmorPbrProfileCatalog.ResolveProfile("eq_t1_md_explorador", ArmorSurfaceSubRole.ArmorTrim);

            // Placas forjadas AAA: metal escovado/acetinado (sem cromo espelhado); hierarquia Heavy > Medium > Light > UnderSuit
            Assert.GreaterOrEqual(heavy.Metallic, 0.72f);
            Assert.LessOrEqual(heavy.Metallic, 0.85f);
            Assert.Greater(heavy.Metallic, medium.Metallic);
            Assert.Greater(medium.Metallic, light.Metallic);
            Assert.Greater(light.Metallic, suit.Metallic);

            // UnderSuit fosco (couro/tecido), placas com smoothness acetinada e bumpScale calibrado sem ruído
            Assert.LessOrEqual(suit.Metallic, 0.10f);
            Assert.LessOrEqual(suit.Smoothness, 0.28f);
            Assert.That(heavy.Smoothness, Is.InRange(0.48f, 0.64f));
            Assert.That(medium.Smoothness, Is.InRange(0.46f, 0.60f));
            Assert.LessOrEqual(heavy.BumpScale, 0.75f);
            Assert.LessOrEqual(medium.BumpScale, 0.72f);
            Assert.GreaterOrEqual(trim.Metallic, 0.70f);

            Assert.AreEqual(ArmorSurfaceSubRole.ArmorPlate, ArmorPbrProfileCatalog.ResolveSurfaceRole("eq_t1_md_explorador_ArmorPlate"));
            Assert.AreEqual(ArmorSurfaceSubRole.UnderSuit, ArmorPbrProfileCatalog.ResolveSurfaceRole("eq_t1_md_explorador_UnderSuit"));
            Assert.AreEqual(ArmorSurfaceSubRole.ArmorTrim, ArmorPbrProfileCatalog.ResolveSurfaceRole("eq_t1_md_explorador_ArmorTrim"));
        }

        [Test]
        public void EquipmentCatalogConformalRegistry_ListsAll55Assets_WithValidClearanceAndMetadata()
        {
            Assert.AreEqual(55, EquipmentCatalogConformalRegistry.AllEntries.Length,
                "Catálogo conformal deve cobrir todas as 55 peças base (20 eq + 9 cal + 9 luv + 9 bot + 8 elm).");

            int eq = 0, cal = 0, luv = 0, bot = 0, elm = 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < EquipmentCatalogConformalRegistry.AllEntries.Length; i++)
            {
                var e = EquipmentCatalogConformalRegistry.AllEntries[i];
                Assert.IsTrue(seen.Add(e.BaseKey), "Duplicado no registro conformal: " + e.BaseKey);
                Assert.IsTrue(EquipmentCatalogConformalRegistry.TryGet("Models/Equipment/" + e.BaseKey + "_M.fbx", out var resolved));
                Assert.AreEqual(e.BaseKey, resolved.BaseKey);
                Assert.GreaterOrEqual(e.MinClearanceMm, 6f);
                Assert.LessOrEqual(e.MaxClearanceMm, 18f);

                switch (e.Slot)
                {
                    case EquipmentSlot.Armor: eq++; break;
                    case EquipmentSlot.LegShinKnee: cal++; break;
                    case EquipmentSlot.Gloves: luv++; break;
                    case EquipmentSlot.Feet: bot++; break;
                    case EquipmentSlot.Headpiece: elm++; break;
                }
            }

            Assert.AreEqual(20, eq, "Devem existir 20 peitorais (eq_*).");
            Assert.AreEqual(9, cal, "Devem existir 9 calças/grevas (cal_*).");
            Assert.AreEqual(9, luv, "Devem existir 9 luvas/manoplas (luv_*).");
            Assert.AreEqual(9, bot, "Devem existir 9 botas (bot_*).");
            Assert.AreEqual(8, elm, "Devem existir 8 elmos/coroas (elm_*).");
        }

        [Test]
        public void All55EquipmentModels_ExistInResources_AndAreProperlySkinnedForMaleAndFemale()
        {
            var missing = new List<string>();
            var refHipsScaleBySuffix = new Dictionary<string, (float BoneScale, float BindScale)>();
            foreach (string suffix in new[] { "_M", "_F" })
            {
                var refPrefab = Resources.Load<GameObject>(suffix == "_F"
                    ? "Models/Characters/Avatars/Avatar_F01"
                    : "Models/Characters/Avatars/Avatar_M01");
                if (refPrefab == null) continue;
                var refSmr = refPrefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (refSmr == null || refSmr.sharedMesh == null || refSmr.bones == null) continue;
                var refBind = refSmr.sharedMesh.bindposes;
                for (int bi = 0; bi < refSmr.bones.Length && bi < refBind.Length; bi++)
                {
                    var b = refSmr.bones[bi];
                    if (b == null) continue;
                    if (EquipmentFitRules.CanonicalBoneName(b.name).Equals("Hips", StringComparison.OrdinalIgnoreCase))
                    {
                        refHipsScaleBySuffix[suffix] = (
                            Mathf.Max(1e-6f, b.lossyScale.magnitude),
                            Mathf.Max(1e-6f, ((Vector3)refBind[bi].GetColumn(0)).magnitude));
                        break;
                    }
                }
            }

            for (int i = 0; i < EquipmentCatalogConformalRegistry.AllEntries.Length; i++)
            {
                var entry = EquipmentCatalogConformalRegistry.AllEntries[i];
                foreach (string suffix in new[] { "_M", "_F" })
                {
                    string resPath = "Models/Equipment/" + entry.BaseKey + suffix;
                    var prefab = Resources.Load<GameObject>(resPath);
                    if (prefab == null)
                    {
                        missing.Add(resPath);
                        continue;
                    }

                    var smr = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    Assert.IsNotNull(smr, resPath + " precisa possuir SkinnedMeshRenderer.");
                    Assert.IsNotNull(smr.sharedMesh, resPath + " sem Mesh válido.");
                    Assert.Greater(smr.sharedMesh.vertexCount, 100, resPath + " malha degenerada.");

                    // Trava anti-encolhimento 100x (FBX_SCALE_NONE): garante que a escala de bindpose e dos ossos
                    // acompanha o esqueleto canônico Avatar_M01/F01 (evita botas/luvas/calças invisíveis de 2mm!).
                    if (refHipsScaleBySuffix.TryGetValue(suffix, out var refScales))
                    {
                        var eqBind = smr.sharedMesh.bindposes;
                        int hipsIdx = -1;
                        for (int bi = 0; bi < smr.bones.Length && bi < eqBind.Length; bi++)
                        {
                            if (smr.bones[bi] != null &&
                                EquipmentFitRules.CanonicalBoneName(smr.bones[bi].name).Equals("Hips", StringComparison.OrdinalIgnoreCase))
                            {
                                hipsIdx = bi;
                                break;
                            }
                        }
                        if (hipsIdx >= 0)
                        {
                            float eqBoneScale = Mathf.Max(1e-6f, smr.bones[hipsIdx].lossyScale.magnitude);
                            float eqBindScale = Mathf.Max(1e-6f, ((Vector3)eqBind[hipsIdx].GetColumn(0)).magnitude);
                            float boneRatio = eqBoneScale / refScales.BoneScale;
                            float bindRatio = eqBindScale / refScales.BindScale;
                            Assert.That(boneRatio, Is.InRange(0.2f, 5.0f),
                                $"{resPath}: escala do osso Hips ({eqBoneScale:G4}) diverge do avatar canônico ({refScales.BoneScale:G4}) — provável export FBX_SCALE_NONE!");
                            Assert.That(bindRatio, Is.InRange(0.2f, 5.0f),
                                $"{resPath}: escala de bindpose Hips ({eqBindScale:G4}) diverge do avatar canônico ({refScales.BindScale:G4}) — peça encolheria ou explodiria em runtime!");
                        }
                    }

                    if (entry.Slot == EquipmentSlot.Armor)
                    {
                        var boneNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        foreach (var b in smr.bones)
                            if (b != null) boneNames.Add(EquipmentFitRules.CanonicalBoneName(b.name));

                        Assert.IsTrue(boneNames.Contains("Spine2"), resPath + ": peitoral precisa de peso em Spine2.");
                        Assert.IsTrue(boneNames.Contains("LeftArm") && boneNames.Contains("RightArm"),
                            resPath + ": peitoral precisa de peso suave em LeftArm e RightArm.");
                        Assert.IsFalse(boneNames.Contains("Head") || boneNames.Contains("Neck"),
                            resPath + ": gola não pode girar com Head/Neck.");
                        Assert.IsFalse(boneNames.Contains("LeftForeArm") || boneNames.Contains("RightForeArm"),
                            resPath + ": peitoral não pode puxar antebraço.");
                    }
                }
            }
            Assert.IsEmpty(missing, "FBXs ausentes em Resources/Models/Equipment/: " + string.Join(", ", missing));
        }

        [Test]
        public void ModularAssembler_ConformalMountOnMultipleBodies_SuppressesBlackBleedAndTracksFit()
        {
            var cases = new[]
            {
                ("M01", AvatarGenderArchetype.Male),
                ("M04", AvatarGenderArchetype.Male),
                ("M07", AvatarGenderArchetype.Male),
                ("F01", AvatarGenderArchetype.Female),
                ("F03", AvatarGenderArchetype.Female),
            };

            foreach (var c in cases)
            {
                var avatarPrefab = Resources.Load<GameObject>("Models/Characters/Avatars/Avatar_" + c.Item1);
                Assert.IsNotNull(avatarPrefab, "Avatar ausente: " + c.Item1);
                var go = UnityEngine.Object.Instantiate(avatarPrefab);
                try
                {
                    go.AddComponent<CharacterWeaponAttachmentController>();
                    var assembler = go.AddComponent<ModularAvatarEquipmentAssembler>();
                    assembler.SourceModelResourcePath = "Models/Characters/Avatars/Avatar_" + c.Item1;
                    assembler.IndexSkeletonIfNeeded(force: true);

                    var unit = new CombatUnitState
                    {
                        UnitId = AvatarCustomizationData.AvatarLeaderUnitId,
                        BodyPresetId = c.Item1,
                        EquippedArmorId = "arm_t1_traje_orbital", // eq_t1_md_explorador (print 33.png)
                        EquippedLegShinKneeId = "cal_t1_lt_espectro",
                        EquippedGlovesId = "luv_t1_luvas_taticas",
                        EquippedFeetId = "bot_t2_md_vanguarda"
                    };

                    assembler.ApplyLoadout(unit, c.Item2, force: true);

                    Assert.AreEqual(c.Item1, assembler.ActiveBodyPresetId);
                    Assert.GreaterOrEqual(assembler.MountedSlotCount, 4, c.Item1 + ": todas as 4 peças devem montar.");
                    Assert.AreEqual(0f, assembler.LastAppliedShaderCoveredZones.X, 1e-5f,
                        c.Item1 + ": _CoveredZones.X deve ser 0 (sem faixa preta serrilhada na clavícula/tronco)!");
                    Assert.AreEqual(0f, assembler.LastAppliedShaderCoveredZones.Z, 1e-5f,
                        c.Item1 + ": _CoveredZones.Z deve ser 0 (sem serrilhado preto na cintura/tornozelo)!");
                    Assert.AreEqual(0f, assembler.LastAppliedShaderCoveredZones.W, 1e-5f,
                        c.Item1 + ": _CoveredZones.W deve ser 0 para nunca pintar mancha preta no deltoide!");
                    Assert.IsTrue(assembler.TryGetActiveConformalFit(EquipmentSlot.Armor, out var armorFit),
                        c.Item1 + ": ajuste conformal do peitoral precisa estar registrado.");
                    Assert.GreaterOrEqual(armorFit.ScaleX, ArmorBodyConformalFitter.MinConformalScale);
                    Assert.LessOrEqual(armorFit.ScaleX, ArmorBodyConformalFitter.MaxConformalScale);

                    // Valida aplicação real dos proxies conformais no SkinnedMeshRenderer preservando 100% EquipmentFitRulesTests
                    var armorPieces = assembler.GetSpawnedObjectsForSlot(EquipmentSlot.Armor);
                    Assert.GreaterOrEqual(armorPieces.Count, 1, c.Item1 + ": peitoral precisa montar.");
                    var smr = armorPieces[0].GetComponent<SkinnedMeshRenderer>();
                    Assert.IsNotNull(smr, c.Item1 + ": peitoral precisa ser SkinnedMeshRenderer.");
                    Assert.AreEqual(assembler.ResolveBone("Hips"), smr.rootBone, c.Item1 + ": rootBone precisa permanecer Hips.");

                    int proxyHits = 0;
                    foreach (var b in smr.bones)
                    {
                        Assert.IsNotNull(b, c.Item1 + ": osso nulo em smr.bones.");
                        Assert.IsTrue(b.IsChildOf(go.transform), c.Item1 + ": osso/proxy precisa morar no esqueleto do avatar.");
                        Assert.IsFalse(b.IsChildOf(assembler.EquippedRoot), c.Item1 + ": osso/proxy nunca pode vazar para EquippedRoot.");
                        if (b.name.StartsWith(ModularAvatarEquipmentAssembler.ConformalProxyPrefix, StringComparison.Ordinal))
                        {
                            proxyHits++;
                            Assert.AreEqual(armorFit.ScaleX, b.localScale.x, 1e-4f, c.Item1 + ": proxy X precisa refletir ScaleX conformal.");
                            Assert.AreEqual(armorFit.ScaleY, b.localScale.y, 1e-4f, c.Item1 + ": proxy Y precisa refletir ScaleY conformal.");
                            Assert.AreEqual(armorFit.ScaleZ, b.localScale.z, 1e-4f, c.Item1 + ": proxy Z precisa refletir ScaleZ conformal.");
                        }
                    }

                    if (armorFit.IsIdentity)
                    {
                        Assert.IsFalse(assembler.HasActiveConformalProxyForSlot(EquipmentSlot.Armor),
                            c.Item1 + ": corpo canônico (identidade) não deve criar proxies desnecessários.");
                    }
                    else
                    {
                        Assert.IsTrue(assembler.HasActiveConformalProxyForSlot(EquipmentSlot.Armor),
                            c.Item1 + ": corpo não-canônico precisa ativar proxies conformais de zona no SkinnedMeshRenderer.");
                        Assert.Greater(proxyHits, 0, c.Item1 + ": smr.bones precisa apontar para os proxies conformais ativos.");
                    }

                    int torsoIdx = assembler.BaseBodyRenderer.sharedMesh.GetBlendShapeIndex("Shrink_Torso");
                    if (torsoIdx >= 0)
                        Assert.AreEqual(100f, assembler.BaseBodyRenderer.GetBlendShapeWeight(torsoIdx), 0.01f);
                    int shIdx = assembler.BaseBodyRenderer.sharedMesh.GetBlendShapeIndex("Shrink_Shoulders");
                    if (shIdx >= 0)
                        Assert.AreEqual(0f, assembler.BaseBodyRenderer.GetBlendShapeWeight(shIdx), 0.01f,
                            "Shrink_Shoulders extremo deve ficar desligado (0) em armaduras conformais.");

                    // Desequipar tudo deve destruir 100% dos proxies conformais (zero leak!)
                    assembler.ClearEquippedPieces();
                    Assert.AreEqual(0, assembler.ActiveConformalProxyCount, c.Item1 + ": ClearEquippedPieces deve limpar 100% dos proxies.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }
    }
}
