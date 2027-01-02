using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Estado persistido em <see cref="PlayerPrefs"/> da rotacao ordenada de habilidades
    /// usada pelo Ataque Automatico, isolado por conta, personagem e classe efetiva.
    /// Controladores de combate podem observar <see cref="Version"/> para resetar cursores
    /// round-robin sem vazar inscricoes em eventos estaticos.
    /// </summary>
    public static class AutoAttackSkillRotationState
    {
        private static readonly Dictionary<string, AutoAttackSkillRotationConfig> Cache =
            new Dictionary<string, AutoAttackSkillRotationConfig>(StringComparer.Ordinal);

        /// <summary>Incrementado a cada <see cref="SaveFor"/> para invalidacao barata de cursores em runtime.</summary>
        public static int Version { get; private set; }

        /// <summary>Disparado apos salvar uma nova rotacao valida.</summary>
        public static event Action Changed;

        public static string ResolveKey(GameSession session, CombatUnitState unit)
        {
            string accountId = session?.ActiveAccountId;
            string unitId = unit?.UnitId;
            string classId = ClassSkillBarAndCooldownSystem.ResolveEffectiveClassId(unit);
            return AutoAttackSkillRotationConfig.BuildStorageKey(accountId, unitId, classId);
        }

        public static AutoAttackSkillRotationConfig GetFor(GameSession session, CombatUnitState unit)
        {
            string key = ResolveKey(session, unit);
            if (Cache.TryGetValue(key, out AutoAttackSkillRotationConfig cached) && cached != null)
                return cached;

            string raw = PlayerPrefs.GetString(key, string.Empty);
            AutoAttackSkillRotationConfig loaded = AutoAttackSkillRotationConfig.Deserialize(raw);
            Cache[key] = loaded;
            return loaded;
        }

        public static void SaveFor(GameSession session, CombatUnitState unit, AutoAttackSkillRotationConfig config)
        {
            string key = ResolveKey(session, unit);
            string serialized = config != null ? config.Serialize() : string.Empty;
            AutoAttackSkillRotationConfig sanitized = AutoAttackSkillRotationConfig.Deserialize(serialized);

            Cache[key] = sanitized;
            PlayerPrefs.SetString(key, serialized);
            PlayerPrefs.Save();

            Version++;
            Changed?.Invoke();
        }

        /// <summary>Limpa o cache em memoria e zera <see cref="Version"/> para testes isolados.</summary>
        public static void ResetCacheForTests()
        {
            Cache.Clear();
            Version = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => ResetCacheForTests();
    }
}
