namespace Klyroo.Agent.Chat;

public static partial class AgentChatLocales
{
    /// <summary>العربية. Draft, waiting for review.</summary>
    public static AgentChatTexts Ar { get; } = new()
    {
        StaticTitle = "المحادثة غير متاحة",
        StaticDescription = "هذه الصفحة غير تفاعلية، لذلك لا يستطيع المساعد الرد هنا.",
        Empty = "اطرح سؤالاً على المساعد للبدء.",
        ErrorUnknown = "حدث خطأ أثناء رد المساعد.",
        ErrorNetwork = "تعذّر الوصول إلى المساعد. تحقّق من اتصالك ثم حاول مرة أخرى.",
        ErrorRateLimited = "يتلقى المساعد طلبات كثيرة جدًا. انتظر قليلاً ثم حاول مرة أخرى.",
        ErrorContentFiltered = "حظر مرشّح المحتوى لدى المزوّد الرد. أعد صياغة رسالتك ثم حاول مرة أخرى.",
        ErrorTimeout = "استغرق المساعد وقتًا طويلاً للرد.",
        ErrorUnavailable = "المساعد غير متاح حاليًا. حاول مرة أخرى بعد قليل.",
        Retry = "إعادة المحاولة",
        Regenerate = "إعادة إنشاء الرد",
        CopyMessage = "نسخ الرد",
        CopyCode = "نسخ الشيفرة",
        Copied = "تم النسخ",
        Edit = "تعديل رسالتك",
        Editing = "أنت تعدّل رسالتك الأخيرة. إرسالها يستبدلها ويستبدل الرد الذي تلاها.",
        CancelEdit = "إلغاء",
        Stopped = "تم الإيقاف",
        StoppedAnnouncement = "تم إيقاف الرد.",
        ToolRunning = "قيد التشغيل",
        ToolCompleted = "تم",
        ToolFailed = "فشل",
        ToolDenied = "مرفوض",
        ToolAwaitingApproval = "بانتظار موافقتك",
        ToolCancelled = "أُلغي",
        ToolInput = "المدخلات",
        ToolOutput = "المخرجات",
        ToolSnapshot = "قراءة الصفحة",
        ToolQuery = "البحث في الصفحة",
        ToolAct = "تعديل الصفحة",
        ToolActWithApproval = "تغييرات تحتاج إلى موافقتك",
        ApprovalQuestion = "يريد المساعد القيام بما يلي. هل توافق؟",
        ApprovalStep = "{0} على «{1}»",
        Approve = "موافقة",
        Deny = "رفض",
        ApprovalAnnouncement = "يحتاج المساعد إلى موافقتك: {0}.",
    };
}
