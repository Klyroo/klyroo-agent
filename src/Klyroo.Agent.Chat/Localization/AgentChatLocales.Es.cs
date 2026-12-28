namespace Klyroo.Agent.Chat;

public static partial class AgentChatLocales
{
    /// <summary>Español. Draft, waiting for review.</summary>
    public static AgentChatTexts Es { get; } = new()
    {
        StaticTitle = "Chat no disponible",
        StaticDescription = "Esta página no es interactiva, así que el asistente no puede responder aquí.",
        Empty = "Haz una pregunta al asistente para empezar.",
        ErrorUnknown = "Algo salió mal mientras el asistente respondía.",
        ErrorNetwork = "No se pudo contactar con el asistente. Comprueba tu conexión y vuelve a intentarlo.",
        ErrorRateLimited = "El asistente está recibiendo demasiadas solicitudes. Espera un momento y vuelve a intentarlo.",
        ErrorContentFiltered = "El filtro de contenido del proveedor bloqueó la respuesta. Reformula tu mensaje y vuelve a intentarlo.",
        ErrorTimeout = "El asistente tardó demasiado en responder.",
        ErrorUnavailable = "El asistente no está disponible en este momento. Vuelve a intentarlo en un momento.",
        Retry = "Reintentar",
        Regenerate = "Regenerar la respuesta",
        CopyMessage = "Copiar la respuesta",
        CopyCode = "Copiar el código",
        Copied = "Copiado",
        Edit = "Editar tu mensaje",
        Editing = "Estás editando tu último mensaje. Al enviarlo, reemplaza el anterior y la respuesta que lo seguía.",
        CancelEdit = "Cancelar",
        Stopped = "Detenido",
        StoppedAnnouncement = "Se detuvo la respuesta.",
        ToolRunning = "en curso",
        ToolCompleted = "hecho",
        ToolFailed = "error",
        ToolDenied = "rechazado",
        ToolAwaitingApproval = "esperando tu aprobación",
        ToolCancelled = "cancelado",
        ToolInput = "Entrada",
        ToolOutput = "Salida",
        ToolSnapshot = "Leyendo la página",
        ToolQuery = "Buscando en la página",
        ToolAct = "Cambiando la página",
        ToolActWithApproval = "Cambios que necesitan tu aprobación",
        ApprovalQuestion = "El asistente quiere hacer esto. ¿Lo apruebas?",
        ApprovalStep = "{0} en «{1}»",
        Approve = "Aprobar",
        Deny = "Rechazar",
        ApprovalAnnouncement = "El asistente necesita tu aprobación: {0}.",
    };
}
