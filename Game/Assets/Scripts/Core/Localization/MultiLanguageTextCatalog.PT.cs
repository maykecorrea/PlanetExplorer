using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core
{
    public static partial class MultiLanguageTextCatalog
    {
        // =====================================================================
        // PORTUGUÊS (PORTUGAL) — PT-PT
        // Adaptação ortográfica, lexical e gramatical europeia sobre PT-BR.
        // =====================================================================
        private static readonly Dictionary<string, string> ExactPt = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Login, Conta & Menu Principal
            ["EM BREVE"] = "EM BREVE",
            ["Em breve"] = "Em breve",
            ["ENTRAR"] = "INICIAR SESSÃO",
            ["CRIAR CONTA"] = "CRIAR CONTA",
            ["USUÁRIO"] = "UTILIZADOR",
            ["E-MAIL OU USUÁRIO"] = "E-MAIL OU UTILIZADOR",
            ["E-MAIL OU USUÁRIO CADASTRADO"] = "E-MAIL OU UTILIZADOR REGISTADO",
            ["Manter conectado automaticamente"] = "Manter sessão iniciada automaticamente",
            ["Lembrar login automaticamente"] = "Memorizar início de sessão automaticamente",
            ["Conectando…"] = "A ligar…",
            ["Salvando sessão de 30 dias…"] = "A guardar sessão de 30 dias…",
            ["Entre com seu e-mail ou usuário e a senha para carregar seu progresso."] = "Inicie sessão com o seu e-mail ou utilizador e palavra-passe para carregar o progresso.",
            ["Crie sua conta: e-mail, usuário e senha — todo progresso fica salvo na sua conta."] = "Crie a sua conta: e-mail, utilizador e palavra-passe — todo o progresso fica guardado na sua conta.",
            ["SENHA"] = "PALAVRA-PASSE",
            ["CONFIRMAR SENHA"] = "CONFIRMAR PALAVRA-PASSE",
            ["Mostrar / Ocultar Senha"] = "Mostrar / Ocultar Palavra-passe",
            ["🔑  RECUPERAR SENHA"] = "🔑  RECUPERAR PALAVRA-PASSE",
            ["RECUPERAR SENHA"] = "RECUPERAR PALAVRA-PASSE",
            ["NOVA SENHA (MÍN. 4 CARACTERES)"] = "NOVA PALAVRA-PASSE (MÍN. 4 CARATERES)",
            ["CONFIRMAR NOVA SENHA"] = "CONFIRMAR NOVA PALAVRA-PASSE",
            ["✓  CONFIRMAR NOVA SENHA"] = "✓  CONFIRMAR NOVA PALAVRA-PASSE",
            ["CONFIGURAÇÕES"] = "DEFINIÇÕES",
            ["✦ CONFIGURAÇÕES DO SISTEMA ✦"] = "✦ DEFINIÇÕES DO SISTEMA ✦",
            ["SALVAR"] = "GUARDAR",
            ["SALVAR & VOLTAR  ▸"] = "GUARDAR & VOLTAR  ▸",
            ["✓ SALVAR PONTOS"] = "✓ GUARDAR PONTOS",
            ["Tela Cheia"] = "Ecrã Inteiro",
            ["Usa a resolução nativa do monitor em tela cheia limpa."] = "Usa a resolução nativa do monitor em ecrã inteiro limpo.",
            ["CONTROLES & ATALHOS"] = "CONTROLOS & ATALHOS",
            ["PONTO DE CONTROLE SALVO"] = "PONTO DE CONTROLO GUARDADO",
            ["BLOQUEADO: Pise em um Disco de Checkpoint para salvar o progresso!"] = "BLOQUEADO: Pise um Disco de Checkpoint para guardar o progresso!",
            ["BLOQUEADO: Não é possível salvar durante combate ou fora da exploração!"] = "BLOQUEADO: Não é possível guardar durante combate ou fora da exploração!",
            ["Acesso à Conta · Progresso salvo no BD exclusivo do seu Login"] = "Acesso à Conta · Progresso guardado na BD exclusiva da sua sessão",
            ["SAIR PARA O DESKTOP"] = "SAIR PARA O AMBIENTE DE TRABALHO",
            ["Não foi possível salvar o e-mail."] = "Não foi possível guardar o e-mail.",
            ["Bônus passivo ativo permanentemente no personagem"] = "Bónus passivo ativo permanentemente na personagem",
            ["Você morreu! Progresso restaurado no último Checkpoint: {0}."] = "Morreu! Progresso restaurado no último Checkpoint: {0}.",
            ["PONTO DE CONTROLE SALVO — {0} (v{1})"] = "PONTO DE CONTROLO GUARDADO — {0} (v{1})",
            ["Tudo foi enviado direto para a sua Mochila."] = "Tudo foi enviado diretamente para a sua Mochila.",
            ["Clique direito ou 2× para ver detalhes e ações"] = "Clique com o botão direito ou 2× para ver detalhes e ações",
            ["GEMAS"] = "GEMAS",
            ["Gemas"] = "Gemas",
            ["Abrir Gemas e Runas do Herói"] = "Abrir Gemas e Runas do Herói",
            ["Gemas e runas caem de monstros, baús e missões. Com 2 gemas iguais você combina 2→1 aqui e encaixa nos espaços dos seus equipamentos."] = "Gemas e runas caem de monstros, baús e missões. Com 2 gemas iguais combina 2→1 aqui e encaixa nos espaços dos seus equipamentos.",
            ["Arraste para girar o personagem 3D"] = "Arraste para rodar a personagem 3D",
            ["Atributos base da linhagem, árvore de magias e habilidades ativas foram atualizados imediatamente."] = "Atributos base da linhagem, árvore de magias e habilidades ativas foram atualizados imediatamente."
        };

        private static readonly RegexRule[] TemplatesPt =
        {
            new RegexRule(@"^Salvar\b", "Guardar"),
            new RegexRule(@"^SALVAR\b", "GUARDAR"),
            new RegexRule(@"^Configurações\b", "Definições"),
            new RegexRule(@"^CONFIGURAÇÕES\b", "DEFINIÇÕES"),
            new RegexRule(@"\bUsuário\b", "Utilizador"),
            new RegexRule(@"\bUSUÁRIO\b", "UTILIZADOR"),
            new RegexRule(@"\busuário\b", "utilizador"),
            new RegexRule(@"\bBônus\b", "Bónus"),
            new RegexRule(@"\bbônus\b", "bónus"),
            new RegexRule(@"\bBÔNUS\b", "BÓNUS"),
            new RegexRule(@"\bTela Cheia\b", "Ecrã Inteiro"),
            new RegexRule(@"\bTELA CHEIA\b", "ECRÃ INTEIRO"),
            new RegexRule(@"\bCâmera\b", "Câmara"),
            new RegexRule(@"\bcâmera\b", "câmara"),
            new RegexRule(@"\bCÂMERA\b", "CÂMARA"),
            new RegexRule(@"\bEquipe\b", "Equipa"),
            new RegexRule(@"\bequipe\b", "equipa"),
            new RegexRule(@"\bEQUIPE\b", "EQUIPA"),
            new RegexRule(@"\bDeletar\b", "Eliminar"),
            new RegexRule(@"\bdeletar\b", "eliminar"),
            new RegexRule(@"\bArquivo\b", "Ficheiro"),
            new RegexRule(@"\barquivo\b", "ficheiro"),
            new RegexRule(@"\bBaixar\b", "Transferir"),
            new RegexRule(@"\bbaixar\b", "transferir"),
            new RegexRule(@"\bAcessar\b", "Aceder"),
            new RegexRule(@"\bacessar\b", "aceder"),
            new RegexRule(@"\bConectando\b", "A ligar"),
            new RegexRule(@"\bSalvando\b", "A guardar"),
            new RegexRule(@"\bCarregando\b", "A carregar")
        };

        private static readonly GlossaryEntry[] GlossaryPt =
        {
            new GlossaryEntry("ponto de controle", "ponto de controlo"),
            new GlossaryEntry("configurações", "definições"),
            new GlossaryEntry("palavra-passe", "palavra-passe"),
            new GlossaryEntry("tela cheia", "ecrã inteiro"),
            new GlossaryEntry("utilizador", "utilizador"),
            new GlossaryEntry("cadastrado", "registado"),
            new GlossaryEntry("cadastrar", "registar"),
            new GlossaryEntry("controles", "controlos"),
            new GlossaryEntry("controle", "comando"),
            new GlossaryEntry("usuário", "utilizador"),
            new GlossaryEntry("salvar", "guardar"),
            new GlossaryEntry("salvo", "guardado"),
            new GlossaryEntry("salva", "guardada"),
            new GlossaryEntry("bônus", "bónus"),
            new GlossaryEntry("câmera", "câmara"),
            new GlossaryEntry("senha", "palavra-passe"),
            new GlossaryEntry("tela", "ecrã"),
            new GlossaryEntry("time", "equipa"),
            new GlossaryEntry("equipe", "equipa"),
            new GlossaryEntry("arquivo", "ficheiro"),
            new GlossaryEntry("deletar", "eliminar"),
            new GlossaryEntry("baixar", "transferir"),
            new GlossaryEntry("acessar", "aceder"),
            new GlossaryEntry("dano mágico", "dano mágico"),
            new GlossaryEntry("físico", "físico")
        };
    }
}
