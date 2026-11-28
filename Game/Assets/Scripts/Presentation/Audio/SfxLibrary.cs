using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation.Audio
{
    /// <summary>
    /// Biblioteca de SFX de combate/mundo do Planet Discover (gerados em /workspace/pd_sfx, ver manifest.csv).
    /// Arquivos em Resources/Audio/SFX/&lt;categoria&gt;/sfx_&lt;categoria&gt;_&lt;nome&gt;_NN.wav (NN = 01, 02...).
    /// Categorias: hero, weapons, monsters, boss, skills, status, world, ui.
    /// Os 15 GameSfxKind continuam no GameAudioManager (Resources/Audio/SFX/sfx_&lt;kind&gt;.wav).
    /// Só resolve e toca; quem decide QUANDO tocar são os eventos do KharDunWorldCombatController.
    /// </summary>
    public static class SfxLibrary
    {
        public const int MaxVariants = 8;
        private static readonly Dictionary<string, AudioClip[]> Cache = new Dictionary<string, AudioClip[]>();
        private static readonly Dictionary<string, int> LastPick = new Dictionary<string, int>();

        /// <summary>Todas as variações existentes (vazio se não houver arquivo).</summary>
        public static AudioClip[] GetVariants(string category, string name)
        {
            string key = category + "/" + name;
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var list = new List<AudioClip>();
            for (int i = 1; i <= MaxVariants; i++)
            {
                var clip = Resources.Load<AudioClip>("Audio/SFX/" + category + "/sfx_" + category + "_" + name + "_" + i.ToString("00"));
                if (clip == null) break;
                list.Add(clip);
            }
            var arr = list.ToArray();
            Cache[key] = arr;
            return arr;
        }

        public static bool Exists(string category, string name) => GetVariants(category, name).Length > 0;

        /// <summary>Sorteia uma variação sem repetir a última (golpes frequentes não soam iguais).</summary>
        public static AudioClip Pick(string category, string name)
        {
            var v = GetVariants(category, name);
            if (v.Length == 0) return null;
            if (v.Length == 1) return v[0];
            string key = category + "/" + name;
            LastPick.TryGetValue(key, out int last);
            int idx = Random.Range(0, v.Length - 1);
            if (idx >= last) idx++;
            LastPick[key] = idx;
            return v[idx];
        }

        /// <summary>One-shot 3D na posição (spatial 0 = 2D). Volume já multiplicado pelo SfxVolume das opções.</summary>
        public static AudioSource PlayAt(string category, string name, Vector3 pos, float volume = 1f, float pitchJitter = 0.04f, float spatial = 0.85f)
        {
            if (!Application.isPlaying) return null;
            var clip = Pick(category, name);
            if (clip == null) return null;
            float vol = Mathf.Clamp01(GameSettingsManager.SfxVolume * volume);
            if (vol <= 0.001f) return null;
            var go = new GameObject("SFX_" + name);
            go.transform.position = pos;
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.clip = clip;
            src.volume = vol;
            src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            src.spatialBlend = spatial;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 4f;
            src.maxDistance = 45f;
            src.dopplerLevel = 0f;
            src.Play();
            Object.Destroy(go, clip.length / Mathf.Max(0.5f, src.pitch) + 0.1f);
            return src;
        }

        public static AudioSource Play2D(string category, string name, float volume = 1f) =>
            PlayAt(category, name, Camera.main != null ? Camera.main.transform.position : Vector3.zero, volume, 0f, 0f);

        /// <summary>Toca o primeiro nome que existir (ex.: line_fire, senão impact_fire).</summary>
        public static AudioSource PlayFirstAt(string category, string[] names, Vector3 pos, float volume = 1f)
        {
            for (int i = 0; i < names.Length; i++)
                if (Exists(category, names[i])) return PlayAt(category, names[i], pos, volume);
            return null;
        }

        /// <summary>Loop preso a um Transform (projétil em voo, feixe, orbe, fogueira, ambiente). Quem chama para/destrói.</summary>
        public static AudioSource PlayLoop(string category, string name, Transform parent, float volume = 1f, float spatial = 1f)
        {
            if (!Application.isPlaying || parent == null) return null;
            var clip = Pick(category, name);
            if (clip == null) return null;
            var go = new GameObject("SFXLoop_" + name);
            go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.volume = Mathf.Clamp01(GameSettingsManager.SfxVolume * volume);
            src.spatialBlend = spatial;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 3f;
            src.maxDistance = 35f;
            src.dopplerLevel = 0f;
            src.time = Random.Range(0f, clip.length * 0.9f);
            src.Play();
            return src;
        }

        // ===== resolução de nomes (iguais ao manifest.csv) =====

        public static string ElementKey(ElementType e)
        {
            switch (e)
            {
                case ElementType.Fire: return "fire";
                case ElementType.Water: return "water";
                case ElementType.Lightning: return "lightning";
                case ElementType.Cosmic: return "cosmic";
                case ElementType.Ice: return "ice";
                case ElementType.Earth: return "earth";
                case ElementType.Light: return "light";
                case ElementType.Dark: return "dark";
                default: return "physical"; // Physical e Wind (nenhuma skill usa Wind hoje)
            }
        }

        /// <summary>Nomes candidatos do impacto (categoria "skills") por tipo de entrega, do mais específico ao genérico.</summary>
        public static string[] ImpactNames(SkillDeliveryType t, ElementType e)
        {
            string el = ElementKey(e);
            switch (t)
            {
                case SkillDeliveryType.AreaAtTarget:
                case SkillDeliveryType.AreaAroundSelf:
                case SkillDeliveryType.GroundTarget:
                    return new[] { "area_" + el, "impact_" + el };
                case SkillDeliveryType.LineBeam:
                    return new[] { "line_" + el, "impact_" + el };
                case SkillDeliveryType.Cone:
                    return new[] { "cone_" + el, "impact_" + el };
                default:
                    return new[] { "impact_" + el };
            }
        }

        public static string CastName(ElementType e) => "cast_" + ElementKey(e);
        public static string ProjectileLoopName(ElementType e) => "projectile_loop_" + ElementKey(e);
        public static string StatusApplyName(StatusEffectType s) => s.ToString().ToLowerInvariant() + "_apply";

        /// <summary>Prefixo da arma em "weapons": {key}_swing_golpe{1..3} (rifle: {key}_shot_golpe{n}) e {key}_hit.</summary>
        public static string WeaponKey(WeaponMotionStyle s)
        {
            switch (s)
            {
                case WeaponMotionStyle.UnarmedOrFist: return "fist";
                case WeaponMotionStyle.SwordAndShield: return "sword_shield";
                case WeaponMotionStyle.TwoHandHeavy: return "heavy";
                case WeaponMotionStyle.RangedRifleOrBow: return "rifle";
                case WeaponMotionStyle.DualFansOrChakram: return "fans";
                case WeaponMotionStyle.ArcaneStaffOrOrb: return "staff";
                case WeaponMotionStyle.TridentOrPolearm: return "polearm";
                default: return "blade";
            }
        }

        public static string WeaponSwingName(WeaponMotionStyle s, int comboStep) =>
            WeaponKey(s) + (s == WeaponMotionStyle.RangedRifleOrBow ? "_shot_golpe" : "_swing_golpe") + (Mathf.Clamp(comboStep, 0, 2) + 1);

        /// <summary>Prefixo do monstro em "monsters" pelo SpeciesId (null = sem som próprio).</summary>
        public static string MonsterKey(string speciesId)
        {
            switch (speciesId)
            {
                case "khardun_scout_weak": return "scout_weak";
                case "khardun_scout_strong": return "scout_strong";
                case "monster_colosso_pedra_general": return "colosso_pedra";
                default: return null;
            }
        }
    }
}
