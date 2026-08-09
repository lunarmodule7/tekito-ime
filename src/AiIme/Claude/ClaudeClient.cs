using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using AiIme.Ai;

namespace AiIme.Claude;

public sealed class ClaudeClient : IAiClient
{
    private const string Endpoint = "https://api.anthropic.com/v1/messages";
    private const string ApiVersion = "2023-06-01";

    private readonly HttpClient _http;

    public ClaudeClient(HttpClient? httpClient = null)
    {
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
    }

    /// <summary>
    /// Server-Sent Eventsでテキスト差分を逐次返す。呼び出し側は<paramref name="usage"/>を
    /// 列挙完了後に読むことで、確定した入出力トークン数を取得できる(設計書Phase3「ストリーミング表示」)。
    /// </summary>
    public async IAsyncEnumerable<string> ConvertStreamingAsync(
        string apiKey,
        string model,
        string systemPrompt,
        IReadOnlyList<ChatMessage> conversation,
        StreamingUsage usage,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var request = new ClaudeRequest
        {
            Model = model,
            MaxTokens = 1024,
            System = systemPrompt,
            Messages = conversation.Select(m => new ClaudeApiMessage { Role = m.Role, Content = m.Content }).ToList(),
            Stream = true,
        };

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        httpRequest.Headers.Add("x-api-key", apiKey);
        httpRequest.Headers.Add("anthropic-version", ApiVersion);
        httpRequest.Content = JsonContent.Create(request);

        using var response = await _http
            .SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            throw new AiClientException(response.StatusCode, body);
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var reader = new StreamReader(stream);

        string? line;
        while ((line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false)) is not null)
        {
            if (!line.StartsWith("data: ", StringComparison.Ordinal))
            {
                continue;
            }

            var json = line["data: ".Length..];
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var eventType = root.GetProperty("type").GetString();

            switch (eventType)
            {
                case "message_start":
                    if (root.TryGetProperty("message", out var message)
                        && message.TryGetProperty("usage", out var startUsage)
                        && startUsage.TryGetProperty("input_tokens", out var inputTokens))
                    {
                        usage.InputTokens = inputTokens.GetInt32();
                    }
                    break;

                case "content_block_delta":
                    if (root.TryGetProperty("delta", out var delta)
                        && delta.TryGetProperty("type", out var deltaType)
                        && deltaType.GetString() == "text_delta"
                        && delta.TryGetProperty("text", out var text))
                    {
                        var chunk = text.GetString();
                        if (!string.IsNullOrEmpty(chunk))
                        {
                            yield return chunk;
                        }
                    }
                    break;

                case "message_delta":
                    if (root.TryGetProperty("usage", out var deltaUsage)
                        && deltaUsage.TryGetProperty("output_tokens", out var outputTokens))
                    {
                        usage.OutputTokens = outputTokens.GetInt32();
                    }
                    break;
            }
        }
    }
}
