using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetDiscover.Presentation;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Rodada "guarda": parado em guarda, parada da corrida e transição parado → corrida → sprint → parada → parado,
    /// pelo HeroAnimationController real (perfil do catálogo), com a correção de rumo do tronco desligada (antes) e ligada
    /// (depois); e NPCs do catálogo que usavam o andar/corrida tortos do pack Sword &amp; Shield.
    /// </summary>
    public static partial class HeroRunCollisionAudit
    {
        private const float SDt = 1f / 30f;

        private static HeroAnimationController SpawnProfiled(string profileId, bool combat, out GameObject go)
        {
            var prof = CharacterActionProfileCatalog.GetProfile(profileId);
            var prefab = Resources.Load<GameObject>(prof.ModelResourcePath);
            go = null;
            if (prefab == null) return null;
            go = UnityEngine.Object.Instantiate(prefab);
            go.name = "RunCol_" + profileId;
            HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
            bool female = prof.ModelResourcePath.IndexOf("Female", StringComparison.OrdinalIgnoreCase) >= 0;
            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, female ? 1.72f : 1.86f);
            var anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
            anim.LoadAllClipsFromResources();
            anim.ApplyProfile(profileId, combatStance: combat);
            return anim;
        }

        private static void HipChest(Animator a, out float hip, out float chest)
        {
            Transform root = a.transform; Vector3 up = Vector3.up;
            Vector3 hf = Vector3.Cross(Vector3.ProjectOnPlane(a.GetBoneTransform(HumanBodyBones.RightUpperLeg).position - a.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position, up), up);
            Vector3 cf = Vector3.Cross(Vector3.ProjectOnPlane(a.GetBoneTransform(HumanBodyBones.RightUpperArm).position - a.GetBoneTransform(HumanBodyBones.LeftUpperArm).position, up), up);
            hip = Vector3.SignedAngle(root.forward, hf, up);
            chest = Vector3.SignedAngle(root.forward, cf, up);
        }

        private static void PlaceFrontCam(Camera cam, Transform t, Vector3 focus, string view)
        {
            Vector3 c = focus + Vector3.up * 1.0f;
            Vector3 off = view == "frente" ? t.forward * 4.2f + Vector3.up * 0.35f
                : view == "lado" ? t.right * 4.2f + Vector3.up * 0.35f
                : Vector3.up * 5.2f + t.forward * 0.001f;
            cam.transform.position = c + off;
            cam.transform.LookAt(c, view == "topo" ? t.forward : Vector3.up);
        }

        private static void RunStanceAudit(string root)
        {
            string depois = Path.Combine(root, "depois"), antes = Path.Combine(root, "antes");
            Directory.CreateDirectory(depois); Directory.CreateDirectory(antes);
            var scene = EditorSceneManager.OpenScene(Scenes[0], OpenSceneMode.Single);
            var main = Camera.main; if (main != null) main.enabled = false;
            var spawn = GameObject.Find("Socket_PlayerSpawn");
            Vector3 p0 = spawn != null ? spawn.transform.position : Vector3.zero;
            if (Physics.Raycast(p0 + Vector3.up * 30f, Vector3.down, out var hit, 80f, SolidWorldPropColliders.GroundPickLayerMask, QueryTriggerInteraction.Ignore)) p0 = hit.point;
            var cam = MakeCam(out var camGo);
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) ps.gameObject.SetActive(false);
            foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) smr.enabled = false;
            var csv = new StringBuilder("fase,personagem,estado,clip,quadrilMedio,troncoMedio,quadrilMaxAbs,troncoMaxAbs,correcaoMedia\n");
            try
            {
                // ---------- 1) guarda parada e parada da corrida (Kael e Aelira), antes/depois
                var cases = new (string tag, string pid, bool combat)[]
                {
                    ("kael_guarda_exploracao", "hero_prince_anu", false), ("kael_guarda_combate", "hero_prince_anu", true),
                    ("aelira_guarda_exploracao", "hero_princess_anu", false), ("aelira_guarda_combate", "hero_princess_anu", true),
                };
                foreach (bool on in new[] { false, true })
                {
                    HeroAnimationController.StanceYawCorrectionGlobalEnabled = on;
                    string fase = on ? "depois" : "antes";
                    foreach (var cs in cases)
                    {
                        var anim = SpawnProfiled(cs.pid, cs.combat, out var go);
                        if (anim == null) { csv.AppendLine($"{fase},{cs.tag},FALTANDO"); continue; }
                        go.transform.SetPositionAndRotation(p0, Quaternion.Euler(0f, GameCamYaw + 180f + 30f, 0f));
                        var a = anim.UnityAnimator;
                        float h = 0, c = 0, hm = 0, cm = 0, corr = 0; int n = 60;
                        for (int i = 0; i < n; i++)
                        {
                            anim.EvaluateGraphStepForBatch(SDt);
                            HipChest(a, out float hi, out float ci);
                            h += hi / n; c += ci / n; hm = Mathf.Max(hm, Mathf.Abs(hi)); cm = Mathf.Max(cm, Mathf.Abs(ci)); corr += anim.LastStanceYawCorrectionDeg / n;
                        }
                        string clip = HeroAnimationController.GetResourceNameOfClip(anim.GetLoadedClip(HeroMotionState.IdleOrStop));
                        csv.AppendLine($"{fase},{cs.tag},guarda,\"{clip}\",{Inv(h)},{Inv(c)},{Inv(hm)},{Inv(cm)},{Inv(corr)}");
                        var tiles = new List<Texture2D>();
                        PlaceGameCam(cam, p0, 6f); tiles.Add(Grab(cam, 480, 480));
                        foreach (var v in new[] { "frente", "lado", "topo" }) { PlaceFrontCam(cam, go.transform, p0, v); tiles.Add(Grab(cam, 480, 480)); }
                        SaveSheet(tiles, 4, Path.Combine(on ? depois : antes, $"guarda_{cs.tag}.png"));

                        // parada da corrida (RunStopClip) no mesmo personagem
                        var stop = HeroAnimationController.LoadClipByResourceName(CharacterActionProfileCatalog.GetProfile(cs.pid).RunStopClip);
                        if (!cs.combat && stop != null)
                        {
                            anim.PlaySpecificClip(stop, instant: true);
                            int sn = Mathf.Max(6, Mathf.FloorToInt(stop.length / SDt) - 1);
                            h = c = hm = cm = corr = 0;
                            var stiles = new List<Texture2D>();
                            for (int i = 0; i < sn; i++)
                            {
                                anim.EvaluateGraphStepForBatch(SDt);
                                HipChest(a, out float hi, out float ci);
                                h += hi / sn; c += ci / sn; hm = Mathf.Max(hm, Mathf.Abs(hi)); cm = Mathf.Max(cm, Mathf.Abs(ci)); corr += anim.LastStanceYawCorrectionDeg / sn;
                                if (i % Mathf.Max(1, sn / 6) == 0 && stiles.Count < 6) { PlaceFrontCam(cam, go.transform, p0, "frente"); stiles.Add(Grab(cam, 400, 400)); }
                            }
                            csv.AppendLine($"{fase},{cs.tag.Split('_')[0]},parada,\"{stop.name}\",{Inv(h)},{Inv(c)},{Inv(hm)},{Inv(cm)},{Inv(corr)}");
                            SaveSheet(stiles, 6, Path.Combine(on ? depois : antes, $"parada_{cs.tag.Split('_')[0]}.png"));
                        }
                        UnityEngine.Object.DestroyImmediate(go);
                    }

                    // ---------- 2) transição parado → corrida → sprint → parada → parado (andando de verdade)
                    foreach (var (tag, pid) in new[] { ("kael", "hero_prince_anu"), ("aelira", "hero_princess_anu") })
                    {
                        var anim = SpawnProfiled(pid, false, out var go);
                        if (anim == null) continue;
                        var a = anim.UnityAnimator;
                        Quaternion rot = Quaternion.Euler(0f, GameCamYaw + 90f, 0f);
                        Vector3 pos = p0 - (rot * Vector3.forward) * 9f;
                        go.transform.SetPositionAndRotation(pos, rot);
                        var tiles = new List<Texture2D>();
                        var seg = new StringBuilder();
                        int total = 150; // 5 s
                        string lastState = "";
                        float maxChest = 0f; string maxAt = "";
                        for (int f = 0; f < total; f++)
                        {
                            float t = f * SDt;
                            float speed; bool sprint = false; string phase;
                            if (t < 0.8f) { speed = 0f; phase = "parado"; }
                            else if (t < 2.0f) { speed = 7f; phase = "corrida"; }
                            else if (t < 3.2f) { speed = 7f * 1.38f; sprint = true; phase = "sprint"; }
                            else { speed = 0f; phase = "parada"; }
                            anim.SetExplorationLocomotion(speed > 0f ? 1f : 0f, sprint, 0f, SDt, speed);
                            pos += go.transform.forward * speed * SDt;
                            go.transform.position = pos;
                            anim.EvaluateGraphStepForBatch(SDt);
                            HipChest(a, out float hi, out float ci);
                            if (Mathf.Abs(ci) > maxChest) { maxChest = Mathf.Abs(ci); maxAt = $"{phase} t={t:0.00}s"; }
                            string st = anim.CurrentState.ToString();
                            if (st != lastState) { seg.Append($" {t:0.00}s:{st}"); lastState = st; }
                            csv.AppendLine($"{fase},{tag},trans_{phase}_{t:0.00},{st},{Inv(hi)},{Inv(ci)},,,{Inv(anim.LastStanceYawCorrectionDeg)}");
                            if (f % 12 == 6 && tiles.Count < 12) { PlaceGameCam(cam, pos, 6.5f); tiles.Add(Grab(cam, 380, 380)); }
                        }
                        csv.AppendLine($"#{fase},{tag},estados:{seg},troncoMaxAbs={Inv(maxChest)} em {maxAt},sprintClip={HeroAnimationController.GetResourceNameOfClip(anim.GetLoadedClip(HeroMotionState.SprintForward))},runClip={HeroAnimationController.GetResourceNameOfClip(anim.GetLoadedClip(HeroMotionState.RunForward))}");
                        SaveSheet(tiles, 6, Path.Combine(on ? depois : antes, $"transicao_parado_corrida_sprint_{tag}.png"));
                        UnityEngine.Object.DestroyImmediate(go);
                    }
                }
                HeroAnimationController.StanceYawCorrectionGlobalEnabled = true;

                // ---------- 3) NPCs do catálogo que usavam "sword and shield run/walk": antes (clip antigo cru) x depois (perfil atual)
                var npcs = new (string pid, string oldRun)[]
                {
                    ("paladina_solar", "Sword_and_Shield_Pack_sword and shield run"),
                    ("inquisidor_psionico", "Sword_and_Shield_Pack_sword and shield run (2)"),
                    ("vanguarda", "Sword_and_Shield_Pack_sword and shield run"),
                    ("ronin_cristal", "Sword_and_Shield_Pack_sword and shield run (2)"),
                    ("nucleo_primordial", "Sword_and_Shield_Pack_sword and shield run"),
                };
                var antesTiles = new List<Texture2D>(); var depoisTiles = new List<Texture2D>();
                foreach (var npc in npcs)
                {
                    var anim = SpawnProfiled(npc.pid, false, out var go);
                    if (anim == null) { csv.AppendLine($"npc,{npc.pid},FALTANDO_MODELO"); continue; }
                    go.transform.SetPositionAndRotation(p0, Quaternion.Euler(0f, GameCamYaw + 90f, 0f));
                    var a = anim.UnityAnimator;
                    var old = Clip(npc.oldRun);
                    if (old == null) { UnityEngine.Object.DestroyImmediate(go); continue; }
                    float h = 0, c = 0; int n = 24;
                    for (int i = 0; i < n; i++) { SamplePose(a, old, old.length * i / n); HipChest(a, out float hi, out float ci); h += hi / n; c += ci / n; }
                    SamplePose(a, old, old.length * 0.3f);
                    PlaceGameCam(cam, p0, 6f); antesTiles.Add(Grab(cam, 380, 380));
                    csv.AppendLine($"antes,{npc.pid},corrida,\"{npc.oldRun}\",{Inv(h)},{Inv(c)},,,");
                    h = c = 0;
                    for (int i = 0; i < 45; i++)
                    {
                        anim.SetExplorationLocomotion(1f, false, 0f, SDt, 7f);
                        anim.EvaluateGraphStepForBatch(SDt);
                        if (i >= 21) { HipChest(a, out float hi, out float ci); h += hi / 24; c += ci / 24; }
                    }
                    PlaceGameCam(cam, p0, 6f); depoisTiles.Add(Grab(cam, 380, 380));
                    var prof = CharacterActionProfileCatalog.GetProfile(npc.pid);
                    csv.AppendLine($"depois,{npc.pid},corrida,\"{prof.RunClip}\",{Inv(h)},{Inv(c)},,,");
                    // guarda/parado do NPC (correção ligada)
                    UnityEngine.Object.DestroyImmediate(go);
                    anim = SpawnProfiled(npc.pid, false, out go);
                    go.transform.SetPositionAndRotation(p0, Quaternion.Euler(0f, GameCamYaw + 90f, 0f));
                    a = anim.UnityAnimator; h = c = 0;
                    for (int i = 0; i < 40; i++) { anim.EvaluateGraphStepForBatch(SDt); if (i >= 16) { HipChest(a, out float hi, out float ci); h += hi / 24; c += ci / 24; } }
                    csv.AppendLine($"depois,{npc.pid},parado,\"{prof.IdleClip}\",{Inv(h)},{Inv(c)},,,{Inv(anim.LastStanceYawCorrectionDeg)}");
                    UnityEngine.Object.DestroyImmediate(go);
                }
                SaveSheet(antesTiles, 5, Path.Combine(antes, "npcs_corrida.png"));
                SaveSheet(depoisTiles, 5, Path.Combine(depois, "npcs_corrida.png"));

                // ---------- 4) varredura do catálogo inteiro: idle e guarda de combate de cada personagem, antes x depois
                var idleCsv = new StringBuilder("perfil,estado,clip,quadrilAntes,troncoAntes,quadrilDepois,troncoDepois,corrigido\n");
                var tA = new List<Texture2D>(); var tD = new List<Texture2D>(); var labels = new StringBuilder();
                foreach (var kv in CharacterActionProfileCatalog.AllProfiles)
                foreach (bool combat in new[] { false, true })
                {
                    if (combat && kv.Value.CombatIdleClip == kv.Value.IdleClip) continue;
                    float[] hc = new float[4];
                    for (int pass = 0; pass < 2; pass++)
                    {
                        HeroAnimationController.StanceYawCorrectionGlobalEnabled = pass == 1;
                        var anim = SpawnProfiled(kv.Key, combat, out var go);
                        if (anim == null || anim.UnityAnimator == null || !anim.UnityAnimator.isHuman) { if (go) UnityEngine.Object.DestroyImmediate(go); hc = null; break; }
                        go.transform.SetPositionAndRotation(p0, Quaternion.Euler(0f, GameCamYaw + 180f + 30f, 0f));
                        var a = anim.UnityAnimator; float h = 0, c = 0; int n = 45;
                        for (int i = 0; i < n; i++) { anim.EvaluateGraphStepForBatch(SDt); HipChest(a, out float hi, out float ci); h += hi / n; c += ci / n; }
                        hc[pass * 2] = h; hc[pass * 2 + 1] = c;
                        bool flagged = Mathf.Abs(hc[0]) >= 8f || Mathf.Abs(hc[1]) >= 8f;
                        if (flagged && tA.Count < 20)
                        {
                            PlaceFrontCam(cam, go.transform, p0, "frente");
                            (pass == 0 ? tA : tD).Add(Grab(cam, 300, 300));
                        }
                        UnityEngine.Object.DestroyImmediate(go);
                    }
                    HeroAnimationController.StanceYawCorrectionGlobalEnabled = true;
                    if (hc == null) { idleCsv.AppendLine($"{kv.Key},{(combat ? "combate" : "parado")},SEM_MODELO_HUMANOIDE"); continue; }
                    string clip = combat ? kv.Value.CombatIdleClip : kv.Value.IdleClip;
                    bool fix = Mathf.Abs(hc[0]) >= 8f || Mathf.Abs(hc[1]) >= 8f;
                    if (fix) labels.AppendLine($"{tA.Count}: {kv.Key} {(combat ? "combate" : "parado")} {clip}");
                    idleCsv.AppendLine($"{kv.Key},{(combat ? "combate" : "parado")},\"{clip}\",{Inv(hc[0])},{Inv(hc[1])},{Inv(hc[2])},{Inv(hc[3])},{(fix ? 1 : 0)}");
                }
                File.WriteAllText(Path.Combine(depois, "idles_catalogo.csv"), idleCsv.ToString());
                File.WriteAllText(Path.Combine(depois, "idles_catalogo_folha_legenda.txt"), "quadro (ordem na folha, de 1): perfil estado clip\n" + labels);
                SaveSheet(tA, 5, Path.Combine(antes, "idles_catalogo_frente.png"));
                SaveSheet(tD, 5, Path.Combine(depois, "idles_catalogo_frente.png"));
            }
            finally
            {
                HeroAnimationController.StanceYawCorrectionGlobalEnabled = true;
                File.WriteAllText(Path.Combine(depois, "guarda_parada_transicao.csv"), csv.ToString());
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }
    }
}
