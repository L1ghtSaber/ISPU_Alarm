using ISPU_Alarm.AppCore.DomainModel;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.DAL;

public class IspuAlarmContext : DbContext
{
    public DbSet<Lesson> Lessons { get; set; } = null!;
    public DbSet<UserEvent> UserEvents { get; set; } = null!;
    public DbSet<Subject> Subjects { get; set; } = null!;
    public DbSet<Teacher> Teachers { get; set; } = null!;
    public DbSet<Classroom> Classrooms { get; set; } = null!;
    public DbSet<AcademicUnit> AcademicUnits { get; set; } = null!;
    public DbSet<Timeslot> Timeslots { get; set; } = null!;
    public DbSet<WeekDay> WeekDays { get; set; } = null!;
    public DbSet<LessonType> LessonTypes { get; set; } = null!;
    public DbSet<Questionnaire> Questionnaires { get; set; } = null!;

    public IspuAlarmContext(DbContextOptions<IspuAlarmContext> opt) : base(opt)
    {
    }

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.Entity<AcademicUnit>(entity =>
        {
            entity.ToTable("academicunit");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.StudyYear).HasColumnName("study_year");
            entity.Property(e => e.Number).HasColumnName("number");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.FullName).HasColumnName("full_name");
            entity.Ignore(e => e.Display);
        });

        mb.Entity<Classroom>(entity =>
        {
            entity.ToTable("classroom");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
        });

        mb.Entity<Lesson>(entity =>
        {
            entity.ToTable("lesson");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.TimeslotId).HasColumnName("timeslot_id");
            entity.Property(e => e.WeekDayId).HasColumnName("week_day_id");
            entity.Property(e => e.WeekNumber).HasColumnName("week_number");
            entity.Property(e => e.LessonTypeId).HasColumnName("lesson_type_id");
            entity.Property(e => e.AcademicUnitId).HasColumnName("academic_unit_id");
            entity.Property(e => e.SubjectId).HasColumnName("subject_id");
            entity.Property(e => e.Note).HasColumnName("note");
        });

        mb.Entity<LessonType>(entity =>
        {
            entity.ToTable("lessontype");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
        });

        mb.Entity<Questionnaire>(entity =>
        {
            entity.ToTable("questionnaire");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Role).HasColumnName("role");
            entity.Property(e => e.AcademicUnitId).HasColumnName("academic_unit_id");
            entity.Property(e => e.TeacherId).HasColumnName("teacher_id");
            entity.Property(e => e.TravelMinutes).HasColumnName("travel_minutes");
            entity.Property(e => e.GetReadyMinutes).HasColumnName("get_ready_minutes");
            entity.Property(e => e.ExtraBeforeLessonMinutes).HasColumnName("extra_before_lesson_minutes");
            entity.Property(e => e.HomeworkIntervalMinutes).HasColumnName("homework_interval_minutes");
            entity.Property(e => e.SleepMinutes).HasColumnName("sleep_minutes");
            entity.Property(e => e.WakeUpTime).HasColumnName("wake_up_time");
            entity.Property(e => e.LeaveHomeTime).HasColumnName("leave_home_time");
            entity.Property(e => e.ArriveUniversityTime).HasColumnName("arrive_university_time");
            entity.Property(e => e.StartHomeworkTime).HasColumnName("start_homework_time");
            entity.Property(e => e.BedTime).HasColumnName("bed_time");
            entity.Property(e => e.LastAcademicUnitId).HasColumnName("last_academic_unit_id");
            entity.Property(e => e.LastTeacherId).HasColumnName("last_teacher_id");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        });

        mb.Entity<Subject>(entity =>
        {
            entity.ToTable("subject");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
        });

        mb.Entity<Teacher>(entity =>
        {
            entity.ToTable("teacher");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name");
        });

        mb.Entity<Timeslot>(entity =>
        {
            entity.ToTable("timeslot");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.StartTime).HasColumnName("start_time");
            entity.Property(e => e.EndTime).HasColumnName("end_time");
        });

        mb.Entity<UserEvent>(entity =>
        {
            entity.ToTable("userevent");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Title).HasColumnName("title");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.Enabled).HasColumnName("enabled");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        });

        mb.Entity<WeekDay>(entity =>
        {
            entity.ToTable("weekday");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.ShortName).HasColumnName("short_name");
            entity.Property(e => e.Name).HasColumnName("name");
        });

        mb.Entity<Lesson>()
            .HasOne(l => l.Subject).WithMany(s => s.Lessons)
            .HasForeignKey(l => l.SubjectId).OnDelete(DeleteBehavior.SetNull);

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

        mb.Entity<Lesson>()
            .HasOne(l => l.LessonType).WithMany(t => t.Lessons)
            .HasForeignKey(l => l.LessonTypeId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<Lesson>()
            .HasOne(l => l.Timeslot).WithMany(t => t.Lessons)
            .HasForeignKey(l => l.TimeslotId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<Lesson>()
            .HasOne(l => l.WeekDay).WithMany(w => w.Lessons)
            .HasForeignKey(l => l.WeekDayId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<Lesson>()
            .HasOne(l => l.AcademicUnit).WithMany(a => a.Lessons)
            .HasForeignKey(l => l.AcademicUnitId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<Lesson>()
            .HasOne(l => l.UserEvent).WithOne()
            .HasForeignKey<Lesson>(l => l.Id).OnDelete(DeleteBehavior.Cascade);

        mb.Entity<Lesson>().Property(l => l.Id).ValueGeneratedNever();
        mb.Entity<Lesson>().Property(l => l.Note).HasColumnType("TEXT");
        mb.Entity<Lesson>().HasIndex(l => new { l.AcademicUnitId, l.WeekNumber, l.WeekDayId, l.TimeslotId });

        mb.Entity<Teacher>().Property(t => t.Name).HasColumnType("TEXT");
        mb.Entity<Classroom>().Property(c => c.Name).HasColumnType("TEXT");
        mb.Entity<Subject>().Property(s => s.Name).HasColumnType("TEXT");

        mb.Entity<UserEvent>().Property(u => u.Enabled).HasDefaultValue(true);
        mb.Entity<UserEvent>().Property(u => u.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
        mb.Entity<UserEvent>().Property(u => u.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

        mb.Entity<Timeslot>().Property(t => t.StartTime).HasColumnType("TEXT");
        mb.Entity<Timeslot>().Property(t => t.EndTime).HasColumnType("TEXT");

        mb.Entity<Questionnaire>().Property(q => q.Id).ValueGeneratedNever();

        mb.Entity<Questionnaire>()
            .HasOne(q => q.AcademicUnit).WithMany()
            .HasForeignKey(q => q.AcademicUnitId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<Questionnaire>()
            .HasOne(q => q.Teacher).WithMany()
            .HasForeignKey(q => q.TeacherId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<Questionnaire>()
            .HasOne(q => q.LastAcademicUnit).WithMany()
            .HasForeignKey(q => q.LastAcademicUnitId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<Questionnaire>()
            .HasOne(q => q.LastTeacher).WithMany()
            .HasForeignKey(q => q.LastTeacherId).OnDelete(DeleteBehavior.SetNull);
    }
}
