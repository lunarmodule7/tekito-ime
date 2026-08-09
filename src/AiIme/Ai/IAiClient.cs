namespace AiIme.Ai;

/// <summary>
/// AIプロバイダ(Claude/OpenAI等)共通の変換クライアント契約。
/// SSEでテキスト差分を逐次返し、<paramref name="usage"/>は列挙完了後に確定トークン数を保持する。
/// </summary>
public interface IAiClient
{
    IAsyncEnumerable<string> ConvertStreamingAsync(
        string apiKey,
        string model,
        string systemPrompt,
        IReadOnlyList<ChatMessage> conversation,
        StreamingUsage usage,
        CancellationToken cancellationToken = default);
}
