using System.ComponentModel.DataAnnotations;
using System.Reflection;
using TaskAllocationExpertSystem.Application;
using TaskAllocationExpertSystem.Domain;

namespace TaskAllocationExpertSystem.Wpf.ViewModels;

public record Section(string Name, Type Type)
{
    public override string ToString() => Name;
}

public record EntityRow(object Entity, Dictionary<string, string> Values);
public record Option(object Key, string Label) { public override string ToString() => Label; }

public static class Display
{
    public static PropertyInfo[] Fields(Type type) => type.GetProperties()
        .Where(p => p.GetCustomAttribute<DisplayAttribute>() != null)
        .ToArray();

    public static string Label(PropertyInfo p) =>
        p.GetCustomAttribute<DisplayAttribute>()?.Name ?? p.Name;

    public static string EnumText(object value) => value switch
    {
        TaskState.New => "Новая",
        TaskState.Planned => "Запланирована",
        TaskState.InProgress => "В работе",
        TaskState.Completed => "Выполнена",
        TaskState.Suspended => "Приостановлена",
        TaskState.Cancelled => "Отменена",
        Priority.Low => "Низкий",
        Priority.Normal => "Обычный",
        Priority.High => "Высокий",
        Priority.Critical => "Критический",
        WorkStatus.Draft => "Черновик",
        WorkStatus.Active => "Активен",
        WorkStatus.Closed => "Закрыт",
        _ => value.ToString() ?? ""
    };

    public static List<Option>? Options(PropertyInfo p, Snapshot s)
    {
        if (p.PropertyType.IsEnum)
            return Enum.GetValues(p.PropertyType).Cast<object>()
                .Select(x => new Option(x, EnumText(x))).ToList();

        IEnumerable<Entity>? entities = p.Name switch
        {
            "EmployeeId" => s.Employees,
            "SkillId" => s.Skills,
            "AreaId" => s.Areas,
            "CategoryId" => s.Categories,
            "WorkPlanId" => s.Plans,
            "TaskId" => s.Tasks,
            _ => null
        };

        return entities?.Select(x => new Option(x.Id, x switch
        {
            Skill sk => $"{s.Categories.FirstOrDefault(c => c.Id == sk.CategoryId)?.Name} → {sk.Name}",
            SkillCategory c => $"{s.Areas.FirstOrDefault(a => a.Id == c.AreaId)?.Name} → {c.Name}",
            _ => x.ToString() ?? ""
        })).ToList();
    }

    public static string Format(PropertyInfo p, object value, Snapshot s)
    {
        var raw = p.GetValue(value);
        return Options(p, s)?.FirstOrDefault(o => Equals(o.Key, raw))?.Label
               ?? (raw switch
               {
                   bool b => b ? "Да" : "Нет",
                   DateOnly d => d.ToString("dd.MM.yyyy"),
                   _ => raw?.ToString() ?? ""
               });
    }
}

public record RecommendationRow(
    int TaskId,
    string Task,
    string Employee,
    string Score,
    string Load,
    string Deadline,
    string Status,
    string Explanation);

public record ProblemRow(int TaskId, string Task, string Employee, string Type, string Message);
public record EmployeeLoadRow(string Employee, string Position, string Capacity, string Used, string Free, int Tasks, string Active);
public record SkillTreeNode(string Name, List<SkillTreeNode> Children);
