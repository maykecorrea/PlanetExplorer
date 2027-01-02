using System;
using System.Collections;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Helper unificado, limpo e direto de Spawn Dinâmico (Príncipe/Princesa), Aterramento Real (Raycast + Bounds.min.y)
    /// e Locomoção Padrão (WASD/Setas/Gamepad + Slide em bordas + HeroAnimationController Mixamo)
    /// reutilizável nas cenas de Khar-Dûn, Nave-Mãe, Arenas Paralelas e Superfície Planetária.
    /// </summary>
    public static class HeroRuntimeSpawnAndLocomotion
    {
        public const float DefaultMaleHeightMeters = 1.82f;
        public const float DefaultFemaleHeightMeters = 1.74f;
        public const float DefaultPartnerHeightMeters = 2.02f;
        public const string ValeriusModelResourcePath = "Models/Characters/Legendaries/Legendary_02_ValeriusKorr";
        public const string RuntimeValeriusPartnerName = "Runtime_Partner_ValeriusKorr";
        /// <summary>Ator do protagonista oficial (Kael/Aelira) que acompanha o herói desde o início (companheiro permanente da PT).</summary>
        public const string RuntimeProtagonistPartnerName = "Runtime_Partner_ProtagonistAnu";
        /// <summary>Ator do Avatar customizado (Orion/etc.) quando outro membro (Kael/Aelira ou Valerius) inicia como líder.</summary>
        public const string RuntimeAvatarPartnerName = "Runtime_Partner_AvatarHero";

        public delegate bool WalkableQuery(Vector3 worldPos, out float gridGroundY);

        public sealed class SpawnedHeroRig
        {
            public GameObject RootObject;
            public Transform Transform;
            public HeroAnimationController AnimatorController;
            public CharacterWeaponAttachmentController WeaponController;
            public float FootOffsetY;
            public string ProfileId;
            public string ModelResourcePath;
            public bool IsFemale;
        }

        /// <summary>
        /// Substitui qualquer placeholder estático (`Preview_Hero_*`) pelo protagonista escolhido pelo jogador
        /// (Masculino ou Feminino em `GameSettingsManager` / `GameSession.Journey`), ajusta altura real (1.82m / 1.74m),
        /// calcula `footOffsetY` exato dos renderers, aterra no piso 3D real via Raycast e conecta `HeroAnimationController`
        /// + `CharacterWeaponAttachmentController`.
        /// </summary>
        /// <summary>Tempos (ms) das etapas do último spawn do herói — diagnóstico de travadas (load/inst/prep/clips/comp/weapon/foot).</summary>
        public static string LastSpawnTimings { get; private set; } = "";

        public static SpawnedHeroRig SpawnOrReplaceRuntimeHero(
            GameObject existingPlaceholder,
            Vector3 fallbackSpawnPos,
            float fallbackYawDegrees,
            GameSession session,
            Transform parent = null,
            bool combatStance = false,
            bool equipWeapon = true)
        {
            SpawnedHeroRig rig = null;
            var it = SpawnCore(existingPlaceholder, fallbackSpawnPos, fallbackYawDegrees, session, parent, combatStance, equipWeapon,
                sliced: false, budgetMs: 0f, onDone: r => rig = r);
            while (it.MoveNext()) { }
            return rig;
        }

        /// <summary>
        /// Variante fatiada (corrotina) do spawn compartilhado, para rodar sob a tela de loading: o modelo, as texturas PBR do
        /// personagem, os clips do perfil e a arma são pré-carregados com Resources.LoadAsync, e as etapas
        /// (instanciar / materiais+escala / animação / componentes / arma / aterrar) caem em frames separados respeitando
        /// <paramref name="budgetMs"/>. É o MESMO código do caminho síncrono (que roda sem pausas), então o herói final é igual.
        /// <paramref name="onDone"/> recebe o rig no último passo. Fora do Play Mode os pré-carregamentos viram cargas síncronas.
        /// </summary>
        public static IEnumerator SpawnOrReplaceRuntimeHeroSliced(
            GameObject existingPlaceholder,
            Vector3 fallbackSpawnPos,
            float fallbackYawDegrees,
            GameSession session,
            Action<SpawnedHeroRig> onDone,
            Transform parent = null,
            bool combatStance = false,
            bool equipWeapon = true,
            float budgetMs = 4f)
        {
            return SpawnCore(existingPlaceholder, fallbackSpawnPos, fallbackYawDegrees, session, parent, combatStance, equipWeapon,
                sliced: true, budgetMs: budgetMs, onDone: onDone);
        }

        /// <summary>Maior fatia (ms de trabalho num único frame) e nº de frames do último spawn fatiado.</summary>
        public static double LastSpawnMaxSliceMs { get; private set; }
        public static int LastSpawnFrames { get; private set; }

        private sealed class SliceClock
        {
            public readonly System.Diagnostics.Stopwatch Stage = System.Diagnostics.Stopwatch.StartNew();
            public readonly System.Diagnostics.Stopwatch Frame = System.Diagnostics.Stopwatch.StartNew();
            public double MaxSlice; public int Frames = 1;
            public double FrameMs => Frame.Elapsed.TotalMilliseconds;
            public void Before() { Stage.Stop(); MaxSlice = Math.Max(MaxSlice, FrameMs); Frames++; }
            public void After() { Frame.Restart(); Stage.Start(); }
        }

        private static IEnumerator PrefetchAsync<T>(List<string> paths, List<UnityEngine.Object> keep, SliceClock clk) where T : UnityEngine.Object
        {
            if (!Application.isPlaying || paths == null) yield break;
            var reqs = new List<ResourceRequest>(paths.Count);
            for (int i = 0; i < paths.Count; i++)
            {
                if (!string.IsNullOrEmpty(paths[i])) reqs.Add(Resources.LoadAsync<T>(paths[i]));
                if (clk.FrameMs >= 3.0) { clk.Before(); yield return null; clk.After(); } // pedir também custa: lotes no orçamento
            }
            for (int i = 0; i < reqs.Count; i++)
            {
                while (!reqs[i].isDone) { clk.Before(); yield return null; clk.After(); }
                if (reqs[i].asset != null) keep.Add(reqs[i].asset);
            }
        }

        // Assets pré-carregados por PrewarmSpawnAssets (tela de loading) — segurados até o próximo spawn terminar.
        private static readonly List<UnityEngine.Object> WarmKeep = new List<UnityEngine.Object>();
        public static string LastPrewarmReport { get; private set; } = "";

        /// <summary>
        /// Pré-carrega com Resources.LoadAsync (sem efeitos colaterais) o que o próximo <see cref="SpawnOrReplaceRuntimeHero"/>
        /// vai pedir: modelo do herói, texturas PBR, clips do perfil e modelos da arma. Roda sob a tela de loading, antes de
        /// ativar a cena; o spawn síncrono das cenas (Khar-Dûn, Nave-Mãe, Vael'Mora) passa a acertar o cache.
        /// </summary>
        public static IEnumerator PrewarmSpawnAssets(GameSession session, bool combatStance = false)
        {
            if (!Application.isPlaying) yield break;
            var clk = new SliceClock();
            GameSettingsManager.EnsureLoaded();
            bool isFemale = GameSettingsManager.HeroGender == HeroProtagonistGender.Female;
            if (session != null && session.Journey != null && session.Journey.HeroCreated && string.IsNullOrEmpty(GameSettingsManager.ActiveCharacterProfileOverrideId))
                isFemale = session.Journey.HeroIsFemale;
            string modelPath = GameSettingsManager.GetHeroModelResourcePath();
            string profileId = GameSettingsManager.GetActiveHeroProfileId();
            CombatUnitState leader = (session != null && session.PlayerSquad != null && session.PlayerSquad.Count > 0) ? session.PlayerSquad[0] : null;
            if (string.IsNullOrEmpty(GameSettingsManager.ActiveCharacterProfileOverrideId) && leader != null)
            {
                bool isMainHero = PlanetDiscover.Core.Story.PartyLeaderSwitchRules.IsProtagonistUnit(leader)
                    || !CharacterActionProfileCatalog.HasDistinctNonAvatarIdentity(leader);
                CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                    leader,
                    session.Avatar,
                    isMainHero: isMainHero,
                    isFemaleHero: isFemale,
                    out string resolvedModel,
                    out string resolvedProfile);
                if (!string.IsNullOrWhiteSpace(resolvedModel)) modelPath = resolvedModel;
                if (!string.IsNullOrWhiteSpace(resolvedProfile)) profileId = resolvedProfile;
                if (CharacterActionProfileCatalog.IsCustomAvatarUnit(leader, session.Avatar, isMainHero) && session.Avatar != null)
                    isFemale = session.Avatar.IsFemale;
                else if (CharacterActionProfileCatalog.IsCanonicalAllyUnit(leader, out bool allyFemale))
                    isFemale = allyFemale;
            }
            else if (session != null && session.Avatar != null && session.Avatar.IsConfigured
                && string.IsNullOrEmpty(GameSettingsManager.ActiveCharacterProfileOverrideId))
            {
                isFemale = session.Avatar.IsFemale;
                modelPath = session.Avatar.BodyModelResourcePath;
            }
            string basePath = isFemale ? "Models/Characters/Hero_Female_Base" : "Models/Characters/Hero_Male_Base";
            if (string.IsNullOrWhiteSpace(modelPath)) modelPath = basePath;
            if (string.IsNullOrWhiteSpace(profileId)) profileId = isFemale ? "hero_princess_anu" : "hero_prince_anu";

            int before = WarmKeep.Count;
            var pf = PrefetchAsync<GameObject>(new List<string> { modelPath }, WarmKeep, clk);
            while (pf.MoveNext()) yield return pf.Current;
            GameObject prefab = WarmKeep.Count > before ? WarmKeep[WarmKeep.Count - 1] as GameObject : null;
            int tex = 0, clips = 0, wpn = 0;
            // texturas + clips + armas pedidos de uma vez (a fila de I/O trabalha em paralelo ao LoadSceneAsync)
            // (o próprio Resources.LoadAsync custa ~0,3 ms por chamada no editor: os pedidos saem em lotes dentro do orçamento)
            var reqs = new List<ResourceRequest>(80);
            var todo = new List<(string path, Type type)>(80);
            if (prefab != null)
            {
                var tp = AAAVisualMaterialUpgrader.PredictCharacterTexturePaths(prefab, isFemale ? "Runtime_Hero_Female" : "Runtime_Hero_Male");
                tex = tp.Count;
                foreach (var p in tp) todo.Add((p, typeof(Texture2D)));
            }
            var cp = HeroAnimationController.PredictClipResourcePaths(profileId, combatStance);
            cp.AddRange(HeroAnimationController.PredictWeaponStyleClipPaths(CharacterWeaponAttachmentController.PredictMotionStyle(leader, profileId)));
            clips = cp.Count;
            foreach (var p in cp) todo.Add((p, typeof(AnimationClip)));
            var wp = CharacterWeaponAttachmentController.PredictLoadoutModelPaths(leader, profileId);
            wpn = wp.Count;
            foreach (var p in wp) todo.Add((p, typeof(GameObject)));
            // t563u: texturas PBR extraídas das armas (PreserveOrUpgradeWeaponMaterials as pede com Resources.Load)
            foreach (var p in wp) foreach (var t in CharacterWeaponAttachmentController.PredictWeaponTexturePaths(p)) todo.Add((t, typeof(Texture2D)));
            foreach (var (path, type) in todo)
            {
                reqs.Add(Resources.LoadAsync(path, type));
                if (clk.FrameMs >= 3.0) { clk.Before(); yield return null; clk.After(); }
            }
            for (int i = 0; i < reqs.Count; i++)
            {
                while (!reqs[i].isDone) { clk.Before(); yield return null; clk.After(); }
                if (reqs[i].asset != null) WarmKeep.Add(reqs[i].asset);
            }
            // cache de clips do controlador (Awake/LoadAll do spawn viram consultas) — um caminho por vez, no orçamento
            foreach (var p in HeroAnimationController.PredictClipResourcePaths(null, false))
            {
                HeroAnimationController.WarmFirstClip(p);
                if (clk.FrameMs >= 3.0) { clk.Before(); yield return null; clk.After(); }
            }
            if (clk.FrameMs >= 2.0) { clk.Before(); yield return null; clk.After(); }
            WeaponSwingTrailController.PrewarmShared(); // shader + textura procedural do rastro (estáticos)
            LastPrewarmReport = $"modelo={(prefab != null ? modelPath : "-")} texturas={tex} clips={clips} armas={wpn} frames={clk.Frames} maior_fatia={Math.Max(clk.MaxSlice, clk.FrameMs):0.0}ms";
        }

        private static IEnumerator SpawnCore(
            GameObject existingPlaceholder,
            Vector3 fallbackSpawnPos,
            float fallbackYawDegrees,
            GameSession session,
            Transform parent,
            bool combatStance,
            bool equipWeapon,
            bool sliced,
            float budgetMs,
            Action<SpawnedHeroRig> onDone)
        {
            var clk = new SliceClock(); var swT = clk.Stage; var tl = new System.Text.StringBuilder();
            var keep = sliced ? new List<UnityEngine.Object>(32) : null;
            void Mark(string k) { tl.Append(k).Append('=').Append(swT.Elapsed.TotalMilliseconds.ToString("0")).Append(' '); swT.Restart(); }
            GameSettingsManager.EnsureLoaded();

            // Sincroniza gênero caso a sessão tenha HeroIsFemale gravado no save/criação de herói
            bool isFemale = GameSettingsManager.HeroGender == HeroProtagonistGender.Female;
            if (session != null && session.Journey != null && string.IsNullOrEmpty(GameSettingsManager.ActiveCharacterProfileOverrideId))
            {
                if (session.Journey.HeroCreated && session.Journey.HeroIsFemale != isFemale)
                {
                    isFemale = session.Journey.HeroIsFemale;
                    GameSettingsManager.SetHeroGender(isFemale ? HeroProtagonistGender.Female : HeroProtagonistGender.Male);
                }
            }

            Vector3 spawnPos = fallbackSpawnPos;
            float spawnYaw = fallbackYawDegrees;
            Transform resolvedParent = parent;

            if (existingPlaceholder != null)
            {
                spawnPos = existingPlaceholder.transform.position;
                spawnYaw = existingPlaceholder.transform.eulerAngles.y;
                if (resolvedParent == null)
                    resolvedParent = existingPlaceholder.transform.parent;
            }

            string modelPath = GameSettingsManager.GetHeroModelResourcePath();
            string profileId = GameSettingsManager.GetActiveHeroProfileId();
            float targetHeight = isFemale ? DefaultFemaleHeightMeters : DefaultMaleHeightMeters;
            CombatUnitState activeLeader = (session != null && session.PlayerSquad != null && session.PlayerSquad.Count > 0) ? session.PlayerSquad[0] : null;
            bool leaderIsCustomAvatar = false;
            string leaderAvatarPresetId = null;
            if (string.IsNullOrEmpty(GameSettingsManager.ActiveCharacterProfileOverrideId) && activeLeader != null)
            {
                bool isMainHero = PlanetDiscover.Core.Story.PartyLeaderSwitchRules.IsProtagonistUnit(activeLeader)
                    || !CharacterActionProfileCatalog.HasDistinctNonAvatarIdentity(activeLeader);
                CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                    activeLeader,
                    session.Avatar,
                    isMainHero: isMainHero,
                    isFemaleHero: isFemale,
                    out string resolvedModel,
                    out string resolvedProfile);
                if (!string.IsNullOrWhiteSpace(resolvedModel)) modelPath = resolvedModel;
                if (!string.IsNullOrWhiteSpace(resolvedProfile)) profileId = resolvedProfile;
                if (CharacterActionProfileCatalog.IsCustomAvatarUnit(activeLeader, session.Avatar, isMainHero))
                {
                    leaderIsCustomAvatar = true;
                    string preset = !string.IsNullOrWhiteSpace(activeLeader.BodyPresetId)
                        ? activeLeader.BodyPresetId
                        : (session.Avatar != null ? session.Avatar.BodyPresetId : null);
                    leaderAvatarPresetId = preset;
                    isFemale = !string.IsNullOrEmpty(preset)
                        ? preset.StartsWith("F", StringComparison.OrdinalIgnoreCase)
                        : (session.Avatar != null ? session.Avatar.IsFemale : isFemale);
                    targetHeight = isFemale ? 1.72f : 1.82f;
                }
                else if (CharacterActionProfileCatalog.IsCanonicalAllyUnit(activeLeader, out bool allyFemale))
                {
                    isFemale = allyFemale;
                    targetHeight = isFemale ? DefaultFemaleHeightMeters : DefaultMaleHeightMeters;
                }
                else if (string.Equals(modelPath, ValeriusModelResourcePath, StringComparison.OrdinalIgnoreCase))
                {
                    isFemale = false;
                    targetHeight = DefaultPartnerHeightMeters;
                }
                else
                {
                    // Heróis Lendários e Classes Arcanas trocados como líder (TAB): usa o gênero do próprio personagem!
                    isFemale = CharacterIdlePersonalityCatalog.IsFemaleCharacterId(profileId)
                        || CharacterIdlePersonalityCatalog.IsFemaleCharacterId(modelPath);
                    targetHeight = isFemale ? DefaultFemaleHeightMeters : DefaultMaleHeightMeters;
                }
            }
            else if (session != null && session.Avatar != null && session.Avatar.IsConfigured
                && string.IsNullOrEmpty(GameSettingsManager.ActiveCharacterProfileOverrideId))
            {
                leaderIsCustomAvatar = true;
                leaderAvatarPresetId = session.Avatar.BodyPresetId;
                isFemale = session.Avatar.IsFemale;
                modelPath = session.Avatar.BodyModelResourcePath;
                targetHeight = session.Avatar.TargetHeightMeters;
            }
            else if (!string.IsNullOrEmpty(GameSettingsManager.ActiveCharacterProfileOverrideId))
            {
                isFemale = CharacterIdlePersonalityCatalog.IsFemaleCharacterId(profileId)
                    || CharacterIdlePersonalityCatalog.IsFemaleCharacterId(modelPath);
            }
            if (string.IsNullOrWhiteSpace(modelPath))
                modelPath = isFemale ? "Models/Characters/Hero_Female_Base" : "Models/Characters/Hero_Male_Base";
            if (string.IsNullOrWhiteSpace(profileId))
                profileId = isFemale ? "hero_princess_anu" : "hero_prince_anu";

            if (sliced)
            {
                var pf = PrefetchAsync<GameObject>(new List<string> { modelPath }, keep, clk);
                while (pf.MoveNext()) yield return pf.Current;
            }
            var prefab = Resources.Load<GameObject>(modelPath);
            if (prefab == null)
            {
                string altPath = isFemale ? "Models/Characters/Hero_Female_Base" : "Models/Characters/Hero_Male_Base";
                prefab = Resources.Load<GameObject>(altPath);
                if (prefab != null) modelPath = altPath;
            }

            Mark("load");
            GameObject heroGo;
            if (prefab != null)
            {
                heroGo = UnityEngine.Object.Instantiate(prefab, resolvedParent);
                heroGo.name = isFemale ? "Runtime_Hero_Female" : "Runtime_Hero_Male";
                if (existingPlaceholder != null)
                {
                    existingPlaceholder.SetActive(false);
                    if (Application.isPlaying) UnityEngine.Object.Destroy(existingPlaceholder);
                    else UnityEngine.Object.DestroyImmediate(existingPlaceholder);
                }
            }
            else if (existingPlaceholder != null)
            {
                heroGo = existingPlaceholder;
                heroGo.SetActive(true);
            }
            else
            {
                heroGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                heroGo.name = "Runtime_Hero_Fallback";
                if (resolvedParent != null) heroGo.transform.SetParent(resolvedParent, false);
                var col = heroGo.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(col);
                    else UnityEngine.Object.DestroyImmediate(col);
                }
            }

            heroGo.transform.position = spawnPos;
            heroGo.transform.rotation = Quaternion.Euler(0f, spawnYaw, 0f);
            heroGo.transform.localScale = Vector3.one;

            Mark("inst");
            if (sliced)
            {
                if (sliced && clk.FrameMs >= budgetMs) { clk.Before(); yield return null; clk.After(); }
                var pf = PrefetchAsync<Texture2D>(AAAVisualMaterialUpgrader.PredictCharacterTexturePaths(heroGo, heroGo.name), keep, clk);
                while (pf.MoveNext()) yield return pf.Current;
                if (sliced && clk.FrameMs >= budgetMs) { clk.Before(); yield return null; clk.After(); }
            }
            PrepareCharacterRenderersAndAnimator(heroGo);
            Mark("prep");
            if (sliced) { clk.Before(); yield return null; clk.After(); }
            ScaleUprightToTargetHeight(heroGo.transform, targetHeight);
            Mark("scale");

            if (sliced)
            {
                if (sliced && clk.FrameMs >= budgetMs) { clk.Before(); yield return null; clk.After(); }
                var clipPaths = HeroAnimationController.PredictClipResourcePaths(profileId, combatStance);
                if (equipWeapon)
                {
                    CombatUnitState lu = (session != null && session.PlayerSquad != null && session.PlayerSquad.Count > 0) ? session.PlayerSquad[0] : null;
                    clipPaths.AddRange(HeroAnimationController.PredictWeaponStyleClipPaths(CharacterWeaponAttachmentController.PredictMotionStyle(lu, profileId)));
                }
                var pf = PrefetchAsync<AnimationClip>(clipPaths, keep, clk);
                while (pf.MoveNext()) yield return pf.Current;
                if (sliced && clk.FrameMs >= budgetMs) { clk.Before(); yield return null; clk.After(); }
            }
            // Conecta animação Mixamo padrão (Idle / Walk / Run / Sprint / Attack)
            var animCtrl = heroGo.GetComponent<HeroAnimationController>()
                ?? heroGo.AddComponent<HeroAnimationController>(); // Awake: clips + PlayableGraph
            // Fatiado: o perfil entra no frame seguinte (Start/Update com perfil nulo são inertes; ApplyProfile re-toca o
            // clip do estado com instant=true, então o estado final é o mesmo do caminho síncrono).
            if (sliced) { Mark("clips.awake"); clk.Before(); yield return null; clk.After(); }
            animCtrl.LoadAllClipsFromResources();
            Mark("clips.load");
            if (sliced && clk.FrameMs >= budgetMs) { clk.Before(); yield return null; clk.After(); }
            string preferredIdleClip = CharacterIdlePersonalityCatalog.GetGenderIdleClip(isFemale);
            animCtrl.ApplyProfile(profileId, combatStance, preferredIdleClipOverride: preferredIdleClip);
            Mark("clips.profile");
            if (sliced) { clk.Before(); yield return null; clk.After(); }
            animCtrl.SetPreferredIdleClip(preferredIdleClip, refreshNow: !combatStance);
            animCtrl.SetCombatStance(combatStance, playTransitionAnim: false);
            if (!combatStance)
            {
                string idlePersonalityId = leaderIsCustomAvatar && !string.IsNullOrWhiteSpace(leaderAvatarPresetId)
                    ? leaderAvatarPresetId
                    : profileId;
                if (animCtrl.PlayPersonalityIdle(idlePersonalityId, 0.1f, fullLayer: false))
                    animCtrl.BypassStanceYawCorrection = false;
            }
            Mark("clips");

            // Movimento secundário das dreads (andar/correr, golpe e dano) — inerte em modelos sem cadeias Dread_/Hair_.
            if (heroGo.GetComponent<ZeroGDreadlockPhysics>() == null)
                heroGo.AddComponent<ZeroGDreadlockPhysics>();

            // Camadas de VFX das skills presas aos eventos de animação (carga na mão no WindupStart, soltura no Impact)
            if (heroGo.GetComponent<SkillVfxLayers>() == null)
                heroGo.AddComponent<SkillVfxLayers>();

            Mark("comp");
            if (sliced && clk.FrameMs >= budgetMs) { clk.Before(); yield return null; clk.After(); }
            // Sincroniza armadura/manoplas modulares 3D ANTES das armas para que gloveOuterRadiusOffset já calibre o escudo
            CombatUnitState leaderUnit = (session != null && session.PlayerSquad != null && session.PlayerSquad.Count > 0)
                ? session.PlayerSquad[0]
                : null;
            if (leaderUnit != null)
                SyncModularAvatarEquipment(heroGo, leaderUnit, session?.Avatar, sourceModelResourcePath: modelPath);

            // Conecta arma equipada (ou arma padrão do protagonista)
            CharacterWeaponAttachmentController weaponCtrl = null;
            if (equipWeapon)
            {
                weaponCtrl = heroGo.GetComponent<CharacterWeaponAttachmentController>()
                    ?? heroGo.AddComponent<CharacterWeaponAttachmentController>();
                if (sliced)
                {
                    var wp = weaponCtrl.ApplyLoadoutForUnitSliced(leaderUnit, profileId, session?.WeaponEnchants);
                    while (wp.MoveNext()) { clk.Before(); yield return wp.Current; clk.After(); }
                }
                else weaponCtrl.ApplyLoadoutForUnit(leaderUnit, profileId, session?.WeaponEnchants);
            }

            Mark("weapon");
            if (equipWeapon) tl.Append("[").Append(CharacterWeaponAttachmentController.LastAttachTimings).Append("] ");
            if (sliced && clk.FrameMs >= budgetMs) { clk.Before(); yield return null; clk.After(); }
            // Recalcula footOffsetY após escala e aterra com precisão sobre o piso 3D real
            float footOffsetY = ComputeFootOffsetY(heroGo.transform);
            float groundY = SampleGroundY(spawnPos, fallbackSpawnPos.y, heroGo.transform, null);
            heroGo.transform.position = new Vector3(spawnPos.x, groundY + footOffsetY, spawnPos.z);
            PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.RegisterLiveHero(heroGo.transform);
            Mark("foot");
            LastSpawnTimings = tl.ToString().Trim();
            LastSpawnMaxSliceMs = Math.Max(clk.MaxSlice, clk.FrameMs);
            LastSpawnFrames = clk.Frames;
            WarmKeep.Clear();

            onDone?.Invoke(new SpawnedHeroRig
            {
                RootObject = heroGo,
                Transform = heroGo.transform,
                AnimatorController = animCtrl,
                WeaponController = weaponCtrl,
                FootOffsetY = footOffsetY,
                ProfileId = profileId,
                ModelResourcePath = modelPath,
                IsFemale = isFemale
            });
        }

        private static bool IsValeriusKorrPartner(string profileId, string actorName)
        {
            string combined = ((profileId ?? string.Empty) + "|" + (actorName ?? string.Empty)).ToLowerInvariant();
            return combined.Contains("valerius")
                || combined.Contains("korr")
                || combined.Contains("grao_arquiteto")
                || combined.Contains("grao_arconte");
        }

        /// <summary>
        /// Inicializa animação padrão, arma equipada na mão e aterramento real em um parceiro já presente na cena (ex: Valerius Korr).
        /// </summary>
        public static HeroAnimationController ConfigureExistingPartnerActor(
            Transform partnerTransform,
            string profileId,
            float fallbackGroundY,
            out float footOffsetY,
            Transform ignoreOther = null)
        {
            footOffsetY = 0f;
            if (partnerTransform == null) return null;

            PrepareCharacterRenderersAndAnimator(partnerTransform.gameObject);

            var anim = partnerTransform.GetComponent<HeroAnimationController>()
                ?? partnerTransform.gameObject.AddComponent<HeroAnimationController>();
            anim.LoadAllClipsFromResources();
            string partnerIdleLookup = !string.IsNullOrEmpty(profileId) ? profileId : partnerTransform.name;
            string partnerDistinctIdle = CharacterIdlePersonalityCatalog.GetIdleClip(partnerIdleLookup)
                ?? CharacterIdlePersonalityCatalog.GetGenderIdleClipForId(partnerIdleLookup);
            if (!string.IsNullOrEmpty(profileId))
                anim.ApplyProfile(profileId, combatStance: false, preferredIdleClipOverride: partnerDistinctIdle);
            else
                anim.SetPreferredIdleClip(partnerDistinctIdle, refreshNow: true);
            anim.SetCombatStance(false, playTransitionAnim: false);
            anim.PlayPersonalityIdle(partnerIdleLookup, 0.15f, fullLayer: false);

            // Garante a espada equipada na mão direita do parceiro (Valerius Korr = Espada de Lava; demais = loadout do perfil)
            if (IsValeriusKorrPartner(profileId, partnerTransform.name))
            {
                var partnerWpn = ValeriusKnightIntroDirector.EquipValeriusLavaBlade(partnerTransform);
                if (partnerWpn != null)
                    partnerWpn.AllowAutoHolster = true;
            }
            else if (!string.IsNullOrEmpty(profileId))
            {
                var wpn = partnerTransform.GetComponent<CharacterWeaponAttachmentController>()
                    ?? partnerTransform.gameObject.AddComponent<CharacterWeaponAttachmentController>();
                wpn.ApplyLoadoutForProfile(profileId);
            }

            footOffsetY = ComputeFootOffsetY(partnerTransform);
            float groundY = SampleGroundY(partnerTransform.position, fallbackGroundY, partnerTransform, ignoreOther);
            partnerTransform.position = new Vector3(partnerTransform.position.x, groundY + footOffsetY, partnerTransform.position.z);
            return anim;
        }

        /// <summary>
        /// Instancia o parceiro a partir do modelo (ou cápsula de fallback em EditMode) quando a cena
        /// não tem placeholder (Cenário A sem NPC, mapas novos, load). Quem posiciona é o CompanionEscortService.
        /// </summary>
        public static GameObject SpawnRuntimePartnerActor(
            string modelResourcePath,
            string objectName,
            Vector3 position,
            float yawDegrees,
            Transform parent,
            string profileId,
            float fallbackGroundY,
            out float footOffsetY,
            Transform ignoreOther = null,
            float targetHeightMeters = 0f)
        {
            footOffsetY = 0f;
            var prefab = !string.IsNullOrEmpty(modelResourcePath) ? Resources.Load<GameObject>(modelResourcePath) : null;
            GameObject go;
            if (prefab != null)
            {
                go = UnityEngine.Object.Instantiate(prefab, parent);
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                if (parent != null) go.transform.SetParent(parent, false);
                var col = go.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(col);
                    else UnityEngine.Object.DestroyImmediate(col);
                }
            }
            go.name = string.IsNullOrEmpty(objectName) ? RuntimeValeriusPartnerName : objectName;
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            go.transform.localScale = Vector3.one;
            if (prefab != null)
                ScaleUprightToTargetHeight(go.transform, targetHeightMeters > 0.05f ? targetHeightMeters : DefaultPartnerHeightMeters);
            ConfigureExistingPartnerActor(go.transform, profileId, fallbackGroundY, out footOffsetY, ignoreOther);
            return go;
        }

        /// <summary>
        /// Conecta animação Humanoid viva (Idle / Guarda / Monstro / Negociando) em qualquer inimigo ou NPC humanoide
        /// de Khar-Dûn ou da Nave-Mãe (ex.: batedores, generais, Valerius Korr, O Anão, mineradores), eliminando 100% T-Pose!
        /// </summary>
        public static HeroAnimationController AttachAmbientHumanoidAnimation(
            GameObject go,
            HeroMotionState initialState,
            float phaseOffsetSeconds = 0.25f,
            bool combatStance = false,
            string optionalProfileId = null)
        {
            if (go == null) return null;
            PrepareCharacterRenderersAndAnimator(go);

            var animator = go.GetComponentInChildren<Animator>(true);
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
                return null;

            var ctrl = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
            ctrl.LoadAllClipsFromResources();

            bool isMonsterIdle = initialState == HeroMotionState.MonsterIdle1 || initialState == HeroMotionState.MonsterIdle2;
            string lookupId = !string.IsNullOrEmpty(optionalProfileId) ? optionalProfileId : go.name;
            string genderIdle = isMonsterIdle
                ? null
                : (CharacterIdlePersonalityCatalog.GetIdleClip(lookupId) ?? CharacterIdlePersonalityCatalog.GetGenderIdleClipForId(lookupId));

            if (!string.IsNullOrEmpty(optionalProfileId))
                ctrl.ApplyProfile(optionalProfileId, combatStance, preferredIdleClipOverride: genderIdle);
            else
            {
                if (!string.IsNullOrEmpty(genderIdle))
                    ctrl.SetPreferredIdleClip(genderIdle, refreshNow: false);
                ctrl.SetCombatStance(combatStance, playTransitionAnim: false);
            }

            if (!isMonsterIdle && !combatStance && initialState == HeroMotionState.IdleOrStop)
            {
                if (!string.IsNullOrEmpty(optionalProfileId) && CharacterIdlePersonalityCatalog.Get(optionalProfileId) != null)
                    ctrl.PlayPersonalityIdle(optionalProfileId, phaseOffsetSeconds, fullLayer: false);
                else if (!string.IsNullOrEmpty(genderIdle))
                {
                    ctrl.PlayMenuShowcaseIdle(genderIdle, phaseOffsetSeconds);
                    ctrl.BypassStanceYawCorrection = false;
                }
                else
                    ctrl.TriggerAmbientIdleState(initialState, phaseOffsetSeconds);
            }
            else
            {
                ctrl.TriggerAmbientIdleState(initialState, phaseOffsetSeconds);
            }
            return ctrl;
        }

        /// <summary>
        /// Garante que SkinnedMeshRenderers do corpo base atualizem bounds corretamente e Animator não aplique Root Motion indesejado.
        /// Preserva <c>updateWhenOffscreen = false</c> das armaduras modulares em <c>EquippedMeshesRoot</c>.
        /// </summary>
        public static void PrepareCharacterRenderersAndAnimator(GameObject go)
        {
            if (go == null) return;

            var skinned = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++)
            {
                if (skinned[i] == null) continue;
                if (!IsUnderTransformNamed(skinned[i].transform, go.transform, PlanetDiscover.Presentation.Characters.ModularAvatarEquipmentAssembler.EquippedMeshesRootName))
                    skinned[i].updateWhenOffscreen = true;
                skinned[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                skinned[i].receiveShadows = true;
                skinned[i].reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes;
            }

            AAAVisualMaterialUpgrader.UpgradeCharacterSkinnedRenderers(go, go.name);

            var animator = go.GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
        }

        /// <summary>
        /// Sincroniza equipamentos 3D modulares, 5 BlendShapes (Shrink_*), MaterialPropertyBlock e offsets de bota/manopla
        /// diretamente no herói vivo em cena (Khar-Dûn, Nave-Mãe, Vael-Mora).
        /// </summary>
        public static void SyncModularAvatarEquipment(
            GameObject heroGo,
            PlanetDiscover.Core.Combat.CombatUnitState unit,
            PlanetDiscover.Core.Characters.AvatarCustomizationData avatar = null,
            Transform visualRoot = null,
            string sourceModelResourcePath = null)
        {
            if (heroGo == null || unit == null) return;
            var existingAsm = heroGo.GetComponent<PlanetDiscover.Presentation.Characters.ModularAvatarEquipmentAssembler>();
            if (existingAsm != null && !string.IsNullOrEmpty(sourceModelResourcePath))
                existingAsm.SourceModelResourcePath = sourceModelResourcePath;
            if (!string.IsNullOrEmpty(sourceModelResourcePath)
                && (sourceModelResourcePath.IndexOf("Hero_Male_Base", StringComparison.OrdinalIgnoreCase) >= 0
                    || sourceModelResourcePath.IndexOf("Hero_Female_Base", StringComparison.OrdinalIgnoreCase) >= 0
                    || sourceModelResourcePath.IndexOf("Legendary_", StringComparison.OrdinalIgnoreCase) >= 0
                    || sourceModelResourcePath.IndexOf("Class_", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                if (existingAsm != null)
                {
                    if (visualRoot != null)
                        existingAsm.SetVisualRoot(visualRoot);
                    existingAsm.ApplyLoadout(unit, PlanetDiscover.Core.Characters.AvatarGenderArchetype.Male, force: true);
                }
                return;
            }
            if (!PlanetDiscover.Presentation.Characters.ModularAvatarEquipmentAssembler.AllowsArmorVisualOverlays(unit, heroGo))
            {
                if (existingAsm != null)
                {
                    if (visualRoot != null)
                        existingAsm.SetVisualRoot(visualRoot);
                    existingAsm.ApplyLoadout(unit, PlanetDiscover.Core.Characters.AvatarGenderArchetype.Male, force: true);
                }
                return;
            }
            var assembler = existingAsm
                            ?? heroGo.AddComponent<PlanetDiscover.Presentation.Characters.ModularAvatarEquipmentAssembler>();
            if (!string.IsNullOrEmpty(sourceModelResourcePath))
                assembler.SourceModelResourcePath = sourceModelResourcePath;
            if (visualRoot != null)
                assembler.SetVisualRoot(visualRoot);
            bool allyFemale = false;
            bool isCanonicalAlly = avatar == null && PlanetDiscover.Core.Story.PartyLeaderSwitchRules.IsCanonicalAllyUnit(unit, out allyFemale);
            var gender = avatar != null
                ? avatar.GenderArchetype
                : ((isCanonicalAlly ? allyFemale : (!string.IsNullOrEmpty(unit.BodyPresetId) && unit.BodyPresetId.StartsWith("F", StringComparison.OrdinalIgnoreCase)))
                    ? PlanetDiscover.Core.Characters.AvatarGenderArchetype.Female
                    : PlanetDiscover.Core.Characters.AvatarGenderArchetype.Male);
            assembler.ApplyLoadout(unit, gender);
        }

        /// <summary>
        /// Ajusta uniformemente a escala local para atingir a altura desejada em metros.
        /// </summary>
        public static void ScaleUprightToTargetHeight(Transform root, float targetHeightMeters)
        {
            if (root == null || float.IsNaN(targetHeightMeters) || float.IsInfinity(targetHeightMeters) || targetHeightMeters <= 0.05f) return;
            if (!TryComputeCharacterBounds(root, out Bounds b)) return;
            if (float.IsNaN(b.size.y) || float.IsInfinity(b.size.y) || b.size.y <= 0.05f) return;
            float factor = Mathf.Clamp(targetHeightMeters / b.size.y, 0.01f, 100f);
            Vector3 nextScale = root.localScale * factor;
            if (float.IsNaN(nextScale.x) || float.IsNaN(nextScale.y) || float.IsNaN(nextScale.z)
                || float.IsInfinity(nextScale.x) || float.IsInfinity(nextScale.y) || float.IsInfinity(nextScale.z))
                return;
            root.localScale = nextScale;
        }

        private static readonly List<Transform> AuditedActorsWithIssues = new List<Transform>();

        /// <summary>
        /// Verifica e auto-recupera SkinnedMeshRenderers desabilitados, com forceRenderingOff,
        /// escala degenerada/NaN ou bounds corrompidos (reiniciando ZeroGDreadlockPhysics quando necessário).
        /// Registra aviso uma única vez por ator para diagnóstico em Player.log sem poluir o console.
        /// </summary>
        public static bool AuditAndHealActorRenderers(Transform root, string tag)
        {
            if (root == null) return false;
            AuditedActorsWithIssues.RemoveAll(t => t == null);
            bool healed = false;
            string issues = null;

            void Flag(string msg)
            {
                healed = true;
                issues = string.IsNullOrEmpty(issues) ? msg : (issues + "; " + msg);
            }

            Vector3 ls = root.localScale;
            if (float.IsNaN(ls.x) || float.IsNaN(ls.y) || float.IsNaN(ls.z)
                || float.IsInfinity(ls.x) || float.IsInfinity(ls.y) || float.IsInfinity(ls.z)
                || Mathf.Abs(ls.x) < 1e-4f || Mathf.Abs(ls.y) < 1e-4f || Mathf.Abs(ls.z) < 1e-4f)
            {
                root.localScale = Vector3.one;
                Flag($"localScale inválido ({ls}) -> restaurado para (1,1,1)");
            }

            var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            bool needsDreadReset = false;
            for (int i = 0; i < smrs.Length; i++)
            {
                var smr = smrs[i];
                if (smr == null) continue;
                // Ignora submeshes de armadura/acessórios propositalmente ocultas pelo assembler modular
                if (!smr.gameObject.activeInHierarchy) continue;

                if (!smr.enabled)
                {
                    smr.enabled = true;
                    Flag($"SMR '{smr.name}' estava desabilitado -> reabilitado");
                }
                if (smr.forceRenderingOff)
                {
                    smr.forceRenderingOff = false;
                    Flag($"SMR '{smr.name}' estava com forceRenderingOff -> limpo");
                }
                Bounds b = smr.bounds;
                bool badBounds = float.IsNaN(b.center.x) || float.IsNaN(b.center.y) || float.IsNaN(b.center.z)
                    || float.IsInfinity(b.center.x) || float.IsInfinity(b.center.y) || float.IsInfinity(b.center.z)
                    || float.IsNaN(b.size.x) || float.IsNaN(b.size.y) || float.IsNaN(b.size.z)
                    || float.IsInfinity(b.size.x) || float.IsInfinity(b.size.y) || float.IsInfinity(b.size.z);
                if (badBounds)
                {
                    needsDreadReset = true;
                    Flag($"SMR '{smr.name}' com bounds não-finitos ({b.center}, {b.size})");
                }
                else if (b.size.y < 0.05f && smr.sharedMesh != null && smr.sharedMesh.vertexCount > 50)
                {
                    smr.updateWhenOffscreen = true;
                    Flag($"SMR '{smr.name}' com altura degenerada ({b.size.y:0.000}) -> updateWhenOffscreen=true");
                }
            }

            if (needsDreadReset)
            {
                var dreads = root.GetComponentsInChildren<ZeroGDreadlockPhysics>(true);
                for (int i = 0; i < dreads.Length; i++)
                    dreads[i]?.ResetToRestPose();
                Flag("ZeroGDreadlockPhysics restaurado para Pose de Repouso");
            }

            if (healed && !AuditedActorsWithIssues.Contains(root))
            {
                if (AuditedActorsWithIssues.Count > 64) AuditedActorsWithIssues.Clear();
                AuditedActorsWithIssues.Add(root);
                Debug.LogWarning($"[ActorVisibilityAudit:{tag}] Auto-recuperação em '{root.name}': {issues}");
            }
            return healed;
        }

        /// <summary>
        /// Calcula o deslocamento vertical exato entre `root.position.y` e a sola real dos pés (excluindo caixas anti-culling
        /// de armaduras modulares, armas, escudos e VFX, com trava anatômica nos ossos Humanoid).
        /// Posicionar `root.position.y = floorY + footOffsetY` garante pés assentados sem flutuação mesmo ao equipar qualquer item!
        /// </summary>
        public static float ComputeFootOffsetY(Transform root)
        {
            if (root == null) return 0f;
            if (!TryComputeCharacterFootMinY(root, out float soleMinY)) return 0f;
            float offset = root.position.y - soleMinY;
            return Mathf.Clamp(offset, -1.85f, 2.25f);
        }

        /// <summary>
        /// Ajusta suavemente `footOffsetY` em tempo real quando animações Mixamo diferentes (ex.: `parado` vs `Running`)
        /// apresentam diferença de altura-base do esqueleto retargetado, evitando flutuação (+10cm) ou afundamento no piso,
        /// mantendo-se 100% imune às caixas anti-culling (3x3x3m) de armaduras modulares, armas e VFX acoplados!
        /// </summary>
        public static float RefineFootOffsetForCurrentPose(
            Transform root,
            HeroAnimationController anim,
            float currentFootOffsetY,
            float groundY,
            float dt)
        {
            float safeCurrent = float.IsNaN(currentFootOffsetY) || float.IsInfinity(currentFootOffsetY) ? 0f : currentFootOffsetY;
            if (root == null) return safeCurrent;
            if (float.IsNaN(groundY) || float.IsInfinity(groundY)) return safeCurrent;
            if (anim != null && (anim.IsDead || anim.IsMountedPoseActive || anim.CurrentState == HeroMotionState.Jump || anim.CurrentState == HeroMotionState.RunningJump))
                return safeCurrent;
            var mountRig = root.GetComponent<PlanetDiscover.Presentation.Mounts.HeroMountRigController>();
            if (mountRig != null && mountRig.IsMounted)
                return safeCurrent;

            Vector3 p = root.position;
            if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z)
                || float.IsInfinity(p.x) || float.IsInfinity(p.y) || float.IsInfinity(p.z))
                return safeCurrent;

            if (!TryComputeCharacterFootMinY(root, out float soleMinY)
                || float.IsNaN(soleMinY) || float.IsInfinity(soleMinY))
                return safeCurrent;

            float desiredOffset = Mathf.Clamp(p.y - soleMinY, -1.85f, 2.25f);
            float safeDt = float.IsNaN(dt) || float.IsInfinity(dt) ? 0f : dt;
            float blend = safeDt > 0f ? Mathf.Clamp01(safeDt * 18f) : 1f;
            float nextOffset = Mathf.Lerp(safeCurrent, desiredOffset, blend);
            if (float.IsNaN(nextOffset) || float.IsInfinity(nextOffset))
                return safeCurrent;

            root.position = new Vector3(p.x, groundY + nextOffset, p.z);
            return nextOffset;
        }

        /// <summary>
        /// Retorna a diferença atual (em metros) entre a sola real dos pés do personagem e o piso esperado.
        /// Valor ideal: próximo de `0.00m` (`|delta| < 0.03m`).
        /// </summary>
        public static float ComputeGroundFootDelta(Transform root, float expectedGroundY)
        {
            if (root == null || !TryComputeCharacterFootMinY(root, out float soleMinY)) return 0f;
            return soleMinY - expectedGroundY;
        }

        /// <summary>
        /// Determina a altura mundial (<c>Y</c>) real da sola dos pés do personagem.
        /// Combina <see cref="TryComputeCharacterBounds"/> (somente corpo base, nunca armaduras/armas/VFX) com a guarda
        /// anatômica dos ossos Humanoid (<c>LeftFoot/RightFoot/LeftToes/RightToes</c>) e considera <c>ActiveSoleThickness</c>
        /// de botas 3D quando o montador não desloca um visualRoot filho separado.
        /// </summary>
        public static bool TryComputeCharacterFootMinY(Transform root, out float soleMinY)
        {
            soleMinY = 0f;
            if (root == null) return false;

            bool hasBounds = TryComputeCharacterBounds(root, out Bounds b);
            bool hasSkel = TryGetHumanoidFootSoleWorldY(root, out float skelSoleY);
            if (!hasBounds && !hasSkel) return false;

            if (hasBounds && hasSkel)
                soleMinY = Mathf.Clamp(b.min.y, skelSoleY - 0.04f, skelSoleY + 0.02f);
            else if (hasBounds)
                soleMinY = b.min.y;
            else
                soleMinY = skelSoleY;

            var assembler = root.GetComponent<PlanetDiscover.Presentation.Characters.ModularAvatarEquipmentAssembler>();
            if (assembler != null && assembler.ActiveSoleThickness > 0f && !assembler.HasSeparateVisualRootOffset)
                soleMinY -= assembler.ActiveSoleThickness;

            return true;
        }

        /// <summary>
        /// Amostra a altura mundial (<c>Y</c>) real da sola mais baixa a partir dos ossos Humanoid (<c>Toes</c> / <c>Foot</c>),
        /// imune a AABBs folgados de <c>SkinnedMeshRenderer</c>, armaduras modulares e armas longas.
        /// </summary>
        internal static bool TryGetHumanoidFootSoleWorldY(Transform root, out float soleWorldY)
        {
            soleWorldY = 0f;
            if (root == null) return false;
            var animator = root.GetComponentInChildren<Animator>(true);
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman || !animator.avatar.isValid)
                return false;

            var lFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            var lToes = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            var rToes = animator.GetBoneTransform(HumanBodyBones.RightToes);
            if (lFoot == null && rFoot == null && lToes == null && rToes == null)
                return false;

            float scaleRef = 1f;
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
            {
                float footAnchorY = float.PositiveInfinity;
                if (lFoot != null) footAnchorY = Mathf.Min(footAnchorY, lFoot.position.y);
                if (rFoot != null) footAnchorY = Mathf.Min(footAnchorY, rFoot.position.y);
                if (footAnchorY < float.PositiveInfinity)
                {
                    float span = head.position.y - footAnchorY;
                    if (span > 0.35f)
                        scaleRef = Mathf.Clamp(span / 1.55f, 0.35f, 2.25f);
                }
            }

            float low = float.PositiveInfinity;
            float toeMargin = 0.025f * scaleRef;
            float ankleMargin = 0.085f * scaleRef;
            if (lToes != null) low = Mathf.Min(low, lToes.position.y - toeMargin);
            if (rToes != null) low = Mathf.Min(low, rToes.position.y - toeMargin);
            if (lFoot != null) low = Mathf.Min(low, lFoot.position.y - ankleMargin);
            if (rFoot != null) low = Mathf.Min(low, rFoot.position.y - ankleMargin);

            if (low >= float.PositiveInfinity) return false;
            soleWorldY = low;
            return true;
        }

        /// <summary>
        /// Indica se um <see cref="Renderer"/> filho pertence a armadura modular (<c>EquippedMeshesRoot</c>/<c>ModularSocket_*</c>),
        /// arma/escudo equipado, VFX/aura/sombra ou ramo inativo — devendo ser ignorado nos bounds físicos do corpo.
        /// </summary>
        public static bool ShouldExcludeFromCharacterBounds(Renderer r, Transform root)
        {
            if (root == null) return r == null || !r.enabled;
            var assembler = root.GetComponent<PlanetDiscover.Presentation.Characters.ModularAvatarEquipmentAssembler>();
            var weaponCtrl = root.GetComponent<CharacterWeaponAttachmentController>();
            return ShouldExcludeFromCharacterBounds(r, root, assembler, weaponCtrl);
        }

        private static bool ShouldExcludeFromCharacterBounds(
            Renderer r,
            Transform root,
            PlanetDiscover.Presentation.Characters.ModularAvatarEquipmentAssembler assembler,
            CharacterWeaponAttachmentController weaponCtrl)
        {
            if (r == null || !r.enabled) return true;
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) return true;
            if (!IsActiveUnderRoot(r.transform, root)) return true;

            if (assembler != null && assembler.IsEquippedRenderer(r)) return true;
            if (weaponCtrl != null && weaponCtrl.OwnsRenderer(r)) return true;

            for (Transform cur = r.transform; cur != null && cur != root; cur = cur.parent)
            {
                string n = cur.name;
                if (string.IsNullOrEmpty(n)) continue;
                if (string.Equals(n, PlanetDiscover.Presentation.Characters.ModularAvatarEquipmentAssembler.EquippedMeshesRootName, StringComparison.Ordinal)
                    || n.StartsWith("ModularSocket_", StringComparison.Ordinal)
                    || n.StartsWith("EquippedWeapon_", StringComparison.Ordinal)
                    || n.StartsWith("EquippedShield_", StringComparison.Ordinal)
                    || n.StartsWith("EquippedBow_", StringComparison.Ordinal)
                    || n.StartsWith("AetherStatusVfx3DRoot", StringComparison.Ordinal)
                    || n.StartsWith("StatusIcon_", StringComparison.Ordinal)
                    || n.StartsWith("StatusHeadIcons_", StringComparison.Ordinal)
                    || n.StartsWith("LevelUpCelestialVfx", StringComparison.Ordinal)
                    || n.StartsWith("MountVisualPivot", StringComparison.Ordinal)
                    || n.StartsWith("MountModelVisual", StringComparison.Ordinal)
                    || n.StartsWith("MountVfxRoot", StringComparison.Ordinal)
                    || n.StartsWith("MountRiderOffsetPivot", StringComparison.Ordinal)
                    || n.IndexOf("WeaponBladeAura", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("WeaponCombatHiltAura", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("SwingEchoRibbon", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("SwingTrail", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Bowstring", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("StageContactShadowDisc", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("SkillChargeVfx", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("SkillResidueSmoke", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.StartsWith(PlanetDiscover.Presentation.Characters.CharacterCelestialEyeFlameVfx.RootObjectName, StringComparison.Ordinal)
                    || n.IndexOf("Telegraph", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Decal", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsActiveUnderRoot(Transform tr, Transform root)
        {
            if (tr == null) return false;
            if (root != null && root.gameObject.activeInHierarchy)
                return tr.gameObject.activeInHierarchy;

            for (Transform cur = tr; cur != null; cur = cur.parent)
            {
                if (!cur.gameObject.activeSelf) return false;
                if (cur == root) return true;
            }
            return true;
        }

        private static bool IsUnderTransformNamed(Transform tr, Transform stopRoot, string targetName)
        {
            for (Transform cur = tr; cur != null && cur != stopRoot; cur = cur.parent)
            {
                if (string.Equals(cur.name, targetName, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Calcula a caixa envoltória combinada das malhas reais do corpo do personagem (ignorando armaduras modulares
        /// com localBounds anti-culling 3x3x3m, armas/escudos equipados, partículas/trilhas, auras/VFX e ramos inativos).
        /// </summary>
        public static bool TryComputeCharacterBounds(Transform root, out Bounds combined)
        {
            combined = default;
            if (root == null) return false;

            var assembler = root.GetComponent<PlanetDiscover.Presentation.Characters.ModularAvatarEquipmentAssembler>();
            var weaponCtrl = root.GetComponent<CharacterWeaponAttachmentController>();

            bool hasBounds = false;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (ShouldExcludeFromCharacterBounds(r, root, assembler, weaponCtrl)) continue;

                Bounds rb = r.bounds;
                if (rb.size.sqrMagnitude < 0.00001f) continue;

                if (!hasBounds)
                {
                    combined = rb;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(rb);
                }
            }
            return hasBounds;
        }

        /// <summary>
        /// Amostra a altura real do piso 3D abaixo de `worldPos` via `Physics.RaycastAll`, ignorando triggers
        /// e colliders pertencentes ao próprio herói/parceiro, com fallback seguro para a altura lógica da grade.
        /// </summary>
        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool IsFiniteVec3(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);

        private static readonly float[] SlideSidestepAnglesDeg = { 28f, -28f, 52f, -52f, 72f, -72f, 86f, -86f };

        public static float SampleGroundY(
            Vector3 worldPos,
            float fallbackY,
            Transform ignoreRootA = null,
            Transform ignoreRootB = null,
            float maxStepUp = 2.2f,
            float currentY = float.NaN)
        {
            float safeFallback = IsFinite(fallbackY)
                ? fallbackY
                : (IsFinite(currentY) ? currentY : (IsFinite(worldPos.y) ? worldPos.y : 0f));
            if (!IsFinite(worldPos.x) || !IsFinite(worldPos.z))
                return safeFallback;

            float safeWorldY = IsFinite(worldPos.y) ? worldPos.y : safeFallback;
            float safeMaxStep = IsFinite(maxStepUp) && maxStepUp > 0f ? maxStepUp : 2.2f;

            // Ao subir escadas/pontes reais acima do gridY plano, ancora a janela de passo na altura atual do ator
            // (currentY) para não rejeitar o 2º/3º degrau e teletransportá-lo para dentro da escada.
            // Se não houver superfície válida abaixo, o retorno continua sendo fallbackY (nunca flutua no ar).
            float stepAnchorY = !IsFinite(currentY) ? safeFallback : Mathf.Max(safeFallback, currentY);
            float rayStartY = Mathf.Max(safeWorldY, stepAnchorY) + 3.5f;
            float minAcceptable = Mathf.Min(safeFallback, stepAnchorY) - 1.6f;
            float maxAcceptable = stepAnchorY + safeMaxStep;
            float rayLen = Mathf.Max(12f, rayStartY - minAcceptable + 1f);
            if (!IsFinite(stepAnchorY) || !IsFinite(rayStartY) || !IsFinite(minAcceptable)
                || !IsFinite(maxAcceptable) || !IsFinite(rayLen) || rayLen <= 0f)
                return safeFallback;

            Vector3 origin = new Vector3(worldPos.x, rayStartY, worldPos.z);
            var hits = Physics.RaycastAll(origin, Vector3.down, rayLen, CharacterCollisionSweep.ObstacleLayerMask, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0)
                return safeFallback;

            float bestY = float.NegativeInfinity;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null || !col.enabled || col.isTrigger) continue;
                if (CharacterCollisionSweep.IsSolidPropObstacleForGrounding(col)) continue;
                Transform tr = col.transform;
                if (tr == null) continue;
                if (ignoreRootA != null && (tr == ignoreRootA || tr.IsChildOf(ignoreRootA))) continue;
                if (ignoreRootB != null && (tr == ignoreRootB || tr.IsChildOf(ignoreRootB))) continue;

                float ny = hits[i].normal.y;
                float hy = hits[i].point.y;
                if (!IsFinite(ny) || !IsFinite(hy)) continue;

                // Ignora paredes verticais e prioriza superfícies pisáveis (normal apontando para cima)
                if (ny < 0.45f) continue;

                if (hy < minAcceptable || hy > maxAcceptable) continue;

                if (!found || hy > bestY)
                {
                    bestY = hy;
                    found = true;
                }
            }

            return found && IsFinite(bestY) ? bestY : safeFallback;
        }

        /// <summary>
        /// Move com deslizamento independente nos eixos X e Z e fallback angular suave (±28°, ±52°, ±72°, ±86°
        /// escalado por cos(ângulo)): se o passo diagonal `(dx, dz)` tocar uma parede/quina/cerca diagonal,
        /// tenta `(dx, 0)`, `(0, dz)` e depois desvios angulares sem travar nem inflar a velocidade.
        /// </summary>
        public static bool TryMoveWithSlide(
            Vector3 currentPos,
            Vector3 desiredDelta,
            WalkableQuery isWalkable,
            out Vector3 nextPos,
            out float gridGroundY)
        {
            nextPos = IsFiniteVec3(currentPos) ? currentPos : Vector3.zero;
            gridGroundY = IsFinite(currentPos.y) ? currentPos.y : 0f;

            if (!IsFiniteVec3(currentPos) || !IsFiniteVec3(desiredDelta))
                return false;

            if (isWalkable == null)
            {
                Vector3 unbounded = currentPos + desiredDelta;
                if (!IsFiniteVec3(unbounded))
                    return false;
                nextPos = unbounded;
                gridGroundY = unbounded.y;
                return true;
            }

            // 1. Passo completo (dx, dz)
            Vector3 full = currentPos + desiredDelta;
            if (IsFiniteVec3(full) && isWalkable(full, out float yFull) && IsFinite(yFull))
            {
                nextPos = full;
                gridGroundY = yFull;
                return true;
            }

            // 2. Slide apenas no eixo dominante e depois no secundário
            bool tryX = Mathf.Abs(desiredDelta.x) > 0.0001f;
            bool tryZ = Mathf.Abs(desiredDelta.z) > 0.0001f;
            bool triedX = false;

            if (tryX && (!tryZ || Mathf.Abs(desiredDelta.x) >= Mathf.Abs(desiredDelta.z)))
            {
                triedX = true;
                Vector3 slideX = currentPos + new Vector3(desiredDelta.x, 0f, 0f);
                if (IsFiniteVec3(slideX) && isWalkable(slideX, out float yX) && IsFinite(yX))
                {
                    nextPos = slideX;
                    gridGroundY = yX;
                    return true;
                }
            }

            if (tryZ)
            {
                Vector3 slideZ = currentPos + new Vector3(0f, 0f, desiredDelta.z);
                if (IsFiniteVec3(slideZ) && isWalkable(slideZ, out float yZ) && IsFinite(yZ))
                {
                    nextPos = slideZ;
                    gridGroundY = yZ;
                    return true;
                }
            }

            if (tryX && !triedX)
            {
                Vector3 slideX = currentPos + new Vector3(desiredDelta.x, 0f, 0f);
                if (IsFiniteVec3(slideX) && isWalkable(slideX, out float yX) && IsFinite(yX))
                {
                    nextPos = slideX;
                    gridGroundY = yX;
                    return true;
                }
            }

            // 3. Desvio angular suave para cercas/rochas/quinas diagonais (±28°, ±52°, ±72°, ±86°, escala cos(ângulo)).
            float flatLenSq = desiredDelta.x * desiredDelta.x + desiredDelta.z * desiredDelta.z;
            if (flatLenSq > 1e-8f)
            {
                for (int i = 0; i < SlideSidestepAnglesDeg.Length; i++)
                {
                    float rad = SlideSidestepAnglesDeg[i] * Mathf.Deg2Rad;
                    float cosA = Mathf.Cos(rad);
                    float sinA = Mathf.Sin(rad);
                    float rx = (desiredDelta.x * cosA - desiredDelta.z * sinA) * cosA;
                    float rz = (desiredDelta.x * sinA + desiredDelta.z * cosA) * cosA;
                    Vector3 sidestep = currentPos + new Vector3(rx, desiredDelta.y, rz);
                    if (IsFiniteVec3(sidestep) && isWalkable(sidestep, out float ySide) && IsFinite(ySide))
                    {
                        nextPos = sidestep;
                        gridGroundY = ySide;
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Busca em anéis concêntricos o ponto andável mais próximo caso um spawn/retorno caia numa borda bloqueada.
        /// Suporta raios amplos (ex.: 24 m) ajustando passo/amostras além de 9,6 m para manter custo baixo.
        /// </summary>
        public static bool SnapToNearestWalkable(
            Vector3 pos,
            WalkableQuery isWalkable,
            out Vector3 snappedPos,
            out float gridGroundY,
            float maxSearchRadius = 9.6f)
        {
            snappedPos = pos;
            gridGroundY = IsFinite(pos.y) ? pos.y : 0f;
            if (!IsFinite(pos.x) || !IsFinite(pos.z)) return false;
            if (isWalkable == null) return true;

            if (isWalkable(pos, out float startY) && IsFinite(startY))
            {
                snappedPos = new Vector3(pos.x, startY, pos.z);
                gridGroundY = startY;
                return true;
            }

            if (!IsFinite(maxSearchRadius) || maxSearchRadius <= 0f)
                return false;

            float r = 0.8f;
            while (r <= maxSearchRadius + 0.001f)
            {
                int angleSteps = r <= 10f ? 16 : 24;
                for (int a = 0; a < angleSteps; a++)
                {
                    float rad = (a / (float)angleSteps) * Mathf.PI * 2f;
                    Vector3 candidate = new Vector3(pos.x + Mathf.Cos(rad) * r, gridGroundY, pos.z + Mathf.Sin(rad) * r);
                    if (isWalkable(candidate, out float gy) && IsFinite(gy))
                    {
                        snappedPos = new Vector3(candidate.x, gy, candidate.z);
                        gridGroundY = gy;
                        return true;
                    }
                }
                r += r < 10f ? 0.8f : 1.2f;
            }

            return false;
        }

        /// <summary>
        /// Conecta a velocidade real de exploração diretamente ao `HeroAnimationController` padrão (Idle / Walk / Run / Sprint).
        /// </summary>
        public static void DriveExplorationAnimation(
            HeroAnimationController anim,
            Vector3 worldHorizontalVelocity,
            float groundY,
            float dt,
            bool isSprinting,
            float maxRunSpeed = 9.5f)
        {
            if (anim == null) return;
            // Direcional pela velocidade REAL relativa ao rosto: ré/lado tocam andar para trás/de lado com passada
            // casada e giro parado vira passos — nada de moonwalk nem idle deslizando (Mayke pt499u).
            // Frente/parado seguem o caminho clássico (gait por velocidade real, sem foot sliding).
            anim.SetDirectionalLocomotion(worldHorizontalVelocity, anim.transform.forward, groundY, dt, maxRunSpeed, isSprinting);
        }
    }
}
