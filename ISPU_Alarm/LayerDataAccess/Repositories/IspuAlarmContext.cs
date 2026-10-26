using ISPU_Alarm.LayerBusinessLogic.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Reflection;

namespace ISPU_Alarm.LayerDataAccess.Repositories;

public class IspuAlarmContext : DbContext
{
    // наборы сущностей по таблицам
    public DbSet<Lesson> Lessons { get; set; } = null!;
    public DbSet<UserEvent> UserEvents { get; set; } = null!;
    public DbSet<Subject> Subjects { get; set; } = null!;
    public DbSet<Teacher> Teachers { get; set; } = null!;
    public DbSet<Classroom> Classrooms { get; set; } = null!;
    public DbSet<AcademicUnit> AcademicUnits { get; set; } = null!;
    public DbSet<Timeslot> Timeslots { get; set; } = null!;
    public DbSet<WeekDay> WeekDays { get; set; } = null!;
    public DbSet<LessonType> LessonTypes { get; set; } = null!;

    public IspuAlarmContext()
    {
    }

    public IspuAlarmContext(DbContextOptions<IspuAlarmContext> opt) : base(opt)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder opt)
    {
        if (opt.IsConfigured) return;

        // для ненастроенных опций
        var asm = Assembly.GetExecutingAssembly();
        using var stream = asm.GetManifestResourceStream("ISPU_Alarm.appsettings.json")
                           ?? throw new InvalidOperationException(
                               "Source ISPU_Alarm.appsettings.json. not found");

        var cfg = new ConfigurationBuilder().AddJsonStream(stream).Build();
        var conn = cfg.GetConnectionString("DefaultConnection")
                   ?? throw new InvalidOperationException("DefaultConnection string not found");

        opt.UseNpgsql(conn);
    }

    // цепочка fluent API - необязательно
    protected override void OnModelCreating(ModelBuilder mb)
    {
        // установка связей и определение поведения
        mb.Entity<Lesson>()
            .HasOne(l => l.Subject).WithMany(s => s.Lessons)
            .HasForeignKey(l => l.SubjectId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<Lesson>()
            .HasOne(l => l.Teacher).WithMany(t => t.Lessons)
            .HasForeignKey(l => l.TeacherId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<Lesson>()
            .HasOne(l => l.Classroom).WithMany(c => c.Lessons)
            .HasForeignKey(l => l.ClassroomId).OnDelete(DeleteBehavior.SetNull);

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
            .HasOne<UserEvent>().WithOne()
            .HasForeignKey<Lesson>(l => l.Id).OnDelete(DeleteBehavior.Cascade);

        mb.Entity<Lesson>().Property(l => l.Id).ValueGeneratedNever();

        // значения по умолчанию
        mb.Entity<UserEvent>().Property(u => u.Enabled).HasDefaultValue(true);
        mb.Entity<UserEvent>().Property(u => u.CreatedAt).HasDefaultValueSql("now()");
        mb.Entity<UserEvent>().Property(u => u.UpdatedAt).HasDefaultValueSql("now()");

        // приведение типов к Postgres
        mb.Entity<Timeslot>().Property(t => t.StartTime).HasColumnType("time");
        mb.Entity<Timeslot>().Property(t => t.EndTime).HasColumnType("time");
    }
}