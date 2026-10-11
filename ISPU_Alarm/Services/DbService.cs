using Npgsql;
using System.Data;
using System.Reflection;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace ISPU_Alarm.Services;

public class DbService
{
    public static bool ADAPTER_MODE = true;

    private static readonly string ConnStr = LoadConnStr();
    private static readonly Dictionary<string, (NpgsqlDataAdapter adapter, DataTable table)> Cache = new();

    private static string LoadConnStr()
    {
        var asm = Assembly.GetExecutingAssembly();
        using var stream = asm.GetManifestResourceStream("ISPU_Alarm.appsettings.json")!;
        var config = new ConfigurationBuilder().AddJsonStream(stream).Build();
        return config.GetConnectionString("DefaultConnection")!;
    }

    public static readonly string[] EditableTables =
    {
        "Subject", "Timeslot", "ClassroomType", "Building",
        "Classroom", "WeekDay", "Teacher", "AcademicGroup",
        "AcademicSubgroup", "AcademicUnit", "LessonType", "Lesson"
    };

    private static string ToLower(string identifier)
    {
        return identifier.ToLowerInvariant();
    }

    // Read

    public DataTable GetTable(string tableName)
    {
       return ADAPTER_MODE ? GetTableAdapter(tableName) : GetTableManual(tableName);
    }

    private DataTable GetTableAdapter(string tableName)
    {
        var sql = $"SELECT * FROM {ToLower(tableName)} ORDER BY id";
        var adapter = new NpgsqlDataAdapter(sql, ConnStr);
        var builder = new NpgsqlCommandBuilder(adapter);

        var table = new DataTable(tableName);
        adapter.Fill(table);
        if (table.Columns.Contains("id"))
            table.PrimaryKey = new[] { table.Columns["id"]! };
        
        adapter.InsertCommand = builder.GetInsertCommand();
        adapter.UpdateCommand = builder.GetUpdateCommand();
        adapter.DeleteCommand = builder.GetDeleteCommand();

        Cache[tableName] = (adapter, table);
        return table;
    }
    
    private DataTable GetTableManual(string tableName)
    {
        using var conn = new NpgsqlConnection(ConnStr);
        conn.Open();
        using var cmd = new NpgsqlCommand($"SELECT * FROM {ToLower(tableName)} ORDER BY id", conn);
        using var reader = cmd.ExecuteReader();

        var table = new DataTable(tableName);
        for (int i = 0; i < reader.FieldCount; i++)
            table.Columns.Add(reader.GetName(i), reader.GetFieldType(i));
        while (reader.Read())
        {
            var vals = new object[reader.FieldCount];
            reader.GetValues(vals);
            table.Rows.Add(vals);
        }
        if (table.Columns.Contains("id"))
            table.PrimaryKey = new[] { table.Columns["id"]! };
        return table;
    }

    // Create

    public void InsertRow(string tableName, Dictionary<string, object?> values)
    {
        if (ADAPTER_MODE) InsertRowAdapter(tableName, values);
        else InsertRowManual(tableName, values);
    }

    private void InsertRowAdapter(string tableName, Dictionary<string, object?> values)
    {
        if (!Cache.TryGetValue(tableName, out var entry)) throw new InvalidOperationException();
        var row = entry.table.NewRow();
        foreach (var kv in values)
            if (entry.table.Columns.Contains(kv.Key))
                row[kv.Key] = kv.Value ?? DBNull.Value;
        entry.table.Rows.Add(row);
    }

    private void InsertRowManual(string tableName, Dictionary<string, object?> values)
    {
        var keys = values.Keys.Select(ToLower).ToList();
        var cols = string.Join(", ", keys);
        var pars = string.Join(", ", keys.Select((_, i) => $"@p{i}"));
        var sql = $"INSERT INTO {ToLower(tableName)} ({cols}) VALUES ({pars})";

        using var conn = new NpgsqlConnection(ConnStr);
        conn.Open();
        using var cmd = new NpgsqlCommand(sql, conn);
        int i = 0;
        foreach (var v in values.Values)
            cmd.Parameters.AddWithValue($"p{i++}", v ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    // Upadate

    public void UpdateRow(string tableName, object id, Dictionary<string, object?> values)
    {
        if (ADAPTER_MODE) UpdateRowAdapter(tableName, id, values);
        else UpdateRowManual(tableName, id, values);
    }

    private void UpdateRowAdapter(string tableName, object id, Dictionary<string, object?> values)
    {
        if (!Cache.TryGetValue(tableName, out var entry)) throw new InvalidOperationException();
        var row = entry.table.Rows.Find(id) ?? throw new InvalidOperationException();
        foreach (var kv in values)
            if (entry.table.Columns.Contains(kv.Key) && kv.Key != "id")
                row[kv.Key] = kv.Value ?? DBNull.Value;
    }

    private void UpdateRowManual(string tableName, object id, Dictionary<string, object?> values)
    {
        var pairs = values.Where(kv => kv.Key != "id").ToList();
        if (pairs.Count == 0) return;
        var sets = string.Join(", ", pairs.Select((kv, i) => $"{ToLower(kv.Key)} = @p{i}"));
        var sql = $"UPDATE {ToLower(tableName)} SET {sets} WHERE id = @id";

        using var conn = new NpgsqlConnection(ConnStr);
        conn.Open();
        using var cmd = new NpgsqlCommand(sql, conn);
        int i = 0;
        foreach (var kv in pairs)
            cmd.Parameters.AddWithValue($"p{i++}", kv.Value ?? DBNull.Value);
        cmd.Parameters.AddWithValue("id", id);
        cmd.ExecuteNonQuery();
    }

    // Delete

    public void DeleteRow(string tableName, object id)
    {
        if (ADAPTER_MODE) DeleteRowAdapter(tableName, id);
        else DeleteRowManual(tableName, id);
    }

    private void DeleteRowAdapter(string tableName, object id)
    {
        if (!Cache.TryGetValue(tableName, out var entry)) throw new InvalidOperationException();
        var row = entry.table.Rows.Find(id) ?? throw new InvalidOperationException();
        row.Delete();
    }

    private void DeleteRowManual(string tableName, object id)
    {
        using var conn = new NpgsqlConnection(ConnStr);
        conn.Open();
        using var cmd = new NpgsqlCommand($"DELETE FROM {ToLower(tableName)} WHERE id = @id", conn);
        cmd.Parameters.AddWithValue("id", id);
        cmd.ExecuteNonQuery();
    }

    // Save

    public int SaveChanges(string tableName)
    {
        if (!ADAPTER_MODE) return 0;
        if (!Cache.TryGetValue(tableName, out var entry))
            throw new InvalidOperationException();

        var adapter = entry.adapter;

        if (adapter.InsertCommand is null ||
            adapter.UpdateCommand is null ||
            adapter.DeleteCommand is null)
            throw new InvalidOperationException();

        using var conn = new NpgsqlConnection(ConnStr);
        conn.Open();

        adapter.InsertCommand.Connection = conn;
        adapter.UpdateCommand.Connection = conn;
        adapter.DeleteCommand.Connection = conn;

        return adapter.Update(entry.table);
    }

    public string Q1_LessonsByTeacher(int teacherId)
    {
        var sb = new StringBuilder($"Занятия преподавателя id={teacherId}:\n");
        const string sql = @"
            SELECT wd.short_name, ts.start_time, s.name, au.full_name
            FROM Lesson l
            JOIN WeekDay wd      ON wd.id = l.week_day_id
            JOIN Timeslot ts     ON ts.id = l.timeslot_id
            JOIN Subject s       ON s.id  = l.subject_id
            JOIN AcademicUnit au ON au.id = l.academic_unit_id
            WHERE l.teacher_id = @tid
            ORDER BY l.week_number, l.week_day_id, l.timeslot_id";

        using var conn = new NpgsqlConnection(ConnStr);
        conn.Open();
        using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("tid", teacherId);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            sb.AppendLine($"{reader.GetString(0)} {reader.GetTimeSpan(1):hh\\:mm} | " +
                          $"{reader.GetString(2)} | {reader.GetString(3)}");
        return sb.ToString();
    }

    public string Q2_TeacherWorkload()
    {
        var sb = new StringBuilder("5 самых нагруженных преподавателей:\n");
        const string sql = @"
            SELECT t.initials, count(l.id)
            FROM Teacher t
            LEFT JOIN Lesson l ON l.teacher_id = t.id
            GROUP BY t.id, t.initials
            ORDER BY count(l.id) DESC, t.initials
            LIMIT 5";

        using var conn = new NpgsqlConnection(ConnStr);
        conn.Open();
        using var cmd = new NpgsqlCommand(sql, conn);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            sb.AppendLine($"{reader.GetString(0),-25} {reader.GetInt64(1)}");
        return sb.ToString();
    }

    public DataTable Q3_FreeClassrooms(short day, short slot)
    {
        const string sql = @"
            SELECT c.full_name, ct.name, c.student_capacity
            FROM Classroom c
            JOIN ClassroomType ct ON ct.id = c.classroom_type_id
            WHERE NOT EXISTS (
                SELECT 1 FROM Lesson l
                WHERE l.classroom_id = c.id
                  AND l.week_day_id  = @day
                  AND l.timeslot_id  = @slot
            )
            ORDER BY c.student_capacity DESC";
        
        using var adapter = new NpgsqlDataAdapter(sql, ConnStr);
        adapter.SelectCommand!.Parameters.AddWithValue("day", day);
        adapter.SelectCommand.Parameters.AddWithValue("slot", slot);

        var table = new DataTable();
        adapter.Fill(table);
        return table;
    }

    public DataSet Q4_Directories()
    {
        using var conn = new NpgsqlConnection(ConnStr);
        var ds = new DataSet();
        using var adapter = new NpgsqlDataAdapter();

        adapter.SelectCommand = new NpgsqlCommand("SELECT id, name FROM Subject", conn);
        adapter.Fill(ds, "Subjects");

        adapter.SelectCommand = new NpgsqlCommand("SELECT id, name FROM LessonType", conn);
        adapter.Fill(ds, "LessonTypes");

        return ds;
    }

    public string Q5_MoveLesson(int lessonId, short slot, short day, short week)
    {
        using var conn = new NpgsqlConnection(ConnStr);
        conn.Open();

        using var cmd = new NpgsqlCommand("CALL move_lesson($1, $2, $3, $4)", conn);
        cmd.Parameters.AddWithValue(lessonId);
        cmd.Parameters.AddWithValue(slot);
        cmd.Parameters.AddWithValue(day);
        cmd.Parameters.AddWithValue(week);

        cmd.ExecuteNonQuery();
        return $"Занятие {lessonId} перенесено на неделю {week}, день {day}, слот {slot}";
    }
}