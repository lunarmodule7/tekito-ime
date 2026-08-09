namespace AiIme.Ai;

public enum AiProvider
{
    Claude,
    OpenAi,
}

public static class AiProviderExtensions
{
    public static AiProvider Parse(string value) =>
        Enum.TryParse<AiProvider>(value, ignoreCase: true, out var provider) ? provider : AiProvider.Claude;
}
