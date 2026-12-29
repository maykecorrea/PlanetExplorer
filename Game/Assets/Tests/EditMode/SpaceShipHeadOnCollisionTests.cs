using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode tests (zero UnityEngine, zero PlanetDiscover.Backend) verifying:
    /// 1) SpaceShipCollisionRules swept anti-tunneling detection, head-on vs glancing classification, bounce &amp; zero-overlap safety;
    /// 2) MothershipCombatState head-on damage bypassing shields, suppressing hull regen so 2 hits breach, immunity &amp; refill reset;
    /// 3) SpaceDeathNoticeRules ShipCollision inference &amp; 7-language Zero-Emoji copy uniqueness;
    /// 4) SpaceShipCollisionRules 7-language Zero-Emoji UI strings;
    /// 5) Static wiring &amp; Zero-Primitive / Zero-Emoji guards across ShipCollisions partial, SpaceFlightWorld3DController, and SpaceFlightHudOverlay.
    /// </summary>
    public sealed class SpaceShipHeadOnCollisionTests
    {
        private static readonly GameLanguage[] AllLanguages =
        {
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.EN,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.CH,
            GameLanguage.AR
        };

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            // Arabic Presentation Forms-A / -B (break glyph shaping in Unity SDF fonts)
            if ((cp >= 0xFB50 && cp <= 0xFDFF) || (cp >= 0xFE70 && cp <= 0xFEFF))
                return true;
            return false;
        }

        private static void AssertNonEmptyZeroEmoji(string value, string context)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"Expected non-empty text for {context}.");
            for (int i = 0; i < value.Length; i++)
            {
                int cp = char.IsHighSurrogate(value, i) && i + 1 < value.Length && char.IsLowSurrogate(value, i + 1)
                    ? char.ConvertToUtf32(value, i++)
                    : value[i];
                Assert.IsFalse(
                    IsForbiddenIconCodePoint(cp),
                    $"Forbidden Unicode icon/presentation code point U+{cp:X4} in {context}: '{value}'.");
            }
        }

        private static void AssertVectorFinite(CosmicVec3 v, string context)
        {
            Assert.IsFalse(float.IsNaN(v.X) || float.IsInfinity(v.X), $"Non-finite X in {context}.");
            Assert.IsFalse(float.IsNaN(v.Y) || float.IsInfinity(v.Y), $"Non-finite Y in {context}.");
            Assert.IsFalse(float.IsNaN(v.Z) || float.IsInfinity(v.Z), $"Non-finite Z in {context}.");
        }

        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts"))) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static List<string> FindForbiddenStringLiterals(string source, string fileName, bool onlyLinesContaining = false, string lineFilter = null)
        {
            var violations = new List<string>();
            string[] lines = source.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                if (onlyLinesContaining && !string.IsNullOrEmpty(lineFilter) && line.IndexOf(lineFilter, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("//") || trimmed.StartsWith("*")) continue;

                int i = 0;
                int len = line.Length;
                while (i < len)
                {
                    if (i + 1 < len && line[i] == '/' && line[i + 1] == '/') break;
                    if (line[i] == '\'')
                    {
                        i += (i + 1 < len && line[i + 1] == '\\') ? 4 : 3;
                        continue;
                    }
                    if (line[i] == '"')
                    {
                        bool isVerbatim = (i >= 1 && line[i - 1] == '@')
                            || (i >= 2 && ((line[i - 2] == '@' && line[i - 1] == '$') || (line[i - 2] == '$' && line[i - 1] == '@')));
                        int j = i + 1;
                        while (j < len)
                        {
                            if (isVerbatim)
                            {
                                if (j + 1 < len && line[j] == '"' && line[j + 1] == '"') { j += 2; continue; }
                                if (line[j] == '"') { j++; break; }
                            }
                            else
                            {
                                if (line[j] == '\\') { j += 2; continue; }
                                if (line[j] == '"') { j++; break; }
                            }
                            j++;
                        }
                        string body = j > i + 1 ? line.Substring(i + 1, Math.Max(0, j - i - 2)) : "";
                        for (int k = 0; k < body.Length; k++)
                        {
                            int cp = char.IsHighSurrogate(body, k) && k + 1 < body.Length && char.IsLowSurrogate(body, k + 1)
                                ? char.ConvertToUtf32(body, k++)
                                : body[k];
                            if (IsForbiddenIconCodePoint(cp))
                            {
                                violations.Add($"{fileName}:{lineIdx + 1} U+{cp:X4}");
                                break;
                            }
                        }
                        i = j;
                        continue;
                    }
                    i++;
                }
            }
            return violations;
        }

        [Test]
        public void SpaceShipCollisionRules_HeadOnVsGlancing_AndAntiTunnelingSwept()
        {
            // Player radius from default visual radius (3.25m * 1.15 = 3.7375m) vs 5m-diameter ship (radius 2.5m)
            float playerRadius = SpaceShipCollisionRules.ComputePlayerCollisionRadius(3.25f);
            float otherRadius = 2.5f;
            float combined = playerRadius + otherRadius; // ~6.2375m
            Assert.AreEqual(3.7375f, playerRadius, 0.001f);
            Assert.AreEqual(3.6f, SpaceShipCollisionRules.ComputePlayerCollisionRadius(float.NaN), 0.001f);
            Assert.AreEqual(3.6f, SpaceShipCollisionRules.ComputePlayerCollisionRadius(1.0f), 0.001f);
            Assert.AreEqual(16.5f, SpaceShipCollisionRules.ComputePlayerCollisionRadius(50.0f), 0.001f);

            // 1. Straight nose-on boost at 420 m/s over dt = 0.04s -> 16.8m swept jump right past (0,0,0)!
            // Both endpoints (-8.4m and +8.4m) lie OUTSIDE combined radius (~6.24m), proving anti-tunneling.
            CosmicVec3 otherPos = CosmicVec3.Zero;
            CosmicVec3 prevPos = new CosmicVec3(0f, 0f, -8.4f);
            CosmicVec3 currPos = new CosmicVec3(0f, 0f, 8.4f);
            Assert.Greater(CosmicVec3.Distance(prevPos, otherPos), combined, "Endpoint must start outside to test tunneling.");
            Assert.Greater(CosmicVec3.Distance(currPos, otherPos), combined, "Endpoint must end outside to test tunneling.");

            bool hitHeadOn = SpaceShipCollisionRules.EvaluateSweptShipCollision(
                prevPos,
                currPos,
                new CosmicVec3(0f, 0f, 420f),
                new CosmicVec3(0f, 0f, 1f),
                playerRadius,
                otherPos,
                CosmicVec3.Zero,
                new CosmicVec3(0f, 0f, -1f),
                otherRadius,
                out ShipCollisionEvaluation headOnEval);

            Assert.IsTrue(hitHeadOn, "Swept collision must catch 420 m/s x 0.04s jump right through a 5m ship.");
            Assert.IsTrue(headOnEval.Collided);
            Assert.IsTrue(headOnEval.IsHeadOn);
            AssertVectorFinite(headOnEval.ContactNormal, "headOn.ContactNormal");
            AssertVectorFinite(headOnEval.ResolvedPlayerPosition, "headOn.ResolvedPlayerPosition");
            AssertVectorFinite(headOnEval.ResolvedPlayerVelocity, "headOn.ResolvedPlayerVelocity");
            Assert.GreaterOrEqual(
                CosmicVec3.Distance(headOnEval.ResolvedPlayerPosition, otherPos),
                combined + SpaceShipCollisionRules.SeparationSkinMeters - 0.005f,
                "ResolvedPlayerPosition must sit outside combined radius + SeparationSkinMeters.");
            float headOnOutNormal = CosmicQuat.Dot(headOnEval.ResolvedPlayerVelocity, headOnEval.ContactNormal);
            Assert.GreaterOrEqual(headOnOutNormal, SpaceShipCollisionRules.MinBounceSpeed - 0.01f);
            Assert.LessOrEqual(headOnOutNormal, SpaceShipCollisionRules.MaxBounceSpeed + 0.01f);

            // 2. Tangential sideswipe (Dot(fwd, -normal) < 0.45f) -> Collided = true, IsHeadOn = false
            bool hitSideswipe = SpaceShipCollisionRules.EvaluateSweptShipCollision(
                new CosmicVec3(5.0f, 0f, -10.0f),
                new CosmicVec3(5.0f, 0f, 10.0f),
                new CosmicVec3(0f, 0f, 120f),
                new CosmicVec3(0f, 0f, 1f),
                playerRadius,
                otherPos,
                CosmicVec3.Zero,
                new CosmicVec3(0f, 0f, 1f),
                otherRadius,
                out ShipCollisionEvaluation sideEval);

            Assert.IsTrue(hitSideswipe);
            Assert.IsTrue(sideEval.Collided);
            Assert.IsFalse(sideEval.IsHeadOn, "Tangential sideswipe must classify as glancing (no -50% hit).");
            Assert.GreaterOrEqual(
                CosmicVec3.Distance(sideEval.ResolvedPlayerPosition, otherPos),
                combined + SpaceShipCollisionRules.SeparationSkinMeters - 0.005f);

            // 3. Slow nose-on bump (< 12 m/s) -> Collided = true, IsHeadOn = false
            bool hitSlow = SpaceShipCollisionRules.EvaluateSweptShipCollision(
                new CosmicVec3(0f, 0f, -5.0f),
                new CosmicVec3(0f, 0f, -4.6f),
                new CosmicVec3(0f, 0f, 10.0f),
                new CosmicVec3(0f, 0f, 1f),
                playerRadius,
                otherPos,
                CosmicVec3.Zero,
                new CosmicVec3(0f, 0f, -1f),
                otherRadius,
                out ShipCollisionEvaluation slowEval);

            Assert.IsTrue(hitSlow);
            Assert.IsTrue(slowEval.Collided);
            Assert.IsFalse(slowEval.IsHeadOn, "Slow bump (< 12 m/s) must classify as glancing (no -50% hit).");

            // 4. Exact overlap (prev == curr == otherPos, dist == 0) must not produce NaN
            bool hitOverlap = SpaceShipCollisionRules.EvaluateSweptShipCollision(
                otherPos,
                otherPos,
                new CosmicVec3(0f, 0f, 50f),
                new CosmicVec3(0f, 0f, 1f),
                playerRadius,
                otherPos,
                CosmicVec3.Zero,
                new CosmicVec3(0f, 0f, -1f),
                otherRadius,
                out ShipCollisionEvaluation overlapEval);

            Assert.IsTrue(hitOverlap);
            Assert.IsTrue(overlapEval.Collided);
            AssertVectorFinite(overlapEval.ContactNormal, "overlap.ContactNormal");
            AssertVectorFinite(overlapEval.ResolvedPlayerPosition, "overlap.ResolvedPlayerPosition");
            AssertVectorFinite(overlapEval.ResolvedPlayerVelocity, "overlap.ResolvedPlayerVelocity");
            AssertVectorFinite(overlapEval.ContactPoint, "overlap.ContactPoint");
            Assert.AreEqual(1f, overlapEval.ContactNormal.Magnitude, 0.001f);
            Assert.GreaterOrEqual(
                CosmicVec3.Distance(overlapEval.ResolvedPlayerPosition, otherPos),
                combined + SpaceShipCollisionRules.SeparationSkinMeters - 0.005f);

            // 5. Non-intersecting miss returns false
            bool hitMiss = SpaceShipCollisionRules.EvaluateSweptShipCollision(
                new CosmicVec3(25.0f, 0f, -20.0f),
                new CosmicVec3(25.0f, 0f, 20.0f),
                new CosmicVec3(0f, 0f, 300f),
                new CosmicVec3(0f, 0f, 1f),
                playerRadius,
                otherPos,
                CosmicVec3.Zero,
                new CosmicVec3(0f, 0f, -1f),
                otherRadius,
                out ShipCollisionEvaluation missEval);

            Assert.IsFalse(hitMiss);
            Assert.IsFalse(missEval.Collided);
        }

        [Test]
        public void MothershipCombatState_HeadOnCollision_BypassesShield_AndKillsInTwoHitsDespiteRegen()
        {
            var stats = new MothershipComputedStats
            {
                MaxHullHp = 296f,
                MaxShieldHp = 162f,
                MaxAttackEnergy = 100f,
                HullRegenPerSec = 8.0f,
                ShieldRegenPerSec = 14.0f,
                EnergyRegenPerSec = 12.0f,
                BaseDefense = 50f
            };

            var combat = new MothershipCombatState();
            combat.SyncCaps(stats, refillAll: true);
            Assert.AreEqual(296f, combat.CurrentHullHp, 0.01f);
            Assert.AreEqual(162f, combat.CurrentShieldHp, 0.01f);

            // Hit 1: 50% of MaxHullHp (148f), bypasses shield completely (shield remains 162f), suppresses hull regen
            combat.ApplyHeadOnShipCollisionDamage(stats, 0.50f, 3.5f, out float dmg1, out bool breached1);
            Assert.AreEqual(148f, dmg1, 0.01f);
            Assert.AreEqual(148f, combat.CurrentHullHp, 0.01f);
            Assert.AreEqual(162f, combat.CurrentShieldHp, 0.01f, "Head-on collision must bypass shields completely.");
            Assert.IsFalse(breached1);
            Assert.IsFalse(combat.IsHullBreached);
            Assert.AreEqual(3.5f, combat.HullRegenSuppressTimer, 0.01f);

            // Tick 1.5s: hull regen MUST stay suppressed while shield still regenerates normally
            combat.CurrentShieldHp = 100f;
            combat.Tick(1.5f, stats);
            Assert.AreEqual(148f, combat.CurrentHullHp, 0.01f, "Passive hull regen must remain suppressed during timer.");
            Assert.Greater(combat.CurrentShieldHp, 100f, "Shield regen must continue normally during hull regen suppression.");
            Assert.AreEqual(2.0f, combat.HullRegenSuppressTimer, 0.01f);

            // Hit 2: 50% of MaxHullHp -> 0 HP, hull breached!
            combat.ApplyHeadOnShipCollisionDamage(stats, 0.50f, 3.5f, out float dmg2, out bool breached2);
            Assert.AreEqual(148f, dmg2, 0.01f);
            Assert.AreEqual(0f, combat.CurrentHullHp, 0.0001f);
            Assert.IsTrue(breached2);
            Assert.IsTrue(combat.IsHullBreached);
            Assert.IsTrue(combat.IsDamageImmune);

            // Hit 3 while IsDamageImmune: ignored cleanly
            combat.ApplyHeadOnShipCollisionDamage(stats, 0.50f, 3.5f, out float dmg3, out bool breached3);
            Assert.AreEqual(0f, dmg3, 0.0001f);
            Assert.IsFalse(breached3);
            Assert.AreEqual(0f, combat.CurrentHullHp, 0.0001f);

            // Full refill in MothershipCombatState is SyncCaps(stats, refillAll: true)
            combat.SyncCaps(stats, refillAll: true);
            Assert.AreEqual(0f, combat.HullRegenSuppressTimer, 0.0001f);
            Assert.IsFalse(combat.IsHullBreached);
            Assert.AreEqual(296f, combat.CurrentHullHp, 0.01f);

            // Verify hull regen resumes normally after refill reset
            combat.CurrentHullHp = 200f;
            combat.Tick(1.0f, stats);
            Assert.Greater(combat.CurrentHullHp, 200f, "Hull regen must work again once SyncCaps(refillAll: true) clears suppression.");
        }

        [Test]
        public void SpaceDeathNoticeRules_ShipCollision_InferCauseAndAll7LanguagesZeroEmoji()
        {
            Assert.AreEqual(SpaceDeathCause.ShipCollision, SpaceDeathNoticeRules.InferCause("Head-on ship collision"));
            Assert.AreEqual(SpaceDeathCause.ShipCollision, SpaceDeathNoticeRules.InferCause("Colisão frontal entre naves"));
            Assert.AreEqual(SpaceDeathCause.ShipCollision, SpaceDeathNoticeRules.InferCause("colisao frontal"));
            Assert.AreEqual(SpaceDeathCause.ShipCollision, SpaceDeathNoticeRules.InferCause("abalroamento"));

            Assert.AreEqual(SpaceDeathCause.EnemyFire, SpaceDeathNoticeRules.InferCause("enemy fire"));
            Assert.AreNotEqual(SpaceDeathCause.ShipCollision, SpaceDeathNoticeRules.InferCause("enemy fire"));
            Assert.AreEqual(SpaceDeathCause.WarpPlanetCollision, SpaceDeathNoticeRules.InferCause("warp planet"));
            Assert.AreNotEqual(SpaceDeathCause.ShipCollision, SpaceDeathNoticeRules.InferCause("warp planet"));

            var allCauses = (SpaceDeathCause[])Enum.GetValues(typeof(SpaceDeathCause));
            for (int l = 0; l < AllLanguages.Length; l++)
            {
                GameLanguage lang = AllLanguages[l];
                var seenCauseLines = new HashSet<string>();
                string shipCollisionLine = null;

                for (int c = 0; c < allCauses.Length; c++)
                {
                    SpaceDeathReport report = SpaceDeathNoticeRules.BuildReport(
                        allCauses[c],
                        sourceName: "",
                        sectorLabel: "",
                        xpLost: 0,
                        levelsLost: 0,
                        levelBefore: 1,
                        levelAfter: 1,
                        totalXpBefore: 0,
                        totalXpAfter: 0,
                        hasSavedCheckpoint: false,
                        savedCheckpointLabel: "");

                    SpaceDeathNoticeContent content = SpaceDeathNoticeRules.BuildContent(report, lang);
                    AssertNonEmptyZeroEmoji(content.CauseLine, $"CauseLine({lang},{allCauses[c]})");
                    AssertNonEmptyZeroEmoji(content.Tip, $"Tip({lang},{allCauses[c]})");
                    seenCauseLines.Add(content.CauseLine);
                    if (allCauses[c] == SpaceDeathCause.ShipCollision)
                        shipCollisionLine = content.CauseLine;
                }

                Assert.IsFalse(string.IsNullOrWhiteSpace(shipCollisionLine), $"Missing ShipCollision cause line for {lang}.");
                Assert.AreEqual(allCauses.Length, seenCauseLines.Count, $"All CauseLine values must be unique in {lang}.");
            }
        }

        [Test]
        public void SpaceShipCollisionRules_LocalizedTexts_All7LanguagesZeroEmoji()
        {
            for (int i = 0; i < AllLanguages.Length; i++)
            {
                GameLanguage lang = AllLanguages[i];
                string banner = SpaceShipCollisionRules.GetHeadOnWarningBannerText(lang, 148, 50);
                string popup = SpaceShipCollisionRules.GetHeadOnPopupText(lang, 148);
                string toast = SpaceShipCollisionRules.GetGlancingToastText(lang);

                AssertNonEmptyZeroEmoji(banner, $"GetHeadOnWarningBannerText({lang})");
                AssertNonEmptyZeroEmoji(popup, $"GetHeadOnPopupText({lang})");
                AssertNonEmptyZeroEmoji(toast, $"GetGlancingToastText({lang})");
                StringAssert.Contains("148", banner, $"Banner should include damage value ({lang}).");
                StringAssert.Contains("50", banner, $"Banner should include remaining % ({lang}).");
                StringAssert.Contains("148", popup, $"Popup should include damage value ({lang}).");
                StringAssert.Contains("50%", popup, $"Popup should include -50% marker ({lang}).");
            }
        }

        [Test]
        public void StaticGuards_ShipCollisionsWiring_AndNoPrimitives()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string partialPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "SpaceFlightWorld3DController.ShipCollisions.cs");
            string mainPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "SpaceFlightWorld3DController.cs");
            string hudPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "SpaceFlightHudOverlay.cs");

            Assert.IsTrue(File.Exists(partialPath), "Missing SpaceFlightWorld3DController.ShipCollisions.cs.");
            Assert.IsTrue(File.Exists(mainPath), "Missing SpaceFlightWorld3DController.cs.");
            Assert.IsTrue(File.Exists(hudPath), "Missing SpaceFlightHudOverlay.cs.");

            string partialSrc = File.ReadAllText(partialPath);
            string mainSrc = File.ReadAllText(mainPath);
            string hudSrc = File.ReadAllText(hudPath);

            // ShipCollisions partial: zero primitives, required guards, combat/death wiring, zero forbidden Unicode
            StringAssert.DoesNotContain("CreatePrimitive", partialSrc, "ShipCollisions partial must not use CreatePrimitive.");
            StringAssert.DoesNotContain("PrimitiveType", partialSrc, "ShipCollisions partial must not use PrimitiveType.");
            StringAssert.Contains("InvulnerabilityGuard.IsInvulnerable", partialSrc);
            StringAssert.Contains("WarpActive", partialSrc);
            StringAssert.Contains("_spawnGraceTimer", partialSrc);
            StringAssert.Contains("CombatState.IsDamageImmune", partialSrc);
            StringAssert.Contains("PhaseInvulnerableActive", partialSrc);
            StringAssert.Contains("ApplyHeadOnShipCollisionDamage", partialSrc);
            StringAssert.Contains("HandlePlayerSpaceShipFatalDeath", partialSrc);
            List<string> partialUnicodeViolations = FindForbiddenStringLiterals(partialSrc, Path.GetFileName(partialPath));
            Assert.IsEmpty(partialUnicodeViolations, "Forbidden Unicode in ShipCollisions partial:\n" + string.Join("\n", partialUnicodeViolations));

            // SpaceFlightWorld3DController.cs hooks
            StringAssert.Contains("CapturePlayerShipPrevLocalPos()", mainSrc);
            StringAssert.Contains("TickPlayerShipCollisions(", mainSrc);
            StringAssert.Contains("ClearShipCollisionState(", mainSrc);

            // SpaceFlightHudOverlay.cs alert wiring
            StringAssert.Contains("ShipCollisionFlashTimer", hudSrc);
            StringAssert.Contains("PickingMode.Ignore", hudSrc);
            List<string> hudUnicodeViolations = FindForbiddenStringLiterals(
                hudSrc,
                Path.GetFileName(hudPath),
                onlyLinesContaining: true,
                lineFilter: "ShipCollision");
            Assert.IsEmpty(hudUnicodeViolations, "Forbidden Unicode in SpaceFlightHudOverlay ship collision alert wiring:\n" + string.Join("\n", hudUnicodeViolations));
        }
    }
}
