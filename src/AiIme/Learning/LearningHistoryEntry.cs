namespace AiIme.Learning;

/// <summary>
/// <paramref name="WasCorrected"/>は、AIが最初に返した変換結果とユーザーが最終的に確定した
/// 文字列が異なっていたか(=編集またはTabでの再指示で修正されたか)を示す。AIが一発で正解した
/// 例より、修正が必要だった例の方が今後の変換精度向上に有用なため、保持期間の優先度に使う。
/// </summary>
public sealed record LearningHistoryEntry(
    long Id, string InputText, string OutputText, DateTimeOffset CreatedAt, bool WasCorrected);
