namespace AiIme.Ai;

/// <summary>プロバイダごとに選択可能なモデルの一覧と既定値(設計書§5 API・AIタブ)。</summary>
public static class AiModelCatalog
{
    public sealed record ModelOption(string Id, string DisplayName);

    private static readonly IReadOnlyList<ModelOption> ClaudeModels =
    [
        new("claude-sonnet-5", "claude-sonnet-5 (既定・バランス)"),
        new("claude-haiku-4-5-20251001", "claude-haiku-4-5 (高速)"),
        new("claude-opus-5", "claude-opus-5 (最高精度)"),
    ];

    private static readonly IReadOnlyList<ModelOption> OpenAiModels =
    [
        new("gpt-5.6-terra", "gpt-5.6-terra (既定・バランス)"),
        new("gpt-5.6-luna", "gpt-5.6-luna (高速)"),
        new("gpt-5.6-sol", "gpt-5.6-sol (最高精度)"),
    ];

    public static IReadOnlyList<ModelOption> GetModels(AiProvider provider) => provider switch
    {
        AiProvider.Claude => ClaudeModels,
        AiProvider.OpenAi => OpenAiModels,
        _ => throw new ArgumentOutOfRangeException(nameof(provider)),
    };

    public static string GetDefaultModel(AiProvider provider) => GetModels(provider)[0].Id;

    /// <summary>指定モデルIDがどのプロバイダに属するか(設定に矛盾したモデルが残っていないか等の判定用)。</summary>
    public static bool BelongsTo(AiProvider provider, string modelId) =>
        GetModels(provider).Any(m => m.Id == modelId);
}
