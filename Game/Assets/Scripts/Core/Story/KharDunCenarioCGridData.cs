using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Story
{
    public enum KharDunCenarioCTileKind
    {
        CavernRock = 0,         // Parede/rocha profunda da caverna (não-andável, altura 5..7)
        EntryPortal = 1,        // Entrada Leste (chegada pelo Portal Oculto do Cenário B)
        CidadeDoKoor = 2,       // Zona segura "Cidade do Koor" (Abrigo das Crias/Feridos + O Anão Comerciante)
        Corridor = 3,           // Corredores subterrâneos e grandes galerias da caverna 5×
        EncounterArena = 4,     // Arenas táticas dos encontros comuns (E1..E15)
        ChestPocket = 5,        // Bolsos dos baús do tesouro (Norte/Sul originais + 4 profundos)
        MiniBossArena = 6,      // Vestíbulo / Portões de Generais e entrada da Cidadela Final do Boss
        BossArena = 7,          // Grande Cidadela Final do BOSS no extremo Oeste da caverna 5× (Colosso Subterrâneo)
        MagmaRift = 8,          // Fenda de Magma na borda oeste extrema da Cidadela Final (fragmento de cristal)
        CollapsingGallery = 9   // Galeria lateral que desaba durante o tremor (saída sul da Cidadela Final)
    }

    public enum KharDunCenarioCSocketCategory
    {
        EntryPortal = 0,
        PlayerSpawn = 1,
        PartnerSpawn = 2,
        DwarfMerchantNpc = 3,
        KorrShelter = 4,
        Checkpoint = 5,
        EncounterEnemy = 6,
        TreasureChest = 7,
        MiniBoss = 8,
        FinalBoss = 9,
        MagmaRiftCrystal = 10,
        CollapsingGalleryTrigger = 11
    }

    public sealed class KharDunCenarioCSocketDef
    {
        public string Name;
        public KharDunCenarioCSocketCategory Category;
        public int GridX;
        public int GridY;
        public float YawDegrees;
        public int SuggestedEnemyLevel;
        public string SuggestedAssetId;
        public string Notes;
    }

    /// <summary>
    /// Planta mestre determinística 180×74 (5,05× maior que a 60×44 original) do Cenário C de Khar-Dûn
    /// ("Cidade do Koor, Galerias Subterrâneas 5× &amp; Cidadela Final do Colosso Subterrâneo"):
    /// - 1 tile = 1,6 m | 1 degrau = 0,45 m | Mapa total = 288,0 m × 118,4 m (~34.099 m² = 5,05× os 6.758 m² originais).
    /// - Preserva o setor assado original 60×44 (Cidade do Koor, Entrada, Loops E1..E5) nas EXATAS coordenadas
    ///   de mundo (X ∈ [0..96 m], Z ∈ [0..70,4 m]) via <see cref="WorldOriginX"/> / <see cref="WorldOriginZ"/>;
    /// - REMOVE o Boss do ponto antigo (antiga câmara vira "Salão dos Ecos" abrindo passagem ampla para Oeste);
    /// - Expande 3 grandes alas subterrâneas alagadas/cristalinas para Oeste, Norte e Sul com encontros E6..E15,
    ///   2 novos Generais das Profundezas, 4 novos Baús e poças realistas de água subterrânea;
    /// - Reposiciona a Cidadela Final do BOSS (Colosso Caranguejo Cósmico das Espadas), o Auto-Checkpoint de entrada,
    ///   a Barreira Hexagonal de 2 portões e a Fenda de Magma lá no EXTREMO FINAL Oeste da fase!
    /// </summary>
    public sealed class KharDunCenarioCGridData
    {
        public const int LegacyWidth = 60;
        public const int LegacyHeight = 44;

        public const int Width = 180;
        public const int Height = 74;
        public const float TileSizeMeters = 1.6f;
        public const float HeightStepMeters = 0.45f;

        /// <summary>Deslocamento em células da planta antiga 60×44 dentro da planta 5× 180×74 (preserva 100% do mundo assado).</summary>
        public const int LegacyOffsetX = 120;
        public const int LegacyOffsetY = 15;

        /// <summary>Origem em mundo do canto sudoeste (gx=0, gy=Height-1) para manter o setor assado em X∈[0..96], Z∈[0..70,4].</summary>
        public const float WorldOriginX = -LegacyOffsetX * TileSizeMeters; // -192.0 m
        public const float WorldOriginZ = -((Height - LegacyHeight) - LegacyOffsetY) * TileSizeMeters; // -24.0 m

        /// <summary>Contagem de tiles BossArena na planta original (x 4..10, y 9..36 + ligação). Usada nos testes de expansão.</summary>
        public const int LegacyBossArenaTileCount = 201;

        // Portão principal de 1 tile entre o vestíbulo final e a Cidadela do Boss no extremo Oeste (barreira fecha aqui).
        public const int GateMinX = 20;
        public const int GateMaxX = 20;
        public const int GateMinY = 33;
        public const int GateMaxY = 38;

        // Segundo acesso à Cidadela Final: a boca da Galeria Lateral (x=20, y=50..53).
        public const int GateBMinX = 20;
        public const int GateBMaxX = 20;
        public const int GateBMinY = 50;
        public const int GateBMaxY = 53;

        /// <summary>Quantidade de acessos à câmara que a barreira de luta sela.</summary>
        public const int BossArenaGateCount = 2;

        /// <summary>Retângulo (em tiles) do acesso <paramref name="index"/> (0 = portão principal, 1 = boca da galeria).</summary>
        public static void GetBossArenaGate(int index, out int minX, out int minY, out int maxX, out int maxY)
        {
            if (index == 0) { minX = GateMinX; minY = GateMinY; maxX = GateMaxX; maxY = GateMaxY; }
            else { minX = GateBMinX; minY = GateBMinY; maxX = GateBMaxX; maxY = GateBMaxY; }
        }

        public static bool IsAnyBossArenaGateTile(int gx, int gy)
        {
            for (int i = 0; i < BossArenaGateCount; i++)
            {
                GetBossArenaGate(i, out var x0, out var y0, out var x1, out var y1);
                if (gx >= x0 && gx <= x1 && gy >= y0 && gy <= y1) return true;
            }
            return false;
        }

        public const int MinEnemyLevel = MapDepthLevelRules.CenarioCMinLevel;             // 8
        public const int MaxNormalEnemyLevel = MapDepthLevelRules.CenarioCMaxNormalLevel; // 13
        public const int BossEnemyLevel = MapDepthLevelRules.CenarioCBossLevel;           // 15

        public readonly KharDunCenarioCTileKind[,] Kinds = new KharDunCenarioCTileKind[Width, Height];
        public readonly int[,] ElevationSteps = new int[Width, Height];
        public readonly bool[,] Walkable = new bool[Width, Height];
        public readonly List<KharDunCenarioCSocketDef> Sockets = new List<KharDunCenarioCSocketDef>();

        public static float GridToWorldX(float gx) => WorldOriginX + (gx + 0.5f) * TileSizeMeters;
        public static float GridToWorldZ(float gy) => WorldOriginZ + ((Height - 1) - gy + 0.5f) * TileSizeMeters;
        public static float StepToWorldY(int step) => step * HeightStepMeters;

        public float GetWorldYAt(int gx, int gy)
        {
            gx = Math.Max(0, Math.Min(Width - 1, gx));
            gy = Math.Max(0, Math.Min(Height - 1, gy));
            return StepToWorldY(ElevationSteps[gx, gy]);
        }

        public static KharDunCenarioCGridData Build()
        {
            var g = new KharDunCenarioCGridData();
            g.GenerateLayout();
            g.RegisterAllSockets();
            return g;
        }

        private void GenerateLayout()
        {
            // 0. Base inteira = rocha profunda não-andável (altura 5..7)
            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
            {
                Kinds[x, y] = KharDunCenarioCTileKind.CavernRock;
                bool border = x <= 1 || x >= Width - 2 || y <= 1 || y >= Height - 2;
                ElevationSteps[x, y] = border ? 7 : 5 + ((x * 7 + y * 13) % 2);
                Walkable[x, y] = false;
            }

            // =========================================================================
            // SETOR 1 (LESTE — gx 120..179, gy 15..58): SETOR ASSADO PRESERVADO 1:1
            // (Entrada, Cidade do Koor, Loops E1..E5, Baús Norte/Sul — SEM BOSS AQUI!)
            // =========================================================================
            const int ox = LegacyOffsetX;
            const int oy = LegacyOffsetY;

            // 1. Entrada Leste (Portal vindo do Cenário B): lx 49..56, ly 15..20
            CarveRect(ox + 49, oy + 15, ox + 56, oy + 20, KharDunCenarioCTileKind.EntryPortal, 1);

            // 2. Bifurcação logo após a entrada: lx 43..49, ly 14..21
            CarveRect(ox + 43, oy + 14, ox + 49, oy + 21, KharDunCenarioCTileKind.Corridor, 1);
            CarvePath(ox + 45, oy + 20, ox + 43, oy + 27, 2, KharDunCenarioCTileKind.Corridor, 1);

            // 3. "Cidade do Koor" (zona segura no sudeste)
            CarveRect(ox + 27, oy + 27, ox + 46, oy + 38, KharDunCenarioCTileKind.CidadeDoKoor, 1);
            CarveRect(ox + 33, oy + 25, ox + 44, oy + 27, KharDunCenarioCTileKind.CidadeDoKoor, 1);
            CarveRect(ox + 34, oy + 30, ox + 41, oy + 35, KharDunCenarioCTileKind.CidadeDoKoor, 2);

            // 4. Corredor Nordeste saindo da bifurcação para Oeste (E1 e E2)
            CarvePath(ox + 44, oy + 16, ox + 39, oy + 14, 2, KharDunCenarioCTileKind.Corridor, 1);
            CarveArena(ox + 36, oy + 11, ox + 42, oy + 17, 1, 2);
            CarvePath(ox + 36, oy + 14, ox + 33, oy + 13, 2, KharDunCenarioCTileKind.Corridor, 1);
            CarveArena(ox + 30, oy + 10, ox + 36, oy + 16, 1, 2);

            // 5. Loop Superior + Baú Norte
            CarvePath(ox + 31, oy + 11, ox + 26, oy + 9, 2, KharDunCenarioCTileKind.Corridor, 1);
            CarveArena(ox + 23, oy + 6, ox + 29, oy + 12, 1, 2);
            CarvePath(ox + 23, oy + 9, ox + 20, oy + 14, 2, KharDunCenarioCTileKind.Corridor, 1);
            CarveRect(ox + 19, oy + 3, ox + 23, oy + 7, KharDunCenarioCTileKind.ChestPocket, 2);
            CarveRect(ox + 20, oy + 7, ox + 22, oy + 9, KharDunCenarioCTileKind.Corridor, 1);

            // 6. Loop Inferior + Baú Sul + atalho para Cidade do Koor
            CarvePath(ox + 32, oy + 15, ox + 29, oy + 22, 2, KharDunCenarioCTileKind.Corridor, 1);
            CarveArena(ox + 25, oy + 19, ox + 31, oy + 25, 1, 2);
            CarvePath(ox + 26, oy + 23, ox + 22, oy + 24, 2, KharDunCenarioCTileKind.Corridor, 1);
            CarveArena(ox + 18, oy + 21, ox + 25, oy + 28, 1, 2);
            CarvePath(ox + 23, oy + 26, ox + 29, oy + 31, 2, KharDunCenarioCTileKind.Corridor, 1);
            CarveRect(ox + 18, oy + 28, ox + 21, oy + 37, KharDunCenarioCTileKind.Corridor, 1);
            CarvePath(ox + 19, oy + 22, ox + 20, oy + 20, 2, KharDunCenarioCTileKind.Corridor, 1);

            // 7. Antigo vestíbulo do Mini-Chefe (General do Portão Leste)
            CarveRect(ox + 16, oy + 13, ox + 22, oy + 20, KharDunCenarioCTileKind.MiniBossArena, 1);
            CarveRect(ox + 18, oy + 15, ox + 21, oy + 18, KharDunCenarioCTileKind.MiniBossArena, 2);

            // 8. ANTIGA CÂMARA DO BOSS -> agora "Salão dos Ecos" (Corridor/EncounterArena, SEM BOSS!)
            // Aberta para Oeste rumo às novas Galerias Profundas 5×!
            CarveRect(ox + 1, oy + 1, ox + 15, oy + 42, KharDunCenarioCTileKind.Corridor, 1);
            CarveRect(ox + 4, oy + 15, ox + 13, oy + 27, KharDunCenarioCTileKind.EncounterArena, 2);
            CarveRect(ox + 3, oy + 5, ox + 9, oy + 12, KharDunCenarioCTileKind.Corridor, 0);
            CarveRect(ox + 3, oy + 30, ox + 9, oy + 38, KharDunCenarioCTileKind.Corridor, 0);
            CarvePath(ox + 16, oy + 35, ox + 26, oy + 35, 1, KharDunCenarioCTileKind.Corridor, 1);
            CarveRect(ox + 16, oy + 34, ox + 21, oy + 37, KharDunCenarioCTileKind.Corridor, 1);
            // Preserva o bolso elevado do Baú Sul (Socket_Chest_C_South em 141,49) após o corredor leste-oeste.
            CarveRect(ox + 19, oy + 33, ox + 23, oy + 36, KharDunCenarioCTileKind.ChestPocket, 2);

            // =========================================================================
            // SETOR 2 (CENTRO-LESTE — gx 72..121, gy 4..69): GALERIAS DAS ÁGUAS SUBTERRÂNEAS
            // =========================================================================
            // Grande portal de saída do Salão dos Ecos para Oeste (3 passagens amplas!)
            CarveRect(110, 32, 122, 40, KharDunCenarioCTileKind.Corridor, 1); // passagem central (14m larga)
            CarveRect(112, 17, 122, 24, KharDunCenarioCTileKind.Corridor, 1); // passagem norte
            CarveRect(112, 49, 122, 55, KharDunCenarioCTileKind.Corridor, 1); // passagem sul

            // 2A. Salão Central das Águas Subterrâneas (amplo com bacias rasas e ilha elevada)
            CarveRect(88, 27, 113, 45, KharDunCenarioCTileKind.Corridor, 1);
            CarveRect(95, 32, 106, 40, KharDunCenarioCTileKind.EncounterArena, 2); // ilha tática E9
            CarveRect(90, 28, 96, 32, KharDunCenarioCTileKind.Corridor, 0);        // bacia úmida NO
            CarveRect(104, 40, 111, 44, KharDunCenarioCTileKind.Corridor, 0);      // bacia úmida SE

            // 2B. Ala Norte Alagada (E7, E8 + Baú Profundo Norte)
            CarvePath(114, 20, 104, 15, 3, KharDunCenarioCTileKind.Corridor, 1);
            CarveRect(78, 8, 114, 23, KharDunCenarioCTileKind.Corridor, 1);
            CarveArena(99, 12, 107, 19, 1, 2);                                     // Encontro E7
            CarveArena(81, 10, 89, 17, 1, 2);                                      // Encontro E8
            CarveRect(90, 11, 97, 19, KharDunCenarioCTileKind.Corridor, 0);        // lago raso central norte
            CarvePath(100, 22, 100, 29, 2, KharDunCenarioCTileKind.Corridor, 1);   // ligação norte ↔ centro
            CarveRect(93, 3, 99, 8, KharDunCenarioCTileKind.ChestPocket, 2);       // Baú Profundo Norte
            CarveRect(95, 7, 97, 10, KharDunCenarioCTileKind.Corridor, 1);

            // 2C. Ala Sul Submersa (E10, E11, General Golem Profundo + Baú Profundo Sul)
            CarvePath(114, 52, 104, 57, 3, KharDunCenarioCTileKind.Corridor, 1);
            CarveRect(76, 49, 114, 65, KharDunCenarioCTileKind.Corridor, 1);
            CarveArena(98, 53, 106, 61, 1, 2);                                     // Encontro E10
            CarveArena(80, 52, 90, 62, 1, 2);                                      // Encontro E11 + General DeepGolem
            CarveRect(91, 53, 97, 62, KharDunCenarioCTileKind.Corridor, 0);        // espelho d'água sul
            CarvePath(98, 44, 98, 51, 2, KharDunCenarioCTileKind.Corridor, 1);     // ligação centro ↔ sul
            CarveRect(93, 65, 99, 70, KharDunCenarioCTileKind.ChestPocket, 2);     // Baú Profundo Sul
            CarveRect(95, 63, 97, 66, KharDunCenarioCTileKind.Corridor, 1);

            // =========================================================================
            // SETOR 3 (CENTRO-OESTE — gx 27..80, gy 4..69): ABISMO DOS CRISTAIS
            // =========================================================================
            // 3A. Ponte & Desfiladeiro Central (liga Salão das Águas -> Câmara dos Cristais -> Santuário Seguro -> Arena do Mini-Chefe -> Cidadela)
            CarveRect(66, 32, 90, 40, KharDunCenarioCTileKind.Corridor, 1);
            CarveRect(46, 28, 68, 44, KharDunCenarioCTileKind.Corridor, 1);
            CarveArena(53, 32, 62, 40, 1, 2);                                      // Encontro E14
            CarveRect(48, 29, 54, 33, KharDunCenarioCTileKind.Corridor, 0);        // poça cristalina NO
            CarveRect(60, 39, 66, 43, KharDunCenarioCTileKind.Corridor, 0);        // poça cristalina SE
            CarveRect(42, 32, 49, 40, KharDunCenarioCTileKind.MiniBossArena, 1);   // Santuário seguro do Checkpoint (antes do Mini-Chefe!)
            CarveRect(43, 34, 47, 38, KharDunCenarioCTileKind.MiniBossArena, 2);   // Plataforma elevada do Checkpoint (fora do aggro!)
            CarveRect(38, 33, 42, 39, KharDunCenarioCTileKind.MiniBossArena, 1);   // Passagem limpa do Checkpoint para a arena do Mini-Chefe

            // 3B. Galeria Cristalina Norte (E12, E13 + Baú do Abismo Norte) — para em gy=22 para manter parede de rocha em gy=23..24!
            CarveRect(64, 11, 80, 19, KharDunCenarioCTileKind.Corridor, 1);
            CarveRect(32, 8, 66, 22, KharDunCenarioCTileKind.Corridor, 1);
            CarveArena(56, 12, 63, 20, 1, 2);                                      // Encontro E12
            CarveArena(37, 13, 45, 21, 1, 2);                                      // Encontro E13
            CarveRect(46, 12, 54, 21, KharDunCenarioCTileKind.Corridor, 0);        // espelho cristalino norte
            CarvePath(56, 22, 56, 30, 2, KharDunCenarioCTileKind.Corridor, 1);     // ligação norte ↔ centro
            CarvePath(44, 22, 44, 33, 2, KharDunCenarioCTileKind.Corridor, 1);     // descida passa pelo Santuário do Checkpoint antes do Mini-Chefe
            CarveRect(42, 3, 48, 8, KharDunCenarioCTileKind.ChestPocket, 2);       // Baú do Abismo Norte
            CarveRect(44, 7, 46, 10, KharDunCenarioCTileKind.Corridor, 1);

            // 3C. Lago Subterrâneo Sul (E15 + Baú do Abismo Sul + acesso à Galeria Lateral) — começa em gy=50 para manter parede em gy=48..49!
            CarveRect(64, 53, 78, 61, KharDunCenarioCTileKind.Corridor, 1);
            CarveRect(32, 50, 66, 65, KharDunCenarioCTileKind.Corridor, 1);
            CarveArena(50, 52, 59, 60, 1, 2);                                      // Encontro E15
            CarveRect(36, 51, 47, 61, KharDunCenarioCTileKind.Corridor, 0);        // lago raso sul
            CarvePath(56, 42, 56, 51, 2, KharDunCenarioCTileKind.Corridor, 1);     // ligação centro ↔ sul
            CarvePath(44, 39, 44, 50, 2, KharDunCenarioCTileKind.Corridor, 1);     // subida passa pelo Santuário do Checkpoint antes do Mini-Chefe
            CarveRect(42, 65, 48, 70, KharDunCenarioCTileKind.ChestPocket, 2);     // Baú do Abismo Sul
            CarveRect(44, 63, 46, 66, KharDunCenarioCTileKind.Corridor, 1);

            // =========================================================================
            // SETOR 4 (EXTREMO OESTE — gx 3..38, gy 16..56): ARENA DO MINI-CHEFE & CIDADELA FINAL DO COLOSSO!
            // =========================================================================
            // 4A. Grande Arena do Besouro de Cristal Alfa + 23 filhotes (gx 21..38, gy 25..47 = 28,8 m × 36,8 m!)
            //     Mantém paredes de rocha em gy 48..49 isolando a Galeria Lateral e em gx 20 (exceto Portão 0) isolando a Cidadela do Boss.
            CarveRect(21, 25, 38, 47, KharDunCenarioCTileKind.MiniBossArena, 1);
            CarveRect(25, 31, 34, 41, KharDunCenarioCTileKind.MiniBossArena, 2);

            // 4B. Grande Cidadela Final do BOSS no extremo Oeste (x 3..19, y 16..56 -> ~675 tiles = 3,36× a arena antiga)
            CarveRect(3, 16, 19, 56, KharDunCenarioCTileKind.BossArena, 1);
            CarveRect(6, 29, 16, 43, KharDunCenarioCTileKind.BossArena, 2);        // plataforma central colossal do Boss
            CarveRect(5, 19, 13, 25, KharDunCenarioCTileKind.BossArena, 0);        // bacia tática norte (com água!)
            CarveRect(5, 47, 13, 53, KharDunCenarioCTileKind.BossArena, 0);        // bacia tática sul (com água!)

            // Portão 0 (acesso principal): coluna x=20, y=33..38 — barreira fecha aqui
            CarveRect(GateMinX, GateMinY, GateMaxX, GateMaxY, KharDunCenarioCTileKind.MiniBossArena, 1);

            // Fenda de Magma na borda oeste extrema da Cidadela Final (22 tiles, não-andável)
            CarveRect(3, 44, 4, 54, KharDunCenarioCTileKind.MagmaRift, -3, walkable: false);

            // Galeria Lateral Desabando (fora da luta, a leste da coluna x=20, conectada ao Lago Sul)
            CarveRect(21, 50, 33, 53, KharDunCenarioCTileKind.CollapsingGallery, 1);
            // Portão 1 (boca da galeria): coluna x=20, y=50..53 — barreira fecha aqui também
            CarveRect(GateBMinX, GateBMinY, GateBMaxX, GateBMaxY, KharDunCenarioCTileKind.CollapsingGallery, 1);
            // Garante que x=19 (lado interno da boca da galeria) é BossArena de elevação 1 (transição suave para elev 1 do portão)
            CarveRect(GateBMinX - 1, GateBMinY, GateBMinX - 1, GateBMaxY, KharDunCenarioCTileKind.BossArena, 1);
        }

        private void CarveRect(int x0, int y0, int x1, int y1, KharDunCenarioCTileKind kind, int elev, bool walkable = true)
        {
            for (int x = Math.Max(1, x0); x <= Math.Min(Width - 2, x1); x++)
            for (int y = Math.Max(1, y0); y <= Math.Min(Height - 2, y1); y++)
            {
                Kinds[x, y] = kind;
                ElevationSteps[x, y] = elev;
                Walkable[x, y] = walkable;
            }
        }

        private void CarveArena(int x0, int y0, int x1, int y1, int baseElev, int highElev)
        {
            CarveRect(x0, y0, x1, y1, KharDunCenarioCTileKind.EncounterArena, baseElev);
            int mx = (x0 + x1) / 2;
            int my = (y0 + y1) / 2;
            CarveRect(mx - 1, my - 1, mx + 1, my, KharDunCenarioCTileKind.EncounterArena, highElev);
        }

        private void CarvePath(int x0, int y0, int x1, int y1, int halfWidth, KharDunCenarioCTileKind kind, int elev)
        {
            int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
            if (steps == 0)
            {
                CarveRect(x0 - halfWidth, y0 - halfWidth, x0 + halfWidth, y0 + halfWidth, kind, elev);
                return;
            }

            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int cx = (int)Math.Round(x0 + (x1 - x0) * t);
                int cy = (int)Math.Round(y0 + (y1 - y0) * t);
                CarveRect(cx - halfWidth, cy - halfWidth, cx + halfWidth, cy + halfWidth, kind, elev);
            }
        }

        private void RegisterAllSockets()
        {
            const int ox = LegacyOffsetX;
            const int oy = LegacyOffsetY;

            // Entrada Leste (vindo do Portal Oculto do Cenário B — posições idênticas à cena assada!)
            AddSocket("Socket_EntryPortal_FromCenarioB", KharDunCenarioCSocketCategory.EntryPortal, ox + 55, oy + 17, -90f, 0,
                "cave_entrance_arch_khardun", "Chegada do Portal Oculto do Cenário B.");
            AddSocket("Socket_PlayerSpawn_CenarioC", KharDunCenarioCSocketCategory.PlayerSpawn, ox + 52, oy + 17, -90f, 0,
                "Hero_Spawn", "Ponto inicial do herói no Cenário C.");
            AddSocket("Socket_PartnerSpawn_CenarioC", KharDunCenarioCSocketCategory.PartnerSpawn, ox + 51, oy + 19, -90f, 0,
                "Partner_01_Spawn", "1º parceiro já integrado ao grupo na Cidade do Koor.");

            // Cidade do Koor (Zona Segura — O Anão Comerciante + Abrigo + Checkpoint)
            AddSocket("Socket_NPC_DwarfMerchant", KharDunCenarioCSocketCategory.DwarfMerchantNpc, ox + 37, oy + 32, 0f, 0,
                "npc_koor_dwarf_merchant", "O Anão: 1º NPC que compra e vende itens.");
            AddSocket("Socket_Checkpoint_CidadeKoor", KharDunCenarioCSocketCategory.Checkpoint, ox + 42, oy + 30, 0f, 0,
                "checkpoint_crystal_cube", "Checkpoint da Cidade do Koor.");
            AddSocket("Socket_KorrShelter_CriasEFeridos", KharDunCenarioCSocketCategory.KorrShelter, ox + 32, oy + 35, -90f, 0,
                "camp_shelter_cube", "Abrigo das crias e feridos da tribo de Korr.");

            // 5 Encontros Comuns originais do Setor Leste (E1..E5 — progressão por profundidade Leste → Oeste: Lv. 8..9)
            AddEncounterGroup("E1", ox + 39, oy + 14);
            AddEncounterGroup("E2", ox + 33, oy + 13);
            AddEncounterGroup("E3", ox + 26, oy + 9);
            AddEncounterGroup("E4", ox + 28, oy + 22);
            AddEncounterGroup("E5", ox + 21, oy + 24);

            // 10 Novos Encontros Comuns ao longo da Caverna Expandida 5× (E6..E15 — escalando de Lv. 10 até Lv. 13 rumo ao Abismo)
            AddEncounterGroup("E6",  ox + 8, oy + 21); // Antiga câmara (agora Salão dos Ecos — Lv. 10)
            AddEncounterGroup("E7",  103, 15);         // Ala Norte Alagada Leste (Lv. 10)
            AddEncounterGroup("E8",   85, 13);         // Ala Norte Alagada Oeste (Lv. 11..12)
            AddEncounterGroup("E9",  100, 36);         // Salão Central das Águas Subterrâneas (Lv. 10)
            AddEncounterGroup("E10", 102, 57);         // Ala Sul Submersa Leste (Lv. 10)
            AddEncounterGroup("E11",  85, 57);         // Ala Sul Submersa Oeste (Lv. 11..12)
            AddEncounterGroup("E12",  59, 16);         // Galeria Cristalina Norte Leste (Lv. 12..13)
            AddCrystalBeetleEncounterGroup("E13",  41, 17); // Fundo da Caverna — Galeria Cristalina Norte Oeste (Besouros de Cristal Lv. 13)
            AddCrystalBeetleEncounterGroup("E14",  57, 36); // Fundo da Caverna — Câmara dos Cristais Gigantes (Besouros de Cristal Lv. 12..13)
            AddCrystalBeetleEncounterGroup("E15",  54, 56); // Fundo da Caverna — Lago Subterrâneo Sul (Besouros de Cristal Lv. 12..13)

            // 2 Baús originais + 4 Novos Baús nas Galerias Profundas 5×
            AddSocket("Socket_Chest_C_North", KharDunCenarioCSocketCategory.TreasureChest, ox + 21, oy + 5, ChestYaw(ox + 21, oy + 5), 0,
                "chest_cube", "Baú Norte no setor leste.");
            AddSocket("Socket_Chest_C_South", KharDunCenarioCSocketCategory.TreasureChest, ox + 21, oy + 34, ChestYaw(ox + 21, oy + 34), 0,
                "chest_cube", "Baú Sul no setor leste.");
            AddSocket("Socket_Chest_C_DeepNorth", KharDunCenarioCSocketCategory.TreasureChest, 96, 5, ChestYaw(96, 5), 0,
                "chest_cube", "Baú Profundo Norte nas Galerias das Águas Subterrâneas.");
            AddSocket("Socket_Chest_C_DeepSouth", KharDunCenarioCSocketCategory.TreasureChest, 96, 67, ChestYaw(96, 67), 0,
                "chest_cube", "Baú Profundo Sul nas Galerias das Águas Subterrâneas.");
            AddSocket("Socket_Chest_C_AbyssNorth", KharDunCenarioCSocketCategory.TreasureChest, 45, 5, ChestYaw(45, 5), 0,
                "chest_cube", "Baú do Abismo Norte na Galeria Cristalina.");
            AddSocket("Socket_Chest_C_AbyssSouth", KharDunCenarioCSocketCategory.TreasureChest, 45, 67, ChestYaw(45, 67), 0,
                "chest_cube", "Baú do Abismo Sul no Lago Subterrâneo.");

            // Generais da Caverna (escalando com a profundidade antes do Boss)
            int lvGate = MapDepthLevelRules.ComputeKharDunCenarioCLevel(ox + 20, oy + 17, isGeneral: true);
            int lvScarab = MapDepthLevelRules.ComputeKharDunCenarioCLevel(ox + 26, oy + 9, isGeneral: true);
            int lvDeepGolem = MapDepthLevelRules.ComputeKharDunCenarioCLevel(82, 57, isGeneral: true);
            int lvAbyssScarab = MapDepthLevelRules.ComputeKharDunCenarioCLevel(63, 36, isGeneral: true);
            int lvCrystalBeetleAlpha = Math.Min(BossEnemyLevel - 1, MapDepthLevelRules.ComputeKharDunCenarioCLevel(29, 36, isGeneral: true) + PlanetDiscover.Core.Monsters.KharDunCrabRules.CrystalBeetleMiniBossLevelBonus); // 13 + 1 = 14 (< Boss 15)
            AddSocket("Socket_MiniBoss_C_Gate", KharDunCenarioCSocketCategory.MiniBoss, ox + 20, oy + 17, 90f, lvGate,
                "monster_colosso_pedra_general", $"GENERAL (Lv. {lvGate}): Colosso de Pedra guardando a passagem para o Salão dos Ecos.");
            AddSocket("Socket_MiniBoss_C_Scarab", KharDunCenarioCSocketCategory.MiniBoss, ox + 26, oy + 9, 135f, lvScarab,
                "monster_escaravelho_general", $"GENERAL (Lv. {lvScarab}): Escaravelho Ósseo do Loop Superior.");
            AddSocket("Socket_MiniBoss_C_DeepGolem", KharDunCenarioCSocketCategory.MiniBoss, 82, 57, 90f, lvDeepGolem,
                "monster_colosso_pedra_general", $"GENERAL DAS PROFUNDEZAS (Lv. {lvDeepGolem}): Colosso de Pedra da Ala Sul Submersa.");
            AddSocket("Socket_MiniBoss_C_AbyssScarab", KharDunCenarioCSocketCategory.MiniBoss, 63, 36, 90f, lvAbyssScarab,
                "monster_escaravelho_general", $"GENERAL DO ABISMO (Lv. {lvAbyssScarab}): Escaravelho Ósseo guardando a Câmara dos Cristais a leste do Santuário.");
            AddSocket(PlanetDiscover.Core.Monsters.KharDunCrabRules.CrystalBeetleAlphaSocketName, KharDunCenarioCSocketCategory.MiniBoss, 29, 36, 90f, lvCrystalBeetleAlpha,
                PlanetDiscover.Core.Monsters.KharDunCrabRules.CrystalBeetleAssetId,
                $"MINI-CHEFE GIGANTE (Lv. {lvCrystalBeetleAlpha} · +1 acima do teto das profundezas): Besouro de Cristal Alfa no centro da arena ampliada (drop garantido de Super Baú!).");

            // 23 filhotes menores do Besouro de Cristal Alfa (Lv. 12–13, bem mais fracos) vagando pela arena ampliada em torno do Alfa
            AddCrystalBeetleBroodSwarm();

            // Checkpoint do Salão Central das Águas Subterrâneas, ao lado do pedestal de cristal com chifres (gx 100, gy 38),
            // na ilha elevada — 6,4 m a leste do pedestal para não esconder o prop (raio de limpeza 4,5 m).
            AddSocket("Socket_Checkpoint_SalaoAguas", KharDunCenarioCSocketCategory.Checkpoint, 104, 38, 0f, 0,
                "checkpoint_crystal_cube", "Checkpoint do Salão das Águas, ao lado do altar de cristal.");

            // Auto-Checkpoint no Santuário Seguro ANTES do Besouro de Cristal Alfa (25,6 m a leste do Alfa, fora do alcance de combate!)
            AddSocket("Socket_Checkpoint_BossEntry", KharDunCenarioCSocketCategory.Checkpoint, 45, 36, -90f, 0,
                "checkpoint_boss_entry_auto", "Auto-Checkpoint no Santuário Seguro antes da arena do Besouro de Cristal Alfa e da Cidadela do BOSS.");

            // CIDADELA FINAL DO BOSS ÚNICO (EXATAMENTE NO FINAL EXTREMO OESTE DA FASE 5×!)
            AddSocket("Socket_Boss_ColossoSubterraneo", KharDunCenarioCSocketCategory.FinalBoss, 11, 36, 90f, BossEnemyLevel,
                "boss_colosso_caranguejo_cosmico", $"BOSS ÚNICO DA 1ª FASE (Lv. {BossEnemyLevel}): Colosso Caranguejo Cósmico das Espadas na Cidadela Final.");
            AddSocket("Socket_MagmaRift_CrystalDrop", KharDunCenarioCSocketCategory.MagmaRiftCrystal, 4, 48, 90f, 0,
                "cristal_destino_02", "Fenda de Magma na borda oeste da Cidadela Final.");
            AddSocket("Socket_CollapsingGallery_Korr", KharDunCenarioCSocketCategory.CollapsingGalleryTrigger, 23, 51, 90f, 0,
                "collapsing_gallery_trigger", "Galeria lateral de fuga ligada à Cidadela Final.");
        }

        private void AddEncounterGroup(string tag, int cx, int cy)
        {
            int baseLevel = MapDepthLevelRules.ComputeKharDunCenarioCLevel(cx, cy, isGeneral: false, isBoss: false, isPackLeader: false);
            int leaderLevel = MapDepthLevelRules.ComputeKharDunCenarioCLevel(cx, cy, isGeneral: false, isBoss: false, isPackLeader: true);
            AddSocket($"Socket_Encounter_{tag}_Enemy_01", KharDunCenarioCSocketCategory.EncounterEnemy, cx - 1, cy, 90f, baseLevel,
                "monster_devorador_crosta", $"Encontro {tag} — inimigo 1 (Lv.{baseLevel}).");
            AddSocket($"Socket_Encounter_{tag}_Enemy_02", KharDunCenarioCSocketCategory.EncounterEnemy, cx + 1, cy - 1, 90f, baseLevel,
                "khardun_scout_strong", $"Encontro {tag} — inimigo 2 (Lv.{baseLevel}).");
            AddSocket($"Socket_Encounter_{tag}_Enemy_03", KharDunCenarioCSocketCategory.EncounterEnemy, cx + 1, cy + 1, 90f, leaderLevel,
                "monster_besta_crosta", $"Encontro {tag} — inimigo 3 (Lv.{leaderLevel}).");
        }

        private void AddCrystalBeetleEncounterGroup(string tag, int cx, int cy)
        {
            int baseLevel = MapDepthLevelRules.ComputeKharDunCenarioCLevel(cx, cy, isGeneral: false, isBoss: false, isPackLeader: false);
            int leaderLevel = MapDepthLevelRules.ComputeKharDunCenarioCLevel(cx, cy, isGeneral: false, isBoss: false, isPackLeader: true);
            string assetId = PlanetDiscover.Core.Monsters.KharDunCrabRules.CrystalBeetleAssetId;
            AddSocket($"Socket_Encounter_{tag}_Enemy_01", KharDunCenarioCSocketCategory.EncounterEnemy, cx - 1, cy, 90f, baseLevel,
                assetId, $"Encontro {tag} — Besouro de Cristal 1 (Lv.{baseLevel}).");
            AddSocket($"Socket_Encounter_{tag}_Enemy_02", KharDunCenarioCSocketCategory.EncounterEnemy, cx + 1, cy - 1, 90f, baseLevel,
                assetId, $"Encontro {tag} — Besouro de Cristal 2 (Lv.{baseLevel}).");
            AddSocket($"Socket_Encounter_{tag}_Enemy_03", KharDunCenarioCSocketCategory.EncounterEnemy, cx + 1, cy + 1, 90f, leaderLevel,
                assetId, $"Encontro {tag} — Besouro de Cristal 3 (Lv.{leaderLevel}).");
        }

        private void AddCrystalBeetleBroodSwarm()
        {
            // Todos dentro de gx 22..33, gy 26..46 (>= 3 tiles do Alfa em 29,36 e >= 12 tiles = 19,2 m do Checkpoint em 45,36)
            var positions = new (int x, int y, float yaw)[]
            {
                // Anel interno próximo ao Alfa (como filhotes em volta do líder)
                (29, 32, 180f), (32, 33, -135f), (33, 36, -90f), (32, 39, -45f),
                (29, 40,   0f), (26, 39,   45f), (25, 36,  90f), (26, 33, 135f),
                // Anel médio/externo patrulhando toda a arena ampliada
                (23, 27, 135f), (27, 26,  165f), (31, 27, -155f), (33, 29, -120f),
                (25, 29, 120f), (29, 28,  180f), (22, 32,   90f), (22, 40,   90f),
                (23, 45,  45f), (27, 46,   15f), (31, 45,  -25f), (33, 43,  -60f),
                (25, 43,  55f), (29, 44,    0f), (23, 36,   90f)
            };

            string assetId = PlanetDiscover.Core.Monsters.KharDunCrabRules.CrystalBeetleAssetId;
            string prefix = PlanetDiscover.Core.Monsters.KharDunCrabRules.CrystalBeetleBroodSocketPrefix;
            for (int i = 0; i < positions.Length; i++)
            {
                var p = positions[i];
                int baseLv = MapDepthLevelRules.ComputeKharDunCenarioCLevel(p.x, p.y);
                int lv = i < 8 ? baseLv : Math.Max(MinEnemyLevel, baseLv - 1); // Anel interno (i < 8): 8×13; anel externo (i >= 8): 15×12 = 23 filhotes (12..13 < Alfa 14 < Boss 15)
                AddSocket($"{prefix}{i + 1:00}", KharDunCenarioCSocketCategory.EncounterEnemy, p.x, p.y, p.yaw, lv,
                    assetId, $"Filhote {i + 1:00} do Besouro de Cristal Alfa (Lv.{lv}, versão menor e mais fraca).");
            }
        }

        private float ChestYaw(int gx, int gy)
            => TreasureChestApproachFacing.ComputeYawDegrees(Walkable, Width, Height, gx, gy);

        private void AddSocket(string name, KharDunCenarioCSocketCategory cat, int gx, int gy, float yaw, int enemyLv, string assetId, string notes)
        {
            Sockets.Add(new KharDunCenarioCSocketDef
            {
                Name = name,
                Category = cat,
                GridX = gx,
                GridY = gy,
                YawDegrees = yaw,
                SuggestedEnemyLevel = enemyLv,
                SuggestedAssetId = assetId,
                Notes = notes
            });
        }

        public bool IsReachable(int startX, int startY, int goalX, int goalY)
        {
            if (startX < 0 || startX >= Width || startY < 0 || startY >= Height) return false;
            if (goalX < 0 || goalX >= Width || goalY < 0 || goalY >= Height) return false;
            if (!Walkable[startX, startY] || !Walkable[goalX, goalY]) return false;

            var visited = new bool[Width, Height];
            var q = new Queue<(int x, int y)>();
            visited[startX, startY] = true;
            q.Enqueue((startX, startY));
            int[] dx = { 1, -1, 0, 0 };
            int[] dy = { 0, 0, 1, -1 };

            while (q.Count > 0)
            {
                var (x, y) = q.Dequeue();
                if (x == goalX && y == goalY) return true;
                for (int i = 0; i < 4; i++)
                {
                    int nx = x + dx[i];
                    int ny = y + dy[i];
                    if (nx < 0 || nx >= Width || ny < 0 || ny >= Height) continue;
                    if (visited[nx, ny] || !Walkable[nx, ny]) continue;
                    visited[nx, ny] = true;
                    q.Enqueue((nx, ny));
                }
            }
            return false;
        }

        public KharDunCenarioCSocketDef FindSocket(string name)
        {
            for (int i = 0; i < Sockets.Count; i++)
                if (Sockets[i] != null && string.Equals(Sockets[i].Name, name, StringComparison.Ordinal))
                    return Sockets[i];
            return null;
        }

        public bool InBounds(int gx, int gy) => gx >= 0 && gy >= 0 && gx < Width && gy < Height;

        public bool IsBossArenaTile(int gx, int gy) =>
            InBounds(gx, gy) && Kinds[gx, gy] == KharDunCenarioCTileKind.BossArena;

        public bool IsBossArenaGateTile(int gx, int gy) => IsAnyBossArenaGateTile(gx, gy);

        /// <summary>Célula da luta (chão da Cidadela Final ou a Fenda de Magma no extremo oeste). Portões e vestíbulo ficam de fora.</summary>
        public bool IsBossFightCell(int gx, int gy)
        {
            if (!InBounds(gx, gy)) return false;
            var k = Kinds[gx, gy];
            if (k == KharDunCenarioCTileKind.BossArena) return true;
            return k == KharDunCenarioCTileKind.MagmaRift && gx < GateMinX;
        }

        public int CountTiles(KharDunCenarioCTileKind kind)
        {
            int n = 0;
            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                if (Kinds[x, y] == kind) n++;
            return n;
        }

        public void GetBossArenaCellBounds(out int minX, out int minY, out int maxX, out int maxY)
        {
            minX = Width; minY = Height; maxX = -1; maxY = -1;
            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
            {
                if (!IsBossArenaTile(x, y)) continue;
                if (x < minX) minX = x;
                if (y < minY) minY = y;
                if (x > maxX) maxX = x;
                if (y > maxY) maxY = y;
            }
        }

        /// <summary>AABB mundo da câmara (apenas tiles BossArena), para clamp da IA, câmera e telegraphs.</summary>
        public void GetBossArenaWorldAabb(out float minX, out float minZ, out float maxX, out float maxZ)
        {
            GetBossArenaCellBounds(out int gx0, out int gy0, out int gx1, out int gy1);
            minX = GridToWorldX(gx0) - TileSizeMeters * 0.5f;
            maxX = GridToWorldX(gx1) + TileSizeMeters * 0.5f;
            // Y de grid cresce para o sul; Z mundo é invertido.
            float zAtGy0 = GridToWorldZ(gy0);
            float zAtGy1 = GridToWorldZ(gy1);
            minZ = Math.Min(zAtGy0, zAtGy1) - TileSizeMeters * 0.5f;
            maxZ = Math.Max(zAtGy0, zAtGy1) + TileSizeMeters * 0.5f;
        }

        public static bool TryWorldToCell(float wx, float wz, out int gx, out int gy)
        {
            gx = (int)Math.Floor((wx - WorldOriginX) / TileSizeMeters);
            gy = (Height - 1) - (int)Math.Floor((wz - WorldOriginZ) / TileSizeMeters);
            return gx >= 0 && gy >= 0 && gx < Width && gy < Height;
        }

        /// <summary>True quando a célula já possui piso assado na cena legacy (60×44 leste, excluindo a brecha oeste recém-aberta).</summary>
        public static bool IsInsideLegacyBakedFloor(int gx, int gy)
        {
            int lx = gx - LegacyOffsetX;
            int ly = gy - LegacyOffsetY;
            if (lx < 2 || lx >= LegacyWidth || ly < 0 || ly >= LegacyHeight) return false;
            // A antiga fenda de magma (lx=1) e a borda oeste (lx=0..1) foram abertas e recebem piso contínuo em runtime.
            return true;
        }

        /// <summary>Tile que, na planta antiga, já era chão (compatibilidade com utilitários legados).</summary>
        public static bool WasLegacyWestWalkable(int x, int y)
        {
            int lx = x - LegacyOffsetX;
            int ly = y - LegacyOffsetY;
            if (lx >= 4 && lx <= 10 && ly >= 9 && ly <= 36) return true;
            if (lx >= 9 && lx <= 11 && ly >= 12 && ly <= 16) return true;
            if (lx >= 10 && lx <= 16 && ly >= 10 && ly <= 17) return true;
            if (lx >= 10 && lx <= 16 && ly >= 33 && ly <= 37) return true;
            return false;
        }
    }
}
