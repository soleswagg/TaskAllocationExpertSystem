using System.Globalization;
using System.Text;
using TaskAllocationExpertSystem.Application;
using TaskAllocationExpertSystem.Domain;

namespace TaskAllocationExpertSystem.Infrastructure.Prolog;

public class PrologDataBuilder
{
    public static List<WorkTask> Movable(
        Snapshot snapshot,
        int planId) =>
        snapshot.Tasks
            .Where(t =>
                t.WorkPlanId == planId &&
                Rules.IsOpen(t) &&
                t.Status != TaskState.InProgress &&
                !snapshot.Assignments.Any(a =>
                    a.TaskId == t.Id &&
                    a.AssignmentStatus == AssignmentKind.Manual))
            .OrderByDescending(t => t.Priority)
            .ThenBy(t => t.Deadline)
            .ThenBy(t => t.Id)
            .ToList();

    public string Build(
        Snapshot snapshot,
        int planId)
    {
        var plan = snapshot.Plans.Single(
            p => p.Id == planId);

        var tasks = Movable(
            snapshot,
            planId);

        var builder = new StringBuilder();

        void Fact(
            string predicate,
            params object[] values)
        {
            builder
                .Append(predicate)
                .Append('(')
                .Append(string.Join(
                    ',',
                    values.Select(v =>
                        Convert.ToString(
                            v,
                            CultureInfo.InvariantCulture))))
                .AppendLine(").");
        }

        int Units(decimal hours) =>
            checked((int)decimal.Round(hours * 100));

        var movableIds =
            tasks.Select(t => t.Id).ToHashSet();

        /*
         * =========================================================
         * Сотрудники
         * =========================================================
         */

        foreach (var employee in snapshot.Employees)
        {
            Fact(
                "employee",
                employee.Id,
                employee.IsActive ? 1 : 0);
        }

        /*
         * Общая ёмкость сотрудника за период плана.
         *
         * Факт сохраняется для общей информации и оценки.
         * При проверке конкретной задачи Prolog использует
         * task_capacity + task_existing_used.
         */
        foreach (var employee in snapshot.Employees)
        {
            var capacity =
                snapshot.PlanCapacity(
                    employee.Id,
                    plan.StartDate,
                    plan.EndDate);

            Fact(
                "employee_capacity",
                employee.Id,
                Units(capacity));
        }

        /*
         * Уже занятая ёмкость сотрудника за весь план.
         *
         * Этот факт не используется как глобальный запрет
         * при назначении конкретной задачи.
         */
        foreach (var employee in snapshot.Employees)
        {
            var used =
                snapshot.Assignments
                    .Where(a =>
                        a.EmployeeId == employee.Id &&
                        !movableIds.Contains(a.TaskId))
                    .Where(a =>
                        snapshot.Tasks.Any(t =>
                            t.Id == a.TaskId &&
                            Rules.IsOpen(t)))
                    .Sum(a => a.AssignedHours);

            Fact(
                "employee_used",
                employee.Id,
                Units(used));
        }

        /*
         * Уже занятая ёмкость именно внутри интервала
         * каждой рассматриваемой задачи.
         *
         * Работа вне интервала задачи не должна её блокировать.
         */
        foreach (var task in tasks)
        {
            foreach (var employee in snapshot.Employees)
            {
                decimal used = 0;

                foreach (var assignment in snapshot.Assignments.Where(a =>
                             a.EmployeeId == employee.Id &&
                             !movableIds.Contains(a.TaskId)))
                {
                    var assignedTask = snapshot.Tasks.FirstOrDefault(t =>
                        t.Id == assignment.TaskId &&
                        Rules.IsOpen(t));

                    if (assignedTask == null)
                        continue;

                    /*
                     * Если есть детализация по дням, используем
                     * именно часы дней, попадающих в окно задачи.
                     */
                    if (assignment.Days.Count > 0)
                    {
                        used += assignment.Days
                            .Where(d =>
                                d.Date >= task.AvailableFrom &&
                                d.Date <= task.Deadline)
                            .Sum(d => d.Hours);
                    }
                    /*
                     * Если детализации по дням нет, используем
                     * AssignedHours только при пересечении
                     * интервалов назначения и задачи.
                     */
                    else if (assignment.PlannedStart <= task.Deadline &&
                             task.AvailableFrom <= assignment.PlannedEnd)
                    {
                        used += assignment.AssignedHours;
                    }
                }

                Fact(
                    "task_existing_used",
                    task.Id,
                    employee.Id,
                    Units(used));
            }
        }

        /*
         * =========================================================
         * Компетенции сотрудников
         * =========================================================
         */

        foreach (var employeeSkill in snapshot.EmployeeSkills
                     .OrderBy(x => x.EmployeeId)
                     .ThenBy(x => x.SkillId))
        {
            Fact(
                "employee_skill",
                employeeSkill.EmployeeId,
                employeeSkill.SkillId,
                employeeSkill.SkillLevel);
        }

        /*
         * =========================================================
         * Задачи
         * =========================================================
         */

        foreach (var task in tasks)
        {
            Fact(
                "task",
                task.Id,
                task.AvailableFrom.DayNumber,
                task.Deadline.DayNumber,
                Units(task.EstimatedHours),
                (int)task.Priority);
        }

        /*
         * Ёмкость каждого сотрудника именно
         * в интервале конкретной задачи.
         */
        foreach (var task in tasks)
        {
            foreach (var employee in snapshot.Employees)
            {
                var capacity =
                    snapshot.PlanCapacity(
                        employee.Id,
                        task.AvailableFrom,
                        task.Deadline);

                Fact(
                    "task_capacity",
                    task.Id,
                    employee.Id,
                    Units(capacity));
            }
        }

        /*
         * Требуемые компетенции задач.
         */
        foreach (var requirement in snapshot.Requirements
                     .Where(x => movableIds.Contains(x.TaskId))
                     .OrderBy(x => x.TaskId)
                     .ThenBy(x => x.SkillId))
        {
            Fact(
                "task_skill",
                requirement.TaskId,
                requirement.SkillId,
                requirement.RequiredLevel);
        }

        return builder.ToString();
    }
}