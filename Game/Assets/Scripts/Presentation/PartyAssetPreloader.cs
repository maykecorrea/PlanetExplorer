using System;
using System.Collections;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Backend;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Pré-Carregador Inteligente Exclusivo da Party Ativa (PC Instalável Alta Performance):
    /// - Carrega na RAM/VRAM SOMENTE os modelos 3D, armas 3D, animações Mixamo e ícones/skills
    ///   dos 1 a 5 personagens que estão atualmente na Party + os assets do mapa de destino!
    /// - Tudo que NÃO faz parte da Party nem do mapa atual é descartado via Resources.UnloadUnusedAssets()
    ///   durante a Tela de Loading entre mapas — zero travadinha (stutter) em combate e RAM sempre limpa!
    /// </summary>
    public sealed class PartyAssetPreloader : MonoBehaviour
    {
        private readonly Dictionary<string, UnityEngine.Object> _retainedAssets =
            new Dictionary<string, UnityEngine.Object>(StringComparer.OrdinalIgnoreCase);

        private string _activeMapId = "";
        private readonly List<string> _activePartyProfiles = new List<string>();

        public string ActiveMapId => _activeMapId;
        public int RetainedAssetCount => _retainedAssets.Count;
        public IReadOnlyList<string> ActivePartyProfiles => _activePartyProfiles;

        /// <summary>
        /// Coleta a lista exata de recursos necessários APENAS para a Party ativa (1–5 heróis) e o mapa de destino.
        /// </summary>
        public static List<string> BuildAssetManifestForPartyAndMap(GameSession session, string targetMapId, out List<string> partyDisplayNames)
        {
            var manifest = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            partyDisplayNames = new List<string>();

            void AddPath(string path)
            {
                if (!string.IsNullOrWhiteSpace(path) && seen.Add(path))
                    manifest.Add(path);
            }

            // 1. Protagonista / Herói Ativo + Membros da Party (1..5)
            GameSettingsManager.EnsureLoaded();
            string mainProfile = GameSettingsManager.GetActiveHeroProfileId();
            var profileIds = new List<string> { mainProfile };
            partyDisplayNames.Add(mainProfile);

            if (session != null && session.PlayerSquad != null)
            {
                bool heroIsFemale = GameSettingsManager.HeroGender == HeroProtagonistGender.Female;
                string mainId = session.PlayerSquad.Count > 0 ? session.PlayerSquad[0].UnitId : null;

                for (int i = 0; i < session.PlayerSquad.Count && i < 5; i++)
                {
                    var unit = session.PlayerSquad[i];
                    if (unit == null) continue;
                    bool isProtagUnit = PlanetDiscover.Core.Story.PartyLeaderSwitchRules.IsProtagonistUnit(unit)
                        || (string.IsNullOrWhiteSpace(unit.BaseLineageId)
                            && string.IsNullOrWhiteSpace(SkillTreeSystem.ResolveUniqueLegendaryIdFromUnit(unit))
                            && unit.UnitId == mainId);
                    string pid = CharacterActionProfileCatalog.ResolveProfileIdForUnit(unit, isProtagUnit, heroIsFemale);
                    if (!profileIds.Contains(pid))
                    {
                        profileIds.Add(pid);
                        partyDisplayNames.Add(string.IsNullOrEmpty(unit.Name) ? pid : unit.Name);
                    }

                    // Armas & Escudos equipados diretamente no CombatUnitState
                    if (!string.IsNullOrEmpty(unit.EquippedWeaponId))
                    {
                        var wDef = ItemCatalog.Get(unit.EquippedWeaponId);
                        if (wDef != null && !string.IsNullOrEmpty(wDef.ResourceModelPath))
                            AddPath(wDef.ResourceModelPath);
                    }
                    if (!string.IsNullOrEmpty(unit.EquippedShieldOrOffhandId))
                    {
                        var sDef = ItemCatalog.Get(unit.EquippedShieldOrOffhandId);
                        if (sDef != null && !string.IsNullOrEmpty(sDef.ResourceModelPath))
                            AddPath(sDef.ResourceModelPath);
                    }

                    // Somente os ícones das skills deste membro da Party
                    var unitNodes = SkillTreeSystem.GetNodesForUnit(unit);
                    for (int s = 0; s < unitNodes.Count; s++)
                    {
                        var sk = unitNodes[s];
                        if (sk != null && !string.IsNullOrEmpty(sk.ThumbnailResourcePath))
                            AddPath(sk.ThumbnailResourcePath);
                    }
                }
            }

            // 2. Modelos 3D, Armas Assinatura 3D e Animações Mixamo SOMENTE desses 1..5 perfis
            for (int i = 0; i < profileIds.Count; i++)
            {
                string pid = profileIds[i];
                var motion = CharacterActionProfileCatalog.GetProfile(pid);
                if (motion != null)
                {
                    AddPath(motion.ModelResourcePath);
                    if (!string.IsNullOrEmpty(motion.IdleClip)) AddPath($"Animations/Hero/{motion.IdleClip}");
                    if (!string.IsNullOrEmpty(motion.WalkClip)) AddPath($"Animations/Hero/{motion.WalkClip}");
                    if (!string.IsNullOrEmpty(motion.RunClip)) AddPath($"Animations/Hero/{motion.RunClip}");
                    if (!string.IsNullOrEmpty(motion.Attack1Clip)) AddPath($"Animations/Hero/{motion.Attack1Clip}");
                    if (!string.IsNullOrEmpty(motion.Attack2Clip)) AddPath($"Animations/Hero/{motion.Attack2Clip}");
                    if (!string.IsNullOrEmpty(motion.CastDefaultClip)) AddPath($"Animations/Hero/{motion.CastDefaultClip}");
                }

                CharacterWeaponAttachmentController.ResolveDefaultLoadoutForProfile(
                    pid, out string mainWpn, out string offWpn, out _);
                AddPath(mainWpn);
                AddPath(offWpn);
            }

            // 3. Assets exclusivos do Mapa de Destino (nada de mapas que o jogador não está!)
            string map = (targetMapId ?? "").Trim().ToLowerInvariant();
            if (map.Contains("terra_nova") || map.Contains("terra_verde"))
            {
                AddPath("Models/Environment/stage01_terra_nova_base_map");
            }
            else if (map.Contains("khardun_surface") || map == "chapter01_map1")
            {
                AddPath("Models/Environment/chapter01_map1_khardun_surface");
            }
            else if (map.Contains("khardun_cavern") || map == "chapter01_map2")
            {
                AddPath("Models/Environment/chapter01_map2_khardun_cavern");
            }
            else if (map.Contains("arena_whitebox"))
            {
                AddPath("Models/Monsters/monster_abyssal_eye");
                AddPath("Models/Monsters/monster_abyssal_paladin");
                AddPath("Models/Monsters/monster_mechanical_dragon");
            }
            else if (map.Contains("cosmic"))
            {
                AddPath("Models/Cosmic/cosmic_galaxy_3d");
                AddPath("Models/Cosmic/cosmic_nebula_3d");
                AddPath("Models/Cosmic/cosmic_universe_web_3d");
            }

            // Pré-carrega automaticamente os monstros 3D nativos do Planeta/Cenário de destino!
            string planetIdForMonsters = !string.IsNullOrWhiteSpace(session?.ActivePlanet?.PlanetId)
                ? session.ActivePlanet.PlanetId
                : targetMapId;
            if (!string.IsNullOrWhiteSpace(planetIdForMonsters))
            {
                var nativeMobs = PlanetDiscover.Core.Combat.FFXI.MonsterBattleCatalog.GetProfilesForPlanet(planetIdForMonsters);
                for (int i = 0; i < nativeMobs.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(nativeMobs[i].ModelResourcePath))
                        AddPath(nativeMobs[i].ModelResourcePath);
                }
            }

            return manifest;
        }

        /// <summary>
        /// Coroutine assíncrona executada durante a Tela de Loading entre mapas:
        /// 1) Libera assets que não pertencem mais à Party nem ao mapa de destino;
        /// 2) Pré-carrega via Resources.LoadAsync tudo da Party ativa + mapa destino reportando progresso 0..1.
        /// </summary>
        public IEnumerator PreloadPartyAndMapAsync(
            GameSession session,
            string targetMapId,
            Action<float, string> onProgress = null)
        {
            var manifest = BuildAssetManifestForPartyAndMap(session, targetMapId, out var partyNames);
            var desiredSet = new HashSet<string>(manifest, StringComparer.OrdinalIgnoreCase);

            // Etapa 1: Descartar tudo que não será usado (mantendo RAM limpa!)
            onProgress?.Invoke(0.08f, "Liberando memória de personagens e mapas fora de uso...");
            var toRemove = new List<string>();
            foreach (var key in _retainedAssets.Keys)
            {
                if (!desiredSet.Contains(key))
                    toRemove.Add(key);
            }
            for (int i = 0; i < toRemove.Count; i++)
                _retainedAssets.Remove(toRemove[i]);

            if (toRemove.Count > 0 && Application.isPlaying)
            {
                var unloadOp = Resources.UnloadUnusedAssets();
                while (unloadOp != null && !unloadOp.isDone)
                    yield return null;
            }

            // Etapa 2: Pré-carregar assincronamente APENAS a Party ativa (1..5) + Mapa destino
            _activeMapId = targetMapId ?? "";
            _activePartyProfiles.Clear();
            _activePartyProfiles.AddRange(partyNames);

            int total = Math.Max(1, manifest.Count);
            string partySummary = partyNames.Count > 0 ? string.Join(", ", partyNames) : "Herói Principal";

            for (int i = 0; i < manifest.Count; i++)
            {
                string resPath = manifest[i];
                if (!_retainedAssets.ContainsKey(resPath))
                {
                    if (Application.isPlaying)
                    {
                        var req = Resources.LoadAsync<UnityEngine.Object>(resPath);
                        while (req != null && !req.isDone)
                            yield return null;
                        if (req != null && req.asset != null)
                            _retainedAssets[resPath] = req.asset;
                    }
                    else
                    {
                        var obj = Resources.Load<UnityEngine.Object>(resPath);
                        if (obj != null)
                            _retainedAssets[resPath] = obj;
                    }
                }

                float pct = 0.15f + (0.75f * ((i + 1f) / total));
                onProgress?.Invoke(pct, $"Pré-carregando Party [{partySummary}] ({i + 1}/{total})...");
            }

            // Etapa 3: Aquecer biblioteca VFX base
            onProgress?.Invoke(0.95f, "Aquecendo shaders & efeitos da Party ativa...");
            VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.SlashBrush);
            VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.AnuCircle);
            yield return null;

            onProgress?.Invoke(1.0f, "Pronto!");
        }

        /// <summary>
        /// Versão rápida síncrona para quando o jogador troca 1 membro da Party no menu sem sair do mapa atual.
        /// </summary>
        public void PreloadPartySyncImmediate(GameSession session, string currentMapId)
        {
            var manifest = BuildAssetManifestForPartyAndMap(session, currentMapId, out var partyNames);
            var desiredSet = new HashSet<string>(manifest, StringComparer.OrdinalIgnoreCase);

            var toRemove = new List<string>();
            foreach (var key in _retainedAssets.Keys)
            {
                if (!desiredSet.Contains(key)) toRemove.Add(key);
            }
            for (int i = 0; i < toRemove.Count; i++) _retainedAssets.Remove(toRemove[i]);

            for (int i = 0; i < manifest.Count; i++)
            {
                string path = manifest[i];
                if (!_retainedAssets.ContainsKey(path))
                {
                    var obj = Resources.Load<UnityEngine.Object>(path);
                    if (obj != null) _retainedAssets[path] = obj;
                }
            }

            _activeMapId = currentMapId ?? "";
            _activePartyProfiles.Clear();
            _activePartyProfiles.AddRange(partyNames);
        }
    }
}
