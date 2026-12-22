using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TaskAllocationExpertSystem.Domain;

namespace TaskAllocationExpertSystem.Application;

public class Settings
{
    public string ConnectionString { get; set; } = "";
    public string PrologPath { get; set; } = "swipl";
}

public class Snapshot
{
    public List<Employee> Employees { get; set; } = [];
    public List<SkillArea> Areas { get; set; } = [];
    public List<SkillCategory> Categories { get; set; } = [];
    public List<Skill> Skills { get; set; } = [];
    public List<EmployeeSkill> EmployeeSkills { get; set; } = [];
    public List<WorkPlan> Plans { get; set; } = [];
    public List<WorkTask> Tasks { get; set; } = [];
    public List<TaskSkill> Requirements { get; set; } = [];
    public List<WeeklyHours> Weekly { get; set; } = [];
    public List<AvailabilityOverride> Overrides { get; set; } = [];
    public List<TaskAssignment> Assignments { get; set; } = [];

    public string Fingerprint() => Convert.ToHexString(
        SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this))));

    public decimal PlanCapacity(int employeeId, DateOnly start, DateOnly end)
    {
        var employee = Employees.FirstOrDefault(x => x.Id == employeeId);
        if (employee == null || !employee.IsActive || start > end) return 0;

        decimal result = 0;
        for (var date = start; date <= end; date = date.AddDays(1))
        {
            if (date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                result += employee.DailyWorkHours;
        }
        return result;
    }

    public decimal UsedHours(int employeeId, int? excludeTaskId = null) => Assignments
        .Where(a => a.EmployeeId == employeeId && a.TaskId != excludeTaskId)
        .Where(a => Tasks.Any(t => t.Id == a.TaskId && Rules.IsOpen(t)))
        .Sum(a => a.AssignedHours);
}

public class Decision
{
    public int Task { get; set; }
    public int? Employee { get; set; }
    public double Score { get; set; }
    public List<string> Reasons { get; set; } = [];
    public List<Rejection> Rejections { get; set; } = [];
}

public record Rejection(int Employee, List<string> Reasons);

public class InferenceResult
{
    public List<Decision> Decisions { get; set; } = [];
}

public record PlanningPreview(int PlanId, string Fingerprint, InferenceResult Result, Snapshot Before);
public record Problem(int TaskId, int? EmployeeId, string Code, string Message);
public record EmployeeLoadRow(string Employee, string Position, string Capacity, string Used, string Free, int Tasks, string Active);
