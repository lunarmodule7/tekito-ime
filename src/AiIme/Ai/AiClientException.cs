namespace AiIme.Ai;

public sealed class AiClientException(System.Net.HttpStatusCode statusCode, string responseBody)
    : Exception($"AI APIの呼び出しに失敗しました ({(int)statusCode}): {responseBody}")
{
    public System.Net.HttpStatusCode StatusCode { get; } = statusCode;
}
