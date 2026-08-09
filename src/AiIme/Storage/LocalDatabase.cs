using System.IO;
using Microsoft.Data.Sqlite;

namespace AiIme.Storage;

/// <summary>ユーザー辞書・学習履歴を保存するローカルSQLiteデータベース(設計書§6)。</summary>
public static class LocalDatabase
{
    private static readonly string DataDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TekitoIME");

    private static readonly string DbPath = Path.Combine(DataDirectory, "dictionary.db");

    public static string ConnectionString => $"Data Source={DbPath}";

    public static SqliteConnection OpenConnection()
    {
        Directory.CreateDirectory(DataDirectory);
        var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        EnsureSchema(connection);
        return connection;
    }

    private static void EnsureSchema(SqliteConnection connection)
    {
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS dictionary_entries (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    reading TEXT NOT NULL,
                    surface TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS conversion_history (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    input_text TEXT NOT NULL,
                    output_text TEXT NOT NULL,
                    created_at TEXT NOT NULL,
                    was_corrected INTEGER NOT NULL DEFAULT 0
                );
                """;
            command.ExecuteNonQuery();
        }

        // was_correctedカラム追加前に作成された既存DBへの後方互換マイグレーション。
        // SqliteのADD COLUMNにIF NOT EXISTS相当が無いため、重複エラーは無視する。
        try
        {
            using var alter = connection.CreateCommand();
            alter.CommandText = "ALTER TABLE conversion_history ADD COLUMN was_corrected INTEGER NOT NULL DEFAULT 0;";
            alter.ExecuteNonQuery();
        }
        catch (SqliteException)
        {
            // 既にカラムが存在する場合
        }
    }
}
