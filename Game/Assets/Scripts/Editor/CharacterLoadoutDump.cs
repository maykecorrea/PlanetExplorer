using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Inventário dos personagens 3D jogáveis como o jogo os monta (modelo + loadout + encaixe real das armas no osso), para o pipeline
    /// de pose autorada no Blender. Escreve JSON (env CLD_OUT, padrão /var/tmp/hero_pose_authored/loadouts.json).
    /// Opcional: CLD_MAPFINGERS=1 mapeia antes os 30 dedos Humanoid em todos os modelos (HeroFingerMapper.MapAll).
    /// Batch: -executeMethod PlanetDiscover.Editor.CharacterLoadoutDump.Run
    /// </summary>
    public static class CharacterLoadoutDump
    {
        static string F(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);
        static string V(Vector3 v) => $"[{F(v.x)},{F(v.y)},{F(v.z)}]";
        static string Q(Quaternion q) => $"[{F(q.x)},{F(q.y)},{F(q.z)},{F(q.w)}]";
        static string S(string s) => s == null ? "null" : "\"" + s.Replace("\\", "/").Replace("\"", "'") + "\"";

        public static void Run()
        {
            int code = 0;
            string outPath = Environment.GetEnvironmentVariable("CLD_OUT") ?? "/var/tmp/hero_pose_authored/loadouts.json";
            var sb = new StringBuilder("[\n");
            try
            {
                if (Environment.GetEnvironmentVariable("CLD_MAPFINGERS") == "1") HeroFingerMapper.MapAll();
                bool first = true;
                foreach (var kv in CharacterActionProfileCatalog.AllProfiles.OrderBy(k => k.Key, StringComparer.Ordinal))
                {
                    var p = kv.Value;
                    if (string.IsNullOrEmpty(p.ModelResourcePath)) continue;
                    var prefab = Resources.Load<GameObject>(p.ModelResourcePath);
                    if (prefab == null) continue;
                    var go = UnityEngine.Object.Instantiate(prefab);
                    try
                    {
                        var animator = go.GetComponentInChildren<Animator>();
                        var wc = go.GetComponent<CharacterWeaponAttachmentController>() ?? go.AddComponent<CharacterWeaponAttachmentController>();
                        wc.ApplyLoadoutForProfile(p.ProfileId);
                        var pers = CharacterIdlePersonalityCatalog.Get(p.ProfileId);
                        int fingers = 0;
                        if (animator != null && animator.isHuman)
                            for (int b = (int)HumanBodyBones.LeftThumbProximal; b <= (int)HumanBodyBones.RightLittleDistal; b++)
                                if (animator.GetBoneTransform((HumanBodyBones)b) != null) fingers++;
                        if (!first) sb.Append(",\n"); first = false;
                        sb.Append("{\"id\":" + S(p.ProfileId) + ",\"name\":" + S(p.DisplayName) + ",\"model\":" + S(p.ModelResourcePath)
                                  + ",\"isHuman\":" + (animator != null && animator.isHuman ? "true" : "false") + ",\"fingers\":" + fingers
                                  + ",\"idleClip\":" + S(p.IdleClip) + ",\"persClip\":" + S(pers?.ClipName) + ",\"mood\":" + S(pers?.Mood)
                                  + ",\"bladeCarry\":" + S(pers?.BladeCarry.ToString()) + ",\"poleCarry\":" + S(pers?.PoleCarry.ToString()) + ",\"rifleCarry\":" + S(pers?.RifleCarry.ToString())
                                  + ",\"freeHandHip\":" + (pers != null && pers.FreeHandHip ? "true" : "false")
                                  + ",\"height\":" + F(animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head).position.y - go.transform.position.y : 0f)
                                  + ",\"weapons\":[");
                        bool fw = true;
                        foreach (var name in new[] { "EquippedWeapon_R", "EquippedWeapon_L", "EquippedShield_L" })
                        {
                            foreach (var t in go.GetComponentsInChildren<Transform>(true).Where(x => x.name == name))
                            {
                                var par = t.parent;
                                Vector3 ps = par.lossyScale;
                                Vector3 posM = Vector3.Scale(t.localPosition, ps);   // metros nos eixos do osso
                                Vector3 sclW = t.lossyScale;
                                string path = name == "EquippedWeapon_R" ? wc.ActiveRightModelPath : wc.ActiveLeftModelPath;
                                float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
                                foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
                                    if (mf.sharedMesh != null) foreach (var v in mf.sharedMesh.vertices) { float y = t.InverseTransformPoint(mf.transform.TransformPoint(v)).y; minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
                                if (!fw) sb.Append(','); fw = false;
                                sb.Append("{\"slot\":" + S(name) + ",\"path\":" + S(path) + ",\"bone\":" + S(par.name) + ",\"localPosM\":" + V(posM) + ",\"localRot\":" + Q(t.localRotation)
                                          + ",\"worldScale\":" + V(sclW) + ",\"family\":" + S(CharacterIdlePersonalityCatalog.ClassifyWeapon(path, (maxY - minY) * Mathf.Abs(sclW.y)).ToString())
                                          + ",\"lenM\":" + F((maxY - minY) * Mathf.Abs(sclW.y)) + ",\"minY\":" + F(minY) + ",\"maxY\":" + F(maxY) + "}");
                            }
                        }
                        sb.Append("]}");
                    }
                    finally { UnityEngine.Object.DestroyImmediate(go); }
                }
            }
            catch (Exception e) { Debug.LogError("[CLD] " + e); code = 1; }
            sb.Append("\n]\n");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            File.WriteAllText(outPath, sb.ToString());
            Debug.Log("[CLD] wrote " + outPath + " code=" + code);
            EditorApplication.Exit(code);
        }
    }
}
