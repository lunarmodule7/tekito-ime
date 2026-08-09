namespace AiIme.Usage;

/// <summary>
/// 各プロバイダ公式の1Mトークンあたり料金(USD)。目安表示専用で、実際の請求は各社の
/// 公式料金ページに従う(変動しうるため定期的な見直しが必要)。
/// Claude Sonnet 5には2026-08-31までの導入価格($2/$10)があるが、恒久的な標準価格を使用する。
/// OpenAI価格は2026-08時点でdevelopers.openai.com/api/docs/pricingにて確認したStandard価格。
/// </summary>
public static class PricingTable
{
    private static readonly Dictionary<string, (decimal InputPerMillion, decimal OutputPerMillion)> Prices = new()
    {
        // Claude (Anthropic)
        ["claude-opus-5"] = (5m, 25m),
        ["claude-sonnet-5"] = (3m, 15m),
        ["claude-haiku-4-5-20251001"] = (1m, 5m),
        ["claude-haiku-4-5"] = (1m, 5m),

        // OpenAI
        ["gpt-5.6-sol"] = (5m, 30m),
        ["gpt-5.6-terra"] = (2m, 12m),
        ["gpt-5.6-luna"] = (0.20m, 1.20m),
    };

    public static decimal EstimateCostUsd(string model, long inputTokens, long outputTokens)
    {
        if (!Prices.TryGetValue(model, out var price))
        {
            return 0m;
        }

        return (inputTokens / 1_000_000m * price.InputPerMillion)
             + (outputTokens / 1_000_000m * price.OutputPerMillion);
    }
}
