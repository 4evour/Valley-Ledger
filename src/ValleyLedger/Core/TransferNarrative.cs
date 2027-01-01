namespace ValleyLedger.Core;

/// <summary>Pure user-facing summaries for one completed transfer batch.</summary>
internal static class TransferNarrative
{
    public static string Describe(bool withdraw, string targetLabel, int requested, int moved,
        TransferEnd end, int busy, int stale, IReadOnlyList<(string Label, int Count)> byBox)
    {
        string verb = withdraw ? "取出" : "存入";
        if (moved == 0)
        {
            string cause = end switch
            {
                TransferEnd.Cancelled => "操作已取消",
                TransferEnd.TimedOut => busy > 0 ? "目标箱子正被占用或等待箱锁超时" : "等待箱子锁超时",
                TransferEnd.SourceChanged => withdraw ? "来源已变化" : "背包物品已变化",
                TransferEnd.Faulted => "取放出现异常",
                _ => busy > 0
                    ? (targetLabel.Length > 0 ? "目标箱子正被占用" : "有箱子正被占用")
                    : stale > 0
                        ? (targetLabel.Length > 0 ? "目标箱子已变化或不可用" : "来源箱子已变化")
                        : withdraw
                            ? (targetLabel.Length > 0 ? "背包没有空间或箱内物品已变化" : "背包没有空间或箱子中没有可取的物品")
                            : (targetLabel.Length > 0 ? "此箱没有空间或背包物品已变化" : "所有箱子都没有剩余空间")
            };
            return targetLabel.Length > 0
                ? $"{cause}，未{verb}物品；{(withdraw ? "未从其他箱子补。" : "未转存到其他箱子。")}"
                : $"跨箱{verb}未移动物品：{cause}；未发生任何转移。";
        }
        if (targetLabel.Length > 0)
        {
            string head = withdraw
                ? $"已从 {targetLabel} 取出 {moved}/{requested} 件到背包"
                : $"已向 {targetLabel} 存入 {moved}/{requested} 件";
            string tail = moved >= requested
                ? "；只操作此箱，未涉及其他箱子。"
                : withdraw
                    ? $"；其余 {requested - moved} 件仍留在该箱，未从其他箱子补。"
                    : $"；其余 {requested - moved} 件留在背包，未转存其他箱子。";
            return Clamp(head + tail);
        }
        List<(string Label, int Count)> boxes = byBox.Where(entry => entry.Count > 0).ToList();
        string prefix = $"跨箱{verb} {moved}/{requested} 件";
        string detail = boxes.Count == 0 ? "" : "：" + Summarize(boxes, 512 - prefix.Length - 120);
        string partial = moved < requested
            ? (withdraw ? $"；其余 {requested - moved} 件留在原处。" : $"；其余 {requested - moved} 件留在背包。")
            : "。";
        string ending = end == TransferEnd.Completed ? "" : $"（{EndText(end)}）";
        return Clamp(prefix + detail + partial + ending);
    }

    private static string EndText(TransferEnd end) => end switch
    {
        TransferEnd.Cancelled => "操作已取消后续步骤",
        TransferEnd.TimedOut => "等待箱锁超时，后续未执行",
        TransferEnd.SourceChanged => "来源已变化，停止后续操作",
        TransferEnd.Faulted => "取放异常",
        _ => "操作结束"
    };

    private static string Summarize(IReadOnlyList<(string Label, int Count)> boxes, int budget)
    {
        budget = Math.Max(48, budget);
        string text = "";
        int shown = 0;
        for (int i = 0; i < boxes.Count; i++)
        {
            string piece = (shown == 0 ? "" : "、") + $"{boxes[i].Label} {boxes[i].Count} 件";
            string omitted = boxes.Count - (shown + 1) > 0 ? $"等 {boxes.Count - shown - 1} 箱" : "";
            if (shown > 0 && text.Length + piece.Length + omitted.Length > budget) break;
            text += piece;
            shown++;
        }
        if (shown < boxes.Count) text += $"等 {boxes.Count - shown} 箱";
        return text;
    }

    private static string Clamp(string text)
        => text.Length <= PeerTransferWire.MaximumDetail ? text
            : text[..(PeerTransferWire.MaximumDetail - 1)] + "…";
}
