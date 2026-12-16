using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.AppCore.Helpers;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ISPU_Alarm.DAL.ApiClients;

public sealed class ScheduleImporter(string connectionString) : IScheduleImporter
{
    public async Task<string> LoadAsync(IProgress<string> progress)
    {
        var groups = await ScheduleClient.DownloadAsync(progress);
        progress.Report("Сохранение...");
        return Save(groups);
    }

    internal string Save(List<ScheduleGroup> groups)
    {
        using var db = new SqliteConnection(connectionString);
        db.Open();
        using var tx = db.BeginTransaction();
        long Sql(string sql, params object?[] values)
        {
            using var cmd = db.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = sql;
            for (int i = 0; i < values.Length; i++)
                cmd.Parameters.AddWithValue("$p" + i, values[i] ?? DBNull.Value);
            return Convert.ToInt64(cmd.ExecuteScalar());
        }

        long Lookup(string table, string name)
        {
            long id = Sql($"SELECT id FROM {table} WHERE name=$p0 ORDER BY id LIMIT 1", name);
            if (id != 0) return id;
            if (table == "LessonType")
            {
                id = Enumerable.Range(1,16).FirstOrDefault(i =>
                    Sql("SELECT count(*) FROM LessonType WHERE id=$p0", i) == 0);
                if (id == 0) throw new InvalidDataException("Нет свободного номера типа занятия");
                Sql("INSERT INTO LessonType(id,name) VALUES($p0,$p1)", id, name);
                return id;
            }
            return Sql($"INSERT INTO {table}(name) VALUES($p0) RETURNING id", name);
        }

        const string createSource = """
            CREATE TABLE ScheduleSource(
                unit INTEGER, week INTEGER, day INTEGER, slot INTEGER, part INTEGER NOT NULL,
                lesson INTEGER UNIQUE REFERENCES Lesson(id) ON DELETE CASCADE,
                seen INTEGER, PRIMARY KEY(unit,week,day,slot,part))
            """;
        if (Sql("SELECT count(*) FROM sqlite_master WHERE type='table' AND name='ScheduleSource'") == 0)
            Sql(createSource);
        else if (Sql("SELECT count(*) FROM pragma_table_info('ScheduleSource') WHERE name='part'") == 0)
        {
            // первое занятие сохраняет прежний идентификатор
            Sql("ALTER TABLE ScheduleSource RENAME TO ScheduleSourceOld");
            Sql(createSource);
            Sql("INSERT INTO ScheduleSource SELECT unit,week,day,slot,0,lesson,seen FROM ScheduleSourceOld");
            Sql("DROP TABLE ScheduleSourceOld");
        }

        Sql("""
            CREATE TEMP TABLE OldCombinedSubjects AS
            SELECT DISTINCT s.id FROM Subject s JOIN Lesson l ON l.subject_id=s.id
            JOIN ScheduleSource src ON src.lesson=l.id WHERE instr(s.name,';')>0
            """);
        long importId = Sql("""
            INSERT INTO RAW_ScheduleImport(source_url,status,parser_version)
            VALUES($p0,'ok','2-split') RETURNING id
            """, ScheduleClient.Url);
        bool partial = false;
        Sql("UPDATE ScheduleSource SET seen=0");
        Sql("""
            CREATE TABLE IF NOT EXISTS ScheduleGroupSource(
                source TEXT PRIMARY KEY,
                unit INTEGER UNIQUE REFERENCES AcademicUnit(id) ON DELETE CASCADE)
            """);
        int count = 0;
        foreach (var group in groups)
        {
            object? year = int.TryParse(group.Year,out int y) && y is >= 1 and <= 5 ? y : null;
            object? number = int.TryParse(group.Subgroup,out int n) && n is >= 1 and <= 4 ? n : null;
            long unit = Sql("SELECT unit FROM ScheduleGroupSource WHERE source=$p0", group.PreviousName);
            if (unit == 0)
                unit = Sql("SELECT id FROM AcademicUnit WHERE full_name=$p0", group.PreviousName);

            string name = group.Name;
            bool manualMatch = false;
            if (unit == 0)
            {
                string normalized = name;
                try { normalized = QuestionnaireTargetNormalizer.Normalize(name, true); }
                catch (ArgumentException) { }
                unit = Sql("SELECT id FROM AcademicUnit WHERE full_name IN ($p0,$p1) AND NOT EXISTS (SELECT 1 FROM ScheduleGroupSource WHERE unit=AcademicUnit.id) ORDER BY id LIMIT 1", name, normalized);
                manualMatch = unit != 0;
            }
            int suffix = 1;
            while (Sql("SELECT count(*) FROM AcademicUnit WHERE full_name=$p0 AND id<>$p1", name, unit) != 0)
            {
                name = suffix == 1 ? $"{group.Name}"
                    : $"{group.Name} ({suffix})";
                suffix++;
            }

            if (unit == 0)
                unit = Sql("INSERT INTO AcademicUnit(full_name,name,study_year,number) VALUES($p0,$p1,$p2,$p3) RETURNING id",
                    name, group.Group, year, number);
            else if (manualMatch)
                Sql("UPDATE AcademicUnit SET full_name=$p0, name=$p1, study_year=$p2, number=$p3 WHERE id=$p4", name, group.Group, year, number, unit);
            else
                Sql("UPDATE AcademicUnit SET full_name=$p0 WHERE id=$p1", name, unit);
            Sql("INSERT INTO ScheduleGroupSource(source,unit) VALUES($p0,$p1) ON CONFLICT(source) DO NOTHING",
                group.PreviousName, unit);
            foreach (var slot in group.Slots)
            {
                if (string.IsNullOrWhiteSpace(slot.Text)) continue;
                var parts = LessonParser.Parse(slot.Text, includeKind: false, divideMultiple: true);
                for (int part = 0; part < parts.Length; part++)
                {
                    var p = parts[part];
                    string kind = p.Kind.Length == 0 ? slot.Kind : p.Kind;
                    string type = kind.Split(',')[0].Trim() switch
                    {
                        "lecture" => "лек.", "seminar" => "сем.", "lab" => "лаб.",
                        "к.проект" or "к.проект." or "к.пр" => "к.пр.", "к.раб" => "к.раб.",
                        var typeName => typeName
                    };
                    string title = p.Subject.Length > 0 ? p.Subject : "Без названия";
                    long subject = Lookup("Subject", title), typeId = Lookup("LessonType",type);
                    long id = Sql("SELECT lesson FROM ScheduleSource WHERE unit=$p0 AND week=$p1 AND day=$p2 AND slot=$p3 AND part=$p4",
                        unit,slot.Week,slot.Day,slot.Number,part);
                    if (id == 0)
                        id = Sql("INSERT INTO UserEvent(title) VALUES($p0) RETURNING id",title);
                    else
                        Sql("UPDATE UserEvent SET title=$p0,updated_at=CURRENT_TIMESTAMP WHERE id=$p1",title,id);
                    Sql("""
                        INSERT INTO Lesson(id,academic_unit_id,week_number,week_day_id,timeslot_id,subject_id,lesson_type_id,note)
                        VALUES($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7)
                        ON CONFLICT(id) DO UPDATE SET academic_unit_id=$p1,week_number=$p2,week_day_id=$p3,
                        timeslot_id=$p4,subject_id=$p5,lesson_type_id=$p6,note=$p7
                        """,id,unit,slot.Week,slot.Day,slot.Number,subject,typeId,p.Note);
                    Sql("DELETE FROM LessonTeacher WHERE lesson_id=$p0",id);
                    Sql("DELETE FROM LessonClassroom WHERE lesson_id=$p0",id);
                    foreach (string teacher in p.Professor.Split(',',StringSplitOptions.TrimEntries))
                        if (teacher != "Н/Д" && teacher.Length > 0)
                        {
                            string normalized = teacher;
                            try { normalized = QuestionnaireTargetNormalizer.Normalize(teacher, false); }
                            catch (ArgumentException) { }
                            long teacherId = Sql("SELECT id FROM Teacher WHERE name=$p0 ORDER BY id LIMIT 1", teacher);
                            if (teacherId == 0) teacherId = Lookup("Teacher", normalized);
                            Sql("INSERT OR IGNORE INTO LessonTeacher VALUES($p0,$p1)", id, teacherId);
                        }
                    foreach (string room in p.Room.Split(',',StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                        Sql("INSERT OR IGNORE INTO LessonClassroom VALUES($p0,$p1)",id,Lookup("Classroom",room));
                    Sql("""
                        INSERT OR REPLACE INTO ScheduleSource(unit,week,day,slot,part,lesson,seen)
                        VALUES($p0,$p1,$p2,$p3,$p4,$p5,1)
                        """,unit,slot.Week,slot.Day,slot.Number,part,id);
                    string? error = p.Subject.Length == 0 ? "Не определён предмет" : null;
                    partial |= error != null;
                    string json = JsonSerializer.Serialize(new
                    {
                        group = group.Name, week = slot.Week, day = slot.Day, slot = slot.Number,
                        part = part + 1, subject = p.Subject, professor = p.Professor,
                        room = p.Room, note = p.Note, kind
                    });
                    Sql("""
                        INSERT INTO RAW_Lesson(import_id,raw_text,parsed_json,parse_status,parse_error,lesson_id)
                        VALUES($p0,$p1,$p2,$p3,$p4,$p5)
                        """,importId,slot.Text,json,error == null ? "ok" : "partial",error,id);
                    count++;
                }
            }
        }
        if (count == 0) throw new InvalidDataException("Сайт вернул пустое расписание");
        Sql("""
            DELETE FROM UserEvent WHERE id IN (SELECT lesson FROM ScheduleSource WHERE seen=0)
            AND NOT EXISTS (SELECT 1 FROM Alarm WHERE user_event_id=UserEvent.id)
            AND NOT EXISTS (SELECT 1 FROM PersonalEvent WHERE id=UserEvent.id)
            """);
        Sql("""
            DELETE FROM Subject WHERE id IN (SELECT id FROM OldCombinedSubjects)
            AND NOT EXISTS (SELECT 1 FROM Lesson WHERE subject_id=Subject.id)
            """);
        Sql("DROP TABLE temp.OldCombinedSubjects");
        if (partial)
            Sql("UPDATE RAW_ScheduleImport SET status='partial' WHERE id=$p0",importId);
        tx.Commit();
        return $"Групп с учётом подгрупп: {groups.Count}. Занятий: {count}.";
    }
}
