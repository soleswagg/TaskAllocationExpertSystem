using System.Data;
using Microsoft.EntityFrameworkCore;
using TaskAllocationExpertSystem.Application;
using TaskAllocationExpertSystem.Domain;

namespace TaskAllocationExpertSystem.Infrastructure;

public class DataService(Settings settings) : IDataService
{
    AppDbContext Open() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseNpgsql(settings.ConnectionString)
        .Options);

    static async Task<List<T>> All<T>(AppDbContext db, CancellationToken ct) where T : class =>
        await db.Set<T>().AsNoTracking().ToListAsync(ct);

    static async Task<Snapshot> Read(AppDbContext db, CancellationToken ct)
    {
        var snapshot = new Snapshot
        {
            Employees = await All<Employee>(db, ct),
            Areas = await All<SkillArea>(db, ct),
            Categories = await All<SkillCategory>(db, ct),
            Skills = await All<Skill>(db, ct),
            EmployeeSkills = await All<EmployeeSkill>(db, ct),
            Plans = await All<WorkPlan>(db, ct),
            Tasks = await All<WorkTask>(db, ct),
            Requirements = await All<TaskSkill>(db, ct),
            // Legacy calendar tables remain in the database for compatibility,
            // but the simplified application does not use them.
            Weekly = [],
            Overrides = [],
            Assignments = await db.Set<TaskAssignment>()
                .Include(x => x.Days)
                .AsNoTracking()
                .ToListAsync(ct)
        };

        snapshot.Employees = snapshot.Employees.OrderBy(x => x.Id).ToList();
        snapshot.Areas = snapshot.Areas.OrderBy(x => x.Id).ToList();
        snapshot.Categories = snapshot.Categories.OrderBy(x => x.Id).ToList();
        snapshot.Skills = snapshot.Skills.OrderBy(x => x.Id).ToList();
        snapshot.Plans = snapshot.Plans.OrderBy(x => x.Id).ToList();
        snapshot.Tasks = snapshot.Tasks.OrderBy(x => x.Id).ToList();
        snapshot.EmployeeSkills = snapshot.EmployeeSkills.OrderBy(x => x.EmployeeId).ThenBy(x => x.SkillId).ToList();
        snapshot.Requirements = snapshot.Requirements.OrderBy(x => x.TaskId).ThenBy(x => x.SkillId).ToList();
        snapshot.Assignments = snapshot.Assignments.OrderBy(x => x.Id).ToList();

        return snapshot;
    }

    public async Task<Snapshot> LoadAsync(CancellationToken ct = default)
    {
        await using var db = Open();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        return await Read(db, ct);
    }

    public async Task InitializeAsync(bool seed, CancellationToken ct = default)
    {
        await using var db = Open();
        await db.Database.MigrateAsync(ct);
        AppLog.Write("Database connected; migrations applied");
        if (seed)
            await SeedData.Create(db, ct);
    }

    public async Task SaveAsync<T>(T entity, CancellationToken ct = default) where T : class
    {
        Rules.Validate(entity);
        await using var db = Open();

        if (entity is WorkTask task)
        {
            var plan = await db.Set<WorkPlan>().SingleAsync(x => x.Id == task.WorkPlanId, ct);
            if (task.AvailableFrom < plan.StartDate || task.Deadline > plan.EndDate)
                throw new InvalidOperationException("Даты задачи должны находиться в периоде плана.");
        }

        if (entity is WorkPlan planEdit && await db.Set<WorkTask>().AnyAsync(
                x => x.WorkPlanId == planEdit.Id &&
                     (x.AvailableFrom < planEdit.StartDate || x.Deadline > planEdit.EndDate), ct))
            throw new InvalidOperationException("Новый период не включает существующие задачи.");

        var metadata = db.Model.FindEntityType(typeof(T))!;
        var key = metadata.FindPrimaryKey()!.Properties
            .Select(p => typeof(T).GetProperty(p.Name)!.GetValue(entity))
            .ToArray();

        var old = entity is Entity e && e.Id == 0
            ? null
            : await db.Set<T>().FindAsync(key, ct);

        if (old == null)
        {
            db.Add(entity);
        }
        else
        {
            var created = typeof(T).GetProperty("CreatedAt");
            if (created != null)
                created.SetValue(entity, created.GetValue(old));

            typeof(T).GetProperty("UpdatedAt")?.SetValue(entity, DateTime.UtcNow);
            db.Entry(old).CurrentValues.SetValues(entity);
        }
        if (entity is TaskAssignment assignment)
        {
            var assignedTask = await db.Set<WorkTask>()
                .SingleAsync(x => x.Id == assignment.TaskId, ct);

            if (!Rules.IsOpen(assignedTask))
                throw new InvalidOperationException(
                    "Назначение можно создать только для открытой задачи.");

            if (assignment.PlannedStart > assignment.PlannedEnd ||
                assignment.PlannedStart < assignedTask.AvailableFrom ||
                assignment.PlannedEnd > assignedTask.Deadline)
                throw new InvalidOperationException(
                    "Даты назначения должны находиться в окне выполнения задачи.");

            if (assignment.AssignedHours <= 0)
                throw new InvalidOperationException(
                    "Количество назначенных часов должно быть положительным.");

            if (assignment.Id == 0)
                assignment.AssignmentStatus = AssignmentKind.Manual;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync<T>(T entity, CancellationToken ct = default) where T : class
    {
        await using var db = Open();
        db.Remove(entity);
        await db.SaveChangesAsync(ct);
    }

    static TaskAssignment MakeAssignment(int taskId, int employeeId, WorkTask task) => new()
    {
        TaskId = taskId,
        EmployeeId = employeeId,
        AssignedHours = task.EstimatedHours,
        PlannedStart = task.AvailableFrom,
        PlannedEnd = task.Deadline,
        AssignmentStatus = AssignmentKind.Recommended,
        Days = []
    };

    public async Task AcceptAsync(PlanningPreview preview, CancellationToken ct = default)
    {
        await using var db = Open();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        var current = await Read(db, ct);
        if (current.Fingerprint() != preview.Fingerprint)
            throw new InvalidOperationException("Данные изменились. Выполните перерасчёт перед сохранением.");

        var plan = await db.Set<WorkPlan>().SingleAsync(x => x.Id == preview.PlanId, ct);
        if (plan.Status == WorkStatus.Closed)
            throw new InvalidOperationException("Закрытый план нельзя изменить.");

        var taskIds = preview.Before.Tasks
            .Where(t => t.WorkPlanId == preview.PlanId && Rules.IsOpen(t) && t.Status != TaskState.InProgress)
            .Select(t => t.Id)
            .ToList();

        //var oldAssignments = await db.Set<TaskAssignment>()
        //   .Where(a => taskIds.Contains(a.TaskId))
        //   .ToListAsync(ct);
        //db.RemoveRange(oldAssignments);
        var oldAssignments = await db.Set<TaskAssignment>()
            .Where(a =>
                taskIds.Contains(a.TaskId) &&
                a.AssignmentStatus == AssignmentKind.Recommended)
            .ToListAsync(ct);

        db.RemoveRange(oldAssignments);

        foreach (var decision in preview.Result.Decisions)
        {
            var task = await db.Set<WorkTask>().SingleAsync(x => x.Id == decision.Task, ct);
            if (decision.Employee is int employeeId)
            {
                db.Add(MakeAssignment(task.Id, employeeId, task));
                task.Status = TaskState.Planned;
            }
            else
            {
                task.Status = TaskState.New;
            }

            task.UpdatedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        AppLog.Write("Simplified planning accepted");
    }
}
