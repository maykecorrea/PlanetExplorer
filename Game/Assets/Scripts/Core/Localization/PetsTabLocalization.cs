using PlanetDiscover.Core;

namespace PlanetDiscover.Core.Localization
{
    /// <summary>
    /// Catálogo de localização nos 7 idiomas oficiais (<see cref="GameLanguage.BR"/>, <see cref="GameLanguage.PT"/>,
    /// <see cref="GameLanguage.EN"/>, <see cref="GameLanguage.FR"/>, <see cref="GameLanguage.AL"/>,
    /// <see cref="GameLanguage.CH"/>, <see cref="GameLanguage.AR"/>) para a aba exclusiva de Pets (zero peso / zero espaço).
    /// Zero emojis, glifos proibidos ou Arabic Presentation Forms (compatível com NoBrokenUnicodeIconsInUiTests).
    /// </summary>
    public static class PetsTabLocalization
    {
        /// <summary>Rótulo curto em maiúsculas exibido na barra superior de 10 abas.</summary>
        public static string GetTabLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "PETS";
                case GameLanguage.EN: return "PETS";
                case GameLanguage.FR: return "FAMILIERS";
                case GameLanguage.AL: return "PETS";
                case GameLanguage.CH: return "宠物";
                case GameLanguage.AR: return "مرافقون";
                default:              return "PETS";
            }
        }

        /// <summary>Subtítulo compacto da aba indicando quantidade obtida e peso zero.</summary>
        public static string GetTabSubtitle(GameLanguage lang, int ownedCount)
        {
            int safeCount = ownedCount < 0 ? 0 : ownedCount;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                case GameLanguage.EN:
                case GameLanguage.FR:
                case GameLanguage.AL:
                case GameLanguage.CH:
                case GameLanguage.AR:
                default:
                    return $"{safeCount} · 0 kg";
            }
        }

        /// <summary>Título principal exibido no cabeçalho da aba de Pets.</summary>
        public static string GetHeaderTitle(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "COLEÇÃO DE PETS";
                case GameLanguage.EN: return "PET COLLECTION";
                case GameLanguage.FR: return "COLLECTION DE FAMILIERS";
                case GameLanguage.AL: return "BEGLEITER-SAMMLUNG";
                case GameLanguage.CH: return "宠物收藏";
                case GameLanguage.AR: return "مجموعة المرافقين";
                default:              return "COLEÇÃO DE PETS";
            }
        }

        /// <summary>Selo com a contagem de pets obtidos frente ao catálogo total.</summary>
        public static string GetOwnedSummaryBadge(GameLanguage lang, int ownedCount, int totalCatalog)
        {
            int safeOwned = ownedCount < 0 ? 0 : ownedCount;
            int safeTotal = totalCatalog < 0 ? 0 : totalCatalog;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return $"{safeOwned} / {safeTotal} obtidos";
                case GameLanguage.EN: return $"{safeOwned} / {safeTotal} owned";
                case GameLanguage.FR: return $"{safeOwned} / {safeTotal} obtenus";
                case GameLanguage.AL: return $"{safeOwned} / {safeTotal} im Besitz";
                case GameLanguage.CH: return $"已拥有 {safeOwned} / {safeTotal}";
                case GameLanguage.AR: return $"{safeOwned} / {safeTotal} مملوك";
                default:              return $"{safeOwned} / {safeTotal} obtidos";
            }
        }

        /// <summary>Selo destacando que pets não ocupam peso nem espaço na mochila.</summary>
        public static string GetZeroWeightSpaceBadge(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "0 kg · 0 espaços";
                case GameLanguage.EN: return "0 kg · 0 slots";
                case GameLanguage.FR: return "0 kg · 0 emplacements";
                case GameLanguage.AL: return "0 kg · 0 Plätze";
                case GameLanguage.CH: return "0 kg · 0 格";
                case GameLanguage.AR: return "0 kg · 0 مساحة";
                default:              return "0 kg · 0 espaços";
            }
        }

        /// <summary>Indicador de qual herói está selecionado para receber o pet.</summary>
        public static string GetEquippingForLabel(GameLanguage lang, string heroName)
        {
            string safeHero = string.IsNullOrWhiteSpace(heroName) ? "-" : heroName.Trim();
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return $"Equipando em: {safeHero}";
                case GameLanguage.EN: return $"Equipping on: {safeHero}";
                case GameLanguage.FR: return $"Équipement sur : {safeHero}";
                case GameLanguage.AL: return $"Ausrüsten für: {safeHero}";
                case GameLanguage.CH: return $"装备对象：{safeHero}";
                case GameLanguage.AR: return $"التجهيز على: {safeHero}";
                default:              return $"Equipando em: {safeHero}";
            }
        }

        /// <summary>Rótulo do filtro que exibe todos os tiers de pets.</summary>
        public static string GetFilterAllLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "TODOS";
                case GameLanguage.EN: return "ALL";
                case GameLanguage.FR: return "TOUS";
                case GameLanguage.AL: return "ALLE";
                case GameLanguage.CH: return "全部";
                case GameLanguage.AR: return "الكل";
                default:              return "TODOS";
            }
        }

        /// <summary>Rótulo compacto dos filtros de tier (T1..T6).</summary>
        public static string GetFilterTierLabel(GameLanguage lang, int tier)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                case GameLanguage.EN:
                case GameLanguage.FR:
                case GameLanguage.AL:
                case GameLanguage.CH:
                case GameLanguage.AR:
                default:
                    return $"T{tier}";
            }
        }

        /// <summary>Selo exibido no pet equipado pelo herói selecionado.</summary>
        public static string GetEquippedBadge(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "EQUIPADO";
                case GameLanguage.EN: return "EQUIPPED";
                case GameLanguage.FR: return "ÉQUIPÉ";
                case GameLanguage.AL: return "AUSGERÜSTET";
                case GameLanguage.CH: return "已装备";
                case GameLanguage.AR: return "مجهز";
                default:              return "EQUIPADO";
            }
        }

        /// <summary>Selo exibido no pet equipado por outro membro do grupo.</summary>
        public static string GetEquippedOnOtherBadge(GameLanguage lang, string ownerName)
        {
            string safeOwner = string.IsNullOrWhiteSpace(ownerName) ? "-" : ownerName.Trim();
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return $"EM {safeOwner}";
                case GameLanguage.EN: return $"ON {safeOwner}";
                case GameLanguage.FR: return $"SUR {safeOwner}";
                case GameLanguage.AL: return $"BEI {safeOwner}";
                case GameLanguage.CH: return $"由 {safeOwner} 装备";
                case GameLanguage.AR: return $"مع {safeOwner}";
                default:              return $"EM {safeOwner}";
            }
        }

        /// <summary>Título da seção do pet atualmente equipado.</summary>
        public static string GetCurrentlyEquippedTitle(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "PET EQUIPADO";
                case GameLanguage.EN: return "EQUIPPED PET";
                case GameLanguage.FR: return "FAMILIER ÉQUIPÉ";
                case GameLanguage.AL: return "AUSGERÜSTETER BEGLEITER";
                case GameLanguage.CH: return "当前装备的宠物";
                case GameLanguage.AR: return "المرافق المجهز";
                default:              return "PET EQUIPADO";
            }
        }

        /// <summary>Texto exibido quando nenhum pet está equipado no herói selecionado.</summary>
        public static string GetNoPetEquippedLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "Nenhum pet equipado";
                case GameLanguage.EN: return "No pet equipped";
                case GameLanguage.FR: return "Aucun familier équipé";
                case GameLanguage.AL: return "Kein Begleiter ausgerüstet";
                case GameLanguage.CH: return "未装备宠物";
                case GameLanguage.AR: return "لا يوجد مرافق مجهز";
                default:              return "Nenhum pet equipado";
            }
        }

        /// <summary>Rótulo do botão primário para equipar o pet selecionado.</summary>
        public static string GetEquipButtonLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "EQUIPAR PET";
                case GameLanguage.EN: return "EQUIP PET";
                case GameLanguage.FR: return "ÉQUIPER FAMILIER";
                case GameLanguage.AL: return "BEGLEITER AUSRÜSTEN";
                case GameLanguage.CH: return "装备宠物";
                case GameLanguage.AR: return "تجهيز المرافق";
                default:              return "EQUIPAR PET";
            }
        }

        /// <summary>Rótulo do botão primário para desequipar o pet atual.</summary>
        public static string GetUnequipButtonLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "DESEQUIPAR";
                case GameLanguage.EN: return "UNEQUIP";
                case GameLanguage.FR: return "RETIRER";
                case GameLanguage.AL: return "ABLEGEN";
                case GameLanguage.CH: return "卸下";
                case GameLanguage.AR: return "إلغاء التجهيز";
                default:              return "DESEQUIPAR";
            }
        }

        /// <summary>Rótulo do botão que abre o inspetor 3D em tela cheia.</summary>
        public static string GetInspect3DButtonLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "INSPECIONAR 3D";
                case GameLanguage.EN: return "INSPECT 3D";
                case GameLanguage.FR: return "INSPECTER 3D";
                case GameLanguage.AL: return "3D PRÜFEN";
                case GameLanguage.CH: return "3D 查看";
                case GameLanguage.AR: return "معاينة 3D";
                default:              return "INSPECIONAR 3D";
            }
        }

        /// <summary>Rótulo do botão que abre o painel de engastes de gemas do pet.</summary>
        public static string GetOpenGemSocketsButtonLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "ENGASTES DE GEMAS";
                case GameLanguage.EN: return "GEM SOCKETS";
                case GameLanguage.FR: return "SERTISSAGES";
                case GameLanguage.AL: return "EDELSTEINFASSUNGEN";
                case GameLanguage.CH: return "宝石镶嵌";
                case GameLanguage.AR: return "فتحات الأحجار";
                default:              return "ENGASTES DE GEMAS";
            }
        }

        /// <summary>Selo de proteção permanente contra venda e descarte.</summary>
        public static string GetProtectedSealLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "Protegido · Inalienável";
                case GameLanguage.EN: return "Protected · Soulbound";
                case GameLanguage.FR: return "Protégé · Inaliénable";
                case GameLanguage.AL: return "Geschützt · Unveräußerlich";
                case GameLanguage.CH: return "受保护 · 不可丢弃";
                case GameLanguage.AR: return "محمي · غير قابل للتخلي";
                default:              return "Protegido · Inalienável";
            }
        }

        /// <summary>Título da seção de habilidade passiva do pet.</summary>
        public static string GetPassiveSectionTitle(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "PASSIVA ÚNICA";
                case GameLanguage.EN: return "UNIQUE PASSIVE";
                case GameLanguage.FR: return "PASSIF UNIQUE";
                case GameLanguage.AL: return "EINZIGARTIGES PASSIV";
                case GameLanguage.CH: return "专属被动";
                case GameLanguage.AR: return "ميزة كامنة فريدة";
                default:              return "PASSIVA ÚNICA";
            }
        }

        /// <summary>Texto exibido quando o pet não possui efeito passivo registrado.</summary>
        public static string GetNoPassiveLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "Sem efeito passivo registrado.";
                case GameLanguage.EN: return "No passive effect registered.";
                case GameLanguage.FR: return "Aucun effet passif enregistré.";
                case GameLanguage.AL: return "Kein passiver Effekt vorhanden.";
                case GameLanguage.CH: return "暂无专属被动效果。";
                case GameLanguage.AR: return "لا يوجد تأثير كامن مسجل.";
                default:              return "Sem efeito passivo registrado.";
            }
        }

        /// <summary>Título da seção de atributos base do pet.</summary>
        public static string GetStatsSectionTitle(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "ATRIBUTOS";
                case GameLanguage.EN: return "STATS";
                case GameLanguage.FR: return "ATTRIBUTS";
                case GameLanguage.AL: return "WERTE";
                case GameLanguage.CH: return "属性";
                case GameLanguage.AR: return "الخصائص";
                default:              return "ATRIBUTOS";
            }
        }

        /// <summary>Título da seção de engastes de gemas no inspetor.</summary>
        public static string GetGemsSectionTitle(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "GEMAS";
                case GameLanguage.EN: return "GEMS";
                case GameLanguage.FR: return "GEMMES";
                case GameLanguage.AL: return "EDELSTEINE";
                case GameLanguage.CH: return "宝石";
                case GameLanguage.AR: return "الأحجار";
                default:              return "GEMAS";
            }
        }

        /// <summary>Linha de metadados exibida em tooltips e no inspetor indicando peso e espaço zero.</summary>
        public static string GetMetaWeightSpaceLine(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "Pet Companheiro · 0,0 kg · 0 espaços";
                case GameLanguage.EN: return "Companion Pet · 0.0 kg · 0 slots";
                case GameLanguage.FR: return "Familier Compagnon · 0,0 kg · 0 emplacements";
                case GameLanguage.AL: return "Begleiter · 0,0 kg · 0 Plätze";
                case GameLanguage.CH: return "同伴宠物 · 0.0 kg · 0 格";
                case GameLanguage.AR: return "مرافق · 0.0 kg · 0 مساحة";
                default:              return "Pet Companheiro · 0,0 kg · 0 espaços";
            }
        }

        /// <summary>Título do estado vazio quando não há pets na seleção atual.</summary>
        public static string GetEmptyStateTitle(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "Nenhum pet nesta seleção";
                case GameLanguage.EN: return "No pets match this selection";
                case GameLanguage.FR: return "Aucun familier dans cette sélection";
                case GameLanguage.AL: return "Keine Begleiter in dieser Auswahl";
                case GameLanguage.CH: return "当前筛选下没有宠物";
                case GameLanguage.AR: return "لا يوجد مرافقون في هذا الاختيار";
                default:              return "Nenhum pet nesta seleção";
            }
        }

        /// <summary>Dica explicativa exibida no estado vazio da aba de Pets.</summary>
        public static string GetEmptyStateHint(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "Colecione pets em missões, exploração ou recompensas. Eles aparecem aqui sem ocupar espaço nem peso na mochila.";
                case GameLanguage.EN: return "Collect pets through quests, exploration, or rewards. They appear here without using bag space or weight.";
                case GameLanguage.FR: return "Obtenez des familiers via les quêtes, l'exploration ou les récompenses. Ils s'affichent ici sans encombrer le sac ni ajouter de poids.";
                case GameLanguage.AL: return "Sammle Begleiter durch Quests, Erkundung oder Belohnungen. Sie erscheinen hier ohne Taschenplatz oder Gewicht zu belegen.";
                case GameLanguage.CH: return "通过任务、探索或奖励收集宠物。它们会存放在此处，不占用背包空间与负重。";
                case GameLanguage.AR: return "اجمع المرافقين عبر المهام أو الاستكشاف أو المكافآت. سيظهرون هنا دون استهلاك مساحة أو وزن من الحقيبة.";
                default:              return "Colecione pets em missões, exploração ou recompensas. Eles aparecem aqui sem ocupar espaço nem peso na mochila.";
            }
        }

        /// <summary>Aviso exibido no botão desabilitado quando o pet já está equipado em outro herói.</summary>
        public static string GetEquippedOnOtherHint(GameLanguage lang, string ownerName)
        {
            string safeOwner = string.IsNullOrWhiteSpace(ownerName) ? "-" : ownerName.Trim();
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return $"Já equipado em {safeOwner}. Desequipe lá primeiro para usar aqui.";
                case GameLanguage.EN: return $"Currently equipped on {safeOwner}. Unequip it there first to use here.";
                case GameLanguage.FR: return $"Déjà équipé sur {safeOwner}. Retirez-le d'abord pour l'utiliser ici.";
                case GameLanguage.AL: return $"Bereits bei {safeOwner} ausgerüstet. Lege ihn dort zuerst ab.";
                case GameLanguage.CH: return $"当前由 {safeOwner} 装备中，请先卸下后再装备到此处。";
                case GameLanguage.AR: return $"مجهز حاليا لدى {safeOwner}. قم بإلغاء تجهيزه هناك أولا لاستخدامه هنا.";
                default:              return $"Já equipado em {safeOwner}. Desequipe lá primeiro para usar aqui.";
            }
        }

        /// <summary>Rótulo compacto exibindo cópias duplicadas do mesmo pet.</summary>
        public static string GetDuplicateCountLabel(GameLanguage lang, int count)
        {
            int safeCount = count < 0 ? 0 : count;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                case GameLanguage.EN:
                case GameLanguage.FR:
                case GameLanguage.AL:
                case GameLanguage.CH:
                case GameLanguage.AR:
                default:
                    return $"x{safeCount}";
            }
        }

        /// <summary>Placeholder do campo de busca por nome ou passiva na aba de Pets.</summary>
        public static string GetSearchPlaceholder(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "Buscar pet ou passiva...";
                case GameLanguage.EN: return "Search pet or passive...";
                case GameLanguage.FR: return "Rechercher familier ou passif...";
                case GameLanguage.AL: return "Begleiter oder Passiv suchen...";
                case GameLanguage.CH: return "搜索宠物或被动...";
                case GameLanguage.AR: return "ابحث عن مرافق أو ميزة...";
                default:              return "Buscar pet ou passiva...";
            }
        }

        /// <summary>Dica de cabeçalho explicando que a coleção de pets é separada da mochila.</summary>
        public static string GetAllCatalogStatsHint(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "Todos os pets ficam aqui sem ocupar espaço nem peso na mochila.";
                case GameLanguage.EN: return "All pets stay here without taking up bag space or weight.";
                case GameLanguage.FR: return "Tous les familiers restent ici sans occuper ni place ni poids dans le sac.";
                case GameLanguage.AL: return "Alle Begleiter bleiben hier, ohne Taschenplatz oder Gewicht zu verbrauchen.";
                case GameLanguage.CH: return "所有宠物都会存放在此处，不占用背包空间与负重。";
                case GameLanguage.AR: return "يبقى جميع المرافقين هنا دون استهلاك مساحة أو وزن من الحقيبة.";
                default:              return "Todos os pets ficam aqui sem ocupar espaço nem peso na mochila.";
            }
        }

        /// <summary>Resumo textual da quantidade de engastes de gema disponíveis no pet.</summary>
        public static string GetSlotSummaryTag(GameLanguage lang, int gemSlots)
        {
            int safeSlots = gemSlots < 0 ? 0 : gemSlots;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    if (safeSlots == 0) return "Sem engastes";
                    return safeSlots == 1 ? "1 engaste" : $"{safeSlots} engastes";
                case GameLanguage.EN:
                    if (safeSlots == 0) return "No sockets";
                    return safeSlots == 1 ? "1 socket" : $"{safeSlots} sockets";
                case GameLanguage.FR:
                    if (safeSlots == 0) return "Sans sertissage";
                    return safeSlots == 1 ? "1 sertissage" : $"{safeSlots} sertissages";
                case GameLanguage.AL:
                    if (safeSlots == 0) return "Keine Fassungen";
                    return safeSlots == 1 ? "1 Fassung" : $"{safeSlots} Fassungen";
                case GameLanguage.CH:
                    return safeSlots == 0 ? "无宝石槽" : $"{safeSlots} 个宝石槽";
                case GameLanguage.AR:
                    if (safeSlots == 0) return "بلا فتحات";
                    if (safeSlots == 1) return "فتحة واحدة";
                    if (safeSlots == 2) return "فتحتان";
                    return $"{safeSlots} فتحات";
                default:
                    if (safeSlots == 0) return "Sem engastes";
                    return safeSlots == 1 ? "1 engaste" : $"{safeSlots} engastes";
            }
        }
    }
}
