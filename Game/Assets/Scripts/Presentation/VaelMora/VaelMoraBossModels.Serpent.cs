using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    public static partial class VaelMoraBossModels
    {
        /// <summary>Serpente Cósmica (serpemte): três pescoços + corpo enrolado. FBX a 110 m, no mundo 90 m (cabeças a ~60–75 m, alcançam o altar por IK).</summary>
        public static readonly VaelMoraBossModelSpec Serpent = new VaelMoraBossModelSpec("boss_serpente_cosmica", 110f, 90f, new Color(1.2f, 1.6f, 1.3f), BossTris, false,
            Idle, "Bote", "Martelo", "MarteloDown", "Gotejo", "Sopro", "Cerco", "Juizo", Hit, Death);
        static partial void AddSerpent(List<VaelMoraBossModelSpec> l) => l.Add(Serpent);

        public static string ClipFor(CosmicSerpentSkill s)
        {
            switch (s)
            {
                case CosmicSerpentSkill.BoteSeco: return "Bote";
                case CosmicSerpentSkill.MarteloDePedra: return "Martelo";
                case CosmicSerpentSkill.GotejoCorrosivo: return "Gotejo";
                case CosmicSerpentSkill.SoproDeOzonio: return "Sopro";
                case CosmicSerpentSkill.CercoTresLinguas: return "Cerco";
                case CosmicSerpentSkill.JuizoTresBocas: return "Juizo";
                default: return Idle;
            }
        }
    }
}
