using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Guardas puro-Core EditMode (zero UnityEngine, zero Backend, zero Presentation) cobrindo:
    /// 1. Bainha dorsal de Valerius Korr (party_valerius -> valerius_korr, escala 1,15x, punho para cima e folga rente).
    /// 2. Cobertura 84/84 armas no disco vs WeaponMountMetricsCatalog e geometria de bainha nos 5 rigs principais
    ///    (valerius_korr, hero_male, hero_female, avatar_m01, avatar_f01), incluindo os 7 espadões BackGreatswordHiltUp.
    /// 3. Travas de regressão estruturais nos scripts de apresentação de auto-holster, rig extraction e escudo sobre arma.
    /// </summary>
    public sealed class KorrAndAllWeaponsHolsterAuditTests
    {
        private static readonly string[] KeyRigIds =
        {
            "valerius_korr",
            "hero_male",
            "hero_female",
            "avatar_m01",
            "avatar_f01",
        };

        private static readonly string[] ExpectedBackGreatswords =
        {
            "void_greatsword",
            "wpn_t4_espada_2m",
            "w2m_t3_espada_brasa_vulcanica",
            "wpn_leg_grao_arquiteto",
            "wpn_leg_quebradora",
            "wpn_leg_mercenario",
            "wpn_ultra_espada_lira",
        };

        private static readonly string[] LegendaryRigIds =
        {
            "valerius_korr",
            "paladina_solar",
            "engenheiro_balistico",
            "inquisidor_psionico",
            "hibrida_draconica",
            "quebradora_sistemas",
            "mercenario_dimensional",
            "gemeos_anomalia",
            "corsario_estelar",
        };

        private static string ResolveRepoRoot()
        {
            string[] seeds = { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
            foreach (string seed in seeds)
            {
                string dir = seed;
                for (int depth = 0; depth < 12 && !string.IsNullOrEmpty(dir); depth++)
                {
                    if (Directory.Exists(Path.Combine(dir, "Game", "Assets")))
                        return dir;
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }

            Assert.Fail($"Nao foi possivel localizar a raiz do repositorio a partir de AppContext.BaseDirectory='{AppContext.BaseDirectory}' ou CWD='{Directory.GetCurrentDirectory()}'.");
            return string.Empty;
        }

        private static string ReadNormalized(string root, params string[] relParts)
        {
            string full = root;
            for (int i = 0; i < relParts.Length; i++)
                full = Path.Combine(full, relParts[i]);
            Assert.IsTrue(File.Exists(full), $"Arquivo ausente: {full}");
            return File.ReadAllText(full).Replace("\r\n", "\n");
        }

        private static string ExtractBracedBlock(string source, int openBraceIndex, string contextLabel)
        {
            Assert.GreaterOrEqual(openBraceIndex, 0, $"Chave de abertura nao encontrada para {contextLabel}.");
            Assert.AreEqual('{', source[openBraceIndex], $"Esperada '{{' para {contextLabel}.");

            int depth = 0;
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inChar = false;

            for (int i = openBraceIndex; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n') inLineComment = false;
                    continue;
                }
                if (inBlockComment)
                {
                    if (c == '*' && next == '/') { inBlockComment = false; i++; }
                    continue;
                }
                if (inString)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '"') inString = false;
                    continue;
                }
                if (inChar)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '/' && next == '/') { inLineComment = true; i++; continue; }
                if (c == '/' && next == '*') { inBlockComment = true; i++; continue; }
                if (c == '"') { inString = true; continue; }
                if (c == '\'') { inChar = true; continue; }

                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openBraceIndex, i - openBraceIndex + 1);
                }
            }

            Assert.Fail($"Bloco desbalanceado para {contextLabel}.");
            return string.Empty;
        }

        private static string ExtractMethodBody(string source, string signaturePattern, string contextLabel)
        {
            Match m = Regex.Match(source, signaturePattern, RegexOptions.Singleline);
            Assert.IsTrue(m.Success, $"Assinatura nao encontrada para {contextLabel}: {signaturePattern}");
            int openBrace = source.IndexOf('{', m.Index + m.Length - 1);
            return ExtractBracedBlock(source, openBrace, contextLabel);
        }

        private static string StripComments(string code)
        {
            return Regex.Replace(
                code,
                @"//[^\n]*|/\*[\s\S]*?\*/",
                string.Empty);
        }

        private static string ExtractAutoHolsterIfBlock(string strippedLateUpdateBody)
        {
            int anchor = strippedLateUpdateBody.IndexOf("AllowAutoHolster", StringComparison.Ordinal);
            Assert.GreaterOrEqual(anchor, 0, "HeroAnimationController.LateUpdate deve checar _cachedWeaponController.AllowAutoHolster.");

            int ifStart = strippedLateUpdateBody.LastIndexOf("if", anchor, StringComparison.Ordinal);
            Assert.GreaterOrEqual(ifStart, 0, "Bloco 'if' de auto-holster nao encontrado em HeroAnimationController.LateUpdate.");

            int openParen = strippedLateUpdateBody.IndexOf('(', ifStart);
            Assert.GreaterOrEqual(openParen, 0, "Parentese de abertura nao encontrado no 'if' de auto-holster.");

            int parenDepth = 0;
            int closeParen = -1;
            for (int i = openParen; i < strippedLateUpdateBody.Length; i++)
            {
                if (strippedLateUpdateBody[i] == '(') parenDepth++;
                else if (strippedLateUpdateBody[i] == ')')
                {
                    parenDepth--;
                    if (parenDepth == 0)
                    {
                        closeParen = i;
                        break;
                    }
                }
            }

            Assert.Greater(closeParen, openParen, "Condicao 'if' desbalanceada no auto-holster de LateUpdate.");
            int openBrace = strippedLateUpdateBody.IndexOf('{', closeParen);
            string body = ExtractBracedBlock(strippedLateUpdateBody, openBrace, "LateUpdate auto-holster block");
            return strippedLateUpdateBody.Substring(ifStart, openBrace - ifStart) + body;
        }

        [Test]
        public void ValeriusKorr_BackHolster_UsesKorrRigMetrics_With115Scale_HiltUpAndFlush()
        {
            Assert.IsTrue(WeaponMountMetricsCatalog.TryGetRigMetrics("party_valerius", out var korrRig),
                "Alias 'party_valerius' deve resolver no WeaponMountMetricsCatalog.");
            Assert.AreEqual("valerius_korr", korrRig.RigId,
                "Alias 'party_valerius' deve resolver para o rig 'valerius_korr'.");
            Assert.Greater(korrRig.BackDepthZ, 0.22f,
                "BackDepthZ de valerius_korr deve ser > 0.22m (torax/armadura muito mais espesso que avatar_m01).");

            Assert.IsTrue(WeaponMountMetricsCatalog.TryGetRigMetrics("avatar_m01", out var avatarM01),
                "Rig 'avatar_m01' deve existir no catalogo.");
            Assert.Greater(korrRig.BackDepthZ, avatarM01.BackDepthZ,
                "valerius_korr deve ter BackDepthZ maior que avatar_m01.");

            Assert.IsTrue(WeaponMountMetricsCatalog.TryGetWeaponMetrics("Models/Weapons/void_greatsword", out var gs),
                "void_greatsword deve existir no catalogo.");
            Assert.AreEqual(WeaponHolsterArchetype.BackGreatswordHiltUp, gs.Archetype,
                "void_greatsword deve usar o arquetipo BackGreatswordHiltUp.");

            MountPoseMeters pose = WeaponMountMetricsCatalog.ComputeBackHolsterTransform(
                korrRig,
                gs,
                isLeftHand: false,
                drawnScaleOverride: WeaponMountMetricsCatalog.StandardWeaponScaleMale * 1.15f);

            Assert.IsTrue(pose.LocalPositionMeters.IsFinite, "LocalPositionMeters de Korr x void_greatsword (1.15x) deve ser finito.");
            Assert.IsTrue(pose.LocalRotation.IsFinite, "LocalRotation de Korr x void_greatsword (1.15x) deve ser finito.");

            MountVec3 bladeDir = pose.LocalRotation.Rotate(new MountVec3(0f, 1f, 0f));
            MountVec3 gripPos = pose.LocalPositionMeters + pose.LocalRotation.Rotate(gs.GripLocal * pose.WorldScale);

            Assert.Less(bladeDir.Y, -0.78f, $"bladeDir.Y deve apontar para baixo (atual={bladeDir.Y:0.000}).");
            Assert.Less(bladeDir.X, -0.45f, $"bladeDir.X deve apontar para o quadril esquerdo (atual={bladeDir.X:0.000}).");
            Assert.Less(Math.Abs(bladeDir.Z), 0.15f, $"Espada deve repousar plana nas costas (|bladeDir.Z|={Math.Abs(bladeDir.Z):0.000}).");
            Assert.GreaterOrEqual(gripPos.Y, 0.15f, $"Punho deve ficar sobre o ombro direito (gripPos.Y={gripPos.Y:0.000}).");
            Assert.Greater(gripPos.X, 0.05f, $"Punho deve ficar do lado direito (+X) para saque (gripPos.X={gripPos.X:0.000}).");

            float clearance = WeaponMountMetricsCatalog.ComputeSurfaceClearanceMeters(korrRig, gs, pose, isLeftHand: false);
            Assert.GreaterOrEqual(clearance, 0.006f, $"Clearance dorsal insuficiente (penetração): {clearance:0.0000}m.");
            Assert.LessOrEqual(clearance, 0.025f, $"Clearance dorsal excessiva (flutuando): {clearance:0.0000}m.");
        }

        [Test]
        public void All84Weapons_CatalogCoverage_AndHolsterGeometry_AcrossKeyRigs()
        {
            Assert.AreEqual(84, WeaponMountMetricsCatalog.WeaponCount,
                "WeaponMountMetricsCatalog deve conter exatamente 84 armas/escudos.");

            string root = ResolveRepoRoot();
            string weaponsDir = Path.Combine(root, "Game", "Assets", "Resources", "Models", "Weapons");
            Assert.IsTrue(Directory.Exists(weaponsDir), $"Diretorio de armas ausente: {weaponsDir}");

            string[] fbxFiles = Directory.GetFiles(weaponsDir, "*.fbx", SearchOption.TopDirectoryOnly);
            Assert.AreEqual(84, fbxFiles.Length,
                $"Esperados exatamente 84 arquivos .fbx em Game/Assets/Resources/Models/Weapons/ (encontrados={fbxFiles.Length}).");

            var diskKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string fbxPath in fbxFiles)
            {
                string stem = Path.GetFileNameWithoutExtension(fbxPath);
                diskKeys.Add(stem);
                Assert.IsTrue(WeaponMountMetricsCatalog.TryGetWeaponMetrics(stem, out _),
                    $"Arma em disco ausente no WeaponMountMetricsCatalog: {stem}");
            }

            foreach (var w in WeaponMountMetricsCatalog.AllWeapons)
            {
                Assert.IsTrue(diskKeys.Contains(w.Key),
                    $"Entrada do WeaponMountMetricsCatalog sem arquivo .fbx em disco: {w.Key}");
            }

            var keyRigs = new List<RigHolsterMetrics>(KeyRigIds.Length);
            foreach (string rigId in KeyRigIds)
            {
                Assert.IsTrue(WeaponMountMetricsCatalog.TryGetRigMetrics(rigId, out var rig),
                    $"Rig obrigatorio ausente no catalogo: {rigId}");
                keyRigs.Add(rig);
            }

            var catalogGreatswords = WeaponMountMetricsCatalog.AllWeapons
                .Where(w => w.Archetype == WeaponHolsterArchetype.BackGreatswordHiltUp)
                .ToList();
            Assert.AreEqual(7, catalogGreatswords.Count,
                "Esperados exatamente 7 espadões com arquetipo BackGreatswordHiltUp.");

            foreach (string expectedGs in ExpectedBackGreatswords)
            {
                Assert.IsTrue(WeaponMountMetricsCatalog.TryGetWeaponMetrics(expectedGs, out var gsMetrics),
                    $"Espadao obrigatorio ausente no catalogo: {expectedGs}");
                Assert.AreEqual(WeaponHolsterArchetype.BackGreatswordHiltUp, gsMetrics.Archetype,
                    $"Espadao '{expectedGs}' deve ter arquetipo BackGreatswordHiltUp.");
            }

            foreach (var rig in keyRigs)
            {
                foreach (var w in WeaponMountMetricsCatalog.AllWeapons)
                {
                    if (!w.CanHolster)
                        continue;

                    if (w.IsBackArchetype)
                    {
                        MountPoseMeters pose = WeaponMountMetricsCatalog.ComputeBackHolsterTransform(rig, w, isLeftHand: false);
                        Assert.IsTrue(pose.LocalPositionMeters.IsFinite, $"{rig.RigId} x {w.Key}: posicao dorsal nao finita.");
                        Assert.IsTrue(pose.LocalRotation.IsFinite, $"{rig.RigId} x {w.Key}: rotacao dorsal nao finita.");

                        float clearance = WeaponMountMetricsCatalog.ComputeSurfaceClearanceMeters(rig, w, pose, isLeftHand: false);
                        Assert.GreaterOrEqual(clearance, 0.006f,
                            $"{rig.RigId} x {w.Key} ({w.Archetype}): clearance dorsal < 6mm ({clearance:0.0000}m).");

                        if (w.ThinAxis == 'X' && !w.IsShield)
                        {
                            MountVec3 thinWorld = pose.LocalRotation.Rotate(new MountVec3(1f, 0f, 0f));
                            Assert.GreaterOrEqual(Math.Abs(thinWorld.Z), 0.98f,
                                $"{rig.RigId} x {w.Key}: arma ThinAxis='X' nao esta plana nas costas (thinWorld={thinWorld}).");
                        }
                    }
                    else
                    {
                        MountPoseMeters pose = WeaponMountMetricsCatalog.ComputeHipHolsterTransform(rig, w, isLeftHand: false);
                        Assert.IsTrue(pose.LocalPositionMeters.IsFinite, $"{rig.RigId} x {w.Key}: posicao de quadril nao finita.");
                        Assert.IsTrue(pose.LocalRotation.IsFinite, $"{rig.RigId} x {w.Key}: rotacao de quadril nao finita.");

                        MountVec3 bladeDir = pose.LocalRotation.Rotate(new MountVec3(0f, 1f, 0f));
                        Assert.Less(Math.Abs(bladeDir.X), 0.15f,
                            $"{rig.RigId} x {w.Key}: arma de quadril inclinada lateralmente (|bladeDir.X|={Math.Abs(bladeDir.X):0.000}).");
                        Assert.Less(bladeDir.Y, -0.70f,
                            $"{rig.RigId} x {w.Key}: arma de quadril nao aponta para baixo (bladeDir.Y={bladeDir.Y:0.000}).");

                        float clearance = WeaponMountMetricsCatalog.ComputeSurfaceClearanceMeters(rig, w, pose, isLeftHand: false);
                        Assert.GreaterOrEqual(clearance, 0.006f,
                            $"{rig.RigId} x {w.Key} ({w.Archetype}): clearance de quadril < 6mm ({clearance:0.0000}m).");
                    }
                }

                foreach (string gsKey in ExpectedBackGreatswords)
                {
                    WeaponMountMetricsCatalog.TryGetWeaponMetrics(gsKey, out var gs);
                    MountPoseMeters pose = WeaponMountMetricsCatalog.ComputeBackHolsterTransform(rig, gs, isLeftHand: false);
                    MountVec3 bladeDir = pose.LocalRotation.Rotate(new MountVec3(0f, 1f, 0f));
                    MountVec3 gripPos = pose.LocalPositionMeters + pose.LocalRotation.Rotate(gs.GripLocal * pose.WorldScale);

                    Assert.Less(bladeDir.Y, -0.78f, $"{rig.RigId} x {gsKey}: punho deve ficar para cima e lamina para baixo.");
                    Assert.Less(bladeDir.X, -0.45f, $"{rig.RigId} x {gsKey}: ponta deve apontar em diagonal para baixo-esquerda (-X).");
                    Assert.Less(Math.Abs(bladeDir.Z), 0.15f, $"{rig.RigId} x {gsKey}: lamina deve repousar plana nas costas.");
                    Assert.GreaterOrEqual(gripPos.Y, 0.15f, $"{rig.RigId} x {gsKey}: punho deve ficar sobre o ombro direito.");
                    Assert.Greater(gripPos.X, 0.05f, $"{rig.RigId} x {gsKey}: punho deve ficar do lado direito (+X).");
                }
            }
        }

        [Test]
        public void KorrAndAllWeapons_HolsterSourceRegressionGuards()
        {
            string root = ResolveRepoRoot();

            // 1. HeroAnimationController.cs: auto-holster em LateUpdate NAO exclui Valerius
            string heroAnimSrc = ReadNormalized(root, "Game", "Assets", "Scripts", "Presentation", "HeroAnimationController.cs");
            string lateUpdateBody = StripComments(ExtractMethodBody(
                heroAnimSrc,
                @"private\s+void\s+LateUpdate\s*\(\s*\)\s*\{",
                "HeroAnimationController.LateUpdate"));
            string autoHolsterBlock = ExtractAutoHolsterIfBlock(lateUpdateBody);
            StringAssert.DoesNotContain(
                "!CharacterWeaponAttachmentController.IsValeriusProfile",
                autoHolsterBlock,
                "Auto-holster em HeroAnimationController.LateUpdate nao deve excluir IsValeriusProfile.");
            StringAssert.Contains(
                "SetWeaponsHolstered",
                autoHolsterBlock,
                "Bloco de auto-holster em HeroAnimationController.LateUpdate deve chamar SetWeaponsHolstered.");

            // 2. ValeriusKnightIntroDirector.cs: EquipValeriusLavaBlade e StandUpArmed
            string introSrc = ReadNormalized(root, "Game", "Assets", "Scripts", "Presentation", "ValeriusKnightIntroDirector.cs");
            string equipBody = StripComments(ExtractMethodBody(
                introSrc,
                @"public\s+static\s+CharacterWeaponAttachmentController\s+EquipValeriusLavaBlade\s*\([^)]*\)\s*\{",
                "ValeriusKnightIntroDirector.EquipValeriusLavaBlade"));
            StringAssert.Contains("ApplyLoadoutForProfile(\"party_valerius\")", equipBody,
                "EquipValeriusLavaBlade deve chamar ApplyLoadoutForProfile(\"party_valerius\").");
            Assert.IsFalse(
                Regex.IsMatch(equipBody, @"localScale\s*\*=\s*1\.15f"),
                "EquipValeriusLavaBlade nao deve multiplicar localScale *= 1.15f externamente.");

            string standUpBody = StripComments(ExtractMethodBody(
                introSrc,
                @"public\s+static\s+void\s+StandUpArmed\s*\([^)]*\)\s*\{",
                "ValeriusKnightIntroDirector.StandUpArmed"));
            Assert.IsTrue(
                Regex.IsMatch(standUpBody, @"AllowAutoHolster\s*=\s*false"),
                "StandUpArmed deve manter AllowAutoHolster = false durante a introducao armada.");

            // 3. CharacterWeaponAttachmentController.cs
            string wpnCtrlSrc = ReadNormalized(root, "Game", "Assets", "Scripts", "Presentation", "CharacterWeaponAttachmentController.cs");

            string lavaLookBody = StripComments(ExtractMethodBody(
                wpnCtrlSrc,
                @"private\s+void\s+ApplyValeriusLavaLookIfNeeded\s*\(\s*\)\s*\{",
                "CharacterWeaponAttachmentController.ApplyValeriusLavaLookIfNeeded"));
            StringAssert.Contains("_rightMount.DrawnLocalScale", lavaLookBody);
            StringAssert.Contains("_rightMount.DrawnWorldScale", lavaLookBody);
            StringAssert.Contains("ApplyCatalogHolsterPoseToSnapshot", lavaLookBody);
            StringAssert.Contains("ApplyMountState", lavaLookBody);

            string tryExtractRigBody = StripComments(ExtractMethodBody(
                wpnCtrlSrc,
                @"private\s+static\s+string\s+TryExtractAvatarOrHeroRigId\s*\([^)]*\)\s*\{",
                "CharacterWeaponAttachmentController.TryExtractAvatarOrHeroRigId"));
            foreach (string legendaryRig in LegendaryRigIds)
            {
                StringAssert.Contains(
                    legendaryRig,
                    tryExtractRigBody,
                    $"TryExtractAvatarOrHeroRigId deve reconhecer o rig lendario '{legendaryRig}'.");
            }
            Assert.IsTrue(
                Regex.IsMatch(
                    tryExtractRigBody,
                    @"if\s*\(\s*rawName\.IndexOf\(\s*""SeleneVaelor""\s*,\s*StringComparison\.OrdinalIgnoreCase\s*\)\s*>=\s*0\s*\)\s*return\s*""selene_vaelor""\s*;"),
                "TryExtractAvatarOrHeroRigId deve mapear SeleneVaelor para 'selene_vaelor'.");
            Assert.IsTrue(
                Regex.IsMatch(
                    tryExtractRigBody,
                    @"if\s*\(\s*rawName\.IndexOf\(\s*""NoxianVaelor""\s*,\s*StringComparison\.OrdinalIgnoreCase\s*\)\s*>=\s*0\s*\)\s*return\s*""noxian_vaelor""\s*;"),
                "TryExtractAvatarOrHeroRigId deve mapear NoxianVaelor para 'noxian_vaelor'.");
            Assert.IsTrue(
                Regex.IsMatch(
                    tryExtractRigBody,
                    @"if\s*\(\s*rawName\.IndexOf\(\s*""GemeosAnomalia""\s*,\s*StringComparison\.OrdinalIgnoreCase\s*\)\s*>=\s*0\s*\)\s*return\s*""gemeos_anomalia""\s*;"),
                "TryExtractAvatarOrHeroRigId deve manter GemeosAnomalia mapeado para 'gemeos_anomalia'.");
            Assert.IsTrue(
                WeaponMountMetricsCatalog.TryGetRigMetrics("selene_vaelor", out var seleneRig)
                && seleneRig.RigId == "gemea_celeste"
                && seleneRig.IsFemale,
                "'selene_vaelor' deve resolver para o rig feminino 'gemea_celeste'.");
            Assert.IsTrue(
                WeaponMountMetricsCatalog.TryGetRigMetrics("noxian_vaelor", out var noxianRig)
                && noxianRig.RigId == "gemeo_abissal"
                && !noxianRig.IsFemale,
                "'noxian_vaelor' deve resolver para o rig masculino 'gemeo_abissal'.");

            string shouldHolsterBody = StripComments(ExtractMethodBody(
                wpnCtrlSrc,
                @"public\s+static\s+bool\s+ShouldHolsterOnBack\s*\([^)]*\)\s*\{",
                "CharacterWeaponAttachmentController.ShouldHolsterOnBack"));
            StringAssert.Contains("wm.IsBackArchetype", shouldHolsterBody,
                "ShouldHolsterOnBack deve consultar wm.IsBackArchetype.");

            StringAssert.Contains("BackShieldOverWeaponExtraOffsetMeters", StripComments(wpnCtrlSrc),
                "CharacterWeaponAttachmentController deve declarar BackShieldOverWeaponExtraOffsetMeters.");
            string applyCatalogBody = StripComments(ExtractMethodBody(
                wpnCtrlSrc,
                @"private\s+void\s+ApplyCatalogHolsterPoseToSnapshot\s*\([^)]*\)\s*\{",
                "CharacterWeaponAttachmentController.ApplyCatalogHolsterPoseToSnapshot"));
            StringAssert.Contains("BackShieldOverWeaponExtraOffsetMeters", applyCatalogBody,
                "ApplyCatalogHolsterPoseToSnapshot deve aplicar BackShieldOverWeaponExtraOffsetMeters.");

            string applyLoadoutUnitBody = StripComments(ExtractMethodBody(
                wpnCtrlSrc,
                @"private\s+IEnumerator\s+ApplyLoadoutForUnitCore\s*\([^)]*\)\s*\{",
                "CharacterWeaponAttachmentController.ApplyLoadoutForUnitCore"));
            Assert.IsTrue(
                Regex.IsMatch(applyLoadoutUnitBody, @"if\s*\(\s*unit\s*!=\s*null\s*\)[\s\S]{0,120}AllowAutoHolster\s*=\s*true"),
                "ApplyLoadoutForUnitCore deve habilitar AllowAutoHolster = true quando unit != null.");

            // 4. KharDunSceneRuntimeController.cs, HeroRuntimeSpawnAndLocomotion.cs e CompanionEscortService.cs
            string kharDunSrc = StripComments(ReadNormalized(root, "Game", "Assets", "Scripts", "Presentation", "KharDunSceneRuntimeController.cs"));
            Assert.IsTrue(
                Regex.IsMatch(kharDunSrc, @"AllowAutoHolster\s*=\s*true"),
                "KharDunSceneRuntimeController.cs deve definir AllowAutoHolster = true para companheiros de party.");

            string spawnSrc = StripComments(ReadNormalized(root, "Game", "Assets", "Scripts", "Presentation", "HeroRuntimeSpawnAndLocomotion.cs"));
            Assert.IsTrue(
                Regex.IsMatch(spawnSrc, @"AllowAutoHolster\s*=\s*true"),
                "HeroRuntimeSpawnAndLocomotion.cs deve definir AllowAutoHolster = true para companheiros de party.");

            string escortSrc = StripComments(ReadNormalized(root, "Game", "Assets", "Scripts", "Presentation", "Party", "CompanionEscortService.cs"));
            Assert.IsTrue(
                Regex.IsMatch(escortSrc, @"AllowAutoHolster\s*=\s*true"),
                "CompanionEscortService.cs deve definir AllowAutoHolster = true para companheiros de party.");
        }
    }
}
