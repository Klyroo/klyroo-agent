namespace Klyroo.Agent.Chat;

public static partial class AgentChatLocales
{
    /// <summary>Português (Brasil). Draft, waiting for review.</summary>
    public static AgentChatTexts PtBr { get; } = new()
    {
        StaticTitle = "Chat indisponível",
        StaticDescription = "Esta página não é interativa, então o assistente não pode responder aqui.",
        Empty = "Faça uma pergunta ao assistente para começar.",
        ErrorUnknown = "Algo deu errado enquanto o assistente respondia.",
        ErrorNetwork = "Não foi possível acessar o assistente. Verifique sua conexão e tente de novo.",
        ErrorRateLimited = "O assistente está recebendo solicitações demais. Aguarde um momento e tente de novo.",
        ErrorContentFiltered = "O filtro de conteúdo do provedor bloqueou a resposta. Reformule sua mensagem e tente de novo.",
        ErrorTimeout = "O assistente demorou demais para responder.",
        ErrorUnavailable = "O assistente está indisponível no momento. Tente de novo daqui a pouco.",
        Retry = "Tentar de novo",
        Regenerate = "Gerar a resposta de novo",
        CopyMessage = "Copiar a resposta",
        CopyCode = "Copiar o código",
        Copied = "Copiado",
        Edit = "Editar sua mensagem",
        Editing = "Você está editando sua última mensagem. Ao enviar, ela substitui a anterior e a resposta que vinha depois.",
        CancelEdit = "Cancelar",
        Stopped = "Interrompido",
        StoppedAnnouncement = "A resposta foi interrompida.",
        ToolRunning = "em andamento",
        ToolCompleted = "concluído",
        ToolFailed = "falhou",
        ToolDenied = "negado",
        ToolAwaitingApproval = "aguardando sua aprovação",
        ToolCancelled = "cancelado",
        ToolInput = "Entrada",
        ToolOutput = "Saída",
        ToolSnapshot = "Lendo a página",
        ToolQuery = "Pesquisando na página",
        ToolAct = "Alterando a página",
        ToolActWithApproval = "Alterações que precisam da sua aprovação",
        ApprovalQuestion = "O assistente quer fazer isto. Você aprova?",
        ApprovalStep = "{0} em “{1}”",
        Approve = "Aprovar",
        Deny = "Negar",
        ApprovalAnnouncement = "O assistente precisa da sua aprovação: {0}.",
    };
}
