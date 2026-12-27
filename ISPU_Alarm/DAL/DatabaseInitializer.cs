using ISPU_Alarm.AppCore.Interfaces.Errors;
using Microsoft.Data.Sqlite;

namespace ISPU_Alarm.DAL;

public static class DatabaseInitializer
{
    private const int SchemaVersion = 8;

    public static void Initialize(string connectionString)
    {
        var options = new SqliteConnectionStringBuilder(connectionString) { Pooling = false, ForeignKeys = true };
        using var connection = new SqliteConnection(options.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        object? Scalar(string sql)
        {
            command.CommandText = sql;
            return command.ExecuteScalar();
        }
        void Execute(string sql)
        {
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }
        void Run(string file)
        {
            using var stream = typeof(DatabaseInitializer).Assembly.GetManifestResourceStream("ISPU_Alarm.DAL.SQL." + file)
                ?? throw new AppErrorException(AppErrorCode.DATABASE_RESOURCE_MISSING, file);
            using var reader = new StreamReader(stream);
            Execute(reader.ReadToEnd());
        }

        var version = Convert.ToInt32(Scalar("pragma user_version"));
        if (version == SchemaVersion) return;
        if (version != 0)
            throw new AppErrorException(AppErrorCode.NEW_DATABASE_REQUIRED);

        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        if (Convert.ToInt32(Scalar("pragma user_version")) != version)
            throw new AppErrorException(AppErrorCode.SCHEMA_UPDATE_BUSY);
        if (Scalar("select 1 from sqlite_master where type='table' and name not like 'sqlite_%' limit 1") != null)
            throw new AppErrorException(AppErrorCode.SCHEMA_VERSION_MISSING);
        Run("01_create_tables.sql");
        Run("02_create_triggers.sql");
        Run("03_create_indexes.sql");
        Run("04_seed_data.sql");

        if (Scalar("pragma foreign_key_check") is { } table)
            throw new AppErrorException(AppErrorCode.FOREIGN_KEY_VIOLATION, table);
        Execute($"pragma user_version = {SchemaVersion}");
        transaction.Commit();
    }
}
