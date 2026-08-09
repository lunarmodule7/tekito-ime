using System.Globalization;
using AiIme.Storage;

namespace AiIme.Learning;

/// <summary>
/// 変換ペアの履歴(設計書§5「学習機能」)。プロンプトのfew-shotに使う直近の変換例を保持する。
/// AIが一発で正解した例(<see cref="LearningHistoryEntry.WasCorrected"/>=false)より、
/// ユーザーが編集・再指示で修正した例の方が今後の変換精度向上に有用なため、無制限な肥大化を
/// 避けつつも修正済み例は<see cref="MaxRetainedCorrectedEntries"/>まで長く優先的に保持し、
/// 未修正例は<see cref="MaxRetainedRegularEntries"/>までと短めに抑える。
/// </summary>
public static class LearningHistoryStore
{
    private const int MaxRetainedCorrectedEntries = 800;
    private const int MaxRetainedRegularEntries = 200;

    public static void Record(string inputText, string outputText, bool wasCorrected)
    {
        using var connection = LocalDatabase.OpenConnection();

        using (var insert = connection.CreateCommand())
        {
            insert.CommandText = """
                INSERT INTO conversion_history (input_text, output_text, created_at, was_corrected)
                VALUES ($input, $output, $createdAt, $wasCorrected);
                """;
            insert.Parameters.AddWithValue("$input", inputText);
            insert.Parameters.AddWithValue("$output", outputText);
            insert.Parameters.AddWithValue("$createdAt", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            insert.Parameters.AddWithValue("$wasCorrected", wasCorrected ? 1 : 0);
            insert.ExecuteNonQuery();
        }

        using var trim = connection.CreateCommand();
        trim.CommandText = """
            DELETE FROM conversion_history
            WHERE id NOT IN (
                SELECT id FROM conversion_history WHERE was_corrected = 1 ORDER BY id DESC LIMIT $keepCorrected
                UNION
                SELECT id FROM conversion_history WHERE was_corrected = 0 ORDER BY id DESC LIMIT $keepRegular
            );
            """;
        trim.Parameters.AddWithValue("$keepCorrected", MaxRetainedCorrectedEntries);
        trim.Parameters.AddWithValue("$keepRegular", MaxRetainedRegularEntries);
        trim.ExecuteNonQuery();
    }

    public static List<LearningHistoryEntry> GetRecent(int limit)
    {
        using var connection = LocalDatabase.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, input_text, output_text, created_at, was_corrected
            FROM conversion_history
            ORDER BY id DESC
            LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$limit", limit);

        var results = new List<LearningHistoryEntry>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            results.Add(new LearningHistoryEntry(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture),
                reader.GetInt32(4) != 0));
        }

        return results;
    }

    public static void Clear()
    {
        using var connection = LocalDatabase.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM conversion_history;";
        command.ExecuteNonQuery();
    }

    public static int Count()
    {
        using var connection = LocalDatabase.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM conversion_history;";
        return Convert.ToInt32(command.ExecuteScalar());
    }
}
