namespace Klyroo.Agent.Chat;

public static partial class AgentChatLocales
{
    /// <summary>Français. Reviewed.</summary>
    public static AgentChatTexts Fr { get; } = new()
    {
        StaticTitle = "Chat indisponible",
        StaticDescription = "Cette page n’est pas interactive : l’assistant ne peut pas répondre ici.",
        Empty = "Posez une question à l’assistant pour commencer.",
        ErrorUnknown = "Un problème est survenu pendant la réponse de l’assistant.",
        ErrorNetwork = "Impossible de joindre l’assistant. Vérifiez votre connexion, puis réessayez.",
        ErrorRateLimited = "L’assistant reçoit trop de demandes. Patientez un instant, puis réessayez.",
        ErrorContentFiltered = "La réponse a été bloquée par le filtre de contenu du fournisseur. Reformulez votre message, puis réessayez.",
        ErrorTimeout = "L’assistant a mis trop de temps à répondre.",
        ErrorUnavailable = "L’assistant n’est pas disponible pour le moment. Réessayez dans un instant.",
        Retry = "Réessayer",
        Regenerate = "Régénérer la réponse",
        CopyMessage = "Copier la réponse",
        CopyCode = "Copier le code",
        Copied = "Copié",
        Edit = "Modifier votre message",
        Editing = "Modification de votre dernier message. L’envoyer le remplace, ainsi que la réponse qui suivait.",
        CancelEdit = "Annuler",
        Stopped = "Arrêté",
        StoppedAnnouncement = "La réponse a été arrêtée.",
        ToolRunning = "en cours",
        ToolCompleted = "terminé",
        ToolFailed = "échec",
        ToolDenied = "refusé",
        ToolAwaitingApproval = "en attente de votre accord",
        ToolCancelled = "annulé",
        ToolInput = "Entrée",
        ToolOutput = "Sortie",
        ToolSnapshot = "Lecture de la page",
        ToolQuery = "Recherche dans la page",
        ToolAct = "Modification de la page",
        ToolActWithApproval = "Modifications à approuver",
        ApprovalQuestion = "L’assistant veut effectuer ceci. Approuvez-vous ?",
        ApprovalStep = "{0} sur « {1} »",
        Approve = "Approuver",
        Deny = "Refuser",
        ApprovalAnnouncement = "L’assistant a besoin de votre accord : {0}.",
    };
}
