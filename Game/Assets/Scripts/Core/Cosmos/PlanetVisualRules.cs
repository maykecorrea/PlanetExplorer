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
        public const float MinAmbient = 0.08f;
        public const float MaxAmbient = 0.24f;
        public const float DefaultAmbient = 0.10f;
        /// <summary>Terra Nova é o planeta-base e fica perto do Sol: sutil luz estelar no lado noturno preservando o terminador dia/noite.</summary>
        public const float TerraNovaAmbient = 0.22f;
        /// <summary>Planeta Confederado Galáctico (Áurea-Nexo): capital ecumenópole iluminada com terminador nítido em órbita.</summary>
        public const float ConfederatedPlanetAmbient = 0.18f;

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
            float ambient;
            if (TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(bodyId)) ambient = TerraNovaAmbient;
            else if (string.Equals(bodyId, PlanetDiscover.Core.World.AureaNexoWorldData.HubBodyId, System.StringComparison.OrdinalIgnoreCase))
                ambient = ConfederatedPlanetAmbient;
            else
                ambient = DefaultAmbient;
            return ambient < MinAmbient ? MinAmbient : (ambient > MaxAmbient ? MaxAmbient : ambient);
        }
    }
}
