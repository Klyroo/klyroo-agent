namespace Klyroo.Agent.Chat;

public static partial class AgentChatLocales
{
    /// <summary>Русский. Draft, waiting for review.</summary>
    public static AgentChatTexts Ru { get; } = new()
    {
        StaticTitle = "Чат недоступен",
        StaticDescription = "Эта страница не интерактивна, поэтому ассистент не может здесь ответить.",
        Empty = "Задайте ассистенту вопрос, чтобы начать.",
        ErrorUnknown = "Во время ответа ассистента что-то пошло не так.",
        ErrorNetwork = "Не удалось связаться с ассистентом. Проверьте подключение и попробуйте снова.",
        ErrorRateLimited = "Ассистент получает слишком много запросов. Подождите немного и попробуйте снова.",
        ErrorContentFiltered = "Ответ заблокирован фильтром содержимого провайдера. Переформулируйте сообщение и попробуйте снова.",
        ErrorTimeout = "Ассистент отвечал слишком долго.",
        ErrorUnavailable = "Ассистент сейчас недоступен. Попробуйте чуть позже.",
        Retry = "Повторить",
        Regenerate = "Сгенерировать ответ заново",
        CopyMessage = "Скопировать ответ",
        CopyCode = "Скопировать код",
        Copied = "Скопировано",
        Edit = "Изменить сообщение",
        Editing = "Вы редактируете последнее сообщение. При отправке оно заменит прежнее вместе с ответом на него.",
        CancelEdit = "Отмена",
        Stopped = "Остановлено",
        StoppedAnnouncement = "Ответ остановлен.",
        ToolRunning = "выполняется",
        ToolCompleted = "готово",
        ToolFailed = "ошибка",
        ToolDenied = "отклонено",
        ToolAwaitingApproval = "ждёт вашего одобрения",
        ToolCancelled = "отменено",
        ToolInput = "Входные данные",
        ToolOutput = "Результат",
        ToolSnapshot = "Чтение страницы",
        ToolQuery = "Поиск на странице",
        ToolAct = "Изменение страницы",
        ToolActWithApproval = "Изменения, требующие вашего одобрения",
        ApprovalQuestion = "Ассистент хочет сделать следующее. Одобряете?",
        ApprovalStep = "{0} для «{1}»",
        Approve = "Одобрить",
        Deny = "Отклонить",
        ApprovalAnnouncement = "Ассистенту нужно ваше одобрение: {0}.",
    };
}
