namespace ConsultHub.Logic.Chat;

public sealed record ChatTurn(string Role, string Content);

public static class HistoryTrimmer
{
    /// <summary>
    /// Keeps the most recent turns, drops leading assistant turns and merges consecutive same-role turns so the
    /// sequence starts with "user" and alternates, which the Messages API requires.
    /// </summary>
    public static IReadOnlyList<ChatTurn> Prepare(IEnumerable<ChatTurn> turns, int maxTurns)
    {
        var recent = turns.Where(t => !string.IsNullOrWhiteSpace(t.Content)).TakeLast(Math.Max(1, maxTurns)).ToList();
        while (recent.Count > 0 && recent[0].Role != "user") recent.RemoveAt(0);

        var result = new List<ChatTurn>();
        foreach (var turn in recent)
        {
            if (result.Count > 0 && result[^1].Role == turn.Role)
                result[^1] = result[^1] with { Content = result[^1].Content + "\n\n" + turn.Content };
            else
                result.Add(turn);
        }
        return result;
    }
}
