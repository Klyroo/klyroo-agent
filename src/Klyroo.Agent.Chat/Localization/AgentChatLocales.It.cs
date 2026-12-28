namespace Klyroo.Agent.Chat;

public static partial class AgentChatLocales
{
    /// <summary>Italiano. Draft, waiting for review.</summary>
    public static AgentChatTexts It { get; } = new()
    {
        StaticTitle = "Chat non disponibile",
        StaticDescription = "Questa pagina non è interattiva, quindi l’assistente non può rispondere qui.",
        Empty = "Fai una domanda all’assistente per iniziare.",
        ErrorUnknown = "Si è verificato un problema durante la risposta dell’assistente.",
        ErrorNetwork = "Impossibile raggiungere l’assistente. Controlla la connessione e riprova.",
        ErrorRateLimited = "L’assistente sta ricevendo troppe richieste. Attendi un momento e riprova.",
        ErrorContentFiltered = "Il filtro dei contenuti del fornitore ha bloccato la risposta. Riformula il messaggio e riprova.",
        ErrorTimeout = "L’assistente ha impiegato troppo tempo a rispondere.",
        ErrorUnavailable = "L’assistente non è disponibile al momento. Riprova tra poco.",
        Retry = "Riprova",
        Regenerate = "Rigenera la risposta",
        CopyMessage = "Copia la risposta",
        CopyCode = "Copia il codice",
        Copied = "Copiato",
        Edit = "Modifica il messaggio",
        Editing = "Stai modificando l’ultimo messaggio. Inviandolo sostituisci quello precedente e la risposta che lo seguiva.",
        CancelEdit = "Annulla",
        Stopped = "Interrotto",
        StoppedAnnouncement = "La risposta è stata interrotta.",
        ToolRunning = "in corso",
        ToolCompleted = "fatto",
        ToolFailed = "non riuscito",
        ToolDenied = "rifiutato",
        ToolAwaitingApproval = "in attesa della tua approvazione",
        ToolCancelled = "annullato",
        ToolInput = "Input",
        ToolOutput = "Output",
        ToolSnapshot = "Lettura della pagina",
        ToolQuery = "Ricerca nella pagina",
        ToolAct = "Modifica della pagina",
        ToolActWithApproval = "Modifiche da approvare",
        ApprovalQuestion = "L’assistente vuole fare questo. Approvi?",
        ApprovalStep = "{0} su «{1}»",
        Approve = "Approva",
        Deny = "Rifiuta",
        ApprovalAnnouncement = "L’assistente ha bisogno della tua approvazione: {0}.",
    };
}
