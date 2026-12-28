namespace Klyroo.Agent.Chat;

public static partial class AgentChatLocales
{
    /// <summary>Deutsch. Draft, waiting for review.</summary>
    public static AgentChatTexts De { get; } = new()
    {
        StaticTitle = "Chat nicht verfügbar",
        StaticDescription = "Diese Seite ist nicht interaktiv, daher kann der Assistent hier nicht antworten.",
        Empty = "Stellen Sie dem Assistenten eine Frage, um zu beginnen.",
        ErrorUnknown = "Beim Antworten des Assistenten ist ein Fehler aufgetreten.",
        ErrorNetwork = "Der Assistent ist nicht erreichbar. Prüfen Sie Ihre Verbindung und versuchen Sie es erneut.",
        ErrorRateLimited = "Der Assistent erhält zu viele Anfragen. Warten Sie einen Moment und versuchen Sie es erneut.",
        ErrorContentFiltered = "Die Antwort wurde vom Inhaltsfilter des Anbieters blockiert. Formulieren Sie Ihre Nachricht um und versuchen Sie es erneut.",
        ErrorTimeout = "Der Assistent hat zu lange für die Antwort gebraucht.",
        ErrorUnavailable = "Der Assistent ist gerade nicht verfügbar. Versuchen Sie es gleich noch einmal.",
        Retry = "Erneut versuchen",
        Regenerate = "Antwort neu erzeugen",
        CopyMessage = "Antwort kopieren",
        CopyCode = "Code kopieren",
        Copied = "Kopiert",
        Edit = "Nachricht bearbeiten",
        Editing = "Sie bearbeiten Ihre letzte Nachricht. Beim Senden ersetzt sie die alte und die Antwort darauf.",
        CancelEdit = "Abbrechen",
        Stopped = "Angehalten",
        StoppedAnnouncement = "Die Antwort wurde angehalten.",
        ToolRunning = "läuft",
        ToolCompleted = "erledigt",
        ToolFailed = "fehlgeschlagen",
        ToolDenied = "abgelehnt",
        ToolAwaitingApproval = "wartet auf Ihre Zustimmung",
        ToolCancelled = "abgebrochen",
        ToolInput = "Eingabe",
        ToolOutput = "Ausgabe",
        ToolSnapshot = "Seite wird gelesen",
        ToolQuery = "Seite wird durchsucht",
        ToolAct = "Seite wird geändert",
        ToolActWithApproval = "Änderungen, die Ihre Zustimmung brauchen",
        ApprovalQuestion = "Der Assistent möchte Folgendes tun. Stimmen Sie zu?",
        ApprovalStep = "{0} für „{1}“",
        Approve = "Zustimmen",
        Deny = "Ablehnen",
        ApprovalAnnouncement = "Der Assistent braucht Ihre Zustimmung: {0}.",
    };
}
