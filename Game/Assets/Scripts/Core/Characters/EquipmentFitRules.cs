using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Characters
{
    /// <summary>
    /// Posicionamento calculado de uma peça RÍGIDA presa a um osso (ombreira, braçadeira, coroa...).
    /// Tudo em metros/frações relativas ao osso e aos bounds da malha — nada de número mágico por item.
    /// </summary>
    public readonly struct RigidSocketPlacement
    {
        public readonly float AlongBone;     // 0 = cabeça do osso, 1 = junta filha
        public readonly float UpOffset;      // metros em Y de mundo (para cima)
        public readonly float OutwardOffset; // metros para fora do centro do corpo (lateral)
        public readonly float UniformScale;  // multiplicador sobre a escala compensada do osso

        public RigidSocketPlacement(float along, float up, float outward, float scale)
        {
            AlongBone = along;
            UpOffset = up;
            OutwardOffset = outward;
            UniformScale = scale;
        }
    }

    /// <summary>
    /// Regras puras (sem UnityEngine) do encaixe de equipamento modular no esqueleto do personagem:
    /// nome canônico de osso para qualquer rig (Mixamo, Unity Humanoid, Unreal, Biped, Blender/Rigify),
    /// cadeia de fallback por slot, osso filho para medir comprimento e encaixe rígido por bounds.
    /// </summary>
    public static class EquipmentFitRules
    {
        public const float MinRigidScale = 0.55f;
        public const float MaxRigidScale = 1.80f;

        private static readonly Dictionary<string, string> Aliases = BuildAliases();

        private static readonly Dictionary<string, string> ChildBone = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Hips", "Spine" }, { "Spine", "Spine1" }, { "Spine1", "Spine2" }, { "Spine2", "Neck" },
            { "Neck", "Head" }, { "Head", "HeadTop_End" },
            { "LeftShoulder", "LeftArm" }, { "LeftArm", "LeftForeArm" }, { "LeftForeArm", "LeftHand" }, { "LeftHand", "LeftHandMiddle1" },
            { "RightShoulder", "RightArm" }, { "RightArm", "RightForeArm" }, { "RightForeArm", "RightHand" }, { "RightHand", "RightHandMiddle1" },
            { "LeftUpLeg", "LeftLeg" }, { "LeftLeg", "LeftFoot" }, { "LeftFoot", "LeftToeBase" }, { "LeftToeBase", "LeftToe_End" },
            { "RightUpLeg", "RightLeg" }, { "RightLeg", "RightFoot" }, { "RightFoot", "RightToeBase" }, { "RightToeBase", "RightToe_End" },
        };

        /// <summary>
        /// Nome canônico (Mixamo curto) de um osso de qualquer rig. Ex.: "mixamorig:Spine2", "spine_03", "Chest",
        /// "Bip01 Spine2", "UpperChest" -> "Spine2"; "clavicle_l", "shoulder.L" -> "LeftShoulder"; "upperarm_r" -> "RightArm".
        /// Nomes desconhecidos voltam só normalizados (sem prefixo).
        /// </summary>
        public static string CanonicalBoneName(string rawName)
        {
            string clean = AvatarCoverageRules.NormalizeBoneName(rawName);
            if (string.IsNullOrEmpty(clean)) return "";
            string key = AliasKey(clean);
            return Aliases.TryGetValue(key, out var canon) ? canon : clean;
        }

        /// <summary>Junta filha usada para medir o comprimento do osso (ex.: LeftShoulder -> LeftArm).</summary>
        public static string GetChildBoneName(string canonicalBone)
        {
            if (string.IsNullOrEmpty(canonicalBone)) return null;
            return ChildBone.TryGetValue(canonicalBone, out var c) ? c : null;
        }

        /// <summary>Ossos tentados em ordem quando o socket principal do slot não existe no rig.</summary>
        public static string[] GetSocketFallbackChain(EquipmentSlot slot, bool mirrored)
        {
            string s = mirrored ? "Right" : "Left";
            switch (slot)
            {
                case EquipmentSlot.Armor: return new[] { "Spine2", "Spine1", "Spine", "Hips" };
                case EquipmentSlot.Headpiece: return new[] { "Head", "Neck", "Spine2" };
                case EquipmentSlot.Shoulder: return new[] { s + "Shoulder", s + "Arm", "Spine2" };
                case EquipmentSlot.Arm: return new[] { s + "Arm", s + "Shoulder", "Spine2" };
                case EquipmentSlot.Forearm: return new[] { s + "ForeArm", s + "Arm" };
                case EquipmentSlot.Gloves: return new[] { s + "Hand", s + "ForeArm" };
                case EquipmentSlot.LegShinKnee: return new[] { s + "Leg", s + "UpLeg", "Hips" };
                case EquipmentSlot.Feet: return new[] { s + "Foot", s + "Leg" };
                default: return new[] { "Hips" };
            }
        }

        /// <summary>
        /// Encaixe rígido por slot calculado a partir do comprimento real do osso (metros, já com a escala do corpo)
        /// e do tamanho da malha (metros, bounds em mundo na escala 1). A largura alvo é anatômica e proporcional ao osso,
        /// então funciona igual para corpos masculinos/femininos e presets M01..F07.
        /// </summary>
        public static RigidSocketPlacement ComputeRigidPlacement(EquipmentSlot slot, float boneLengthMeters, float meshSizeX, float meshSizeY, float meshSizeZ)
        {
            float bone = boneLengthMeters > 0.01f ? boneLengthMeters : 0.12f;
            float meshWidth = Math.Max(0.005f, Math.Max(meshSizeX, meshSizeZ));
            float meshHeight = Math.Max(0.005f, meshSizeY);

            float along, up = 0f, outward = 0f, targetWidth;
            switch (slot)
            {
                case EquipmentSlot.Shoulder:
                    // Ombreira assenta na junta do ombro (fim da clavícula), cobrindo o deltoide e levemente acima dele.
                    along = 1.0f;
                    targetWidth = bone * 1.05f;
                    up = meshHeight * 0.18f;
                    outward = bone * 0.10f;
                    break;
                case EquipmentSlot.Headpiece:
                    // Coroas/diademas/visores: sobre o crânio (comprimento do osso Head ~ altura do crânio).
                    along = 0.55f;
                    targetWidth = bone * 0.95f;
                    break;
                case EquipmentSlot.Arm:
                    along = 0.45f; targetWidth = bone * 0.40f; outward = bone * 0.03f; break;
                case EquipmentSlot.Forearm:
                    along = 0.55f; targetWidth = bone * 0.36f; outward = bone * 0.02f; break;
                case EquipmentSlot.LegShinKnee:
                    along = 0.30f; targetWidth = bone * 0.32f; break;
                case EquipmentSlot.Feet:
                    along = 0.0f; targetWidth = bone * 0.70f; break;
                case EquipmentSlot.Armor:
                    along = 0.5f; targetWidth = bone * 2.6f; break;
                default:
                    return new RigidSocketPlacement(0f, 0f, 0f, 1f);
            }

            float scale = Clamp(targetWidth / meshWidth, MinRigidScale, MaxRigidScale);
            return new RigidSocketPlacement(along, up * scale, outward, scale);
        }

        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);

        private static string AliasKey(string s)
        {
            var chars = new char[s.Length];
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == ' ' || c == '_' || c == '-' || c == '.') continue;
                chars[n++] = char.ToLowerInvariant(c);
            }
            string k = new string(chars, 0, n);
            if (k.StartsWith("bip01", StringComparison.Ordinal)) k = k.Substring(5);
            else if (k.StartsWith("bip001", StringComparison.Ordinal)) k = k.Substring(6);
            else if (k.StartsWith("def", StringComparison.Ordinal) && k.Length > 4) k = k.Substring(3); // Rigify DEF-
            return k;
        }

        private static Dictionary<string, string> BuildAliases()
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            void Map(string canon, params string[] names)
            {
                d[AliasKey(canon)] = canon;
                foreach (var n in names) d[AliasKey(n)] = canon;
            }
            Map("Hips", "pelvis", "hip", "root_hips", "Bip01 Pelvis");
            Map("Spine", "spine_01", "lowerback", "Bip01 Spine");
            Map("Spine1", "spine_02", "abdomen", "Bip01 Spine1");
            Map("Spine2", "spine_03", "chest", "upperchest", "upper_chest", "Spine3", "Bip01 Spine2", "thorax");
            Map("Neck", "neck_01", "Bip01 Neck");
            Map("Head", "Bip01 Head");
            foreach (var side in new[] { ("Left", "l", "L"), ("Right", "r", "R") })
            {
                string S = side.Item1, s = side.Item2, U = side.Item3;
                Map(S + "Shoulder", "clavicle_" + s, U + "_Clavicle", "Bip01 " + U + " Clavicle", "shoulder." + U, S + "Clavicle");
                Map(S + "Arm", "upperarm_" + s, "upper_arm." + U, U + "_UpperArm", "Bip01 " + U + " UpperArm", S + "UpperArm");
                Map(S + "ForeArm", "lowerarm_" + s, "forearm." + U, U + "_Forearm", "Bip01 " + U + " Forearm", S + "LowerArm");
                Map(S + "Hand", "hand_" + s, "hand." + U, U + "_Hand", "Bip01 " + U + " Hand");
                Map(S + "UpLeg", "thigh_" + s, "thigh." + U, U + "_Thigh", "Bip01 " + U + " Thigh", S + "UpperLeg");
                Map(S + "Leg", "calf_" + s, "shin." + U, U + "_Calf", "Bip01 " + U + " Calf", S + "LowerLeg");
                Map(S + "Foot", "foot_" + s, "foot." + U, U + "_Foot", "Bip01 " + U + " Foot");
                Map(S + "ToeBase", "ball_" + s, "toe." + U, U + "_Toe0", "Bip01 " + U + " Toe0", S + "Toes");
            }
            return d;
        }
    }
}
