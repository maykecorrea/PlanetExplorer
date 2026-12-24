using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class RosterRigAndMagicArtEffectTests
    {
        [Test]
        public void All87Skills_HaveZeroDuplicateArtEffectPatterns_AndUniqueChoreographies()
        {
            var all = CharacterActionProfileCatalog.AllSkillChoreographies;
            Assert.GreaterOrEqual(all.Count, 85, "Esperado >= 85 habilidades com coreografia própria.");

            var seenPatterns = new Dictionary<MagicArtEffectPattern, string>();
            foreach (var kv in all)
            {
                var spec = kv.Value;
                Assert.IsNotNull(spec, $"Spec nulo para {kv.Key}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.AnimationClip), $"Skill {kv.Key} sem clipe de animação!");
                // As 8 skills do Herdeiro de ANU espelham de propósito a skill-fonte (mesmo ícone/arte,
                // ClassSkillBarAndCooldownSystem.ProtagonistSkillIconAliases) até ganharem VFX próprio — não é Ctrl+C/Ctrl+V.
                if (PlanetDiscover.Core.Combat.ClassSkillBarAndCooldownSystem.ProtagonistSkillIconAliases.TryGetValue(kv.Key, out var aliasSrc)
                    && all.TryGetValue(aliasSrc, out var aliasSpec))
                {
                    Assert.AreEqual(aliasSpec.VfxPattern, spec.VfxPattern, $"{kv.Key} deve espelhar a arte de {aliasSrc}");
                    continue;
                }
                Assert.IsFalse(seenPatterns.ContainsKey(spec.VfxPattern),
                    $"Art Effect duplicado (Ctrl+C/Ctrl+V)! {kv.Key} compartilhou {spec.VfxPattern} com {(seenPatterns.ContainsKey(spec.VfxPattern) ? seenPatterns[spec.VfxPattern] : "")}");
                seenPatterns[spec.VfxPattern] = kv.Key;
            }
        }

        [Test]
        public void All32CharacterProfiles_HaveValidModelPaths_AndPersonalizedActionClips()
        {
            var profiles = CharacterActionProfileCatalog.AllProfiles;
            Assert.GreaterOrEqual(profiles.Count, 32, "Esperado >= 32 perfis (2 Protagonistas + 10 Lendários + 20+ Classes).");

            foreach (var kv in profiles)
            {
                var p = kv.Value;
                Assert.IsNotNull(p);
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.ModelResourcePath), $"Perfil {kv.Key} sem ModelResourcePath!");
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.IdleClip), $"Perfil {kv.Key} sem IdleClip!");
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.WalkClip), $"Perfil {kv.Key} sem WalkClip!");
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.RunClip), $"Perfil {kv.Key} sem RunClip!");
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.Attack1Clip), $"Perfil {kv.Key} sem Attack1Clip!");
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.CastDefaultClip), $"Perfil {kv.Key} sem CastDefaultClip!");

                // Verifica se o prefab 3D realmente existe em Resources/
                var prefab = Resources.Load<GameObject>(p.ModelResourcePath);
                Assert.IsNotNull(prefab, $"Prefab 3D não encontrado em Resources/{p.ModelResourcePath} para {kv.Key}!");
            }
        }

        [Test]
        public void All87MagicArtEffects_SpawnCleanlyIn3D_WithGeometryAndZeroExceptions()
        {
            var all = CharacterActionProfileCatalog.AllSkillChoreographies;
            Vector3 caster = new Vector3(0f, 0f, 0f);
            Vector3 target = new Vector3(0f, 0f, 3.2f);

            foreach (var kv in all)
            {
                GameObject fx = null;
                try
                {
                    fx = AetherMagicArtEffect3DController.SpawnNow(kv.Value, caster, target);
                    Assert.IsNotNull(fx, $"Art Effect retornou null para {kv.Key}");
                    Assert.Greater(fx.transform.childCount, 0, $"Art Effect vazio (0 elementos 3D) para {kv.Key} ({kv.Value.VfxPattern})");
                }
                finally
                {
                    if (fx != null) UnityEngine.Object.DestroyImmediate(fx);
                }
            }
        }

        [Test]
        public void PrinceOfAnu_HasZeroGDreadlockBones_AndPhysicsDiscoversChains()
        {
            // Rig v3 (DS-13): o Hero_Male_Base atual ganhou 8 cadeias novas Dread_S01..S08 (4 ossos cada: _1.._3 com
            // pele + ponta _4), filhas de mixamorig:Head. Os 78 ossos Mixamo e o Avatar Humanoid continuam iguais.
            var malePrefab = Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");
            Assert.IsNotNull(malePrefab, "Hero_Male_Base.fbx não encontrado!");

            GameObject instM = UnityEngine.Object.Instantiate(malePrefab);
            try
            {
                int mixamo = 0, dreadSkinned = 0;
                var dreadRoots = new List<Transform>();
                foreach (var t in instM.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.StartsWith("mixamorig:", StringComparison.Ordinal)) mixamo++;
                    if (t.name.StartsWith("Dread_", StringComparison.Ordinal) && t.parent != null
                        && !t.parent.name.StartsWith("Dread_", StringComparison.Ordinal))
                    {
                        dreadRoots.Add(t);
                        Assert.AreEqual("mixamorig:Head", t.parent.name, $"{t.name} deve nascer da cabeça.");
                    }
                    Assert.AreNotEqual("Dread_01_01", t.name, "Nome legado v1 ativaria o clamp das mangas no HeroAnimationController.");
                }
                Assert.AreEqual(78, mixamo, "Os 78 ossos Mixamo do humanoide devem continuar intactos.");
                Assert.GreaterOrEqual(dreadRoots.Count, 8, "Príncipe de ANU deve possuir >= 8 cadeias de dreads.");

                var smr = instM.GetComponentInChildren<SkinnedMeshRenderer>(true);
                Assert.IsNotNull(smr, "Malha com skin não encontrada.");
                foreach (var b in smr.bones)
                    if (b != null && b.name.StartsWith("Dread_", StringComparison.Ordinal)) dreadSkinned++;
                Assert.GreaterOrEqual(dreadSkinned, 24, "As dreads precisam ter pele (>= 24 ossos Dread_ com peso).");

                var animator = instM.GetComponent<Animator>();
                Assert.IsNotNull(animator, "Animator ausente no modelo importado.");
                Assert.IsNotNull(animator.avatar, "Avatar ausente.");
                Assert.IsTrue(animator.avatar.isValid && animator.avatar.isHuman, "Avatar Humanoid deve continuar válido com os ossos extras.");

                var physM = instM.AddComponent<ZeroGDreadlockPhysics>();
                physM.InitializeChains();
                Assert.GreaterOrEqual(physM.ActiveChainCount, 8, "A física deve descobrir as 8 cadeias Dread_S##.");
                Assert.GreaterOrEqual(physM.ActiveJointCount, 32, "Cada cadeia deve ter 4 juntas (3 segmentos).");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instM);
            }
        }

        [Test]
        public void PrincessOfAnu_DreadlockPhysics_IsSafeWithoutHairBones()
        {
            // O modelo feminino atual não tem cadeias Hair_/Dread_: o componente precisa ficar inerte (sem exceção).
            var femalePrefab = Resources.Load<GameObject>("Models/Characters/Hero_Female_Base");
            Assert.IsNotNull(femalePrefab, "Hero_Female_Base.fbx não encontrado!");
            GameObject instF = UnityEngine.Object.Instantiate(femalePrefab);
            try
            {
                var physF = instF.AddComponent<ZeroGDreadlockPhysics>();
                Assert.DoesNotThrow(() => physF.InitializeChains());
                Assert.GreaterOrEqual(physF.ActiveChainCount, 0);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instF);
            }
        }

        [Test]
        public void AAAVfxPipeline_All14Textures_10BlenderMeshes_4Shaders_And4MaterialTemplates_LoadCleanly()
        {
            // 1. Valida todas as 14 texturas Flow 512x512 em Resources/Textures/VFX/
            for (int i = 0; i < VfxObjectPoolAndLibrary.TextureResourcePaths.Length; i++)
            {
                var tex = VfxObjectPoolAndLibrary.GetTexture((VfxTextureKind)i);
                Assert.IsNotNull(tex, $"Textura VFX AAA ausente: Resources/{VfxObjectPoolAndLibrary.TextureResourcePaths[i]}");
                Assert.AreEqual(512, tex.width, $"Textura {tex.name} deveria ser 512px!");
                Assert.AreEqual(512, tex.height, $"Textura {tex.name} deveria ser 512px!");
            }

            // 2. Valida todos os 10 meshes modulares exportados pelo Blender 3.3.21 em Resources/Models/VFX/
            for (int i = 0; i < VfxObjectPoolAndLibrary.MeshResourcePaths.Length; i++)
            {
                var mesh = VfxObjectPoolAndLibrary.GetMesh((VfxMeshKind)i);
                Assert.IsNotNull(mesh, $"Mesh VFX Blender ausente: Resources/{VfxObjectPoolAndLibrary.MeshResourcePaths[i]}");
                Assert.Greater(mesh.vertexCount, 4, $"Mesh {mesh.name} vazio!");
                Assert.Greater(mesh.uv.Length, 0, $"Mesh {mesh.name} sem UVs lineares!");
            }

            // 3. Valida todos os 4 Master Shaders HLSL URP + 4 Material Templates Anti-Stripping WebGL!
            for (int i = 0; i < VfxObjectPoolAndLibrary.ShaderNames.Length; i++)
            {
                var mat = Resources.Load<Material>(VfxObjectPoolAndLibrary.MaterialTemplatePaths[i]);
                Assert.IsNotNull(mat, $"Material Template VFX ausente: Resources/{VfxObjectPoolAndLibrary.MaterialTemplatePaths[i]}");
                Assert.IsNotNull(mat.shader, $"Shader nulo no template {mat.name}");
                Assert.AreEqual(VfxObjectPoolAndLibrary.ShaderNames[i], mat.shader.name, $"Template {mat.name} não aponta para o shader correto!");
                Assert.IsFalse(mat.shader.name.Contains("Error"), $"Shader HLSL com erro de compilação: {mat.shader.name}");
            }

            // 4. Paleta HDR dos 8 Elementos + Cósmico + Físico
            foreach (ElementType el in Enum.GetValues(typeof(ElementType)))
            {
                var pal = VfxObjectPoolAndLibrary.GetElementVfxPalette(el);
                Assert.Greater(pal.HotCore.r + pal.HotCore.g + pal.HotCore.b, 3.0f, $"Paleta HDR do elemento {el} precisa ultrapassar threshold do Bloom!");
            }
        }

        [Test]
        public void AAAVfxPipeline_ObjectPool_DedicatedArenaEffects_CameraShake_And25StatusRigs_RunWithZeroErrors()
        {
            var spawned = new List<GameObject>();
            var camGo = new GameObject("TestCamRig");
            var statusHost = new GameObject("TestStatusVfxHost");
            try
            {
                // 1. Testa Micro Camera Shake
                var camRig = camGo.AddComponent<HD2DCameraRig>();
                camRig.TriggerMicroShake(0.45f, 0.22f);
                Assert.IsTrue(camRig.IsShaking);

                // 2. Testa os 6 Efeitos Cinemáticos AAA Dedicados da Arena 360°
                Vector3 pos = new Vector3(2f, 0f, 3f);
                spawned.Add(AetherMagicArtEffect3DController.PlayCriticalKnockbackEffect(pos, Vector3.right, isMonk: false));
                spawned.Add(AetherMagicArtEffect3DController.PlayCriticalKnockbackEffect(pos, Vector3.right, isMonk: true));
                spawned.Add(AetherMagicArtEffect3DController.PlayHeadshotEffect(pos + Vector3.up * 1.5f));
                spawned.Add(AetherMagicArtEffect3DController.PlayCliffFallOrWallSlamEffect(pos, isCliffFall: true));
                spawned.Add(AetherMagicArtEffect3DController.PlaySkillchainExplosionEffect(pos, skillchainLevel: 4, ElementType.Light));
                spawned.Add(AetherMagicArtEffect3DController.PlayMagicBurstEffect(pos, ElementType.Lightning, isWaterLightningSynergy: true));
                spawned.Add(AetherMagicArtEffect3DController.PlayQuantumOracleEffect(pos, isRollback: true));
                spawned.Add(AetherMagicArtEffect3DController.PlayQuantumOracleEffect(pos, isRollback: false));

                foreach (var fx in spawned)
                {
                    Assert.IsNotNull(fx);
                    Assert.Greater(fx.transform.childCount, 0, $"Efeito dedicado {fx.name} nasceu sem geometria 3D!");
                }

                // 3. Testa TODOS os 25 Status Effects no AetherStatusVfx3DController AAA
                var ctrl = statusHost.AddComponent<AetherStatusVfx3DController>();
                var dummyUnit = new CombatUnitState { UnitId = "vfx_dummy", Name = "Teste", BaseMaxHp = 500, CurrentHp = 500 };
                foreach (StatusEffectType st in Enum.GetValues(typeof(StatusEffectType)))
                {
                    if (st == StatusEffectType.None) continue;
                    dummyUnit.Statuses.Add(new ActiveStatusEffect { Type = st, RemainingSeconds = 10f });
                }
                ctrl.BindUnit(dummyUnit);
                Assert.GreaterOrEqual(ctrl.ActiveVfxCount, 25, "Todos os 25+ Status Effects devem gerar seus rigs VFX 3D AAA!");
            }
            finally
            {
                foreach (var fx in spawned)
                    if (fx != null) UnityEngine.Object.DestroyImmediate(fx);
                UnityEngine.Object.DestroyImmediate(camGo);
                UnityEngine.Object.DestroyImmediate(statusHost);
            }
        }

        [Test]
        public void AllActiveCatalogSkills_HaveDirectDedicated3DVfxChoreographies_ZeroFamilyFallback()
        {
            var all = CharacterActionProfileCatalog.AllSkillChoreographies;
            Assert.GreaterOrEqual(all.Count, 230, "Esperado >= 230 coreografias 3D exclusivas (93 base + 143 desmembradas/lendárias/espécies).");

            var missing = new List<string>();
            var checkedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var cls in AetherChroniclesCatalog.AllClasses)
            {
                if (cls.ActiveSkills == null) continue;
                foreach (var sk in cls.ActiveSkills)
                {
                    if (string.IsNullOrEmpty(sk.Id) || !checkedIds.Add(sk.Id)) continue;
                    if (!all.ContainsKey(sk.Id))
                        missing.Add($"Class:{cls.Id}/{sk.Id}");
                }
            }

            foreach (var leg in AetherChroniclesCatalog.AllLegendaries)
            {
                if (leg.UniqueSkills == null) continue;
                foreach (var sk in leg.UniqueSkills)
                {
                    if (string.IsNullOrEmpty(sk.Id) || !checkedIds.Add(sk.Id)) continue;
                    if (!all.ContainsKey(sk.Id))
                        missing.Add($"Legendary:{leg.Id}/{sk.Id}");
                }
            }

            foreach (var sk in JobCatalog.Skills)
            {
                if (sk == null || sk.Kind == SkillKind.Passive || string.IsNullOrEmpty(sk.Id)) continue;
                if (!checkedIds.Add(sk.Id)) continue;
                if (!all.ContainsKey(sk.Id))
                    missing.Add($"Job:{sk.Id}");
            }

            Assert.IsEmpty(missing, $"Skills ativas ainda sem coreografia 3D dedicada (caindo em fallback): {string.Join(", ", missing)}");
            Assert.GreaterOrEqual(checkedIds.Count, 190, "Esperado >= 190 skills ativas auditadas nos catálogos oficiais.");
        }
    }
}
