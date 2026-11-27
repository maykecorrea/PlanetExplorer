using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Resolvedor central com cache de ícones únicos 256×256 de Habilidades (169+ ícones em Resources/Textures/UI/Skills/)
    /// compartilhado entre o HUD de Combate UGUI (GameHUDController), o HUD FFXI UI Toolkit (FFXICombatAndAdminPanels),
    /// a Árvore de Habilidades e os Colares de Skills (SplitCharacterModalPanel).
    /// </summary>
    public static class CombatSkillIconResolver
    {
        private static readonly Dictionary<string, Texture2D> Cache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        public static Texture2D Resolve(string skillIdOrActionKey, string arcanaFallback = null, string legendaryFallback = null)
        {
            string cacheKey = $"{skillIdOrActionKey}|{arcanaFallback}|{legendaryFallback}";
            if (Cache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            Texture2D tex = null;

            // 1. Caminho canônico único (169+ ícones 256×256 + aliases do Herdeiro de ANU, Weapon Skills & Ações Táticas)
            if (!string.IsNullOrEmpty(skillIdOrActionKey))
            {
                string resolvedKey = ClassSkillBarAndCooldownSystem.ResolveIconKey(skillIdOrActionKey);
                string uniquePath = SkillTreeSystem.ResolveUniqueSkillThumbnailPath(
                    resolvedKey, arcanaFallback, legendaryFallback);
                if (!string.IsNullOrEmpty(uniquePath))
                    tex = Resources.Load<Texture2D>(uniquePath);

                // 2. Nó na Árvore de Habilidades (caso o nó tenha um path explícito diferente)
                if (tex == null)
                {
                    var node = SkillTreeSystem.GetNode(skillIdOrActionKey) ?? SkillTreeSystem.GetNode(resolvedKey);
                    if (node != null && !string.IsNullOrEmpty(node.ThumbnailResourcePath))
                        tex = Resources.Load<Texture2D>(node.ThumbnailResourcePath);
                }

                // 3. Fallback direto por nome em Resources/Textures/UI/Skills/
                if (tex == null)
                    tex = Resources.Load<Texture2D>($"Textures/UI/Skills/{resolvedKey}");
                if (tex == null && !string.Equals(resolvedKey, skillIdOrActionKey, StringComparison.OrdinalIgnoreCase))
                    tex = Resources.Load<Texture2D>($"Textures/UI/Skills/{skillIdOrActionKey}");
            }

            // 4. Fallbacks de classe Arcana ou Herói Lendário
            if (tex == null && !string.IsNullOrEmpty(arcanaFallback))
                tex = Resources.Load<Texture2D>(SkillTreeSystem.ResolveArcanaThumbnailPath(arcanaFallback));
            if (tex == null && !string.IsNullOrEmpty(legendaryFallback))
                tex = Resources.Load<Texture2D>(SkillTreeSystem.ResolveLegendaryThumbnailPath(legendaryFallback));

            // 5. Fallback garantido (nunca retorna nulo em botão de combate)
            if (tex == null)
                tex = Resources.Load<Texture2D>("Textures/UI/Skills/skill_basic_strike");

            Cache[cacheKey] = tex;
            return tex;
        }

        public static Texture2D ResolveForElement(ElementType element)
        {
            switch (element)
            {
                case ElementType.Fire:      return Resolve("arc_fire");
                case ElementType.Ice:       return Resolve("arc_bliz");
                case ElementType.Lightning: return Resolve("arc_thun");
                case ElementType.Water:     return Resolve("ter_tidal");
                case ElementType.Earth:     return Resolve("ter_tectonic");
                case ElementType.Wind:      return Resolve("ter_solar_wind");
                case ElementType.Light:     return Resolve("lum_holy");
                case ElementType.Dark:      return Resolve("cav_colap");
                case ElementType.Cosmic:    return Resolve("ora_temporal_collapse");
                default:                    return Resolve("skill_basic_strike");
            }
        }

        public static void ClearCache() => Cache.Clear();
    }
}
