namespace Klyroo.Agent.Chat;

public static partial class AgentChatLocales
{
    /// <summary>Português (Portugal). Draft, waiting for review.</summary>
    public static AgentChatTexts Pt { get; } = new()
    {
        StaticTitle = "Chat indisponível",
        StaticDescription = "Esta página não é interativa, por isso o assistente não pode responder aqui.",
        Empty = "Faça uma pergunta ao assistente para começar.",
        ErrorUnknown = "Ocorreu um problema enquanto o assistente respondia.",
        ErrorNetwork = "Não foi possível contactar o assistente. Verifique a ligação e tente novamente.",
        ErrorRateLimited = "O assistente está a receber demasiados pedidos. Aguarde um momento e tente novamente.",
        ErrorContentFiltered = "O filtro de conteúdo do fornecedor bloqueou a resposta. Reformule a mensagem e tente novamente.",
        ErrorTimeout = "O assistente demorou demasiado a responder.",
        ErrorUnavailable = "O assistente não está disponível neste momento. Tente novamente daqui a pouco.",
        Retry = "Tentar novamente",
        Regenerate = "Gerar a resposta novamente",
        CopyMessage = "Copiar a resposta",
        CopyCode = "Copiar o código",
        Copied = "Copiado",
        Edit = "Editar a mensagem",
        Editing = "Está a editar a última mensagem. Ao enviá-la, substitui a anterior e a resposta que se seguia.",
        CancelEdit = "Cancelar",
        Stopped = "Parado",
        StoppedAnnouncement = "A resposta foi parada.",
        ToolRunning = "em curso",
        ToolCompleted = "concluído",
        ToolFailed = "falhou",
        ToolDenied = "recusado",
        ToolAwaitingApproval = "a aguardar a sua aprovação",
        ToolCancelled = "cancelado",
        ToolInput = "Entrada",
        ToolOutput = "Saída",
        ToolSnapshot = "A ler a página",
        ToolQuery = "A pesquisar na página",
        ToolAct = "A alterar a página",
        ToolActWithApproval = "Alterações que precisam da sua aprovação",
        ApprovalQuestion = "O assistente quer fazer isto. Aprova?",
        ApprovalStep = "{0} em «{1}»",
        Approve = "Aprovar",
        Deny = "Recusar",
        ApprovalAnnouncement = "O assistente precisa da sua aprovação: {0}.",
    };
}
