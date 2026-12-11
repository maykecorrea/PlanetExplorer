using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>
    /// Garante paridade 100% verbatim entre o roteiro oficial unificado dos 5 Chefes (Fase 1 Khar-Dûn e Fase 2 Vael-Mora),
    /// os IDs de áudio (VO_*), os diálogos de VaelMoraDialogueCatalog/VaelLines, retratos e perfis de voz.
    /// </summary>
    public sealed class BossDialogueOfficialScriptTests
    {
        [Test]
        public void Boss1_KharDun_DevoradorDeCrosta_AllOfficialVoiceIdsRegistered()
        {
            var e1 = BossDialogueCatalog.Get(BossDialogueCatalog.VoKharDunCrab01Emergencia);
            Assert.IsNotNull(e1);
            Assert.AreEqual("Ferro estranho... carne fraca... a crosta devora tudo o que cai do céu.", e1.TextPt);
            Assert.IsFalse(e1.IsSfxOnly);

            foreach (var sfxId in new[]
            {
                BossDialogueCatalog.VoKharDunCrab02Laminas,
                BossDialogueCatalog.VoKharDunCrab03Furia50,
                BossDialogueCatalog.VoKharDunCrab04Colapso
            })
            {
                var entry = BossDialogueCatalog.Get(sfxId);
                Assert.IsNotNull(entry, sfxId);
                Assert.IsTrue(entry.IsSfxOnly, sfxId + " deve ser SFX/vocalização pura sem fala articulada");
            }
        }

        [Test]
        public void Boss2_ArvoreAncestral_AllSevenOfficialLinesMatchVerbatim()
        {
            Assert.AreEqual(
                "Antes de abrir a boca, pare. Escute o que está correndo debaixo das suas botas.",
                VaelMoraDialogueCatalog.Cena3GiganteArvore.Lines[0].TextPt);
            Assert.AreEqual(BossDialogueCatalog.VoArvore01Abertura, VaelMoraDialogueCatalog.Cena3GiganteArvore.Lines[0].AudioId);

            Assert.AreEqual(
                "O mundo respira em ciclos... o que sobe cai, o que se parte volta à raiz. E você carrega uma centelha antiga demais para mãos tão apressadas.",
                VaelMoraDialogueCatalog.Cena3GiganteArvore.Lines[1].TextPt);
            Assert.AreEqual(BossDialogueCatalog.VoArvore02Centelha, VaelMoraDialogueCatalog.Cena3GiganteArvore.Lines[1].AudioId);

            Assert.AreEqual(
                "Toda energia tomada exige retorno. Se veio apenas arrancar o que brilha, erga sua lâmina e prove que suporta o peso da terra. Se veio compreender, curve-se e escute.",
                VaelMoraDialogueCatalog.Cena3ArvoreEscolhaLine.TextPt);
            Assert.AreEqual(BossDialogueCatalog.VoArvore03Escolha, VaelMoraDialogueCatalog.Cena3ArvoreEscolhaLine.AudioId);

            Assert.AreEqual(
                "Poucos ainda sabem ouvir antes de cortar. Leve a primeira chave... e leve meus frutos. Mais adiante, uma fome antiga vai testar se você prefere alimentar ou destruir.",
                VaelMoraDialogueCatalog.Cena3GiganteArvore.OutroLines[0].TextPt);
            Assert.AreEqual(BossDialogueCatalog.VoArvore04Pacto, VaelMoraDialogueCatalog.Cena3GiganteArvore.OutroLines[0].AudioId);

            Assert.AreEqual(
                "Então é aço que você oferece à raiz. Que a clareira cobre o preço da sua pressa.",
                VaelMoraDialogueCatalog.Cena3ArvoreCombateInicioLine.TextPt);
            Assert.AreEqual(BossDialogueCatalog.VoArvore05CombateInicio, VaelMoraDialogueCatalog.Cena3ArvoreCombateInicioLine.AudioId);

            Assert.AreEqual(
                "A terra lembra cada passo arrogante!",
                VaelMoraDialogueCatalog.Cena3ArvoreCombateGolpeLine.TextPt);
            Assert.AreEqual(BossDialogueCatalog.VoArvore06CombateGolpe, VaelMoraDialogueCatalog.Cena3ArvoreCombateGolpeLine.AudioId);

            Assert.AreEqual(
                "Você cortou o galho... mas não a raiz. Tome a chave. O tempo à frente não será tão paciente quanto eu.",
                VaelMoraDialogueCatalog.Cena3ArvoreDerrotaLines[0].TextPt);
            Assert.AreEqual(BossDialogueCatalog.VoArvore07Derrota, VaelMoraDialogueCatalog.Cena3ArvoreDerrotaLines[0].AudioId);
        }

        [Test]
        public void Boss3_SerpenteCosmica_AllSixOfficialScenesMatchVerbatimWithThreeHeads()
        {
            var openingParty = VaelMoraDialogueCatalog.BuildCena4SerpenteOpeningLines(partyReunited: true);
            Assert.AreEqual(
                "Olhem só o que se arrastou até a minha pedra. Três mortais… e cheiro insuportável de mentira bem ensaiada.",
                openingParty[0].TextPt);
            Assert.AreEqual(BossDialogueCatalog.VoSerpente01Abertura, openingParty[0].AudioId);

            var openingSolo = VaelMoraDialogueCatalog.BuildCena4SerpenteOpeningLines(partyReunited: false);
            Assert.AreEqual(
                "Olhem só o que se arrastou até a minha pedra. Mais um mortal… e cheiro insuportável de mentira bem ensaiada.",
                openingSolo[0].TextPt);

            Assert.AreEqual("Cabeça Central", openingParty[1].Speaker);
            Assert.AreEqual("Antes de tocar na minha chave, responda sem enfeite.", openingParty[1].TextPt);
            Assert.AreEqual("Cabeça Esquerda", openingParty[2].Speaker);
            Assert.AreEqual("Diga o que realmente o trouxe até Vael-Mora — dever... ou medo do que deixou para trás?", openingParty[2].TextPt);
            Assert.AreEqual("Cabeça Direita", openingParty[3].Speaker);
            Assert.AreEqual("Minta uma única sílaba e o ácido dissolve até o seu nome.", openingParty[3].TextPt);

            var truth = VaelMoraDialogueCatalog.Cena4Serpente.OutroLines;
            Assert.AreEqual(3, truth.Count);
            Assert.AreEqual("Raro... o pulso não vacilou.", truth[0].TextPt);
            Assert.AreEqual("Honestidade crua tem um gosto amargo, mas limpo.", truth[1].TextPt);
            Assert.AreEqual("Leve a chave, a proteção contra o meu ácido e uma gota do meu veneno. O glutão do abismo reconhecerá o sabor.", truth[2].TextPt);

            var lie = VaelMoraDialogueCatalog.Cena4SerpenteMentiraCombateLines;
            Assert.AreEqual(2, lie.Count);
            Assert.AreEqual("Cabeça Direita", lie[0].Speaker);
            Assert.AreEqual("MENTIRA! Eu senti o cheiro antes de você respirar!", lie[0].TextPt);
            Assert.AreEqual("Cabeça Central", lie[1].Speaker);
            Assert.AreEqual("Julgamento encerrado. Que o ácido mostre o que sobra de você sem disfarce.", lie[1].TextPt);

            Assert.AreEqual("Cabeça Esquerda", VaelMoraDialogueCatalog.Cena4SerpenteCombateAcidoLine.Speaker);
            Assert.AreEqual("Para onde olha agora? Três olhos, nenhuma saída!", VaelMoraDialogueCatalog.Cena4SerpenteCombateAcidoLine.TextPt);

            Assert.AreEqual("Cabeça Central", VaelMoraDialogueCatalog.Cena4SerpenteDerrotaLines[0].Speaker);
            Assert.AreEqual(
                "Forte o bastante para sobreviver à própria mentira... Leve a chave e o veneno. Vael vai enxergar o que você tentou esconder de nós.",
                VaelMoraDialogueCatalog.Cena4SerpenteDerrotaLines[0].TextPt);
        }

        [Test]
        public void Boss4_GlobOGrandeComedor_AllSevenOfficialLinesMatchVerbatim()
        {
            Assert.AreEqual("QUEM?! QUEM TÁ PISANDO NO MEU FUNDO?!", VaelMoraDialogueCatalog.Cena5Slime.Lines[0].TextPt);
            Assert.AreEqual(BossDialogueCatalog.VoGlob01Abertura, VaelMoraDialogueCatalog.Cena5Slime.Lines[0].AudioId);

            Assert.AreEqual(
                "Pequeno... magro... não dá nem para um gole! Quer a chave que brilha no meu bucho? Então pague o banquete! Traga os frutos doces da Árvore e o veneno quente da Serpente — ou vire o prato principal!",
                VaelMoraDialogueCatalog.Cena5Slime.Lines[1].TextPt);
            Assert.AreEqual(BossDialogueCatalog.VoGlob02Exigencia, VaelMoraDialogueCatalog.Cena5Slime.Lines[1].AudioId);

            Assert.AreEqual(
                "Haaaah... doce da raiz... e o ardor da cobra! Isso sim acorda o abismo! Pegue sua maldita chave antes que eu mude de ideia... e suma da minha mesa!",
                VaelMoraDialogueCatalog.Cena5Slime.OutroLines[0].TextPt);
            Assert.AreEqual(BossDialogueCatalog.VoGlob03Banquete, VaelMoraDialogueCatalog.Cena5Slime.OutroLines[0].AudioId);

            Assert.AreEqual(
                "VEIO DE MÃOS VAZIAS E OLHO GRANDE?! ENTÃO OLHE PARA CIMA! EU VOU CRESCER ATÉ ENGOLIR ESSE ABISMO INTEIRO COM VOCÊ DENTRO!",
                VaelMoraDialogueCatalog.Cena5GlobGanancia12xLine.TextPt);
            Assert.AreEqual("NÃO CORRE, PETISCO! VAI VIRAR POEIRA NO MEU CHÃO!", VaelMoraDialogueCatalog.Cena5GlobCombateEsmagarLine.TextPt);
            Assert.AreEqual("AINDA DE PÉ?! EU NÃO MASTIGO DUAS VEZES!", VaelMoraDialogueCatalog.Cena5GlobCombateFomeLine.TextPt);
            Assert.AreEqual("Argh... finalmente... o estômago... calou... Pegue a chave... devorador...", VaelMoraDialogueCatalog.Cena5GlobDerrotaLines[0].TextPt);
        }

        [Test]
        public void Boss5_VaelMestreDoTempo_AllSevenOfficialLinesAndFightTriggersWork()
        {
            Assert.AreEqual("Sejam bem-vindos ao meu reino, eu sou Vael. Aqueles que aqui entrarem não retornarão. O tempo de vocês agora é meu.", VaelLines.Get("VO_Vael_01_Abertura", "pt"));
            Assert.AreEqual("Eons vigiando um relógio quebrado... Malakor corrompeu a própria espiral enquanto eu tentava congelar o erro. Se vieram atravessar meu domínio, provem que habitam o instante — e não a sombra dele.", VaelLines.Get("VO_Vael_02_Malakor", "pt"));
            Assert.AreEqual("Você ainda está PRESO AO QUE já acabou.", VaelLines.Get("VO_Vael_03_CombatePassado", "pt"));
            Assert.AreEqual("Não corra antes da hora.", VaelLines.Get("VO_Vael_04_CombateFuturo", "pt"));
            Assert.AreEqual("Fique imóvel. Sinta o peso de um segundo que nunca termina.", VaelLines.Get("VO_Vael_05_EstaseCostelas", "pt"));
            Assert.AreEqual("O pêndulo racha... finalmente alguém caminha no ritmo do presente. Mostrem-me se conseguem romper o ciclo!", VaelLines.Get("VO_Vael_06_FaseFinal", "pt"));
            Assert.AreEqual("Enfim, poderei seguir no tempo... Estava preso há eons... Adeus...", VaelLines.Get("VO_Vael_07_Derrota", "pt"));

            // Verifica gatilhos de combate: abertura -> Malakor -> Fase Final 30% -> Derrota antes de Defeated
            var fight = new VaelBossFight(VaelArenaGeometry.Default(new VmVec2(0f, 0f)), maxHp: 10000);
            var ev = new List<VaelEvent>();
            fight.Begin(ev);
            Assert.IsTrue(ev.Any(e => e.Kind == VaelEventKind.Line && e.LineId == "vael.intro"));

            ev.Clear();
            for (int i = 0; i < 40; i++) fight.Tick(0.1f, new VmVec2(0f, 12f), new VmVec2(0f, 0f), 0f, ev);
            Assert.IsTrue(ev.Any(e => e.Kind == VaelEventKind.Line && e.LineId == "vael.malakor"), "VO_Vael_02_Malakor deve disparar na abertura");

            ev.Clear();
            fight.ApplyHit(7200, false, true, false, ev);
            Assert.IsTrue(ev.Any(e => e.Kind == VaelEventKind.Line && e.LineId == "vael.fasefinal"), "VO_Vael_06_FaseFinal deve disparar aos 30% de HP");

            ev.Clear();
            fight.ApplyHit(5000, false, true, false, ev);
            int lineIdx = ev.FindIndex(e => e.Kind == VaelEventKind.Line && e.LineId == "vael.derrota");
            int defIdx = ev.FindIndex(e => e.Kind == VaelEventKind.Defeated);
            Assert.GreaterOrEqual(lineIdx, 0, "VO_Vael_07_Derrota deve disparar na derrota");
            Assert.Greater(defIdx, lineIdx, "Fala de derrota deve vir antes do evento Defeated para não sumir com o HUD");
        }

        [Test]
        public void AllBossSpeakers_ResolvePortraitsAndBossVoiceProfile()
        {
            Assert.AreEqual("portrait_boss_colosso_caranguejo", CharacterPortraitCatalog.ResolveAssetName("Devorador de Crosta"));
            Assert.AreEqual("portrait_boss_gigante_arvore", CharacterPortraitCatalog.ResolveAssetName("Árvore Ancestral"));
            Assert.AreEqual("portrait_boss_serpente_cosmica", CharacterPortraitCatalog.ResolveAssetName("Cabeça Esquerda"));
            Assert.AreEqual("portrait_boss_serpente_cosmica", CharacterPortraitCatalog.ResolveAssetName("Cabeça Central"));
            Assert.AreEqual("portrait_boss_serpente_cosmica", CharacterPortraitCatalog.ResolveAssetName("Cabeça Direita"));
            Assert.AreEqual("portrait_boss_glob_king", CharacterPortraitCatalog.ResolveAssetName("Glob, o Grande Comedor"));
            Assert.AreEqual("portrait_boss_guardiao_cristal", CharacterPortraitCatalog.ResolveAssetName("VAEL"));

            foreach (var speaker in new[] { "Devorador de Crosta", "Árvore Ancestral", "Serpente Cósmica", "Cabeça Central", "Cabeça Esquerda", "Cabeça Direita", "Glob, o Grande Comedor", "VAEL" })
                Assert.AreEqual("enemy_boss", VoiceLineService.ResolveCharacterId(speaker), speaker);
        }
    }
}
