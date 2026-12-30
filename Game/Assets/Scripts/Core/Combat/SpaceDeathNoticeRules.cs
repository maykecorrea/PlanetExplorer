using System;
using System.Globalization;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Causas canônicas de destruição da nave do jogador no modo Voo Espacial 3D.
    /// </summary>
    public enum SpaceDeathCause
    {
        Unknown = 0,
        EnemyFire = 1,
        WarpPlanetCollision = 2,
        CometImpact = 3,
        BlackHoleHorizon = 4,
        CosmicMine = 5,
        SiegeBattery = 6,
        SpaceMonster = 7,
        FleetBattle = 8,
        ShipCollision = 9
    }

    /// <summary>
    /// Relatório puro (sem UnityEngine) da destruição da nave no espaço, usado para
    /// preencher o modal dedicado de morte espacial e decidir entre rebobinar o último save
    /// ou regressar em segurança à Nave-Mãe.
    /// </summary>
    public sealed class SpaceDeathReport
    {
        public SpaceDeathCause Cause;
        public string SourceName;
        public string SectorLabel;
        public bool RestoredFromCheckpoint;
        public bool HasSavedCheckpoint;
        public int LevelBefore;
        public int LevelAfter;
        public int TotalXpBefore;
        public int TotalXpAfter;
        public int XpLost;
        public int LevelsLost;
        public string SavedCheckpointLabel;
    }

    /// <summary>
    /// Textos localizados prontos para exibição no modal de morte espacial.
    /// </summary>
    public sealed class SpaceDeathNoticeContent
    {
        public string Kicker;
        public string Title;
        public string CauseLine;
        public string Body;
        public string XpLine;
        public string Tip;
        public string PrimaryButtonLabel;
        public string SecondaryButtonLabel;
        public string KeyHint;
        public bool HighlightLoss;
    }

    /// <summary>
    /// Regras puras (C# 9.0, sem UnityEngine) para classificar a causa de destruição da nave
    /// e montar o conteúdo localizado nos 7 idiomas suportados (EN, BR, PT, CH, FR, AL, AR).
    /// </summary>
    public static class SpaceDeathNoticeRules
    {
        /// <summary>
        /// Infere a causa espacial a partir de um rótulo, tag interna ou mensagem de combate.
        /// Retorna <see cref="SpaceDeathCause.Unknown"/> para texto vazio e
        /// <see cref="SpaceDeathCause.EnemyFire"/> como fallback para qualquer outro texto não vazio.
        /// </summary>
        public static SpaceDeathCause InferCause(string sourceLabelOrTag)
        {
            if (string.IsNullOrWhiteSpace(sourceLabelOrTag))
                return SpaceDeathCause.Unknown;

            string raw = sourceLabelOrTag.Trim().ToLowerInvariant();

            if (ContainsAnyToken(raw,
                "blackhole", "black_hole", "black hole", "buraco negro",
                "singularidade", "singularity", "event horizon", "horizonte de eventos",
                "horizonte", "tidal crush", "tidal", "força de maré", "forca de mare"))
            {
                return SpaceDeathCause.BlackHoleHorizon;
            }

            if (ContainsAnyToken(raw,
                "warpplanet", "warp_planet", "warp planet",
                "materialização", "materializacao", "materialization",
                "fatal materialization", "colisão planetária", "colisao planetaria",
                "planetary collision"))
            {
                return SpaceDeathCause.WarpPlanetCollision;
            }

            if (ContainsAnyToken(raw, "comet", "comets", "cometa", "cometas", "asteroid", "asteroide", "meteor", "meteoro"))
            {
                return SpaceDeathCause.CometImpact;
            }

            if (ContainsAnyToken(raw,
                "cosmicmine", "cosmic_mine", "cosmic mine",
                "gravitymine", "gravity_mine", "gravity mine",
                "mina gravitacional", "mina cósmica", "mina cosmica",
                "mina", "minas", "mine", "mines", "anomalia cósmica", "anomalia cosmica",
                "cosmic hazard", "anomalia", "anomaly"))
            {
                return SpaceDeathCause.CosmicMine;
            }

            if (ContainsAnyToken(raw,
                "siegebattery", "siege_battery", "siege battery",
                "bateria de cerco", "bateria orbital", "bateria", "battery",
                "siege", "cerco", "artilharia", "artillery", "turret", "torreta",
                "canhão orbital", "canhao orbital", "orbital cannon"))
            {
                return SpaceDeathCause.SiegeBattery;
            }

            if (ContainsAnyToken(raw,
                "spacemonster", "space_monster", "space monster",
                "monstro espacial", "monstro", "monster",
                "pétalas astrais", "petalas astrais", "astral petals", "blossom",
                "consumido por plasma", "consumed by plasma",
                "drenado no vácuo", "drenado no vacuo", "drained in void",
                "criatura", "creature", "voidbeast",
                // Todas as 11 especies de SpaceMonsterCatalog (IDs + nomes/titulos PT e EN)
                // classificadas antes de FleetBattle (evita sm_leviathan_evo cair em "leviathan" de frota).
                "sm_alien_fish", "pescador abissal", "abyssal void angler", "void angler",
                "sm_phantom_jellyfish", "medusa espectral", "phantom reaper jellyfish", "reaper jellyfish", "jellyfish",
                "sm_space_cephalopod", "kraken estelar", "kraken", "abyssal space cephalopod", "space cephalopod", "cephalopod", "cefalópode", "cefalopode",
                "sm_celestial_bird", "fênix astral", "fenix astral", "celestial zenith roc", "zenith roc",
                "sm_thalassodraco", "thalassodraco",
                "sm_whale_veil", "baleia do véu", "baleia do veu", "whale of the crystal veil", "crystal veil", "jardim estelar", "star garden leviathan",
                "sm_leviathan_evo", "chrono-abyssal", "crono-abissal", "chrono abyssal", "crono abissal", "hyperborean leviathan", "leviatã hiperbóreo", "leviata hiperboreo",
                "sm_draco_obsidianus", "draco obsidiano", "draco obsidianus",
                "sm_sakura_dragon", "dragão sakura", "dragao sakura", "astral sakura dragon", "sakura dragon",
                "sm_void_hierophant", "hierofante do vazio", "void hierophant", "hierofante", "hierophant",
                "sm_cosmic_dragon", "dragão cósmico", "dragao cosmico", "nebula cosmic dragon", "cosmic dragon"))
            {
                return SpaceDeathCause.SpaceMonster;
            }

            if (ContainsAnyToken(raw,
                "shipcollision", "ship_collision", "ship collision",
                "head-on", "colisão frontal", "colisao frontal",
                "colisão entre naves", "colisao entre naves",
                "abalroamento", "ship ram", "ramming"))
            {
                return SpaceDeathCause.ShipCollision;
            }

            if (ContainsAnyToken(raw,
                "fleetbattle", "fleet_battle", "fleet battle",
                "frota inimiga", "hostile fleet", "frota", "frotas", "fleet", "fleets",
                "armada", "esquadrão", "esquadrao", "squadron",
                "dreadnought", "battlecruiser", "leviathan", "leviatã", "leviata"))
            {
                return SpaceDeathCause.FleetBattle;
            }

            if (ContainsAnyToken(raw, "planet", "planeta", "warp", "dobra"))
            {
                return SpaceDeathCause.WarpPlanetCollision;
            }

            if (ContainsAnyToken(raw,
                "enemyfire", "enemy_fire", "enemy fire",
                "guard", "guarda", "inimigo", "inimiga", "enemy",
                "hostile", "hostil", "combat", "combate", "laser",
                "missile", "míssil", "missil", "pirat", "interceptor",
                "arconte", "archon"))
            {
                return SpaceDeathCause.EnemyFire;
            }

            return SpaceDeathCause.EnemyFire;
        }

        /// <summary>
        /// Constrói um <see cref="SpaceDeathReport"/> normalizado, garantindo valores não negativos
        /// para perdas e totais de XP.
        /// </summary>
        public static SpaceDeathReport BuildReport(
            SpaceDeathCause cause,
            string sourceName,
            string sectorLabel,
            int xpLost,
            int levelsLost,
            int levelBefore,
            int levelAfter,
            int totalXpBefore,
            int totalXpAfter,
            bool hasSavedCheckpoint,
            string savedCheckpointLabel)
        {
            return new SpaceDeathReport
            {
                Cause = cause,
                SourceName = CleanText(sourceName),
                SectorLabel = CleanText(sectorLabel),
                RestoredFromCheckpoint = false,
                HasSavedCheckpoint = hasSavedCheckpoint,
                LevelBefore = Math.Max(1, levelBefore),
                LevelAfter = Math.Max(1, levelAfter),
                TotalXpBefore = Math.Max(0, totalXpBefore),
                TotalXpAfter = Math.Max(0, totalXpAfter),
                XpLost = Math.Max(0, xpLost),
                LevelsLost = Math.Max(0, levelsLost),
                SavedCheckpointLabel = CleanText(savedCheckpointLabel)
            };
        }

        /// <summary>
        /// Monta todo o conteúdo textual localizado do modal de morte espacial nos 7 idiomas.
        /// </summary>
        public static SpaceDeathNoticeContent BuildContent(SpaceDeathReport report, GameLanguage lang)
        {
            SpaceDeathReport safe = report ?? new SpaceDeathReport();
            int xpLost = Math.Max(0, safe.XpLost);
            int levelsLost = Math.Max(0, safe.LevelsLost);
            int levelBefore = Math.Max(1, safe.LevelBefore);
            int levelAfter = Math.Max(1, safe.LevelAfter);
            bool hasCheckpoint = safe.HasSavedCheckpoint;
            bool restored = safe.RestoredFromCheckpoint;
            string source = CleanSourceForDisplay(safe.SourceName);
            string sector = CleanText(safe.SectorLabel);
            string checkpointLabel = CleanText(safe.SavedCheckpointLabel);
            string xpFormatted = xpLost.ToString("N0", CultureInfo.InvariantCulture);

            string causeLine = BuildCauseLine(safe.Cause, source, sector, lang);

            var content = new SpaceDeathNoticeContent
            {
                CauseLine = causeLine,
                HighlightLoss = xpLost > 0 || levelsLost > 0
            };

            switch (lang)
            {
                case GameLanguage.BR:
                    content.Kicker = "VAZIO CÓSMICO — SINAL PERDIDO";
                    content.Title = "NAVE DESTRUÍDA";
                    content.Body = BuildBodyBr(restored, hasCheckpoint, checkpointLabel);
                    content.XpLine = BuildXpLineBr(xpLost, xpFormatted, levelsLost, levelBefore, levelAfter, hasCheckpoint);
                    content.Tip = BuildTipBr(safe.Cause, hasCheckpoint, checkpointLabel);
                    content.PrimaryButtonLabel = hasCheckpoint ? "REBOBINAR ÚLTIMO SAVE" : "SEM SAVE DISPONÍVEL";
                    content.SecondaryButtonLabel = "VOLTAR À NAVE-MÃE";
                    content.KeyHint = hasCheckpoint
                        ? "[ENTER] Rebobinar · Escolha um destino"
                        : "[ENTER] Voltar à Nave-Mãe";
                    break;

                case GameLanguage.PT:
                    content.Kicker = "VAZIO CÓSMICO — SINAL PERDIDO";
                    content.Title = "NAVE DESTRUÍDA";
                    content.Body = BuildBodyPt(restored, hasCheckpoint, checkpointLabel);
                    content.XpLine = BuildXpLinePt(xpLost, xpFormatted, levelsLost, levelBefore, levelAfter, hasCheckpoint);
                    content.Tip = BuildTipPt(safe.Cause, hasCheckpoint, checkpointLabel);
                    content.PrimaryButtonLabel = hasCheckpoint ? "REBOBINAR ÚLTIMO SAVE" : "SEM SAVE GUARDADO";
                    content.SecondaryButtonLabel = "REGRESSAR À NAVE-MÃE";
                    content.KeyHint = hasCheckpoint
                        ? "[ENTER] Rebobinar · Escolha um destino"
                        : "[ENTER] Regressar à Nave-Mãe";
                    break;

                case GameLanguage.EN:
                    content.Kicker = "COSMIC VOID — SIGNAL LOST";
                    content.Title = "SHIP DESTROYED";
                    content.Body = BuildBodyEn(restored, hasCheckpoint, checkpointLabel);
                    content.XpLine = BuildXpLineEn(xpLost, xpFormatted, levelsLost, levelBefore, levelAfter, hasCheckpoint);
                    content.Tip = BuildTipEn(safe.Cause, hasCheckpoint, checkpointLabel);
                    content.PrimaryButtonLabel = hasCheckpoint ? "REWIND LAST SAVE" : "NO SAVE AVAILABLE";
                    content.SecondaryButtonLabel = "RETURN TO MOTHERSHIP";
                    content.KeyHint = hasCheckpoint
                        ? "[ENTER] Rewind · Choose a destination"
                        : "[ENTER] Return to Mothership";
                    break;

                case GameLanguage.FR:
                    content.Kicker = "VIDE COSMIQUE — SIGNAL PERDU";
                    content.Title = "VAISSEAU DÉTRUIT";
                    content.Body = BuildBodyFr(restored, hasCheckpoint, checkpointLabel);
                    content.XpLine = BuildXpLineFr(xpLost, xpFormatted, levelsLost, levelBefore, levelAfter, hasCheckpoint);
                    content.Tip = BuildTipFr(safe.Cause, hasCheckpoint, checkpointLabel);
                    content.PrimaryButtonLabel = hasCheckpoint ? "REPRENDRE LA SAUVEGARDE" : "AUCUNE SAUVEGARDE";
                    content.SecondaryButtonLabel = "RETOUR AU VAISSEAU-MÈRE";
                    content.KeyHint = hasCheckpoint
                        ? "[ENTER] Rembobiner · Choisissez une destination"
                        : "[ENTER] Retour au vaisseau-mère";
                    break;

                case GameLanguage.AL:
                    content.Kicker = "KOSMISCHE LEERE — SIGNAL VERLOREN";
                    content.Title = "SCHIFF ZERSTÖRT";
                    content.Body = BuildBodyAl(restored, hasCheckpoint, checkpointLabel);
                    content.XpLine = BuildXpLineAl(xpLost, xpFormatted, levelsLost, levelBefore, levelAfter, hasCheckpoint);
                    content.Tip = BuildTipAl(safe.Cause, hasCheckpoint, checkpointLabel);
                    content.PrimaryButtonLabel = hasCheckpoint ? "STAND ZURÜCKSPULEN" : "KEIN SPEICHERSTAND";
                    content.SecondaryButtonLabel = "ZURÜCK ZUM MUTTERSCHIFF";
                    content.KeyHint = hasCheckpoint
                        ? "[ENTER] Zurückspulen · Ziel wählen"
                        : "[ENTER] Zurück zum Mutterschiff";
                    break;

                case GameLanguage.CH:
                    content.Kicker = "宇宙虚空 — 信号中断";
                    content.Title = "星舰已损毁";
                    content.Body = BuildBodyCh(restored, hasCheckpoint, checkpointLabel);
                    content.XpLine = BuildXpLineCh(xpLost, xpFormatted, levelsLost, levelBefore, levelAfter, hasCheckpoint);
                    content.Tip = BuildTipCh(safe.Cause, hasCheckpoint, checkpointLabel);
                    content.PrimaryButtonLabel = hasCheckpoint ? "回溯至上次存档" : "无可用存档";
                    content.SecondaryButtonLabel = "返回母舰";
                    content.KeyHint = hasCheckpoint
                        ? "[ENTER] 回溯存档 · 请选择返回位置"
                        : "[ENTER] 返回母舰";
                    break;

                case GameLanguage.AR:
                    content.Kicker = "الفراغ الكوني — انقطع الاتصال";
                    content.Title = "تم تدمير السفينة";
                    content.Body = BuildBodyAr(restored, hasCheckpoint, checkpointLabel);
                    content.XpLine = BuildXpLineAr(xpLost, xpFormatted, levelsLost, levelBefore, levelAfter, hasCheckpoint);
                    content.Tip = BuildTipAr(safe.Cause, hasCheckpoint, checkpointLabel);
                    content.PrimaryButtonLabel = hasCheckpoint ? "استعادة آخر نقطة حفظ" : "لا يوجد حفظ متاح";
                    content.SecondaryButtonLabel = "العودة إلى السفينة الأم";
                    content.KeyHint = hasCheckpoint
                        ? "[ENTER] استعادة الحفظ · اختر وجهتك"
                        : "[ENTER] العودة إلى السفينة الأم";
                    break;

                default:
                    content.Kicker = "COSMIC VOID — SIGNAL LOST";
                    content.Title = "SHIP DESTROYED";
                    content.Body = BuildBodyEn(restored, hasCheckpoint, checkpointLabel);
                    content.XpLine = BuildXpLineEn(xpLost, xpFormatted, levelsLost, levelBefore, levelAfter, hasCheckpoint);
                    content.Tip = BuildTipEn(safe.Cause, hasCheckpoint, checkpointLabel);
                    content.PrimaryButtonLabel = hasCheckpoint ? "REWIND LAST SAVE" : "NO SAVE AVAILABLE";
                    content.SecondaryButtonLabel = "RETURN TO MOTHERSHIP";
                    content.KeyHint = hasCheckpoint
                        ? "[ENTER] Rewind · Choose a destination"
                        : "[ENTER] Return to Mothership";
                    break;
            }

            return content;
        }

        private static string BuildCauseLine(SpaceDeathCause cause, string source, string sector, GameLanguage lang)
        {
            string label = GetCauseLabel(cause, lang);
            string result = label;
            if (!string.IsNullOrEmpty(source))
                result = result + " — " + source;
            if (!string.IsNullOrEmpty(sector))
                result = result + " · " + sector;
            return result;
        }

        private static string GetCauseLabel(SpaceDeathCause cause, GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                    switch (cause)
                    {
                        case SpaceDeathCause.EnemyFire: return "Causa: Fogo inimigo em órbita";
                        case SpaceDeathCause.WarpPlanetCollision: return "Causa: Colisão de dobra com corpo celeste";
                        case SpaceDeathCause.CometImpact: return "Causa: Impacto direto de cometa";
                        case SpaceDeathCause.BlackHoleHorizon: return "Causa: Horizonte de eventos de buraco negro";
                        case SpaceDeathCause.CosmicMine: return "Causa: Detonação de mina ou anomalia cósmica";
                        case SpaceDeathCause.SiegeBattery: return "Causa: Barragem de bateria de cerco orbital";
                        case SpaceDeathCause.SpaceMonster: return "Causa: Ataque de monstro espacial";
                        case SpaceDeathCause.FleetBattle: return "Causa: Fogo cruzado de frota inimiga";
                        case SpaceDeathCause.ShipCollision: return "Causa: Colisão frontal entre naves";
                        default: return "Causa: Falha catastrófica de casco no vazio";
                    }

                case GameLanguage.PT:
                    switch (cause)
                    {
                        case SpaceDeathCause.EnemyFire: return "Causa: Fogo inimigo em órbita";
                        case SpaceDeathCause.WarpPlanetCollision: return "Causa: Colisão de dobra com corpo celeste";
                        case SpaceDeathCause.CometImpact: return "Causa: Impacto direto de cometa";
                        case SpaceDeathCause.BlackHoleHorizon: return "Causa: Horizonte de eventos de buraco negro";
                        case SpaceDeathCause.CosmicMine: return "Causa: Detonação de mina ou anomalia cósmica";
                        case SpaceDeathCause.SiegeBattery: return "Causa: Barragem de bateria de cerco orbital";
                        case SpaceDeathCause.SpaceMonster: return "Causa: Ataque de monstro espacial";
                        case SpaceDeathCause.FleetBattle: return "Causa: Fogo cruzado de frota hostil";
                        case SpaceDeathCause.ShipCollision: return "Causa: Colisão frontal entre naves";
                        default: return "Causa: Falha catastrófica do casco no vazio";
                    }

                case GameLanguage.EN:
                    switch (cause)
                    {
                        case SpaceDeathCause.EnemyFire: return "Cause: Hostile orbital fire";
                        case SpaceDeathCause.WarpPlanetCollision: return "Cause: Warp collision inside a celestial body";
                        case SpaceDeathCause.CometImpact: return "Cause: Direct comet impact";
                        case SpaceDeathCause.BlackHoleHorizon: return "Cause: Black hole event horizon collapse";
                        case SpaceDeathCause.CosmicMine: return "Cause: Cosmic mine or anomaly detonation";
                        case SpaceDeathCause.SiegeBattery: return "Cause: Orbital siege battery barrage";
                        case SpaceDeathCause.SpaceMonster: return "Cause: Space monster assault";
                        case SpaceDeathCause.FleetBattle: return "Cause: Hostile fleet crossfire";
                        case SpaceDeathCause.ShipCollision: return "Cause: Head-on ship collision";
                        default: return "Cause: Catastrophic hull failure in the void";
                    }

                case GameLanguage.FR:
                    switch (cause)
                    {
                        case SpaceDeathCause.EnemyFire: return "Cause : Tir ennemi en orbite";
                        case SpaceDeathCause.WarpPlanetCollision: return "Cause : Collision de saut avec un astre";
                        case SpaceDeathCause.CometImpact: return "Cause : Impact direct d'une comète";
                        case SpaceDeathCause.BlackHoleHorizon: return "Cause : Horizon des événements d'un trou noir";
                        case SpaceDeathCause.CosmicMine: return "Cause : Détonation de mine ou d'anomalie cosmique";
                        case SpaceDeathCause.SiegeBattery: return "Cause : Barrage de batterie de siège orbitale";
                        case SpaceDeathCause.SpaceMonster: return "Cause : Assaut d'un monstre spatial";
                        case SpaceDeathCause.FleetBattle: return "Cause : Tirs croisés d'une flotte hostile";
                        case SpaceDeathCause.ShipCollision: return "Cause : Collision frontale entre vaisseaux";
                        default: return "Cause : Rupture catastrophique de coque dans le vide";
                    }

                case GameLanguage.AL:
                    switch (cause)
                    {
                        case SpaceDeathCause.EnemyFire: return "Ursache: Feindliches Orbitalfeuer";
                        case SpaceDeathCause.WarpPlanetCollision: return "Ursache: Warp-Kollision mit einem Himmelskörper";
                        case SpaceDeathCause.CometImpact: return "Ursache: Direkter Kometeneinschlag";
                        case SpaceDeathCause.BlackHoleHorizon: return "Ursache: Ereignishorizont eines Schwarzen Lochs";
                        case SpaceDeathCause.CosmicMine: return "Ursache: Kosmische Mine oder Anomalie";
                        case SpaceDeathCause.SiegeBattery: return "Ursache: Sperrfeuer einer Belagerungsbatterie";
                        case SpaceDeathCause.SpaceMonster: return "Ursache: Angriff eines Weltraummonsters";
                        case SpaceDeathCause.FleetBattle: return "Ursache: Kreuzfeuer einer feindlichen Flotte";
                        case SpaceDeathCause.ShipCollision: return "Ursache: Frontalzusammenstoß zwischen Schiffen";
                        default: return "Ursache: Katastrophales Hüllenversagen im All";
                    }

                case GameLanguage.CH:
                    switch (cause)
                    {
                        case SpaceDeathCause.EnemyFire: return "毁损原因：轨道敌方火力击中";
                        case SpaceDeathCause.WarpPlanetCollision: return "毁损原因：跃迁坠入天体内部";
                        case SpaceDeathCause.CometImpact: return "毁损原因：遭受彗星正面撞击";
                        case SpaceDeathCause.BlackHoleHorizon: return "毁损原因：坠入黑洞事件视界";
                        case SpaceDeathCause.CosmicMine: return "毁损原因：触发宇宙水雷或空间异常";
                        case SpaceDeathCause.SiegeBattery: return "毁损原因：轨道攻城炮台齐射";
                        case SpaceDeathCause.SpaceMonster: return "毁损原因：遭受星海巨兽袭击";
                        case SpaceDeathCause.FleetBattle: return "毁损原因：陷入敌方舰队交叉火力";
                        case SpaceDeathCause.ShipCollision: return "毁损原因：舰船迎面相撞";
                        default: return "毁损原因：虚空中的致命船体失压";
                    }

                case GameLanguage.AR:
                    switch (cause)
                    {
                        case SpaceDeathCause.EnemyFire: return "السبب: نيران معادية في المدار";
                        case SpaceDeathCause.WarpPlanetCollision: return "السبب: اصطدام طي فضائي بجرم سماوي";
                        case SpaceDeathCause.CometImpact: return "السبب: اصطدام مباشر بمذنب";
                        case SpaceDeathCause.BlackHoleHorizon: return "السبب: انهيار داخل أفق حدث ثقب أسود";
                        case SpaceDeathCause.CosmicMine: return "السبب: انفجار لغم كوني أو شذوذ فضائي";
                        case SpaceDeathCause.SiegeBattery: return "السبب: قصف بطارية حصار مدارية";
                        case SpaceDeathCause.SpaceMonster: return "السبب: هجوم وحش فضائي";
                        case SpaceDeathCause.FleetBattle: return "السبب: نيران متقاطعة من أسطول معاد";
                        case SpaceDeathCause.ShipCollision: return "السبب: تصادم أمامي بين السفن";
                        default: return "السبب: انهيار كارثي للهيكل في الفراغ";
                    }

                default:
                    return GetCauseLabel(cause, GameLanguage.EN);
            }
        }

        private static string BuildBodyBr(bool restored, bool hasCheckpoint, string checkpointLabel)
        {
            if (restored)
                return "O casco se partiu no silêncio orbital e sua baliza foi silenciada. O Éter já rebobinou a linha temporal até o último save espacial gravado.";
            if (hasCheckpoint)
            {
                return string.IsNullOrEmpty(checkpointLabel)
                    ? "Seu casco rompeu na escuridão entre as estrelas e a telemetria perdeu o pulso. Escolha rebobinar até o último save espacial ou recuar imediatamente para a Nave-Mãe."
                    : "Seu casco rompeu na escuridão entre as estrelas. Rebobine para o save gravado (" + checkpointLabel + ") ou recue imediatamente para o hangar da Nave-Mãe.";
            }
            return "Seu casco rompeu na escuridão entre as estrelas. Não há um save espacial anterior gravado nesta campanha — retorne à Nave-Mãe para reparar a nave e retomar o voo.";
        }

        private static string BuildBodyPt(bool restored, bool hasCheckpoint, string checkpointLabel)
        {
            if (restored)
                return "O casco cedeu no silêncio orbital e a baliza apagou-se. O Éter já repôs a linha temporal a partir do último save espacial guardado.";
            if (hasCheckpoint)
            {
                return string.IsNullOrEmpty(checkpointLabel)
                    ? "O casco partiu-se na escuridão entre as estrelas e a telemetria perdeu o sinal. Escolha rebobinar até ao último save espacial ou regressar de imediato à Nave-Mãe."
                    : "O casco partiu-se na escuridão entre as estrelas. Rebobine até ao save guardado (" + checkpointLabel + ") ou regresse de imediato ao hangar da Nave-Mãe.";
            }
            return "O casco partiu-se na escuridão entre as estrelas. Não existe um save espacial anterior nesta campanha — regresse à Nave-Mãe para reparar a nave e retomar a missão.";
        }

        private static string BuildBodyEn(bool restored, bool hasCheckpoint, string checkpointLabel)
        {
            if (restored)
                return "Your hull shattered in orbital silence and the beacon went dark. The Aether has already rewound the timeline to your last saved space checkpoint.";
            if (hasCheckpoint)
            {
                return string.IsNullOrEmpty(checkpointLabel)
                    ? "Your hull broke apart in the abyss between the stars and telemetry flatlined. Rewind to your last saved space checkpoint or withdraw straight to the Mothership."
                    : "Your hull broke apart in the abyss between the stars. Rewind to your saved checkpoint (" + checkpointLabel + ") or withdraw straight to the Mothership.";
            }
            return "Your hull broke apart in the abyss between the stars. No earlier space save exists for this campaign — return to the Mothership to repair and relaunch.";
        }

        private static string BuildBodyFr(bool restored, bool hasCheckpoint, string checkpointLabel)
        {
            if (restored)
                return "Votre coque s'est brisée dans le silence orbital et la balise s'est tue. L'Éther a déjà rembobiné la chronologie jusqu'à la dernière sauvegarde spatiale.";
            if (hasCheckpoint)
            {
                return string.IsNullOrEmpty(checkpointLabel)
                    ? "Votre coque s'est disloquée dans l'abîme stellaire et la télémétrie s'est éteinte. Rembobinez vers la dernière sauvegarde spatiale ou repliez-vous vers le vaisseau-mère."
                    : "Votre coque s'est disloquée dans l'abîme stellaire. Rembobinez vers la sauvegarde (" + checkpointLabel + ") ou repliez-vous vers le vaisseau-mère.";
            }
            return "Votre coque s'est disloquée dans l'abîme stellaire. Aucune sauvegarde spatiale antérieure n'est disponible — retournez au vaisseau-mère pour réparer le navire.";
        }

        private static string BuildBodyAl(bool restored, bool hasCheckpoint, string checkpointLabel)
        {
            if (restored)
                return "Deine Hülle zerbrach in der orbitalen Stille und das Signal erlosch. Der Äther hat die Zeitlinie bereits zum letzten Weltraum-Speicherstand zurückgespult.";
            if (hasCheckpoint)
            {
                return string.IsNullOrEmpty(checkpointLabel)
                    ? "Deine Hülle zerbarst in der Dunkelheit zwischen den Sternen. Spule zum letzten Weltraum-Speicherstand zurück oder ziehe dich sofort zum Mutterschiff zurück."
                    : "Deine Hülle zerbarst in der Dunkelheit zwischen den Sternen. Spule zum Speicherstand (" + checkpointLabel + ") zurück oder kehre sofort zum Mutterschiff zurück.";
            }
            return "Deine Hülle zerbarst in der Dunkelheit zwischen den Sternen. Für diese Kampagne gibt es keinen früheren Weltraum-Speicherstand — kehre zur Reparatur zum Mutterschiff zurück.";
        }

        private static string BuildBodyCh(bool restored, bool hasCheckpoint, string checkpointLabel)
        {
            if (restored)
                return "舰体在轨道死寂中解体，信标彻底熄灭。以太已将时间线回溯至上一次星际存档。";
            if (hasCheckpoint)
            {
                return string.IsNullOrEmpty(checkpointLabel)
                    ? "你的舰体在星辰之间的深渊中碎裂，遥测信号中断。你可以回溯至上次星际存档，或立即撤回母舰整备。"
                    : "你的舰体在星辰之间的深渊中碎裂。你可以回溯至存档（" + checkpointLabel + "），或立即撤回母舰整备。";
            }
            return "你的舰体在星辰之间的深渊中碎裂。当前战役尚无更早的星际存档——请返回母舰维修后重新起航。";
        }

        private static string BuildBodyAr(bool restored, bool hasCheckpoint, string checkpointLabel)
        {
            if (restored)
                return "تحطم هيكل سفينتك في صمت المدار وانقطعت الإشارة. لقد أعاد الأثير خط الزمن بالفعل إلى آخر نقطة حفظ فضائية.";
            if (hasCheckpoint)
            {
                return string.IsNullOrEmpty(checkpointLabel)
                    ? "تحطم هيكل سفينتك في ظلام الفضاء وتوقفت القياسات عن البث. اختر استعادة آخر نقطة حفظ فضائية أو التراجع فوراً إلى السفينة الأم."
                    : "تحطم هيكل سفينتك في ظلام الفضاء. يمكنك استعادة نقطة الحفظ (" + checkpointLabel + ") أو التراجع فوراً إلى السفينة الأم.";
            }
            return "تحطم هيكل سفينتك في ظلام الفضاء. لا توجد نقطة حفظ فضائية سابقة لهذه الحملة — عد إلى السفينة الأم للإصلاح ومعاودة الإطلاق.";
        }

        private static string BuildXpLineBr(int xpLost, string xpFormatted, int levelsLost, int levelBefore, int levelAfter, bool hasCheckpoint)
        {
            if (xpLost > 0 && levelsLost > 0)
                return "XP não consolidado perdido: " + xpFormatted + " · Níveis perdidos: " + levelsLost + " (Nv. " + levelBefore + " para Nv. " + levelAfter + ")";
            if (xpLost > 0)
                return "XP não consolidado perdido nesta destruição: " + xpFormatted;
            if (levelsLost > 0)
                return "Níveis perdidos nesta destruição: " + levelsLost + " (Nv. " + levelBefore + " para Nv. " + levelAfter + ")";
            return hasCheckpoint
                ? "Nenhum XP não consolidado foi perdido — o último save espacial segue íntegro."
                : "Nenhum XP não consolidado foi perdido — não há save espacial anterior.";
        }

        private static string BuildXpLinePt(int xpLost, string xpFormatted, int levelsLost, int levelBefore, int levelAfter, bool hasCheckpoint)
        {
            if (xpLost > 0 && levelsLost > 0)
                return "XP não consolidado perdido: " + xpFormatted + " · Níveis perdidos: " + levelsLost + " (Nv. " + levelBefore + " para Nv. " + levelAfter + ")";
            if (xpLost > 0)
                return "XP não consolidado perdido nesta destruição: " + xpFormatted;
            if (levelsLost > 0)
                return "Níveis perdidos nesta destruição: " + levelsLost + " (Nv. " + levelBefore + " para Nv. " + levelAfter + ")";
            return hasCheckpoint
                ? "Não foi perdido XP não consolidado — o último save espacial permanece intacto."
                : "Não foi perdido XP não consolidado — não existe save espacial anterior.";
        }

        private static string BuildXpLineEn(int xpLost, string xpFormatted, int levelsLost, int levelBefore, int levelAfter, bool hasCheckpoint)
        {
            if (xpLost > 0 && levelsLost > 0)
                return "Unconsolidated XP lost: " + xpFormatted + " · Levels lost: " + levelsLost + " (Lv. " + levelBefore + " to Lv. " + levelAfter + ")";
            if (xpLost > 0)
                return "Unconsolidated XP lost in this destruction: " + xpFormatted;
            if (levelsLost > 0)
                return "Levels lost in this destruction: " + levelsLost + " (Lv. " + levelBefore + " to Lv. " + levelAfter + ")";
            return hasCheckpoint
                ? "No unconsolidated XP was lost — your last space save remains intact."
                : "No unconsolidated XP was lost — no prior space save exists.";
        }

        private static string BuildXpLineFr(int xpLost, string xpFormatted, int levelsLost, int levelBefore, int levelAfter, bool hasCheckpoint)
        {
            if (xpLost > 0 && levelsLost > 0)
                return "XP non consolidé perdu : " + xpFormatted + " · Niveaux perdus : " + levelsLost + " (Niv. " + levelBefore + " à Niv. " + levelAfter + ")";
            if (xpLost > 0)
                return "XP non consolidé perdu lors de la destruction : " + xpFormatted;
            if (levelsLost > 0)
                return "Niveaux perdus lors de la destruction : " + levelsLost + " (Niv. " + levelBefore + " à Niv. " + levelAfter + ")";
            return hasCheckpoint
                ? "Aucun XP non consolidé perdu — la dernière sauvegarde spatiale reste intacte."
                : "Aucun XP non consolidé perdu — aucune sauvegarde spatiale antérieure.";
        }

        private static string BuildXpLineAl(int xpLost, string xpFormatted, int levelsLost, int levelBefore, int levelAfter, bool hasCheckpoint)
        {
            if (xpLost > 0 && levelsLost > 0)
                return "Nicht gesicherte EP verloren: " + xpFormatted + " · Stufen verloren: " + levelsLost + " (St. " + levelBefore + " auf St. " + levelAfter + ")";
            if (xpLost > 0)
                return "Bei dieser Zerstörung verlorene EP: " + xpFormatted;
            if (levelsLost > 0)
                return "Bei dieser Zerstörung verlorene Stufen: " + levelsLost + " (St. " + levelBefore + " auf St. " + levelAfter + ")";
            return hasCheckpoint
                ? "Keine ungesicherten EP verloren — dein letzter Speicherstand ist unversehrt."
                : "Keine ungesicherten EP verloren — kein früherer Weltraum-Speicherstand vorhanden.";
        }

        private static string BuildXpLineCh(int xpLost, string xpFormatted, int levelsLost, int levelBefore, int levelAfter, bool hasCheckpoint)
        {
            if (xpLost > 0 && levelsLost > 0)
                return "损失未结算经验：" + xpFormatted + " · 损失等级：" + levelsLost + "（Lv." + levelBefore + " 降至 Lv." + levelAfter + "）";
            if (xpLost > 0)
                return "本次损毁损失的未结算经验：" + xpFormatted;
            if (levelsLost > 0)
                return "本次损毁损失的等级：" + levelsLost + "（Lv." + levelBefore + " 降至 Lv." + levelAfter + "）";
            return hasCheckpoint
                ? "未损失未结算经验——上次星际存档保持完好。"
                : "未损失未结算经验——尚无更早的星际存档。";
        }

        private static string BuildXpLineAr(int xpLost, string xpFormatted, int levelsLost, int levelBefore, int levelAfter, bool hasCheckpoint)
        {
            if (xpLost > 0 && levelsLost > 0)
                return "الخبرة غير المثبتة المفقودة: " + xpFormatted + " · المستويات المفقودة: " + levelsLost + " (المستوى " + levelBefore + " إلى " + levelAfter + ")";
            if (xpLost > 0)
                return "الخبرة غير المثبتة المفقودة في هذا التدمير: " + xpFormatted;
            if (levelsLost > 0)
                return "المستويات المفقودة في هذا التدمير: " + levelsLost + " (المستوى " + levelBefore + " إلى " + levelAfter + ")";
            return hasCheckpoint
                ? "لم تفقد أي خبرة غير مثبتة — آخر نقطة حفظ فضائية ما زالت سليمة."
                : "لم تفقد أي خبرة غير مثبتة — لا توجد نقطة حفظ فضائية سابقة.";
        }

        private static string BuildTipBr(SpaceDeathCause cause, bool hasCheckpoint, string checkpointLabel)
        {
            string suffix = hasCheckpoint && !string.IsNullOrEmpty(checkpointLabel)
                ? " Último save: " + checkpointLabel + "."
                : string.Empty;
            switch (cause)
            {
                case SpaceDeathCause.WarpPlanetCollision:
                    return "Verifique a rota e a margem orbital antes de acionar a dobra para não materializar dentro de astros." + suffix;
                case SpaceDeathCause.CometImpact:
                    return "Acompanhe a trilha incandescente dos cometas e desvie lateralmente antes do cruzamento de órbita." + suffix;
                case SpaceDeathCause.BlackHoleHorizon:
                    return "Acione a dobra quântica [TAB] assim que o alerta de maré surgir para escapar do horizonte de eventos." + suffix;
                case SpaceDeathCause.CosmicMine:
                    return "Mantenha distância de minas gravitacionais e neutralize anomalias à distância com disparos de precisão." + suffix;
                case SpaceDeathCause.SiegeBattery:
                    return "Elimine as baterias de cerco antes da sobrecarga e use propulsores laterais para quebrar a mira." + suffix;
                case SpaceDeathCause.SpaceMonster:
                    return "Observe os telégrafos de ataque dos monstros espaciais e recarregue os escudos antes de avançar." + suffix;
                case SpaceDeathCause.FleetBattle:
                    return "Evite mergulhar no centro do fogo cruzado da frota; ataque pelas bordas e salve antes de grandes cercos." + suffix;
                case SpaceDeathCause.ShipCollision:
                    return "Desvie lateralmente ou freie antes do impacto; colisões frontais ignoram escudos, então evite o choque com casco abaixo de 50%." + suffix;
                default:
                    return "Grave seu progresso antes de entrar em setores hostis e recue quando o escudo entrar em estado crítico." + suffix;
            }
        }

        private static string BuildTipPt(SpaceDeathCause cause, bool hasCheckpoint, string checkpointLabel)
        {
            string suffix = hasCheckpoint && !string.IsNullOrEmpty(checkpointLabel)
                ? " Último save: " + checkpointLabel + "."
                : string.Empty;
            switch (cause)
            {
                case SpaceDeathCause.WarpPlanetCollision:
                    return "Confirme a rota e a margem orbital antes de iniciar a dobra para evitar materializar no interior de astros." + suffix;
                case SpaceDeathCause.CometImpact:
                    return "Vigie o rasto incandescente dos cometas e manobre lateralmente antes do cruzamento de órbita." + suffix;
                case SpaceDeathCause.BlackHoleHorizon:
                    return "Ative a dobra quântica [TAB] assim que soar o alerta de maré para escapar ao horizonte de eventos." + suffix;
                case SpaceDeathCause.CosmicMine:
                    return "Mantenha distância das minas gravitacionais e destrua anomalias à distância." + suffix;
                case SpaceDeathCause.SiegeBattery:
                    return "Abata as baterias de cerco antes da sobrecarga e use os propulsores laterais para escapar à mira." + suffix;
                case SpaceDeathCause.SpaceMonster:
                    return "Leia os telégrafos dos monstros espaciais e deixe os escudos recarregarem antes de investir." + suffix;
                case SpaceDeathCause.FleetBattle:
                    return "Evite permanecer no centro do fogo cruzado da frota; flanqueie pelos limites e guarde antes dos combates." + suffix;
                case SpaceDeathCause.ShipCollision:
                    return "Desvie lateralmente ou trave antes do impacto; colisões frontais ignoram escudos, por isso evite choques com casco abaixo de 50%." + suffix;
                default:
                    return "Guarde o progresso antes de entrar em sectores hostis e recue quando o escudo ficar crítico." + suffix;
            }
        }

        private static string BuildTipEn(SpaceDeathCause cause, bool hasCheckpoint, string checkpointLabel)
        {
            string suffix = hasCheckpoint && !string.IsNullOrEmpty(checkpointLabel)
                ? " Last save: " + checkpointLabel + "."
                : string.Empty;
            switch (cause)
            {
                case SpaceDeathCause.WarpPlanetCollision:
                    return "Check your orbital clearance before jumping to warp so you never materialize inside a celestial body." + suffix;
                case SpaceDeathCause.CometImpact:
                    return "Track incoming comet trails early and strafe wide before their orbital lane intersects yours." + suffix;
                case SpaceDeathCause.BlackHoleHorizon:
                    return "Engage quantum warp [TAB] as soon as tidal warnings trigger to break free of the event horizon." + suffix;
                case SpaceDeathCause.CosmicMine:
                    return "Keep clear of gravity mines and detonate cosmic anomalies safely from standoff range." + suffix;
                case SpaceDeathCause.SiegeBattery:
                    return "Destroy orbital siege batteries before overload completes and keep moving laterally to dodge barrages." + suffix;
                case SpaceDeathCause.SpaceMonster:
                    return "Read space monster telegraphs and let your shields recover before closing back in." + suffix;
                case SpaceDeathCause.FleetBattle:
                    return "Stay off the center of fleet crossfire; flank the outer ring and save before committing to major engagements." + suffix;
                case SpaceDeathCause.ShipCollision:
                    return "Strafe clear or brake before impact; head-on collisions bypass shields, so avoid ramming when hull is below 50%." + suffix;
                default:
                    return "Save your progress before entering hostile sectors and pull back whenever shields turn critical." + suffix;
            }
        }

        private static string BuildTipFr(SpaceDeathCause cause, bool hasCheckpoint, string checkpointLabel)
        {
            string suffix = hasCheckpoint && !string.IsNullOrEmpty(checkpointLabel)
                ? " Dernière sauvegarde : " + checkpointLabel + "."
                : string.Empty;
            switch (cause)
            {
                case SpaceDeathCause.WarpPlanetCollision:
                    return "Vérifiez votre dégagement orbital avant le saut afin d'éviter toute matérialisation dans un astre." + suffix;
                case SpaceDeathCause.CometImpact:
                    return "Surveillez la traînée des comètes et déviez latéralement avant le croisement orbital." + suffix;
                case SpaceDeathCause.BlackHoleHorizon:
                    return "Activez le saut quantique [TAB] dès l'alerte de marée pour échapper à l'horizon des événements." + suffix;
                case SpaceDeathCause.CosmicMine:
                    return "Restez à l'écart des mines gravitationnelles et neutralisez les anomalies à distance." + suffix;
                case SpaceDeathCause.SiegeBattery:
                    return "Détruisez les batteries de siège avant la surcharge et utilisez vos propulseurs latéraux." + suffix;
                case SpaceDeathCause.SpaceMonster:
                    return "Anticipez les attaques télégraphiées des monstres spatiaux et rechargez vos boucliers." + suffix;
                case SpaceDeathCause.FleetBattle:
                    return "Évitez le centre des tirs croisés de la flotte et sauvegardez avant chaque grand affrontement." + suffix;
                case SpaceDeathCause.ShipCollision:
                    return "Écartez-vous ou freinez avant l'impact ; les collisions frontales ignorent les boucliers, évitez-les sous 50 % de coque." + suffix;
                default:
                    return "Sauvegardez avant d'explorer des secteurs hostiles et repliez-vous dès que le bouclier faiblit." + suffix;
            }
        }

        private static string BuildTipAl(SpaceDeathCause cause, bool hasCheckpoint, string checkpointLabel)
        {
            string suffix = hasCheckpoint && !string.IsNullOrEmpty(checkpointLabel)
                ? " Letzter Stand: " + checkpointLabel + "."
                : string.Empty;
            switch (cause)
            {
                case SpaceDeathCause.WarpPlanetCollision:
                    return "Prüfe vor jedem Warp-Sprung den Orbitalabstand, um nicht in einem Himmelskörper zu materialisieren." + suffix;
                case SpaceDeathCause.CometImpact:
                    return "Verfolge die Leuchtspur von Kometen frühzeitig und weiche seitlich aus." + suffix;
                case SpaceDeathCause.BlackHoleHorizon:
                    return "Zünde den Quanten-Warp [TAB] sofort bei Gezeitenwarnung, um dem Ereignishorizont zu entkommen." + suffix;
                case SpaceDeathCause.CosmicMine:
                    return "Halte Abstand zu Gravitationsminen und zerstöre Anomalien aus sicherer Entfernung." + suffix;
                case SpaceDeathCause.SiegeBattery:
                    return "Schalte Belagerungsbatterien vor der Überladung aus und bleibe in seitlicher Bewegung." + suffix;
                case SpaceDeathCause.SpaceMonster:
                    return "Achte auf die Angriffsvorzeichen der Weltraummonster und lade die Schilde rechtzeitig nach." + suffix;
                case SpaceDeathCause.FleetBattle:
                    return "Meide das Zentrum des Flottenfeuers, greife über die Flanken an und speichere vor großen Gefechten." + suffix;
                case SpaceDeathCause.ShipCollision:
                    return "Weiche seitlich aus oder bremse vor dem Aufprall; Frontalkollisionen umgehen Schilde, vermeide sie unter 50 % Hülle." + suffix;
                default:
                    return "Speichere deinen Fortschritt vor feindlichen Sektoren und ziehe dich bei kritischen Schilden zurück." + suffix;
            }
        }

        private static string BuildTipCh(SpaceDeathCause cause, bool hasCheckpoint, string checkpointLabel)
        {
            string suffix = hasCheckpoint && !string.IsNullOrEmpty(checkpointLabel)
                ? " 最近存档：" + checkpointLabel + "。"
                : string.Empty;
            switch (cause)
            {
                case SpaceDeathCause.WarpPlanetCollision:
                    return "启动跃迁前请确认轨道安全距离，避免在天体内部具现。" + suffix;
                case SpaceDeathCause.CometImpact:
                    return "提前观察彗星尾迹并横向规避，避免进入其撞击轨道。" + suffix;
                case SpaceDeathCause.BlackHoleHorizon:
                    return "潮汐警报响起时立即按下 [TAB] 量子跃迁，挣脱事件视界引力。" + suffix;
                case SpaceDeathCause.CosmicMine:
                    return "远离引力水雷，并在安全距离外提前摧毁空间异常。" + suffix;
                case SpaceDeathCause.SiegeBattery:
                    return "在过载完成前优先摧毁轨道攻城炮台，并持续侧移规避齐射。" + suffix;
                case SpaceDeathCause.SpaceMonster:
                    return "留意星海巨兽的攻击预警，并在护盾恢复后再重新接战。" + suffix;
                case SpaceDeathCause.FleetBattle:
                    return "切勿停留在敌方舰队交叉火力中心，建议从外围包抄并在大战前存档。" + suffix;
                case SpaceDeathCause.ShipCollision:
                    return "撞击前及时侧移或减速；迎面相撞会无视护盾，船体低于50%时切勿直接冲撞。" + suffix;
                default:
                    return "进入危险星域前请提前存档，护盾告急时及时撤离。" + suffix;
            }
        }

        private static string BuildTipAr(SpaceDeathCause cause, bool hasCheckpoint, string checkpointLabel)
        {
            string suffix = hasCheckpoint && !string.IsNullOrEmpty(checkpointLabel)
                ? " آخر حفظ: " + checkpointLabel + "."
                : string.Empty;
            switch (cause)
            {
                case SpaceDeathCause.WarpPlanetCollision:
                    return "تحقق من خلو المسار المداري قبل قفزة الطي لتجنب التجسد داخل الأجرام السماوية." + suffix;
                case SpaceDeathCause.CometImpact:
                    return "راقب مسار المذنبات مبكراً وقم بالمناورة الجانبية قبل تقاطع مدارها معك." + suffix;
                case SpaceDeathCause.BlackHoleHorizon:
                    return "فعّل الطي الكمي [TAB] فور ظهور تحذير المد للهروب من أفق الحدث." + suffix;
                case SpaceDeathCause.CosmicMine:
                    return "حافظ على مسافة آمنة من الألغام الجاذبية ودمر الشذوذ الفضائي من بعيد." + suffix;
                case SpaceDeathCause.SiegeBattery:
                    return "دمر بطاريات الحصار المدارية قبل اكتمال التحميل الزائد وتحرك جانبياً لتفادي القصف." + suffix;
                case SpaceDeathCause.SpaceMonster:
                    return "انتبه لمؤشرات هجوم الوحوش الفضائية وأعد شحن الدروع قبل الاقتراب مجدداً." + suffix;
                case SpaceDeathCause.FleetBattle:
                    return "تجنب البقاء في وسط نيران الأسطول المتقاطعة وهاجم من الأطراف مع الحفظ قبل المعارك الكبرى." + suffix;
                case SpaceDeathCause.ShipCollision:
                    return "ناور جانبياً أو اكبح السرعة قبل الاصطدام؛ فالتصادم الأمامي يتجاوز الدروع، لذا تجنبه عندما ينخفض الهيكل عن 50%." + suffix;
                default:
                    return "احفظ تقدمك قبل دخول القطاعات المعادية وانسحب عندما تصبح الدروع حرجة." + suffix;
            }
        }

        private static string CleanText(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        private static string CleanSourceForDisplay(string value)
        {
            string clean = CleanText(value);
            return clean.TrimEnd('!', '.', ' ');
        }

        private static bool ContainsAnyToken(string lowerText, params string[] tokens)
        {
            for (int i = 0; i < tokens.Length; i++)
            {
                string token = tokens[i];
                if (string.IsNullOrEmpty(token)) continue;
                if (ContainsToken(lowerText, token))
                    return true;
            }
            return false;
        }

        private static bool ContainsToken(string text, string token)
        {
            int start = 0;
            while (start <= text.Length - token.Length)
            {
                int idx = text.IndexOf(token, start, StringComparison.Ordinal);
                if (idx < 0) return false;

                bool requireWordBounds = token.Length <= 5 && token.IndexOf(' ') < 0 && token.IndexOf('_') < 0;
                if (!requireWordBounds)
                    return true;

                bool leftOk = idx == 0 || !char.IsLetter(text[idx - 1]);
                int end = idx + token.Length;
                bool rightOk = end == text.Length || !char.IsLetter(text[end]);
                if (leftOk && rightOk)
                    return true;

                start = idx + 1;
            }
            return false;
        }
    }
}
