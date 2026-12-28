using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core.Audio;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Garante integridade 100% da Biblioteca Mística &amp; Suave de Áudio:
    /// - Todos os 18 ambientes estéreo sem costura cobrindo as 26 cenas do jogo.
    /// - Todos os 9 drop-ins de Vael-Mora substituindo placeholders sinusoidais.
    /// - Todos os 37 SFX místicos gerais (UI, mundo, magia, espaço, RTS, passos).
    /// - Todas as 100 espécies de monstros (60 pm_*, 11 sm_*, 5 mb_*/Hidra, 14 kd_*, 5 Vael-Mora, 5 Secretos).
    /// </summary>
    public class MysticAudioLibraryTests
    {
        private static string ResolveResourcesRoot()
        {
            string[] starts = { Directory.GetCurrentDirectory(), AppDomain.CurrentDomain.BaseDirectory };
            foreach (var start in starts)
            {
                string dir = start;
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string c1 = Path.Combine(dir, "Game", "Assets", "Resources");
                    if (Directory.Exists(c1)) return c1;
                    string c2 = Path.Combine(dir, "Assets", "Resources");
                    if (Directory.Exists(c2)) return c2;
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }
            return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets", "Resources"));
        }

        private static bool ResourceAudioExists(string resPathWithoutExt)
        {
            string baseDir = ResolveResourcesRoot();
            string ogg = Path.Combine(baseDir, resPathWithoutExt.Replace('/', Path.DirectorySeparatorChar) + ".ogg");
            string wav = Path.Combine(baseDir, resPathWithoutExt.Replace('/', Path.DirectorySeparatorChar) + ".wav");
            if (File.Exists(ogg))
                return new FileInfo(ogg).Length > 1024 && File.Exists(ogg + ".meta");
            if (File.Exists(wav))
                return new FileInfo(wav).Length > 1024 && File.Exists(wav + ".meta");
            return false;
        }

        [Test]
        public void All18Environments_ResolveToRealSeamlessAmbienceOgg()
        {
            var missing = new List<string>();
            int count = 0;
            foreach (var profile in MysticAudioCatalog.AllEnvironmentProfiles)
            {
                count++;
                if (!ResourceAudioExists(profile.AmbientLoopResourcePath))
                    missing.Add(profile.Environment + " -> " + profile.AmbientLoopResourcePath);
            }
            Assert.AreEqual(18, count);
            Assert.IsEmpty(missing, "Ambientes faltando:\n" + string.Join("\n", missing));
        }

        [Test]
        public void All26Scenes_MapToValidEnvironmentWithRealAudio()
        {
            string[] scenes =
            {
                "PlanetDiscover", "SampleScene", "Scene_ArchonBase", "Scene_AureaNexo",
                "Scene_CoracaoAnu", "Scene_DreamWorld", "Scene_EclipsePerpetuo", "Scene_FendaDestrocos",
                "Scene_FerrumIX", "Scene_Hangar_360", "Scene_KharDun_CenarioA", "Scene_KharDun_CenarioB",
                "Scene_KharDun_CenarioC", "Scene_MarDeNevoa", "Scene_MiragemDeVidro", "Scene_MotherShip_Base",
                "Scene_NoZero", "Scene_PlanetaryConquest", "Scene_PortoLivreAnu", "Scene_Secret_ForjaEter",
                "Scene_Secret_NebulaDraconis", "Scene_Secret_OrbeObsidiana", "Scene_Secret_SantuarioEter",
                "Scene_Secret_TronoEstrelas", "Scene_SelvaVyr", "Scene_VaelMora"
            };
            foreach (var s in scenes)
            {
                var env = MysticAudioCatalog.ResolveEnvironmentForSceneName(s);
                var profile = MysticAudioCatalog.GetEnvironmentProfile(env);
                Assert.IsTrue(ResourceAudioExists(profile.AmbientLoopResourcePath), s + " -> " + profile.AmbientLoopResourcePath);
            }
        }

        [Test]
        public void AllGeneralMysticSfx_AndVaelMoraDropIns_ExistWithMeta()
        {
            var missing = new List<string>();
            foreach (var key in MysticAudioCatalog.AllGeneralKeys)
            {
                string p = MysticAudioCatalog.GeneralResourcePath(key);
                if (!ResourceAudioExists(p)) missing.Add(p);
            }
            foreach (var stem in MysticAudioCatalog.AllVaelMoraDropIns)
            {
                string p = MysticAudioCatalog.VaelMoraDropInPrefix + stem;
                if (!ResourceAudioExists(p)) missing.Add(p);
            }
            Assert.IsEmpty(missing, "SFX gerais/Vael-Mora faltando:\n" + string.Join("\n", missing));
        }

        [Test]
        public void AllCoreMonsterBanks_MiniBosses_KharDun_VaelMora_Secret_Exist()
        {
            var missing = new List<string>();

            foreach (var id in MysticAudioCatalog.AllMiniBossIds)
            {
                Assert.IsTrue(MysticAudioCatalog.HasDedicatedMonsterBank(id));
                foreach (var act in new[] { MysticMonsterAction.Spawn, MysticMonsterAction.IdleLoop, MysticMonsterAction.Aggro, MysticMonsterAction.Attack, MysticMonsterAction.Skill, MysticMonsterAction.Hurt, MysticMonsterAction.Death })
                {
                    string p = MysticAudioCatalog.ResolveMonsterActionPath(id, act);
                    if (!ResourceAudioExists(p)) missing.Add(p);
                }
            }

            foreach (var id in MysticAudioCatalog.AllKharDunMonsterIds)
            {
                Assert.IsTrue(MysticAudioCatalog.HasDedicatedMonsterBank(id));
                foreach (var act in new[] { MysticMonsterAction.Idle, MysticMonsterAction.Aggro, MysticMonsterAction.Attack, MysticMonsterAction.Skill, MysticMonsterAction.Hurt, MysticMonsterAction.Death })
                {
                    string p = MysticAudioCatalog.ResolveMonsterActionPath(id, act);
                    if (!ResourceAudioExists(p)) missing.Add(p);
                }
            }

            foreach (var id in MysticAudioCatalog.AllVaelMoraBossIds)
            {
                Assert.IsTrue(MysticAudioCatalog.HasDedicatedMonsterBank(id));
                foreach (var act in new[] { MysticMonsterAction.Spawn, MysticMonsterAction.IdleLoop, MysticMonsterAction.Attack, MysticMonsterAction.Skill, MysticMonsterAction.Hurt, MysticMonsterAction.Death })
                {
                    string p = MysticAudioCatalog.ResolveMonsterActionPath(id, act);
                    if (!ResourceAudioExists(p)) missing.Add(p);
                }
            }

            foreach (var id in MysticAudioCatalog.AllSecretGuardianIds)
            {
                Assert.IsTrue(MysticAudioCatalog.HasDedicatedMonsterBank(id));
                foreach (var act in new[] { MysticMonsterAction.Spawn, MysticMonsterAction.IdleLoop, MysticMonsterAction.Attack, MysticMonsterAction.Skill, MysticMonsterAction.Hurt, MysticMonsterAction.Death })
                {
                    string p = MysticAudioCatalog.ResolveMonsterActionPath(id, act);
                    if (!ResourceAudioExists(p)) missing.Add(p);
                }
            }

            Assert.IsEmpty(missing, "SFX de monstros faltando:\n" + string.Join("\n", missing));
        }

        [Test]
        public void All60PlanetaryAnd11SpaceMonsters_HaveFullDedicatedBanks()
        {
            string baseDir = ResolveResourcesRoot();

            string pmDir = Path.Combine(baseDir, "Audio", "SFX", "monsters_pm");
            string smDir = Path.Combine(baseDir, "Audio", "SFX", "monsters_sm");
            Assert.IsTrue(Directory.Exists(pmDir), "monsters_pm ausente");
            Assert.IsTrue(Directory.Exists(smDir), "monsters_sm ausente");

            var pmFiles = Directory.GetFiles(pmDir, "pm_*.ogg");
            var smFiles = Directory.GetFiles(smDir, "sm_*.ogg");
            Assert.AreEqual(360, pmFiles.Length, "Esperado 60 especies x 6 acoes = 360 OGGs em monsters_pm");
            Assert.AreEqual(66, smFiles.Length, "Esperado 11 especies x 6 acoes = 66 OGGs em monsters_sm");

            foreach (var f in pmFiles) Assert.IsTrue(File.Exists(f + ".meta"), "Falta .meta: " + f);
            foreach (var f in smFiles) Assert.IsTrue(File.Exists(f + ".meta"), "Falta .meta: " + f);
        }

        [Test]
        public void SecretPlanetGuardianResolver_MapsAll5SecretWorlds()
        {
            Assert.AreEqual("secret_santuario_eter", MysticAudioCatalog.ResolveSecretGuardianIdForPlanet("planet_secret_aether"));
            Assert.AreEqual("secret_orbe_obsidiana", MysticAudioCatalog.ResolveSecretGuardianIdForPlanet("cosmos_planet_14"));
            Assert.AreEqual("secret_nebula_draconis", MysticAudioCatalog.ResolveSecretGuardianIdForPlanet("cosmos_planet_17"));
            Assert.AreEqual("secret_forja_eter", MysticAudioCatalog.ResolveSecretGuardianIdForPlanet("cosmos_planet_19"));
            Assert.AreEqual("secret_trono_estrelas", MysticAudioCatalog.ResolveSecretGuardianIdForPlanet("cosmos_planet_25"));
        }
    }
}
