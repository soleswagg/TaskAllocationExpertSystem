using TaskAllocationExpertSystem.Domain;

namespace TaskAllocationExpertSystem.Application;

public class PlanningService(IDataService data, IPrologInferenceService prolog) : IPlanningService
{
    public async Task<PlanningPreview> CalculateAsync(int planId, CancellationToken ct = default)
    {
        var snapshot = await data.LoadAsync(ct);
        var plan = snapshot.Plans.SingleOrDefault(p => p.Id == planId)
                   ?? throw new InvalidOperationException("План работ не найден.");

        if (plan.Status == WorkStatus.Closed)
            throw new InvalidOperationException("Закрытый план нельзя пересчитать.");

        foreach (var task in snapshot.Tasks.Where(t => t.WorkPlanId == planId && Rules.IsOpen(t)))
            Rules.Validate(task);

        var result = await prolog.InferAsync(snapshot, planId, ct);
        return new(planId, snapshot.Fingerprint(), result, snapshot);
    }

    public Task AcceptAsync(PlanningPreview preview, CancellationToken ct = default) =>
        data.AcceptAsync(preview, ct);
}

public class ExplanationService : IExplanationService
{
    static readonly Dictionary<string, string> Text = new()
    {
        ["skill_match"] = "Все требуемые компетенции есть у сотрудника",
        ["required_skill_levels_met"] = "Уровни компетенций соответствуют требованиям",
        ["enough_capacity"] = "Достаточно свободной рабочей ёмкости",
        ["deadline_feasible"] = "Трудоёмкость помещается до дедлайна",
        ["selected"] = "Сотрудник выбран как наиболее подходящий среди допустимых кандидатов",
        ["inactive"] = "Сотрудник неактивен",
        ["missing_skill"] = "Отсутствует обязательная компетенция",
        ["insufficient_level"] = "Недостаточный уровень компетенции",
        ["insufficient_time"] = "Недостаточно свободной рабочей ёмкости с учётом уже назначенных задач",
        ["deadline_impossible"] = "До дедлайна недостаточно рабочих часов",
        ["overload_required"] = "Назначение потребовало бы превышения доступной ёмкости",
        ["no_candidate"] = "Нет допустимого сотрудника",
        ["priority_conflict"] = "Подходящие сотрудники уже заняты более приоритетными задачами",
        ["deadline_risk"] = "Задача использует весь доступный запас времени до дедлайна",
        ["overdue"] = "Дедлайн задачи уже прошёл",
        ["overload"] = "Текущая загрузка превышает рабочую ёмкость",
        ["unassigned"] = "Задача не имеет назначенного исполнителя"
    };

    public string Explain(IEnumerable<string> reasons) =>
        string.Join("; ", reasons.Distinct().Select(x => Text.GetValueOrDefault(x, x)));
}

public class ProblemAnalysisService(IExplanationService explanation) : IProblemAnalysisService
{
    public List<Problem> Analyze(Snapshot snapshot)
    {
        var result = new List<Problem>();

        foreach (var task in snapshot.Tasks.Where(Rules.IsOpen))
        {
            var assignment = snapshot.Assignments.FirstOrDefault(a => a.TaskId == task.Id);

            if (task.Deadline < DateOnly.FromDateTime(DateTime.Today))
                result.Add(new(task.Id, assignment?.EmployeeId, "overdue", explanation.Explain(["overdue"])));

            if (assignment == null)
            {
                result.Add(new(task.Id, null, "unassigned", explanation.Explain(["unassigned"])));
                continue;
            }

            var employee = snapshot.Employees.FirstOrDefault(x => x.Id == assignment.EmployeeId);
            if (employee == null)
                continue;

            foreach (var requirement in snapshot.Requirements.Where(x => x.TaskId == task.Id))
            {
                var skill = snapshot.EmployeeSkills.FirstOrDefault(x =>
                    x.EmployeeId == employee.Id && x.SkillId == requirement.SkillId);

                if (skill == null)
                    result.Add(new(task.Id, employee.Id, "missing_skill", explanation.Explain(["missing_skill"])));
                else if (skill.SkillLevel < requirement.RequiredLevel)
                    result.Add(new(task.Id, employee.Id, "insufficient_level", explanation.Explain(["insufficient_level"])));
            }

            var capacity = snapshot.PlanCapacity(employee.Id, task.AvailableFrom, task.Deadline);
            var used = snapshot.UsedHours(employee.Id, task.Id);
            if (used + task.EstimatedHours > capacity)
                result.Add(new(task.Id, employee.Id, "overload", explanation.Explain(["overload"])));
        }

        return result.DistinctBy(x => (x.TaskId, x.EmployeeId, x.Code)).ToList();
    }
}
