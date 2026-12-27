using ISPU_Alarm.AppCore.Interfaces.Errors;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using Microsoft.Data.Sqlite;

namespace ISPU_Alarm.DAL.Repositories;

internal sealed class ScheduleImportRepository(string connectionString) : IScheduleImportRepository
{
    public Task<List<ScheduleDownloadDto>> GetDownloadsAsync(int semesterId) => Task.Run(() =>
    {
        using var db = new SqliteConnection(connectionString);
        db.Open();
        return ScheduleImportReader.Read(db, semesterId);
    });

    public Task DeleteImportsAsync(IReadOnlyList<int> imports, CancellationToken token) => Task.Run(() =>
    {
        using var db = new SqliteConnection(connectionString);
        db.Open();
        using var transaction = db.BeginTransaction();
        using var command = db.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "delete from RAW_ScheduleImport where id=$id";
        var id = command.Parameters.Add("$id", SqliteType.Integer);
        foreach (int batch in imports.Distinct())
        {
            token.ThrowIfCancellationRequested();
            id.Value = batch;
            if (command.ExecuteNonQuery() != 1) throw new AppErrorException(AppErrorCode.HISTORY_CHANGED);
        }
        token.ThrowIfCancellationRequested();
        transaction.Commit();
    }, token);

    public Task RestoreAsync(int semesterId, IReadOnlyList<int> imports, ShouldDisableObsoleteLesson disable, CancellationToken token) => Task.Run(() =>
    {
        using var db = new SqliteConnection(connectionString);
        db.Open();
        using var transaction = db.BeginTransaction();
        var writer = new ScheduleImportWriter(db, transaction, token);
        foreach (int batch in imports) writer.Restore(semesterId, batch, disable);
        token.ThrowIfCancellationRequested();
        transaction.Commit();
    }, token);

    public Task SaveAsync(ScheduleImportDto import, ShouldDisableObsoleteLesson disableObsolete,
        CancellationToken cancellationToken) => Task.Run(() =>
    {
        if (import.Pages.Count == 0) throw new AppInputException(AppErrorCode.EMPTY_IMPORT);
        using var db = new SqliteConnection(connectionString);
        db.Open();
        using var transaction = db.BeginTransaction();
        var writer = new ScheduleImportWriter(db, transaction, cancellationToken);
        foreach (var page in import.Pages)
            writer.WritePage(import, page, disableObsolete);
        cancellationToken.ThrowIfCancellationRequested();
        transaction.Commit();
    }, cancellationToken);
}
