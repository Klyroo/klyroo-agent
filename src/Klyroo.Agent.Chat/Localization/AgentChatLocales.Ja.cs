namespace Klyroo.Agent.Chat;

public static partial class AgentChatLocales
{
    /// <summary>日本語. Draft, waiting for review.</summary>
    public static AgentChatTexts Ja { get; } = new()
    {
        StaticTitle = "チャットを利用できません",
        StaticDescription = "このページはインタラクティブではないため、アシスタントはここで回答できません。",
        Empty = "アシスタントに質問して始めましょう。",
        ErrorUnknown = "アシスタントの回答中に問題が発生しました。",
        ErrorNetwork = "アシスタントに接続できません。接続を確認してから、もう一度お試しください。",
        ErrorRateLimited = "アシスタントへのリクエストが多すぎます。しばらく待ってから、もう一度お試しください。",
        ErrorContentFiltered = "プロバイダーのコンテンツ フィルターにより回答がブロックされました。メッセージを言い換えて、もう一度お試しください。",
        ErrorTimeout = "アシスタントの回答に時間がかかりすぎました。",
        ErrorUnavailable = "アシスタントは現在利用できません。しばらくしてからもう一度お試しください。",
        Retry = "再試行",
        Regenerate = "回答を再生成",
        CopyMessage = "回答をコピー",
        CopyCode = "コードをコピー",
        Copied = "コピーしました",
        Edit = "メッセージを編集",
        Editing = "最後のメッセージを編集中です。送信すると、元のメッセージとその回答が置き換えられます。",
        CancelEdit = "キャンセル",
        Stopped = "停止しました",
        StoppedAnnouncement = "回答を停止しました。",
        ToolRunning = "実行中",
        ToolCompleted = "完了",
        ToolFailed = "失敗",
        ToolDenied = "拒否",
        ToolAwaitingApproval = "承認待ち",
        ToolCancelled = "キャンセル済み",
        ToolInput = "入力",
        ToolOutput = "出力",
        ToolSnapshot = "ページを読み取り中",
        ToolQuery = "ページを検索中",
        ToolAct = "ページを変更中",
        ToolActWithApproval = "承認が必要な変更",
        ApprovalQuestion = "アシスタントが次の操作を行おうとしています。承認しますか？",
        ApprovalStep = "「{1}」で {0}",
        Approve = "承認",
        Deny = "拒否",
        ApprovalAnnouncement = "アシスタントが承認を求めています：{0}。",
    };
}
