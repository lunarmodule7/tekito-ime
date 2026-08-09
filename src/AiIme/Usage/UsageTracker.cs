using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AiIme.Usage;

/// <summary>月次のAPI使用量・概算コストを記録する(設計書§4 API使用量・コスト目安表示)。</summary>
public sealed class UsageTracker
{
    private static readonly string DataDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TekitoIME");

    private static readonly string FilePath = Path.Combine(DataDirectory, "usage.json");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly object _lock = new();
    private Dictionary<string, MonthlyUsage> _byMonth;

    public UsageTracker()
    {
        _byMonth = Load();
    }

    public MonthlyUsage CurrentMonth
    {
        get
        {
            lock (_lock)
            {
                return _byMonth.TryGetValue(CurrentMonthKey, out var usage) ? usage : new MonthlyUsage();
            }
        }
    }

    public void RecordUsage(string model, int inputTokens, int outputTokens)
    {
        var cost = PricingTable.EstimateCostUsd(model, inputTokens, outputTokens);

        lock (_lock)
        {
            var key = CurrentMonthKey;
            var existing = _byMonth.TryGetValue(key, out var usage) ? usage : new MonthlyUsage();
            _byMonth[key] = existing with
            {
                RequestCount = existing.RequestCount + 1,
                InputTokens = existing.InputTokens + inputTokens,
                OutputTokens = existing.OutputTokens + outputTokens,
                EstimatedCostUsd = existing.EstimatedCostUsd + cost,
            };
            Save(_byMonth);
        }
    }

    private static string CurrentMonthKey => DateTime.UtcNow.ToString("yyyy-MM");

    private static Dictionary<string, MonthlyUsage> Load()
    {
        if (!File.Exists(FilePath))
        {
            return [];
        }

        var json = File.ReadAllText(FilePath);
        return JsonSerializer.Deserialize<Dictionary<string, MonthlyUsage>>(json, JsonOptions) ?? [];
    }

    private static void Save(Dictionary<string, MonthlyUsage> data)
    {
        Directory.CreateDirectory(DataDirectory);
        var json = JsonSerializer.Serialize(data, JsonOptions);
        File.WriteAllText(FilePath, json);
    }
}

public sealed record MonthlyUsage
{
    [JsonPropertyName("requestCount")] public int RequestCount { get; init; }
    [JsonPropertyName("inputTokens")] public long InputTokens { get; init; }
    [JsonPropertyName("outputTokens")] public long OutputTokens { get; init; }
    [JsonPropertyName("estimatedCostUsd")] public decimal EstimatedCostUsd { get; init; }
}
