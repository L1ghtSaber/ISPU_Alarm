using ISPU_Alarm.AppCore.Interfaces.Errors;
using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.DAL.PersistenceModel;
using Microsoft.EntityFrameworkCore;
using ISPU_Alarm.AppCore.Enums;

namespace ISPU_Alarm.DAL;

public class IspuAlarmContext : DbContext
{
    public DbSet<Alarm> Alarms => Set<Alarm>();
    public DbSet<Melody> Melodies => Set<Melody>();
    public DbSet<AcademicUnit> AcademicUnits => Set<AcademicUnit>();
    public DbSet<Teacher> Teachers => Set<Teacher>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<LessonType> LessonTypes => Set<LessonType>();
    public DbSet<Classroom> Classrooms => Set<Classroom>();
    public DbSet<WeekDay> WeekDays => Set<WeekDay>();
    public DbSet<Timeslot> Timeslots => Set<Timeslot>();
    public DbSet<Game> Games => Set<Game>();
    public DbSet<Questionnaire> Questionnaires => Set<Questionnaire>();
    internal DbSet<ScheduleViewState> ScheduleViewStates => Set<ScheduleViewState>();
    public DbSet<UserEvent> UserEvents => Set<UserEvent>();
    internal DbSet<UnitLesson> UnitLessons => Set<UnitLesson>();
    public DbSet<Lesson> Lessons => Set<Lesson>();
    public DbSet<Semester> Semesters => Set<Semester>();

    public IspuAlarmContext(DbContextOptions<IspuAlarmContext> opt) : base(opt)
    {
    }

    private static string StoreKind(EventKind kind) => kind switch
    {
        EventKind.LESSON => "lesson",
        EventKind.PERSONAL => "personal",
        EventKind.ALARM => "alarm",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static EventKind ReadKind(string value) => value switch
    {
        "lesson" => EventKind.LESSON,
        "personal" => EventKind.PERSONAL,
        "alarm" => EventKind.ALARM,
        _ => throw new AppErrorException(AppErrorCode.UNKNOWN_EVENT_KIND, value)
    };

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.Entity<Melody>(entity =>
        {
            entity.ToTable("Melody");
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Title).HasColumnName("title");
            entity.Property(e => e.FileName).HasColumnName("file_name");
            entity.Property(e => e.Path).HasColumnName("path");
        });

        mb.Entity<Alarm>(entity =>
        {
            entity.ToTable("Alarm");
            entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(e => e.Mode).HasColumnName("mode");
            entity.Property(e => e.LostAnchor).HasColumnName("lost_anchor");
            entity.Property(e => e.AnchorEventId).HasColumnName("anchor_event_id");
            entity.Property(e => e.SemesterId).HasColumnName("semester_id");
            entity.Property(e => e.UseQuestionnaire).HasColumnName("use_questionnaire");
            entity.Property(e => e.DaysOfWeek).HasColumnName("days_of_week");
            entity.Property(e => e.FromDate).HasColumnName("from_date");
            entity.Property(e => e.ThroughDate).HasColumnName("through_date");
            entity.Property(e => e.OffsetMinutes).HasColumnName("offset_minutes");
            entity.Property(e => e.GameEnabled).HasColumnName("game_enabled");
            entity.Property(e => e.SoundEnabled).HasColumnName("sound_enabled");
            entity.Property(e => e.MelodyId).HasColumnName("melody_id");
            entity.Property(e => e.VibrationEnabled).HasColumnName("vibration_enabled");
            entity.Property(e => e.RepeatEnabled).HasColumnName("repeat_enabled");
            entity.Property(e => e.RepeatIntervalSeconds).HasColumnName("repeat_interval_seconds");
            entity.Property(e => e.RepeatMaxCount).HasColumnName("repeat_max_count");
            entity.Property(e => e.SnoozeSeconds).HasColumnName("snooze_seconds");
            entity.Property(e => e.FlashlightBlink).HasColumnName("flashlight_blink");
            entity.HasOne(e => e.Melody).WithMany().HasForeignKey(e => e.MelodyId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<UserEvent>().WithOne().HasForeignKey<Alarm>(e => e.Id);
        });

        mb.Entity<AcademicUnit>(entity =>
        {
            entity.ToTable("AcademicUnit");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.StudyYear).HasColumnName("study_year");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.SubNumber).HasColumnName("sub_number");
            entity.Property(e => e.FullName).HasColumnName("full_name");
            entity.Ignore(e => e.Display);
        });

        mb.Entity<Teacher>(entity =>
        {
            entity.ToTable("Teacher");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
        });

        mb.Entity<Subject>(entity =>
        {
            entity.ToTable("Subject");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
        });

        mb.Entity<LessonType>(entity =>
        {
            entity.ToTable("LessonType");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(e => e.Name).HasColumnName("name");
        });

        mb.Entity<Classroom>(entity =>
        {
            entity.ToTable("Classroom");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
        });

        mb.Entity<WeekDay>(entity =>
        {
            entity.ToTable("WeekDay");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(e => e.ShortName).HasColumnName("short_name");
            entity.Property(e => e.Name).HasColumnName("name");
        });

        mb.Entity<Timeslot>(entity =>
        {
            entity.ToTable("Timeslot");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(e => e.StartTime).HasColumnName("start_time");
            entity.Property(e => e.EndTime).HasColumnName("end_time");
        });

        mb.Entity<Game>(entity =>
        {
            entity.ToTable("Game");
            entity.Property(e => e.ResultType).HasColumnName("result_type");
            entity.Property(e => e.HigherIsBetter).HasColumnName("higher_is_better");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.Enabled).HasColumnName("enabled");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        });

        mb.Entity<Questionnaire>(entity =>
        {
            entity.ToTable("Questionnaire");
            entity.Property(e => e.Gender).HasColumnName("gender");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(e => e.Role).HasColumnName("role");
            entity.Property(e => e.AcademicUnitId).HasColumnName("academic_unit_id");
            entity.Property(e => e.TeacherId).HasColumnName("teacher_id");
            entity.Property(e => e.TravelMinutes).HasColumnName("travel_minutes").IsRequired();
            entity.Property(e => e.GetReadyMinutes).HasColumnName("get_ready_minutes").IsRequired();
            entity.Property(e => e.ExtraBeforeLessonMinutes).HasColumnName("extra_before_lesson_minutes").IsRequired();
            entity.Property(e => e.HomeworkIntervalMinutes).HasColumnName("homework_interval_minutes").IsRequired();
            entity.Property(e => e.SleepMinutes).HasColumnName("sleep_minutes").IsRequired();
            entity.Property(e => e.WakeUpTime).HasColumnName("wake_up_time").HasConversion<int>(v => (int)v!.Value.TotalMinutes, v => TimeSpan.FromMinutes(v)).IsRequired();
            entity.Property(e => e.StartHomeworkTime).HasColumnName("start_homework_time").HasConversion<int>(v => (int)v!.Value.TotalMinutes, v => TimeSpan.FromMinutes(v)).IsRequired();
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.HasOne(e => e.Teacher).WithMany().HasForeignKey(e => e.TeacherId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.AcademicUnit).WithMany().HasForeignKey(e => e.AcademicUnitId).OnDelete(DeleteBehavior.Restrict);
            entity.Ignore(e => e.LeaveHomeTime);
            entity.Ignore(e => e.ArriveUniversityTime);
            entity.Ignore(e => e.BedTime);
        });

        mb.Entity<ScheduleViewState>(entity =>
        {
            entity.ToTable("ScheduleViewState");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(e => e.LastAcademicUnitId).HasColumnName("last_academic_unit_id");
            entity.Property(e => e.LastTeacherId).HasColumnName("last_teacher_id");
            entity.Property(e => e.SemesterId).HasColumnName("semester_id");
            entity.HasOne<Teacher>().WithMany().HasForeignKey(e => e.LastTeacherId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<AcademicUnit>().WithMany().HasForeignKey(e => e.LastAcademicUnitId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<Questionnaire>().WithOne().HasForeignKey<ScheduleViewState>(e => e.Id).OnDelete(DeleteBehavior.Cascade);
        });

        mb.Entity<EventTiming>(entity =>
        {
            entity.ToTable("EventTiming");
            entity.HasKey(e => e.EventId);
            entity.Property(e => e.EventId).HasColumnName("event_id").ValueGeneratedNever();
            entity.Property(e => e.TimeZone).HasColumnName("time_zone");
            entity.Property(e => e.IsRecurring).HasColumnName("is_recurring");
            entity.Property(e => e.OneTimeStart).HasColumnName("one_time_start");
            entity.Property(e => e.OneTimeEnd).HasColumnName("one_time_end");
            entity.Property(e => e.RecFrequency).HasColumnName("rec_frequency");
            entity.Property(e => e.RecInterval).HasColumnName("rec_interval");
            entity.Property(e => e.RecStartDate).HasColumnName("rec_start_date");
            entity.Property(e => e.RecUntilDate).HasColumnName("rec_until_date");
            entity.Property(e => e.DaysOfWeek).HasColumnName("days_of_week");
            entity.Property(e => e.RecStartTime).HasColumnName("rec_start_time");
            entity.Property(e => e.RecEndTime).HasColumnName("rec_end_time");
            entity.Property(e => e.EndDayOffset).HasColumnName("end_day_offset");
            entity.HasOne<UserEvent>().WithOne(e => e.Timing).HasForeignKey<EventTiming>(e => e.EventId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        mb.Entity<EventPause>(entity =>
        {
            entity.ToTable("EventPause");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Scope).HasColumnName("scope");
            entity.Property(e => e.EventId).HasColumnName("event_id");
            entity.Property(e => e.FromDate).HasColumnName("from_date");
            entity.Property(e => e.ThroughDate).HasColumnName("through_date");
            entity.HasOne<UserEvent>().WithMany(e => e.Pauses).HasForeignKey(e => e.EventId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        mb.Entity<EventException>(entity =>
        {
            entity.ToTable("EventException");
            entity.HasKey(e => new { e.EventId, e.OriginalStart });
            entity.Property(e => e.EventId).HasColumnName("event_id");
            entity.Property(e => e.OriginalStart).HasColumnName("original_start");
            entity.Property(e => e.Action).HasColumnName("action");
            entity.Property(e => e.ReplacementEventId).HasColumnName("replacement_event_id");
            entity.HasOne<UserEvent>().WithMany(e => e.Exceptions).HasForeignKey(e => e.EventId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<UserEvent>().WithMany().HasForeignKey(e => e.ReplacementEventId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<UserEvent>(entity =>
        {
            entity.ToTable("UserEvent");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Kind).HasColumnName("kind")
                .HasConversion<string>(kind => StoreKind(kind), value => ReadKind(value));
            entity.Property(e => e.Title).HasColumnName("title");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.Enabled).HasColumnName("enabled");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("current_timestamp");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("current_timestamp");
        });

        mb.Entity<Lesson>(entity =>
        {
            entity.ToTable("Lesson");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(e => e.TimeslotId).HasColumnName("timeslot_id");
            entity.Property(e => e.WeekDayId).HasColumnName("week_day_id");
            entity.Property(e => e.WeekNumber).HasColumnName("week_number");
            entity.Property(e => e.LessonTypeId).HasColumnName("lesson_type_id");
            entity.Property(e => e.SubjectId).HasColumnName("subject_id");
            entity.Property(e => e.Note).HasColumnName("note");
            entity.Property(e => e.IsPartial).HasColumnName("is_partial");
            entity.Property(e => e.SourceText).HasColumnName("source_text");
            entity.HasOne(e => e.Subject).WithMany(e => e.Lessons).HasForeignKey(e => e.SubjectId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(e => e.LessonType).WithMany(e => e.Lessons).HasForeignKey(e => e.LessonTypeId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.WeekDay).WithMany(e => e.Lessons).HasForeignKey(e => e.WeekDayId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.Timeslot).WithMany(e => e.Lessons).HasForeignKey(e => e.TimeslotId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.UserEvent).WithOne().HasForeignKey<Lesson>(e => e.Id).OnDelete(DeleteBehavior.Cascade);
        });

        mb.Entity<Semester>(entity =>
        {
            entity.ToTable("Semester");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.StartYear).HasColumnName("start_year");
            entity.Property(e => e.Term).HasColumnName("term");
        });

        mb.Entity<Lesson>()
            .HasMany(l => l.AcademicUnits).WithMany(u => u.Lessons)
            .UsingEntity<Dictionary<string, object>>("LessonAcademicUnit",
                right => right.HasOne<AcademicUnit>().WithMany()
                    .HasForeignKey("academic_unit_id").OnDelete(DeleteBehavior.Cascade),
                left => left.HasOne<Lesson>().WithMany()
                    .HasForeignKey("lesson_id").OnDelete(DeleteBehavior.Cascade),
                join =>
                {
                    join.ToTable("LessonAcademicUnit");
                    join.HasKey("lesson_id", "academic_unit_id");
                });

        mb.Entity<Lesson>()
            .HasMany(l => l.Teachers).WithMany(t => t.Lessons)
            .UsingEntity<Dictionary<string, object>>("LessonTeacher",
                right => right.HasOne<Teacher>().WithMany()
                    .HasForeignKey("teacher_id").OnDelete(DeleteBehavior.Cascade),
                left => left.HasOne<Lesson>().WithMany()
                    .HasForeignKey("lesson_id").OnDelete(DeleteBehavior.Cascade),
                join =>
                {
                    join.ToTable("LessonTeacher");
                    join.HasKey("lesson_id", "teacher_id");
                });

        mb.Entity<Lesson>()
            .HasMany(l => l.Classrooms).WithMany(c => c.Lessons)
            .UsingEntity<Dictionary<string, object>>("LessonClassroom",
                right => right.HasOne<Classroom>().WithMany()
                    .HasForeignKey("classroom_id").OnDelete(DeleteBehavior.Cascade),
                left => left.HasOne<Lesson>().WithMany()
                    .HasForeignKey("lesson_id").OnDelete(DeleteBehavior.Cascade),
                join =>
                {
                    join.ToTable("LessonClassroom");
                    join.HasKey("lesson_id", "classroom_id");
                });

        mb.Entity<UnitLesson>(entity =>
        {
            entity.ToView("UnitLesson");
            entity.HasNoKey();
            entity.Property(e => e.UnitId).HasColumnName("unit_id");
            entity.Property(e => e.LessonId).HasColumnName("lesson_id");
        });
    }
}
