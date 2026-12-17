using System;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Regras puras (sem Unity) da renderização 3D dos planetas no Voo Espacial: tamanho visual aceitável
    /// (guarda contra planeta invisível por escala 0/NaN) e conjunto de texturas por corpo.
    /// Terra Nova usa o modelo legado planet_1 (não existe planet_cosmos_01.fbx); a albedo cosmos_01 (marciana, 4K)
    /// destoava das normais/emissivas legadas dele, então ele usa o conjunto legado completo (mundo azul-verde).
    /// </summary>
    public static class PlanetVisualRules
    {
        public const float MinRadiusRatio = 0.5f;
        public const float MaxRadiusRatio = 1.6f;
        public const float DefaultAmbient = 0.32f;
        /// <summary>Terra Nova é o planeta-base e fica perto do Sol: o lado noturno nunca pode sumir contra o espaço.</summary>
        public const float TerraNovaAmbient = 0.46f;
        /// <summary>Planeta Confederado Galáctico (Áurea-Nexo): capital ecumenópole iluminada com visibilidade orbital premium.</summary>
        public const float ConfederatedPlanetAmbient = 0.42f;

        /// <summary>Raio medido (bounds do renderer) próximo o bastante do raio físico do corpo.</summary>
        public static bool IsRenderedRadiusSane(float measuredRadius, float targetRadius)
        {
            if (float.IsNaN(measuredRadius) || float.IsInfinity(measuredRadius)) return false;
            if (targetRadius <= 0.0001f) return false;
            float ratio = measuredRadius / targetRadius;
            return ratio >= MinRadiusRatio && ratio <= MaxRadiusRatio;
        }

        /// <summary>Modelo legado (sem GLB cosmos) de Terra Nova: usar albedo+normal+emissiva legadas do mesmo planeta.</summary>
        public static bool UsesLegacyTextureSet(string bodyId, bool isCosmosModel)
        {
            return !isCosmosModel && TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(bodyId);
        }

        public static float AmbientFor(string bodyId)
        {
            if (TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(bodyId)) return TerraNovaAmbient;
            if (string.Equals(bodyId, PlanetDiscover.Core.World.AureaNexoWorldData.HubBodyId, System.StringComparison.OrdinalIgnoreCase))
                return ConfederatedPlanetAmbient;
            return DefaultAmbient;
        }
    }
}
