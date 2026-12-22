namespace Klyroo.Agent.Chat;

public static partial class AgentChatLocales
{
    /// <summary>Nederlands. Draft, waiting for review.</summary>
    public static AgentChatTexts Nl { get; } = new()
    {
        StaticTitle = "Chat niet beschikbaar",
        StaticDescription = "Deze pagina is niet interactief, dus de assistent kan hier niet antwoorden.",
        Empty = "Stel de assistent een vraag om te beginnen.",
        ErrorUnknown = "Er ging iets mis terwijl de assistent antwoordde.",
        ErrorNetwork = "De assistent is niet bereikbaar. Controleer je verbinding en probeer het opnieuw.",
        ErrorRateLimited = "De assistent krijgt te veel verzoeken. Wacht even en probeer het opnieuw.",
        ErrorContentFiltered = "Het inhoudsfilter van de aanbieder heeft het antwoord geblokkeerd. Formuleer je bericht anders en probeer het opnieuw.",
        ErrorTimeout = "De assistent deed er te lang over om te antwoorden.",
        ErrorUnavailable = "De assistent is nu niet beschikbaar. Probeer het zo opnieuw.",
        Retry = "Opnieuw proberen",
        Regenerate = "Antwoord opnieuw genereren",
        CopyMessage = "Antwoord kopiëren",
        CopyCode = "Code kopiëren",
        Copied = "Gekopieerd",
        Edit = "Je bericht bewerken",
        Editing = "Je bewerkt je laatste bericht. Versturen vervangt het, samen met het antwoord dat erop volgde.",
        CancelEdit = "Annuleren",
        Stopped = "Gestopt",
        StoppedAnnouncement = "Het antwoord is gestopt.",
        ToolRunning = "bezig",
        ToolCompleted = "klaar",
        ToolFailed = "mislukt",
        ToolDenied = "geweigerd",
        ToolAwaitingApproval = "wacht op je goedkeuring",
        ToolCancelled = "geannuleerd",
        ToolInput = "Invoer",
        ToolOutput = "Uitvoer",
        ToolSnapshot = "De pagina lezen",
        ToolQuery = "Zoeken op de pagina",
        ToolAct = "De pagina wijzigen",
        ToolActWithApproval = "Wijzigingen die je goedkeuring nodig hebben",
        ApprovalQuestion = "De assistent wil dit doen. Keur je het goed?",
        ApprovalStep = "{0} op „{1}”",
        Approve = "Goedkeuren",
        Deny = "Weigeren",
        ApprovalAnnouncement = "De assistent heeft je goedkeuring nodig: {0}.",
    };
}
