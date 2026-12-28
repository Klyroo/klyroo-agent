namespace Klyroo.Agent.Chat;

public static partial class AgentChatLocales
{
    /// <summary>简体中文. Draft, waiting for review.</summary>
    public static AgentChatTexts ZhCn { get; } = new()
    {
        StaticTitle = "聊天不可用",
        StaticDescription = "此页面不是交互式页面，助手无法在此回答。",
        Empty = "向助手提问即可开始。",
        ErrorUnknown = "助手回答时出现问题。",
        ErrorNetwork = "无法连接到助手。请检查网络连接后重试。",
        ErrorRateLimited = "助手收到的请求过多。请稍候再试。",
        ErrorContentFiltered = "回答被服务提供商的内容过滤器拦截。请换个说法后重试。",
        ErrorTimeout = "助手回答超时。",
        ErrorUnavailable = "助手暂时不可用。请稍后再试。",
        Retry = "重试",
        Regenerate = "重新生成回答",
        CopyMessage = "复制回答",
        CopyCode = "复制代码",
        Copied = "已复制",
        Edit = "编辑你的消息",
        Editing = "正在编辑你的上一条消息。发送后会替换原消息及其后的回答。",
        CancelEdit = "取消",
        Stopped = "已停止",
        StoppedAnnouncement = "回答已停止。",
        ToolRunning = "运行中",
        ToolCompleted = "已完成",
        ToolFailed = "失败",
        ToolDenied = "已拒绝",
        ToolAwaitingApproval = "等待你的批准",
        ToolCancelled = "已取消",
        ToolInput = "输入",
        ToolOutput = "输出",
        ToolSnapshot = "正在读取页面",
        ToolQuery = "正在搜索页面",
        ToolAct = "正在修改页面",
        ToolActWithApproval = "需要你批准的修改",
        ApprovalQuestion = "助手想要执行以下操作。是否批准？",
        ApprovalStep = "在“{1}”上{0}",
        Approve = "批准",
        Deny = "拒绝",
        ApprovalAnnouncement = "助手需要你的批准：{0}。",
    };
}
