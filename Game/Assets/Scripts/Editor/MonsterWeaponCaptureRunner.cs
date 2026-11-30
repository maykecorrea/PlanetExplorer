using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Captura idle / golpe (quadro do impacto) / skill com os clipes reais do jogo.
    /// Humanoides Mixamo: perfil HeroAnimationController + WeaponMotionStyle.
    /// Paladino (avatar Legacy): clipes Idle/Attack/Skill do próprio FBX.
    /// Iluminação: sol + Trilight da zona A2_Trilhas. Chão: Terrain com textura de pedra de Khar-Dûn.
    /// Unity -batchmode -executeMethod PlanetDiscover.EditorTools.MonsterWeaponCaptureRunner.CaptureBatch
    /// </summary>
    public static class MonsterWeaponCaptureRunner
    {
        public const int W = 1280;
        public const int H = 720;
        public const string DefaultOut = "/var/tmp/armas_monstros_work/capturas";

        private static readonly StringBuilder Log = new StringBuilder();
        private static PlayableGraph _graph;
        private static AnimationClipPlayable _play;
        private static AnimationPlayableOutput _out;
        private static AnimationClip _curClip;
        private static Animator _curAnim;

        [MenuItem("Planet Discover/Capturas/Armas dos monstros")]
        public static void CaptureBatch()
        {
            string dest = Environment.GetEnvironmentVariable("MONSTER_WEAPON_CAPTURE_DIR");
            if (string.IsNullOrEmpty(dest)) dest = DefaultOut;
            Directory.CreateDirectory(dest);
            var shots = new List<string>();
            int failed = 0;

            var stage = BuildStage();
            try
            {
                string only = Environment.GetEnvironmentVariable("MONSTER_WEAPON_CAPTURE_SPECIES");
                foreach (var kv in MonsterWeaponCatalog.SpeciesPrimaryWeapon)
                {
                    string species = kv.Key;
                    if (!SpeciesWanted(species, only)) continue;
                    try
                    {
                        if (CaptureSpecies(species, 6, dest, shots, includeLevels: false))
                            Log.AppendLine("[ok] " + species);
                        else
                        {
                            failed++;
                            Log.AppendLine("[sem clipe] " + species);
                        }
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        Log.AppendLine("[FALHA] " + species + ": " + ex.Message);
                        Debug.LogException(ex);
                    }
                }

                // Prova de nível: humanoide compatível em Nv.1 / 3 (desarmado) e Nv.4 (armado).
                foreach (var id in new[] { "khardun_scout_strong", "cavern_stone_monster" })
                {
                    if (!SpeciesWanted(id, only)) continue;
                    foreach (int lv in new[] { 1, 3, 4 })
                    {
                        try
                        {
                            CaptureLevelProof(id, lv, dest, shots);
                        }
                        catch (Exception ex)
                        {
                            failed++;
                            Log.AppendLine("[FALHA] " + id + " lv" + lv + ": " + ex.Message);
                            Debug.LogException(ex);
                        }
                    }
                }
            }
            finally
            {
                DisposeGraph();
                if (stage != null)
                {
                    foreach (var o in stage)
                        if (o != null) UnityEngine.Object.DestroyImmediate(o);
                }
            }

            File.WriteAllText(Path.Combine(dest, "capturas_resumo.txt"),
                DateTime.Now.ToString("yyyy-MM-dd HH:mm") + " America/Sao_Paulo\n" + Log);
            Debug.Log("[MonsterWeaponCapture] " + shots.Count + " capturas, falhas=" + failed + "\n" + Log);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static List<UnityEngine.Object> BuildStage()
        {
            var spawned = new List<UnityEngine.Object>();

            // Sol + ambiente oficiais da zona A2_Trilhas (KharDunPhase1EnvironmentPass.ZoneAAtmosphereKeys).
            var sunGo = new GameObject("CapSun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.99f, 0.90f, 0.78f);
            sun.intensity = 1.85f; // 2,45 no jogo com post-exposure; sem volume, 1,85 evita estouro
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.68f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;
            sunGo.transform.rotation = Quaternion.Euler(47f, 62f, 0f);
            spawned.Add(sunGo);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.50f, 0.52f, 0.59f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.38f, 0.33f);
            RenderSettings.ambientGroundColor = new Color(0.23f, 0.19f, 0.14f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.48f, 0.43f, 0.38f);
            RenderSettings.fogDensity = 0.0045f;

            var data = new TerrainData();
            data.heightmapResolution = 33;
            data.size = new Vector3(48f, 0.55f, 48f);
            float[,] h = new float[data.heightmapResolution, data.heightmapResolution];
            int res = data.heightmapResolution;
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
                h[z, x] = 0.12f + 0.08f * Mathf.PerlinNoise(x * 0.17f, z * 0.17f);
            data.SetHeights(0, 0, h);

            var layer = new TerrainLayer();
            var alb = Resources.Load<Texture2D>("Textures/KharDun/khardun_stone_floor_albedo");
            var nrm = Resources.Load<Texture2D>("Textures/KharDun/khardun_stone_floor_normal");
            if (alb != null) layer.diffuseTexture = alb;
            if (nrm != null) layer.normalMapTexture = nrm;
            layer.tileSize = new Vector2(7f, 7f);
            data.terrainLayers = new[] { layer };
            var terrainGo = Terrain.CreateTerrainGameObject(data);
            terrainGo.name = "CapTerrain";
            terrainGo.transform.position = new Vector3(-24f, 0f, -24f);
            var terrain = terrainGo.GetComponent<Terrain>();
            if (terrain != null)
            {
                terrain.shadowCastingMode = ShadowCastingMode.On;
                terrain.drawInstanced = false;
            }
            spawned.Add(terrainGo);
            spawned.Add(data);

            var camGo = new GameObject("CapCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.48f, 0.43f, 0.38f);
            cam.fieldOfView = 38f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 80f;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            spawned.Add(camGo);

            return spawned;
        }

        private static float GroundY(Vector3 xz)
        {
            var t = Terrain.activeTerrain;
            if (t != null) return t.SampleHeight(xz) + t.transform.position.y;
            return 0.2f;
        }

        private static bool CaptureSpecies(string species, int level, string dest, List<string> shots, bool includeLevels)
        {
            if (!MonsterWeaponCatalog.TryGetLoadout(species, level, out var lo) || lo.Weapon == null)
            {
                Log.AppendLine(species + " Nv." + level + " sem loadout armado (esperado se Nv.<4).");
                return false;
            }

            var pack = SpawnActor(species, lo, level, dest);
            if (pack == null) return false;
            try
            {
                if (pack.Idle == null || pack.Strike == null)
                {
                    Log.AppendLine(species + " NÃO capturado em T-pose. Motivo: " + pack.SkipReason);
                    return false;
                }

                SweepVfx(pack.Go);
                Sample(pack, pack.Idle, pack.IdleTime);
                pack.Rig?.ApplyGripFingerCurl();
                PlaceFeet(pack.Go, pack.Ground);
                Shot(pack, dest, species + "_idle.png");
                shots.Add(species + "_idle.png");
                StopLegacySampling();

                SweepVfx(pack.Go);
                Sample(pack, pack.Strike, pack.StrikeTime);
                pack.Rig?.ApplyGripFingerCurl();
                PlaceFeet(pack.Go, pack.Ground);
                Shot(pack, dest, species + "_golpe.png");
                shots.Add(species + "_golpe.png");
                StopLegacySampling();

                var skillClip = pack.Skill ?? pack.Strike;
                float skillT = pack.Skill != null ? pack.SkillTime : pack.StrikeTime;
                SweepVfx(pack.Go);
                Sample(pack, skillClip, skillT);
                pack.Rig?.ApplyGripFingerCurl();
                PlaceFeet(pack.Go, pack.Ground);
                Shot(pack, dest, species + "_skill.png");
                shots.Add(species + "_skill.png");
                StopLegacySampling();

                Log.AppendLine(string.Format(
                    "{0} arma={1} mesh={2} idle={3} t={4:0.00}/{5:0.00}s golpe={6} t={7:0.00}/{8:0.00}s skill={9} t={10:0.00}/{11:0.00}s",
                    species, lo.Weapon.DisplayName, pack.ModelPath,
                    ClipLabel(pack.Idle), pack.IdleTime, pack.Idle.length,
                    ClipLabel(pack.Strike), pack.StrikeTime, pack.Strike.length,
                    ClipLabel(skillClip), skillT, skillClip.length));
                return true;
            }
            finally
            {
                StopLegacySampling();
                if (pack.Go != null) UnityEngine.Object.DestroyImmediate(pack.Go);
            }
        }

        private static void CaptureLevelProof(string species, int level, string dest, List<string> shots)
        {
            bool shouldArm = MonsterWeaponCatalog.ShouldWieldWeapon(species, level);
            MonsterWeaponCatalog.TryGetLoadout(species, level, out var lo);
            var pack = SpawnActor(species, lo, level, dest, forceEvenIfUnarmed: true);
            if (pack == null)
            {
                Log.AppendLine("[nível] " + species + " Nv." + level + " não nasceu.");
                return;
            }
            try
            {
                if (pack.Idle == null)
                {
                    Log.AppendLine("[nível] " + species + " Nv." + level + " sem clipe de idle — não capturado em T-pose. " + pack.SkipReason);
                    return;
                }
                bool hasWeapon = pack.Rig != null && pack.Rig.RightWeapon != null;
                SweepVfx(pack.Go);
                Sample(pack, pack.Idle, pack.IdleTime);
                if (hasWeapon) pack.Rig.ApplyGripFingerCurl();
                PlaceFeet(pack.Go, pack.Ground);
                string file = species + "_lv" + level + "_idle.png";
                Shot(pack, dest, file);
                shots.Add(file);
                Log.AppendLine(string.Format("[nível] {0} Nv.{1} shouldArm={2} hasWeapon={3} (prova {4})",
                    species, level, shouldArm, hasWeapon, shouldArm == hasWeapon ? "OK" : "FALHOU"));
            }
            finally
            {
                StopLegacySampling();
                if (pack.Go != null) UnityEngine.Object.DestroyImmediate(pack.Go);
            }
        }

        private sealed class ActorPack
        {
            public GameObject Go;
            public Animator Anim;
            public MonsterWeaponRig Rig;
            public AnimationClip Idle, Strike, Skill;
            public float IdleTime, StrikeTime, SkillTime;
            public string ModelPath;
            public string SkipReason;
            public Vector3 Ground;
            public Camera Cam;
            public bool UseLegacySample;
        }

        private static ActorPack SpawnActor(string species, MonsterWeaponLoadout lo, int level, string dest, bool forceEvenIfUnarmed = false)
        {
            string modelPath = ResolveModel(species);
            var prefab = Resources.Load<GameObject>(modelPath);
            if (prefab == null)
            {
                Log.AppendLine(species + " modelo ausente em " + modelPath);
                return null;
            }

            var go = UnityEngine.Object.Instantiate(prefab);
            go.name = species;
            HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
            if (modelPath.StartsWith("Models/KharDun/", StringComparison.Ordinal))
                KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(go, modelPath);
            else
                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(go, modelPath);

            float gy = GroundY(Vector3.zero);
            Vector3 ground = new Vector3(0f, gy, 0f);
            go.transform.position = ground;
            go.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);

            var anim = go.GetComponentInChildren<Animator>(true);
            if (anim != null)
            {
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            // Escala de jogo (DarkSpawn): pedra ~2,05 m, demais humanoides ~1,95 m.
            float targetH = modelPath.IndexOf("stone", StringComparison.OrdinalIgnoreCase) >= 0
                || modelPath.IndexOf("colosso", StringComparison.OrdinalIgnoreCase) >= 0 ? 2.05f : 1.95f;
            if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(go.transform, out Bounds b) && b.size.y > 0.01f)
            {
                go.transform.localScale *= targetH / b.size.y;
                PlaceFeet(go, ground);
            }

            MonsterWeaponRig rig = null;
            if (lo != null && lo.Weapon != null && MonsterWeaponCatalog.ShouldWieldWeapon(species, level))
                rig = MonsterWeaponRig.AttachIfArmed(go, species, level);
            DisableTrails(go);

            var pack = new ActorPack
            {
                Go = go, Anim = anim, Rig = rig, ModelPath = modelPath, Ground = ground,
                Cam = GameObject.Find("CapCam") != null ? GameObject.Find("CapCam").GetComponent<Camera>() : null
            };
            ResolveClips(pack, lo, species);
            return pack;
        }

        private static bool SpeciesWanted(string species, string only)
        {
            if (string.IsNullOrEmpty(only)) return true;
            var parts = only.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
                if (string.Equals(parts[i].Trim(), species, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private static bool IsPaladinMesh(ActorPack pack)
        {
            return pack != null && pack.ModelPath != null
                && pack.ModelPath.IndexOf("paladin", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool TryLoadPaladinFbxClips(ActorPack pack, string species)
        {
            var embedded = Resources.LoadAll<AnimationClip>("Models/Monsters/monster_abyssal_paladin");
            pack.Idle = FindClip(embedded, "Idle");
            pack.Strike = FindClip(embedded, "Attack");
            pack.Skill = FindClip(embedded, "Skill");
            if (pack.Idle == null || pack.Strike == null)
            {
                pack.SkipReason = "avatar Legacy sem clipes Idle/Attack carregáveis do FBX (animationType=1, não Humanoid — clipes Mixamo não retargetam).";
                return false;
            }
            pack.UseLegacySample = true;
            pack.IdleTime = MidLoop(pack.Idle);
            pack.StrikeTime = ImpactTime(pack.Strike);
            pack.SkillTime = pack.Skill != null ? ImpactTime(pack.Skill) : pack.StrikeTime;
            Log.AppendLine(species + " clipes do FBX paladino (Legacy): Idle/Attack/Skill (SampleAnimation, sem T-pose).");
            return true;
        }

        private static void ResolveClips(ActorPack pack, MonsterWeaponLoadout lo, string species)
        {
            // Paladino é Legacy (sem Animator Humanoid). Os clipes Idle/Attack/Skill
            // estão no próprio FBX e são amostrados com AnimationClip.SampleAnimation.
            if (IsPaladinMesh(pack))
            {
                if (!TryLoadPaladinFbxClips(pack, species))
                    return;
                return;
            }

            if (pack.Anim == null)
            {
                pack.SkipReason = "sem Animator no prefab.";
                return;
            }

            if (pack.Anim.avatar == null || !pack.Anim.isHuman)
            {
                pack.SkipReason = "Animator sem avatar Humanoid — clipes Mixamo do jogo não retargetam. Não capturar em T-pose.";
                return;
            }

            var ctrl = pack.Go.GetComponent<HeroAnimationController>() ?? pack.Go.AddComponent<HeroAnimationController>();
            ctrl.LoadAllClipsFromResources();
            ctrl.SetCombatStance(true, playTransitionAnim: false);
            if (lo != null && lo.Weapon != null)
                ctrl.ApplyWeaponMotionStyle(MonsterWeaponRig.MotionOf(lo.Weapon.MotionKind), refreshCurrentClip: false);

            pack.Idle = ctrl.GetLoadedClip(HeroMotionState.SoldierIdle)
                ?? ctrl.GetLoadedClip(HeroMotionState.IdleOrStop)
                ?? HeroAnimationController.LoadClipByResourceName("Pro_Melee_Axe_Pack_standing idle looking ver. 1")
                ?? HeroAnimationController.LoadClipByResourceName("MONSTROPARADO2");
            pack.Strike = ctrl.GetLoadedClip(HeroMotionState.MeleeDownwardAttack)
                ?? ctrl.GetLoadedClip(HeroMotionState.StrikeObject);
            HeroMotionState skillMotion = HeroMotionState.MagicCast1;
            if (lo != null && lo.Weapon != null && lo.Weapon.Skills != null && lo.Weapon.Skills.Length > 0)
            {
                string kind = lo.Weapon.Skills[0].TelegraphKind ?? "";
                if (kind == "circle" || kind == "ring") skillMotion = HeroMotionState.MagicCast1;
                else if (kind == "cross") skillMotion = HeroMotionState.CapoeiraStrike;
                else skillMotion = HeroMotionState.MonkClassStrike;
            }
            pack.Skill = ctrl.GetLoadedClip(skillMotion)
                ?? HeroAnimationController.LoadClipByResourceName("magic cast 1");

            if (pack.Idle == null)
                pack.Idle = HeroAnimationController.LoadClipByResourceName("MONSTROPARADO2");
            if (pack.Strike == null)
                pack.Strike = HeroAnimationController.LoadClipByResourceName("Standing Melee Attack Downward");

            if (pack.Idle == null || pack.Strike == null)
            {
                pack.SkipReason = "perfil HeroAnimationController não carregou clipes de idle/golpe (Resources/Animations/Hero).";
                return;
            }

            pack.IdleTime = MidLoop(pack.Idle);
            pack.StrikeTime = ImpactTime(pack.Strike);
            pack.SkillTime = pack.Skill != null ? ImpactTime(pack.Skill) : pack.StrikeTime;

            // Se a skill[0] cai no mesmo clipe do golpe (ex.: adagas capoeira/armada),
            // usa a skill[1] para a captura provar um movimento distinto, ainda próprio da arma.
            if (lo != null && lo.Weapon != null && lo.Weapon.Skills != null && lo.Weapon.Skills.Length > 1
                && pack.Skill != null && pack.Strike != null
                && (pack.Skill == pack.Strike || (pack.Skill.name == pack.Strike.name && Mathf.Abs(pack.Skill.length - pack.Strike.length) < 0.02f)))
            {
                string kind2 = lo.Weapon.Skills[1].TelegraphKind ?? "";
                HeroMotionState altMotion = HeroMotionState.MonkClassStrike;
                if (kind2 == "circle" || kind2 == "ring") altMotion = HeroMotionState.MagicCast1;
                else if (kind2 == "cross") altMotion = HeroMotionState.CapoeiraStrike;
                var alt = ctrl.GetLoadedClip(altMotion);
                if (alt != null && alt != pack.Strike
                    && !(alt.name == pack.Strike.name && Mathf.Abs(alt.length - pack.Strike.length) < 0.02f))
                {
                    pack.Skill = alt;
                    pack.SkillTime = ImpactTime(pack.Skill);
                    Log.AppendLine(species + " skill[0] repetia o golpe; captura usa skill[1] '" + lo.Weapon.Skills[1].DisplayName + "'.");
                }
            }
        }

        private static AnimationClip FindClip(AnimationClip[] clips, string name)
        {
            if (clips == null) return null;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null && string.Equals(clips[i].name, name, StringComparison.OrdinalIgnoreCase))
                    return clips[i];
            }
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null && clips[i].name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
                    return clips[i];
            }
            return null;
        }

        private static float MidLoop(AnimationClip c)
        {
            if (c == null || c.length < 0.05f) return 0f;
            return c.length * 0.42f;
        }

        private static string ClipLabel(AnimationClip c)
        {
            if (c == null) return "-";
            string res = HeroAnimationController.GetResourceNameOfClip(c);
            if (!string.IsNullOrEmpty(res) && res != c.name)
                return res + " [" + c.name + "]";
            return c.name;
        }

        private static bool IsMagicCastClip(string name, AnimationClip c)
        {
            if (!string.IsNullOrEmpty(name)
                && (name.Equals("magic cast 1", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("Scene", StringComparison.OrdinalIgnoreCase)))
                return true;
            return c != null && c.name.Equals("Scene", StringComparison.OrdinalIgnoreCase);
        }

        private static float ImpactTime(AnimationClip c)
        {
            if (c == null) return 0f;
            string name = HeroAnimationController.GetResourceNameOfClip(c) ?? c.name;
            // "magic cast 1": a tabela mediu 8,3 s; o FBX importado tem ~0,90 s (take ativo).
            // Impacto medido em 0,108 * 8,3 ≈ 0,90 s — o final do clipe curto, não 10% dele.
            if (IsMagicCastClip(name, c) && ClipMotionTable.TryGet("magic cast 1", out var mc)
                && mc.ImpactT > 0.01f && mc.LengthSeconds > c.length * 1.5f)
                return Mathf.Clamp(mc.ImpactT * mc.LengthSeconds, 0.05f, c.length);
            if (ClipMotionTable.TryGet(name, out var d) && d.ImpactT > 0.01f)
                return Mathf.Clamp(d.ImpactT * c.length, 0f, c.length);
            return Mathf.Clamp(c.length * 0.40f, 0f, c.length);
        }

        private static void Sample(ActorPack pack, AnimationClip clip, float timeSeconds)
        {
            if (pack == null || clip == null) return;
            float t = Mathf.Clamp(timeSeconds, 0f, Mathf.Max(0.01f, clip.length));
            if (pack.UseLegacySample || pack.Anim == null)
            {
                SampleLegacy(pack.Go, clip, t);
                return;
            }
            SampleAnimator(pack.Anim, clip, t);
        }

        /// <summary>
        /// Amostra clipe Legacy e força a malha esquelética a atualizar no EditMode/batchmode.
        /// SampleAnimation sozinho move os ossos mas o SkinnedMeshRenderer pode ficar na bind pose
        /// (arma segue a mão, o corpo não).
        /// </summary>
        private static void SampleLegacy(GameObject go, AnimationClip clip, float t)
        {
            if (go == null || clip == null) return;

            var anim = go.GetComponentInChildren<Animation>(true);
            if (anim == null) anim = go.AddComponent<Animation>();
            string n = string.IsNullOrEmpty(clip.name) ? "clip" : clip.name;
            if (anim.GetClip(n) == null) anim.AddClip(clip, n);
            anim.playAutomatically = false;
            anim.clip = clip;
            AnimationState st = anim[n];
            if (st != null)
            {
                st.enabled = true;
                st.weight = 1f;
                st.speed = 0f;
                st.time = t;
                st.normalizedTime = clip.length > 0.0001f ? t / clip.length : 0f;
                anim.Play(n);
                anim.Sample();
            }

            if (!AnimationMode.InAnimationMode())
                AnimationMode.StartAnimationMode();
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(go, clip, t);
            if (anim != null && anim.gameObject != go)
                AnimationMode.SampleAnimationClip(anim.gameObject, clip, t);
            AnimationMode.EndSampling();

            clip.SampleAnimation(go, t);
            if (anim != null) clip.SampleAnimation(anim.gameObject, t);

            var smrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                if (smrs[i] == null) continue;
                smrs[i].updateWhenOffscreen = true;
                bool en = smrs[i].enabled;
                smrs[i].enabled = false;
                smrs[i].enabled = en;
            }
        }

        private static void StopLegacySampling()
        {
            if (AnimationMode.InAnimationMode())
                AnimationMode.StopAnimationMode();
        }

        private static void SampleAnimator(Animator animator, AnimationClip clip, float timeSeconds)
        {
            if (animator == null || clip == null) return;
            if (!_graph.IsValid() || _curAnim != animator)
            {
                DisposeGraph();
                _graph = PlayableGraph.Create("MonsterWeaponCapture");
                _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                _out = AnimationPlayableOutput.Create(_graph, "out", animator);
                _curAnim = animator;
                _curClip = null;
            }
            if (_curClip != clip)
            {
                if (_play.IsValid()) _play.Destroy();
                _play = AnimationClipPlayable.Create(_graph, clip);
                _play.SetApplyFootIK(true);
                _out.SetSourcePlayable(_play);
                _curClip = clip;
            }
            float t = Mathf.Clamp(timeSeconds, 0f, Mathf.Max(0.01f, clip.length));
            _play.SetTime(t);
            _play.SetTime(t);
            _graph.Evaluate(0f);
        }

        private static void DisposeGraph()
        {
            if (_play.IsValid()) _play.Destroy();
            if (_graph.IsValid()) _graph.Destroy();
            _curClip = null;
            _curAnim = null;
        }

        private static void PlaceFeet(GameObject go, Vector3 ground)
        {
            if (go == null) return;
            float off = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(go.transform);
            Vector3 p = go.transform.position;
            float gy = GroundY(p);
            go.transform.position = new Vector3(p.x, gy + off, p.z);
        }

        private static void Shot(ActorPack pack, string dest, string file)
        {
            var cam = pack.Cam;
            if (cam == null) return;
            HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(pack.Go.transform, out Bounds b);
            Vector3 center = b.center;
            float h = Mathf.Max(1.4f, b.size.y);
            // 3/4 de frente-direita: prova a arma na mão, não a costas em T-pose.
            // Pedra/colosso são largos: um pouco mais de perfil revela o cabo no punho.
            bool bulky = pack.ModelPath != null && (
                pack.ModelPath.IndexOf("stone", StringComparison.OrdinalIgnoreCase) >= 0
                || pack.ModelPath.IndexOf("colosso", StringComparison.OrdinalIgnoreCase) >= 0);
            float side = bulky ? 1.15f : 0.85f;
            float back = bulky ? 1.70f : 1.55f;
            Vector3 fwd = pack.Go.transform.forward;
            Vector3 right = pack.Go.transform.right;
            Vector3 camPos = center + fwd * (h * back) + right * (h * side) + Vector3.up * (h * 0.14f);
            Vector3 look = center + Vector3.up * (h * 0.06f);
            cam.transform.position = camPos;
            cam.transform.rotation = Quaternion.LookRotation((look - camPos).normalized, Vector3.up);

            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            rt.Create();
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            File.WriteAllBytes(Path.Combine(dest, file), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[MonsterWeaponCapture] " + file);
        }

        private static void DisableTrails(GameObject go)
        {
            if (go == null) return;
            var ctrls = go.GetComponentsInChildren<WeaponSwingTrailController>(true);
            for (int i = 0; i < ctrls.Length; i++) ctrls[i].enabled = false;
            var trails = go.GetComponentsInChildren<TrailRenderer>(true);
            for (int i = 0; i < trails.Length; i++)
            {
                trails[i].Clear();
                trails[i].emitting = false;
                trails[i].enabled = false;
            }
            var lines = go.GetComponentsInChildren<LineRenderer>(true);
            for (int i = 0; i < lines.Length; i++) lines[i].enabled = false;
        }

        private static void SweepVfx(GameObject keep)
        {
            try { VfxPool.Clear(); } catch { /* pool pode não estar inicializado */ }

            var keepSet = new HashSet<Transform>();
            if (keep != null)
            {
                keepSet.Add(keep.transform);
                foreach (var t in keep.GetComponentsInChildren<Transform>(true)) keepSet.Add(t);
            }
            var terrain = GameObject.Find("CapTerrain");
            if (terrain != null) keepSet.Add(terrain.transform);
            foreach (var name in new[] { "CapSun", "CapCam", "CapTerrain" })
            {
                var g = GameObject.Find(name);
                if (g != null) keepSet.Add(g.transform);
            }

            void KillIfLoose(Component c)
            {
                if (c == null) return;
                if (keepSet.Contains(c.transform)) return;
                var p = c.transform.parent;
                if (p != null && keepSet.Contains(p)) return;
                UnityEngine.Object.DestroyImmediate(c.gameObject);
            }

            var trails = UnityEngine.Object.FindObjectsByType<TrailRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < trails.Length; i++)
            {
                if (trails[i] == null) continue;
                if (keepSet.Contains(trails[i].transform))
                {
                    trails[i].Clear();
                    trails[i].emitting = false;
                    trails[i].enabled = false;
                    continue;
                }
                KillIfLoose(trails[i]);
            }
            var lines = UnityEngine.Object.FindObjectsByType<LineRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i] == null) continue;
                if (keepSet.Contains(lines[i].transform)) { lines[i].enabled = false; continue; }
                KillIfLoose(lines[i]);
            }
            var particles = UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < particles.Length; i++)
            {
                if (particles[i] == null) continue;
                if (keepSet.Contains(particles[i].transform))
                {
                    particles[i].Clear(true);
                    particles[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    continue;
                }
                KillIfLoose(particles[i]);
            }
        }

        private static string ResolveModel(string species)
        {
            switch (species)
            {
                case "khardun_scout_weak": return "Models/KharDun/khardun_scout_weak";
                case "khardun_scout_strong":
                case "ferrum_rail_trooper":
                    return "Models/KharDun/khardun_scout_strong";
                case "shroom_warden_alpha":
                case "tide_weaver":
                case "rift_corsair_raider":
                    return "Models/KharDun/khardun_scout_strong";
                case "cavern_stone_monster":
                case "rift_chrono_golem":
                case "anu_fractured_titan":
                    return "Models/KharDun/cavern_stone_monster";
                case "monster_colosso_pedra_general":
                case "eclipse_hollow_knight":
                case "ferrum_iron_general":
                case "eclipse_shadow_inquisitor":
                    return "Models/KharDun/monster_colosso_pedra_general";
                case "monster_abyssal_paladin":
                case "eclipse_umbral_warden":
                case "anu_twilight_herald":
                    return "Models/Monsters/monster_abyssal_paladin";
                case "rift_dimensional_reaper":
                    // Reaper usa as adagas; o paladino tem Idle/Attack/Skill próprios (Legacy).
                    return "Models/Monsters/monster_abyssal_paladin";
                default:
                    return "Models/KharDun/khardun_scout_strong";
            }
        }
    }
}
