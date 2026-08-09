using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using AiIme.Ai;

namespace AiIme.OpenAi;

/// <summary>OpenAI Chat Completions API(ストリーミング)を用いた<see cref="IAiClient"/>実装。</summary>
public sealed class OpenAiClient : IAiClient
{
    private const string Endpoint = "https://api.openai.com/v1/chat/completions";

    private readonly HttpClient _http;

    public OpenAiClient(HttpClient? httpClient = null)
    {
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
    }

    public async IAsyncEnumerable<string> ConvertStreamingAsync(
        string apiKey,
        string model,
        string systemPrompt,
        IReadOnlyList<ChatMessage> conversation,
        StreamingUsage usage,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var messages = new List<OpenAiApiMessage> { new() { Role = "system", Content = systemPrompt } };
        messages.AddRange(conversation.Select(m => new OpenAiApiMessage { Role = m.Role, Content = m.Content }));

        var request = new OpenAiRequest
        {
            Model = model,
            Messages = messages,
            Stream = true,
        };

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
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

            var payload = line["data: ".Length..];
            if (payload == "[DONE]")
            {
                break;
            }

            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;

            if (root.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
            {
                var delta = choices[0].GetProperty("delta");
                if (delta.TryGetProperty("content", out var contentEl) && contentEl.ValueKind == JsonValueKind.String)
                {
                    var chunk = contentEl.GetString();
                    if (!string.IsNullOrEmpty(chunk))
                    {
                        yield return chunk;
                    }
                }
            }

            // stream_options.include_usage=true の場合、最終チャンクにusageが載る
            if (root.TryGetProperty("usage", out var usageEl) && usageEl.ValueKind == JsonValueKind.Object)
            {
                if (usageEl.TryGetProperty("prompt_tokens", out var promptTokens))
                {
                    usage.InputTokens = promptTokens.GetInt32();
                }

                if (usageEl.TryGetProperty("completion_tokens", out var completionTokens))
                {
                    usage.OutputTokens = completionTokens.GetInt32();
                }
            }
        }
    }
}
