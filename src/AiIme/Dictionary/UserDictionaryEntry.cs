namespace AiIme.Dictionary;

/// <summary>
/// 固有名詞・人名などの読み-表記ペア。<paramref name="Reading"/>はローマ字で統一する
/// (アプリの入力自体がローマ字前提のため、ユーザーが実際に打つ文字列とそのまま照合できる)。
/// </summary>
public sealed record UserDictionaryEntry(long Id, string Reading, string Surface)
{
    public override string ToString() => $"{Reading} → {Surface}";
}
