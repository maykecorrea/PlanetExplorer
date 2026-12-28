using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Caranguejos de Khar-Dûn vivos: o comum (monster_devorador_crosta, malha estática) vira inimigo de verdade com
    /// animação procedural, colisor, espécie e drops; o Boss só existe na arena e acorda com a luta; carapaça PBR URP Lit.
    /// </summary>
    public class KharDunCrabAliveTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void Cleanup()
        {
            foreach (var go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        // ===== Quem é inimigo =====

        [Test]
        public void Caranguejo_comum_e_reconhecido_como_visual_de_inimigo_e_boss_nao()
        {
            Assert.IsTrue(KharDunCrabRules.IsCommonCrabName("monster_devorador_crosta"));
            Assert.IsTrue(KharDunCrabRules.IsEnemyVisualName("monster_devorador_crosta"));
            Assert.IsTrue(KharDunCrabRules.IsEnemyVisualName("Crab_monster_devorador_crosta"), "wrapper criado em runtime continua sendo inimigo");
            Assert.IsTrue(KharDunCrabRules.IsEnemyVisualName("khardun_scout_strong"));
            Assert.IsTrue(KharDunCrabRules.IsEnemyVisualName("monster_besta_crosta"));

            Assert.IsTrue(KharDunCrabRules.IsBossCrabName("Boss_Colosso_Caranguejo_Cosmico"));
            Assert.IsTrue(KharDunCrabRules.IsBossCrabName("boss_colosso_caranguejo_cosmico(Clone)"));
            Assert.IsFalse(KharDunCrabRules.IsCommonCrabName("Boss_Colosso_Caranguejo_Cosmico"), "o Boss não é caranguejo comum");
            Assert.IsFalse(KharDunCrabRules.IsEnemyVisualName("Boss_Colosso_Caranguejo_Cosmico"), "o Boss não entra como inimigo de socket");
        }

        [Test]
        public void Props_npcs_luzes_e_sockets_nao_viram_inimigo()
        {
            Assert.IsFalse(KharDunCrabRules.IsEnemyVisualName("prop_crystal_cluster"));
            Assert.IsFalse(KharDunCrabRules.IsEnemyVisualName("npc_koor_miner_a"));
            Assert.IsFalse(KharDunCrabRules.IsEnemyVisualName("Light_Boss_Colosso_MagmaRim"));
            Assert.IsFalse(KharDunCrabRules.IsEnemyVisualName("Socket_Encounter_E1_Enemy_01"));
            Assert.IsFalse(KharDunCrabRules.IsEnemyVisualName("PlugAndPlay_boss_colosso_caranguejo_cosmico"));
            Assert.IsFalse(KharDunCrabRules.IsEnemyVisualName(null));
            Assert.IsFalse(KharDunCrabRules.IsEnemyVisualName(""));
        }

        // ===== Espécie e drops =====

        [Test]
        public void Sockets_de_caranguejo_do_CenarioC_tem_especie_e_drops_proprios()
        {
            var grid = KharDunCenarioCGridData.Build();
            var resolvedSpecies = new HashSet<string>();
            int crabs = 0;
            int wolves = 0;
            int beetles = 0;
            foreach (var s in grid.Sockets)
            {
                if (s.Category != KharDunCenarioCSocketCategory.EncounterEnemy) continue;
                string species = KharDunCrabRules.ResolveEncounterSpecies(s.SuggestedAssetId, "khardun_scout_strong");
                resolvedSpecies.Add(species);
                if (s.SuggestedAssetId == KharDunCrabRules.CommonCrabAssetId)
                {
                    crabs++;
                    Assert.AreEqual(KharDunCrabRules.CommonCrabSpeciesId, species, s.Name);
                }
                else if (KharDunLavaWolfRules.IsLavaWolfName(s.SuggestedAssetId))
                {
                    wolves++;
                    Assert.AreEqual(KharDunLavaWolfRules.WolfSpeciesId, species, s.Name);
                }
                else if (KharDunCrabRules.IsCrystalBeetleName(s.SuggestedAssetId))
                {
                    beetles++;
                    Assert.AreEqual(KharDunCrabRules.CrystalBeetleSpeciesId, species, s.Name);
                }
                else if (KharDunCrabRules.IsCrystalScorpionName(s.SuggestedAssetId))
                {
                    Assert.AreEqual(KharDunCrabRules.CrystalScorpionSpeciesId, species, s.Name);
                }
                else if (KharDunCrabRules.IsScarabGeneralName(s.SuggestedAssetId))
                {
                    Assert.AreEqual(KharDunCrabRules.ScarabGeneralSpeciesId, species, s.Name);
                }
                else Assert.AreEqual("khardun_scout_strong", species, s.Name);
            }
            Assert.Greater(crabs, 0, "o Cenário C tem caranguejos comuns nos encontros");
            Assert.Greater(wolves, 0, "o Cenário C tem lobos de magma (monster_besta_crosta) nos encontros");
            Assert.Greater(beetles, 0, "o Cenário C tem besouros de cristal (monster_besouro_cristal) nos encontros");

            foreach (var speciesId in resolvedSpecies)
            {
                var speciesEntry = MonsterBestiaryCodex.GetMonster(speciesId);
                Assert.IsNotNull(speciesEntry, $"espécie resolvida no Códice: {speciesId}");
                Assert.Greater(speciesEntry.Drops.Count, 0, $"espécie resolvida solta drops: {speciesId}");
            }

            var wolfEntry = MonsterBestiaryCodex.GetMonster(KharDunLavaWolfRules.WolfSpeciesId);
            Assert.IsNotNull(wolfEntry, "lobo de magma no Códice");
            Assert.AreEqual(KharDunLavaWolfRules.WolfAssetId, wolfEntry.ModelAssetId);
            Assert.Greater(wolfEntry.Drops.Count, 0, "lobo de magma solta drops");

            var beetleEntry = MonsterBestiaryCodex.GetMonster(KharDunCrabRules.CrystalBeetleSpeciesId);
            Assert.IsNotNull(beetleEntry, "besouro de cristal no Códice");
            Assert.AreEqual(KharDunCrabRules.CrystalBeetleAssetId, beetleEntry.ModelAssetId);
            Assert.Greater(beetleEntry.Drops.Count, 0, "besouro de cristal solta drops");

            var entry = MonsterBestiaryCodex.GetMonster(KharDunCrabRules.CommonCrabSpeciesId);
            Assert.IsNotNull(entry, "caranguejo comum no Códice");
            Assert.AreEqual(MonsterCombatRank.Soldier, entry.Rank);
            Assert.IsFalse(entry.IsBoss);
            Assert.AreEqual(KharDunCrabRules.CommonCrabAssetId, entry.ModelAssetId);
            Assert.AreEqual("planet_khardun", entry.PlanetId);
            Assert.Greater(entry.Drops.Count, 0, "caranguejo comum solta drops");

            var rng = new System.Random(7);
            int total = 0;
            for (int i = 0; i < 50; i++) total += MonsterBestiaryCodex.RollMonsterDrops(KharDunCrabRules.CommonCrabSpeciesId, rng).Count;
            Assert.Greater(total, 0, "rolagem de drops do caranguejo comum devolve itens");
        }

        // ===== Boss só na arena =====

        [Test]
        public void Boss_so_existe_na_arena_do_socket_e_com_o_Boss_vivo_no_CenarioC()
        {
            var grid = KharDunCenarioCGridData.Build();
            var bossSockets = grid.Sockets.FindAll(s => s.Category == KharDunCenarioCSocketCategory.FinalBoss);
            Assert.AreEqual(1, bossSockets.Count, "um único socket de Boss");
            var b = bossSockets[0];
            Assert.AreEqual(KharDunCrabRules.BossSocketName, b.Name);
            Assert.AreEqual(KharDunCrabRules.BossAssetId, b.SuggestedAssetId);

            float cx = KharDunCenarioCGridData.GridToWorldX(b.GridX), cz = KharDunCenarioCGridData.GridToWorldZ(b.GridY);
            Assert.IsTrue(KharDunCrabRules.ShouldKeepBossVisual(true, false, true, cx, cz, cx, cz));
            Assert.IsTrue(KharDunCrabRules.ShouldKeepBossVisual(true, false, true, cx + 5f, cz - 5f, cx, cz));
            Assert.IsFalse(KharDunCrabRules.ShouldKeepBossVisual(true, true, true, cx, cz, cx, cz), "Boss derrotado não fica como prop");
            Assert.IsFalse(KharDunCrabRules.ShouldKeepBossVisual(false, false, true, cx, cz, cx, cz), "fora do Cenário C não existe");
            Assert.IsFalse(KharDunCrabRules.ShouldKeepBossVisual(true, false, false, cx, cz, cx, cz), "sem socket de arena não existe");

            // Cidade do Koor e os encontros comuns estão fora da arena
            float kx = KharDunCenarioCGridData.GridToWorldX(KharDunCenarioCGridData.LegacyOffsetX + 37),
                  kz = KharDunCenarioCGridData.GridToWorldZ(KharDunCenarioCGridData.LegacyOffsetY + 32);
            Assert.IsFalse(KharDunCrabRules.ShouldKeepBossVisual(true, false, true, kx, kz, cx, cz));
            foreach (var s in grid.Sockets)
            {
                if (s.Category != KharDunCenarioCSocketCategory.EncounterEnemy) continue;
                Assert.IsFalse(KharDunCrabRules.IsInsideBossArena(KharDunCenarioCGridData.GridToWorldX(s.GridX), KharDunCenarioCGridData.GridToWorldZ(s.GridY), cx, cz),
                    $"{s.Name} não pode cair dentro da arena do Boss");
            }
        }

        [Test]
        public void Luta_do_Boss_comeca_ao_entrar_na_arena()
        {
            Assert.IsTrue(KharDunCrabRules.ShouldEngageBoss(10f, 10f, 10f, 10f));
            Assert.IsTrue(KharDunCrabRules.ShouldEngageBoss(18f, 10f, 10f, 10f));
            Assert.IsFalse(KharDunCrabRules.ShouldEngageBoss(10f + KharDunCrabRules.BossArenaHalfExtentMeters + 1f, 10f, 10f, 10f));
        }

        // ===== Animação procedural =====

        [Test]
        public void Pose_parado_respira_e_andando_balanca_mais()
        {
            float idleMax = 0f, walkMax = 0f;
            for (int i = 0; i < 120; i++)
            {
                float t = i * 0.033f;
                var idle = KharDunCrabRules.EvaluatePose(t, 0f, -1f, -1f, -1f, 1.85f);
                var walk = KharDunCrabRules.EvaluatePose(t, 4.8f, -1f, -1f, -1f, 1.85f);
                idleMax = Mathf.Max(idleMax, Mathf.Abs(idle.BobY));
                walkMax = Mathf.Max(walkMax, Mathf.Abs(walk.BobY) + Mathf.Abs(walk.SideSway));
            }
            Assert.Greater(idleMax, 0.001f, "parado não é estátua");
            Assert.Greater(walkMax, idleMax * 2f, "andando de lado balança bem mais");
        }

        [Test]
        public void Ataque_tem_preparo_bote_e_volta()
        {
            var windup = KharDunCrabRules.EvaluatePose(0f, 0f, KharDunCrabRules.AttackWindupSeconds * 0.99f, -1f, -1f, 1f);
            var lunge = KharDunCrabRules.EvaluatePose(0f, 0f, KharDunCrabRules.AttackWindupSeconds + KharDunCrabRules.AttackLungeSeconds * 0.99f, -1f, -1f, 1f);
            var done = KharDunCrabRules.EvaluatePose(0f, 0f, KharDunCrabRules.AttackTotalSeconds + 0.1f, -1f, -1f, 1f);
            Assert.Less(windup.ForwardOffset, 0f, "recua no preparo");
            Assert.Greater(lunge.ForwardOffset, 0.2f, "bote para frente");
            Assert.AreEqual(0f, done.ForwardOffset, 1e-4f, "volta ao normal");
            Assert.AreEqual(0.45f, KharDunCrabRules.AttackWindupSeconds + KharDunCrabRules.AttackLungeSeconds, 1e-4f, "bote coincide com o impacto do golpe (0,45 s)");
        }

        [Test]
        public void Hit_recua_e_morte_vira_e_afunda()
        {
            var hit = KharDunCrabRules.EvaluatePose(0f, 0f, -1f, 0.01f, -1f, 1f);
            Assert.Less(hit.ForwardOffset, 0f);
            Assert.Less(hit.PitchDeg, 0f);
            var dead = KharDunCrabRules.EvaluatePose(0f, 0f, -1f, -1f, KharDunCrabRules.DeathSeconds, 1f);
            Assert.Greater(dead.RollDeg, 150f, "barriga para cima");
            Assert.Less(dead.SinkY, -0.3f, "afunda no chão");
        }

        [Test]
        public void Attach_embrulha_o_visual_liga_colisor_e_anima_andando_e_morrendo()
        {
            var parent = new GameObject("Actors"); _spawned.Add(parent);
            var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = KharDunCrabRules.CommonCrabAssetId;
            visual.transform.SetParent(parent.transform, false);
            visual.transform.position = new Vector3(3f, 0.5f, 4f);
            visual.isStatic = true;
            Object.DestroyImmediate(visual.GetComponent<Collider>());

            var crab = KharDunCrabCreatureAnimator.Attach(visual.transform);
            Assert.IsNotNull(crab);
            Assert.AreEqual(parent.transform, crab.transform.parent, "wrapper fica no lugar do visual");
            Assert.AreEqual(crab.transform, visual.transform.parent, "visual vira filho do wrapper");
            Assert.AreSame(visual.transform, crab.Body);
            Assert.IsFalse(visual.isStatic, "caranguejo não pode ser estático");
            Assert.IsTrue(KharDunCrabRules.IsEnemyVisualName(crab.name));
            var col = crab.GetComponent<CapsuleCollider>();
            Assert.IsNotNull(col, "colisor de seleção/golpe");
            Assert.IsTrue(col.isTrigger, "trigger: não bloqueia o raycast do chão");
            Assert.AreSame(crab, KharDunCrabCreatureAnimator.Attach(visual.transform), "idempotente");

            Vector3 basePos = visual.transform.localPosition;
            for (int i = 0; i < 20; i++) { crab.transform.position += new Vector3(0.16f, 0f, 0f); crab.Step(1f / 30f); }
            Assert.Greater(crab.CurrentSpeed, 1f, "mede a velocidade real da IA");
            Assert.AreNotEqual(basePos, visual.transform.localPosition, "corpo anima andando");

            crab.PlayDeath();
            for (int i = 0; i < 45; i++) crab.Step(1f / 30f);
            Assert.Greater(Quaternion.Angle(Quaternion.identity, visual.transform.localRotation), 120f, "vira na morte");

            crab.ResetAlive();
            Assert.Less(Vector3.Distance(basePos, visual.transform.localPosition), 1e-4f, "renasce de pé");
            Assert.Less(Quaternion.Angle(Quaternion.identity, visual.transform.localRotation), 0.01f);

            crab.Frozen = true;
            Vector3 before = visual.transform.localPosition;
            crab.PlayAttack();
            crab.Step(0.3f);
            Assert.AreEqual(before, visual.transform.localPosition, "Stop/Petrify congela a pose");
        }

        // ===== Material do Boss =====

        [Test]
        public void Material_do_Boss_e_URP_Lit_com_carapaca_PBR_e_nao_o_piso_de_rocha()
        {
            var m = KharDunCrabMaterials.GetOrCreateBossMaterial();
            Assert.IsNotNull(m);
            var alb = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.GetTexture("_MainTex");
            Assert.IsNotNull(alb, "tem albedo");
            Assert.AreEqual("boss_colosso_caranguejo_cosmico_albedo", alb.name);
            Assert.IsFalse(KharDunCrabMaterials.UsesFloorRockTexture(m));
            if (m.shader.name == "Universal Render Pipeline/Lit")
            {
                Assert.IsNotNull(m.GetTexture("_BumpMap"), "normal map");
                Assert.IsNotNull(m.GetTexture("_EmissionMap"), "emissive seletivo dedicado");
                Assert.IsTrue(m.IsKeywordEnabled("_NORMALMAP"));
                Assert.IsTrue(m.IsKeywordEnabled("_EMISSION"));
                Assert.Greater(m.GetColor("_BaseColor").grayscale, 0.9f, "cor neutra branca preservando o albedo PBR AAA");
            }

            var boss = GameObject.CreatePrimitive(PrimitiveType.Cube);
            boss.name = KharDunCrabRules.BossObjectName;
            _spawned.Add(boss);
            var rock = new Material(m.shader);
            rock.SetTexture(m.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex", Resources.Load<Texture2D>("Textures/PBR/ground_pbr_03_crystal_vein_bedrock"));
            boss.GetComponent<Renderer>().sharedMaterial = rock;
            Assert.AreEqual(1, KharDunCrabMaterials.ApplyBossMaterial(boss));
            Assert.AreSame(m, boss.GetComponent<Renderer>().sharedMaterial, "troca mesmo quando já tinha textura (de rocha)");
        }

        [Test]
        public void Materiais_salvos_do_Boss_usam_a_carapaca_e_nao_o_piso()
        {
            foreach (var path in new[]
            {
                "Assets/Resources/Materials/KharDun/Prop_boss_colosso_caranguejo_cosmico.mat",
                "Assets/Resources/Materials/KharDun/Mat_Boss_CosmicCrab_ObsidianCrystal.mat"
            })
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                Assert.IsNotNull(mat, path);
                Assert.IsFalse(KharDunCrabMaterials.UsesFloorRockTexture(mat), path);
                var alb = mat.GetTexture("_BaseMap");
                Assert.IsNotNull(alb, path);
                Assert.AreEqual("boss_colosso_caranguejo_cosmico_albedo", alb.name, path);
                Assert.IsNotNull(mat.GetTexture("_BumpMap"), path);
                Assert.IsNotNull(mat.GetTexture("_EmissionMap"), path);
            }
        }
    }
}
