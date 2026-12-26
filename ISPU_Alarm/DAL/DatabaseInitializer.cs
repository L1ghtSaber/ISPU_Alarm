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
                ?? throw new InvalidOperationException($"Не найден ресурс {file}.");
            using var reader = new StreamReader(stream);
            Execute(reader.ReadToEnd());
        }

        var version = Convert.ToInt32(Scalar("pragma user_version"));
        if (version == SchemaVersion) return;
        if (version != 0)
            throw new InvalidOperationException("Для редактора требуется новая база данных. Существующая база не изменена.");

        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        if (Convert.ToInt32(Scalar("pragma user_version")) != version)
            throw new InvalidOperationException("Схема уже обновляется. Повторите запуск.");
        if (Scalar("select 1 from sqlite_master where type='table' and name not like 'sqlite_%' limit 1") != null)
            throw new InvalidOperationException("Обнаружена непустая база данных без версии схемы.");
        Run("01_create_tables.sql");
        Run("02_create_triggers.sql");
        Run("03_create_indexes.sql");
        Run("04_seed_data.sql");

        if (Scalar("pragma foreign_key_check") is { } table)
            throw new InvalidOperationException($"Нарушена связь в таблице {table}. Обновление отменено.");
        Execute($"pragma user_version = {SchemaVersion}");
        transaction.Commit();
    }
}
