using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>Cor do aro do ícone de status (mesma paleta dos números de dano / painel de resistências; branco só para Físico).</summary>
    public enum StatusRimKind
    {
        Physical = 0,   // branco
        Fire = 1,       // laranja 0xFF6B35
        Ice = 2,        // ciano 0x52D6FF
        Poison = 3,     // verde 0x7AE552
        Lightning = 4,  // violeta 0xA77BFF
        Cosmic = 5,     // magenta 0xE255FF
        Heal = 6        // menta 0x38E89E (buffs de vida)
    }

    public sealed class StatusIconInfo
    {
        public StatusEffectType Type;
        public string IconFile;       // sem extensão, em Resources/Textures/UI/StatusEffects/
        public StatusRimKind Rim;
        public bool IsBuff;
        public int Priority;          // menor = mais à esquerda na fileira
        public string SourceArt;      // arte-fonte (BlenderSource)
        public string Reason;         // por que esta arte combina com o efeito

        public string ResourcePath => StatusEffectIconCatalog.ResourceFolder + IconFile;
    }

    /// <summary>
    /// Fonte única "efeito -> ícone": cada <see cref="StatusEffectType"/> tem uma arte própria (sem placeholder repetido),
    /// o elemento do aro e a ordem de exibição. Usado pelo ícone sobre a cabeça, pela bandeja do herói e pelo HUD do alvo.
    /// Tabela completa e motivos em Game/Docs/StatusEffectIcons/STATUS_EFFECT_ICONS.md.
    /// </summary>
    public static class StatusEffectIconCatalog
    {
        public const string ResourceFolder = "Textures/UI/StatusEffects/";

        private static readonly Dictionary<StatusEffectType, StatusIconInfo> Map = new Dictionary<StatusEffectType, StatusIconInfo>();
        private static readonly Dictionary<StatusEffectType, Texture2D> TexCache = new Dictionary<StatusEffectType, Texture2D>();
        private static StatusEffectType[] _all;
        private static int _nextPriority;

        static StatusEffectIconCatalog()
        {
            // ---- Debuffs: controle pesado primeiro (ordem de leitura sobre a cabeça) ----
            Add(StatusEffectType.Doom, StatusRimKind.Cosmic, false, "Mechanical skull doom countdown", "Caveira mecânica com contagem: Sentença (3 turnos até 0 HP).");
            Add(StatusEffectType.Petrify, StatusRimKind.Ice, false, "Petrify status effect icon", "Estátua de pedra/cristal: Cristalização.");
            Add(StatusEffectType.Stop, StatusRimKind.Ice, false, "Frozen clockwork gear", "Engrenagem de relógio congelada: Estase (congela CT/ação/movimento).");
            Add(StatusEffectType.Stun, StatusRimKind.Lightning, false, "Cosmic vortex game status icon", "Espiral dourada girando: tontura/Atordoamento (e não confunde com Haste, que é o raio).");
            Add(StatusEffectType.Sleep, StatusRimKind.Ice, false, "Crescent mask in blue spores", "Máscara lunar entre esporos azuis: Hibernação.");
            Add(StatusEffectType.Charm, StatusRimKind.Cosmic, false, "Neural charm debuff icon", "Coração/cérebro rosa enlaçado: Sedução Neural.");
            Add(StatusEffectType.Confuse, StatusRimKind.Lightning, false, "Cyber-cranial core sparking", "Núcleo craniano em curto-circuito: Confusão.");
            Add(StatusEffectType.Immobilize, StatusRimKind.Cosmic, false, "Immobilized boot gravity", "Bota presa por gravidade: Imobilizado.");
            Add(StatusEffectType.Disable, StatusRimKind.Lightning, false, "Cyber gauntlet paralyzed by electricity", "Manopla paralisada por choque: Travamento Motor.");
            Add(StatusEffectType.Silence, StatusRimKind.Cosmic, false, "Silence status effect icon", "Cadeados/correntes sobre runa vocal: Silêncio.");
            Add(StatusEffectType.Blind, StatusRimKind.Lightning, false, "Cyber visor status effect icon", "Visor ciber escurecido: Cegueira Óptica.");
            Add(StatusEffectType.Berserk, StatusRimKind.Physical, false, "Berserk neural blood-rage", "Máscara rubra com raios: Fúria Neural (ataque físico).");
            Add(StatusEffectType.Toad, StatusRimKind.Poison, false, "Toad crystal mutation", "Sapo cristalino: Mutação.");
            Add(StatusEffectType.Undead, StatusRimKind.Poison, false, "Necro-virus skull", "Caveira necro-viral: Necro-Vírus (curas causam dano).");
            Add(StatusEffectType.Slow, StatusRimKind.Ice, false, "Hourglass slowed in temporal mire", "Ampulheta pingando no lodo temporal: Desaceleração.");
            Add(StatusEffectType.Burn, StatusRimKind.Fire, false, "Glowing solar plasma flame emblem", "Emblema de chama de plasma: Queimadura.");
            Add(StatusEffectType.Poison, StatusRimKind.Poison, false, "Poison biohazard chalice", "Cálice biohazard fumegante: Radiação/Veneno.");
            Add(StatusEffectType.Pressagio, StatusRimKind.Cosmic, false, "Glowing cosmic skull (zodíaco)", "Caveira com relógio zodiacal: Presságio (aura de mau agouro, -25% defesas).");
            Add(StatusEffectType.Atheist, StatusRimKind.Cosmic, false, "Arcane crystal eye nullification", "Olho arcano selado: Corte de Sinal (Sintonia = 0).");

            // ---- Buffs ----
            Add(StatusEffectType.Reraise, StatusRimKind.Heal, true, "Glowing skull rising from chalice", "Caveira ressurgindo do cálice: Backup Vital (revive).");
            Add(StatusEffectType.Shield, StatusRimKind.Physical, true, "Glowing sci-fi vocal rune", "Selo rúnico circular fechado: Escudo Protetor.");
            Add(StatusEffectType.Protect, StatusRimKind.Physical, true, "Glowing horned war-helm crest", "Elmo de guerra: Campo Físico (-33% dano físico).");
            Add(StatusEffectType.Shell, StatusRimKind.Cosmic, true, "Shattered arcane star sigil", "Estrela arcana em aro blindado: Campo Arcano (-33% dano mágico).");
            Add(StatusEffectType.Reflect, StatusRimKind.Cosmic, true, "Glowing quantum clock", "Barreira de fase (redemoinho com selo e ponteiros): Espelho de Fase. Arte parecida com Stop (gelo/relógio) por isso fica só como buff com aro magenta.");
            Add(StatusEffectType.Haste, StatusRimKind.Lightning, true, "Electric shock burst sigil", "Raio dourado com rastros giratórios: velocidade/Aceleração (lê como \"rápido\" e não parece Stop).");
            Add(StatusEffectType.Regen, StatusRimKind.Heal, true, "Glowing crystalline heart pierced", "Coração de cristal: Nanoregeneração.");
            Add(StatusEffectType.Faith, StatusRimKind.Cosmic, true, "Glowing celestial eye", "Olho celeste: Super-Sintonia.");
            Add(StatusEffectType.Float, StatusRimKind.Ice, true, "Glowing crescent moon", "Lua com cristais flutuando: Antigravidade.");
            Add(StatusEffectType.Invisible, StatusRimKind.Cosmic, true, "Glowing cosmic crystal mask", "Máscara de cristal: Camuflagem.");
        }

        private static void Add(StatusEffectType type, StatusRimKind rim, bool isBuff, string source, string reason)
        {
            Map[type] = new StatusIconInfo
            {
                Type = type,
                IconFile = "fx_" + type.ToString().ToLowerInvariant(),
                Rim = rim,
                IsBuff = isBuff,
                Priority = _nextPriority++,
                SourceArt = source,
                Reason = reason
            };
        }

        /// <summary>Todos os efeitos reais do enum (exceto None) — cada um precisa de ícone.</summary>
        public static IReadOnlyList<StatusEffectType> AllTypes
        {
            get
            {
                if (_all != null) return _all;
                var list = new List<StatusEffectType>();
                foreach (StatusEffectType t in Enum.GetValues(typeof(StatusEffectType)))
                    if (t != StatusEffectType.None) list.Add(t);
                _all = list.ToArray();
                return _all;
            }
        }

        public static StatusIconInfo Get(StatusEffectType type)
        {
            Map.TryGetValue(type, out var info);
            return info;
        }

        public static bool IsMapped(StatusEffectType type) => Map.ContainsKey(type);

        public static bool IsBuff(StatusEffectType type) => Map.TryGetValue(type, out var i) && i.IsBuff;

        public static int Priority(StatusEffectType type) => Map.TryGetValue(type, out var i) ? i.Priority : 1000 + (int)type;

        /// <summary>Caminho Resources (sem extensão); null se o efeito não tem ícone.</summary>
        public static string ResourcePath(StatusEffectType type) => Map.TryGetValue(type, out var i) ? i.ResourcePath : null;

        public static Texture2D LoadTexture(StatusEffectType type)
        {
            if (TexCache.TryGetValue(type, out var cached) && cached != null) return cached;
            string path = ResourcePath(type);
            if (string.IsNullOrEmpty(path)) return null;
            var tex = Resources.Load<Texture2D>(path);
            if (tex != null) TexCache[type] = tex;
            return tex;
        }

        public static Color RimColor(StatusRimKind kind)
        {
            switch (kind)
            {
                case StatusRimKind.Fire: return Hex(0xFF6B35);
                case StatusRimKind.Ice: return Hex(0x52D6FF);
                case StatusRimKind.Poison: return Hex(0x7AE552);
                case StatusRimKind.Lightning: return Hex(0xA77BFF);
                case StatusRimKind.Cosmic: return Hex(0xE255FF);
                case StatusRimKind.Heal: return Hex(0x38E89E);
                default: return Color.white; // Físico: único uso de branco
            }
        }

        public static Color RimColor(StatusEffectType type)
            => RimColor(Map.TryGetValue(type, out var i) ? i.Rim : StatusRimKind.Cosmic);

        private static Color Hex(int rgb)
            => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }
}
