namespace AiIme.Learning;

/// <summary>
/// 学習履歴から現在の入力と似た過去の変換例を選び、few-shotとしてプロンプトへ渡す候補を絞り込む
/// (設計書Phase3「学習履歴を用いたプロンプトのfew-shot最適化」)。
/// 埋め込みAPI等は使わず、単語単位(空白区切り)のJaccard類似度による軽量な近さ判定に留める。
/// ローマ字入力は単語単位で綴りがほぼ一致するため、文字n-gramより単語単位の方が
/// 偶然の一致(短い文字列同士でよくある部分文字列の重複)に強い。
/// 閾値未満の場合は空リストを返し、無関係な例をプロンプトに混入させない。
/// </summary>
public static class FewShotSelector
{
    private const double MinSimilarity = 0.2;

    public static List<LearningHistoryEntry> SelectRelevant(
        string currentInput,
        IReadOnlyList<LearningHistoryEntry> candidates,
        int maxCount = 3)
    {
        var currentWords = ToWordSet(currentInput);
        if (currentWords.Count == 0)
        {
            return [];
        }

        return candidates
            .Select(entry => (entry, score: JaccardSimilarity(currentWords, ToWordSet(entry.InputText))))
            .Where(x => x.score >= MinSimilarity)
            .OrderByDescending(x => x.score)
            .Take(maxCount)
            .Select(x => x.entry)
            .ToList();
    }

    private static HashSet<string> ToWordSet(string text) =>
        text.Trim().ToLowerInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet();

    private static double JaccardSimilarity(HashSet<string> a, HashSet<string> b)
    {
        if (a.Count == 0 || b.Count == 0)
        {
            return 0;
        }

        var intersection = a.Intersect(b).Count();
        var union = a.Count + b.Count - intersection;
        return union == 0 ? 0 : (double)intersection / union;
    }
}
