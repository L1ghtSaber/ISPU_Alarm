using Microsoft.Data.Sqlite;

namespace ISPU_Alarm.DAL;

public static class DatabaseInitializer
{
    public static void Initialize(string connectionString)
    {
        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";
        var version = Convert.ToInt32(command.ExecuteScalar());

        if (version == 1) return;
        if (version != 0)
            throw new InvalidOperationException($"Unsupported database version: {version}");

        command.CommandText = "SELECT count(*) FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%';";
        if (Convert.ToInt32(command.ExecuteScalar()) != 0)
            throw new InvalidOperationException("Database schema is not initialized or is incompatible");

        using var stream = typeof(DatabaseInitializer).Assembly
                               .GetManifestResourceStream("ISPU_Alarm.DAL.SQL.01_create_tables.sql")
                           ?? throw new InvalidOperationException("Source ISPU_Alarm.DAL.SQL.01_create_tables.sql not found");
        using var reader = new StreamReader(stream);

        command.CommandText = reader.ReadToEnd();
        command.ExecuteNonQuery();
    }
}
