using AiIme.Storage;

namespace AiIme.Dictionary;

/// <summary>固有名詞・人名などの読み-表記ペア(設計書§5 辞書タブ「ユーザー辞書の編集」)。</summary>
public static class UserDictionaryStore
{
    public static List<UserDictionaryEntry> GetAll()
    {
        using var connection = LocalDatabase.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, reading, surface FROM dictionary_entries ORDER BY id;";

        var results = new List<UserDictionaryEntry>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            results.Add(new UserDictionaryEntry(reader.GetInt64(0), reader.GetString(1), reader.GetString(2)));
        }

        return results;
    }

    public static long Add(string reading, string surface)
    {
        using var connection = LocalDatabase.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO dictionary_entries (reading, surface) VALUES ($reading, $surface); SELECT last_insert_rowid();";
        command.Parameters.AddWithValue("$reading", reading);
        command.Parameters.AddWithValue("$surface", surface);
        return (long)command.ExecuteScalar()!;
    }

    public static void Update(long id, string reading, string surface)
    {
        using var connection = LocalDatabase.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE dictionary_entries SET reading = $reading, surface = $surface WHERE id = $id;";
        command.Parameters.AddWithValue("$reading", reading);
        command.Parameters.AddWithValue("$surface", surface);
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public static void Delete(long id)
    {
        using var connection = LocalDatabase.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM dictionary_entries WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }
}
