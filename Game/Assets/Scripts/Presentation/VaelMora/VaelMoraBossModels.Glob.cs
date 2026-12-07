using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    public static partial class VaelMoraBossModels
    {
        /// <summary>Rei Glob (BOSSSLIME): 6,5 m, corpo mole (blend shapes Squash/Stretch/Inflate + osso do corpo), cerne na barriga.</summary>
        public static readonly VaelMoraBossModelSpec Glob = new VaelMoraBossModelSpec("boss_rei_glob", 6.5f, 6.5f, new Color(0.75f, 1.5f, 1.7f), BossTris, true,
            Idle, "Swim", "ChuvaSucata", "Arrancada", "Vortice", "JatoBolhas", "Esmagamento", "TudoQueAfunda", CoreOpen, Hit, Death);
        /// <summary>Contorno do Glob: base sutil na névoa; reforçado quando o vórtice/ondas cobrem o corpo.</summary>
        public static readonly Color GlobRim = new Color(0.55f, 1f, 0.95f);
        public const float GlobRimBase = 0.35f, GlobRimVortex = 0.9f;
        /// <summary>Glob na câmara subaquática (névoa ciano escura): albedo clareado; forma 12x = mesmos clipes em carmesim escuro.</summary>
        public static readonly Color GlobArenaTint = new Color(1.4f, 1.5f, 1.6f), Glob12xTint = new Color(0.6f, 0.16f, 0.2f);
        /// <summary>Titã 12x ao fundo (atrás da arte do meio): silhueta carmesim escura, emissão baixa — os avisos vermelhos/rosa leem por cima.</summary>
        public const float Glob12xEmission = 0.4f;
        static partial void AddGlob(List<VaelMoraBossModelSpec> l) => l.Add(Glob);

        public static string ClipFor(GlobSkill s)
        {
            switch (s)
            {
                case GlobSkill.ChuvaSucata: return "ChuvaSucata";
                case GlobSkill.Arrancada: return "Arrancada";
                case GlobSkill.Vortice: return "Vortice";
                case GlobSkill.JatoBolhas: return "JatoBolhas";
                case GlobSkill.Esmagamento: return "Esmagamento";
                case GlobSkill.TudoQueAfunda: return "TudoQueAfunda";
                default: return Idle;
            }
        }
    }
}
