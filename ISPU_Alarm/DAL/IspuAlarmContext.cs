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
