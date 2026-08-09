namespace AiIme.Ai;

/// <summary>ストリーミング中に段階的に確定するトークン数(完了後に確定値となる)。</summary>
public sealed class StreamingUsage
{
    public int InputTokens { get; internal set; }
    public int OutputTokens { get; internal set; }
}
