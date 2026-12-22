using Microsoft.EntityFrameworkCore;
using TaskAllocationExpertSystem.Domain;

namespace TaskAllocationExpertSystem.Infrastructure;

public static class SeedData
{
    public static async Task Create(AppDbContext db, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        if (await db.Set<Employee>().AnyAsync(ct) ||
            await db.Set<WorkPlan>().AnyAsync(ct) ||
            await db.Set<SkillArea>().AnyAsync(ct))
            return;

        var start = DateOnly.FromDateTime(DateTime.Today);
        while (start.DayOfWeek != DayOfWeek.Monday)
            start = start.AddDays(1);

        var areas = new[]
        {
            new SkillArea { Name = "Производство", Description = "Демонстрационные компетенции предприятия" },
            new SkillArea { Name = "Логистика", Description = "Демонстрационные компетенции предприятия" },
            new SkillArea { Name = "Продажи", Description = "Демонстрационные компетенции предприятия" }
        };
        db.AddRange(areas);
        await db.SaveChangesAsync(ct);

        var categories = new[]
        {
            new SkillCategory { Name = "Контроль качества", AreaId = areas[0].Id },
            new SkillCategory { Name = "Производственные операции", AreaId = areas[0].Id },
            new SkillCategory { Name = "Склад", AreaId = areas[1].Id },
            new SkillCategory { Name = "Транспорт", AreaId = areas[1].Id },
            new SkillCategory { Name = "Работа с клиентами", AreaId = areas[2].Id },
            new SkillCategory { Name = "Документооборот", AreaId = areas[2].Id }
        };
        db.AddRange(categories);
        await db.SaveChangesAsync(ct);

        var skillNames = new[]
        {
            "Визуальный контроль", "Измерения", "Приёмка партии", "Настройка оборудования",
            "Сборка", "Упаковка", "Инвентаризация", "Комплектация", "Адресное хранение",
            "Планирование маршрутов", "Экспедирование", "Погрузка", "Переговоры",
            "Презентация продукта", "Работа с возражениями", "Договоры", "Отчётность", "Сертификация"
        };
        var skills = skillNames.Select((name, i) => new Skill
        {
            Name = name,
            CategoryId = categories[Math.Min(i / 3, categories.Length - 1)].Id
        }).ToArray();
        db.AddRange(skills);
        await db.SaveChangesAsync(ct);

        var names = new[]
        {
            "Анна Воронова", "Михаил Орлов", "Елена Соколова", "Алексей Морозов",
            "Ольга Белова", "Дмитрий Волков", "Ирина Лебедева", "Павел Козлов",
            "Мария Новикова", "Сергей Фомин"
        };

        var positions = new[]
        {
            "Специалист качества", "Мастер производства", "Специалист склада",
            "Логист", "Менеджер клиентов"
        };

        var employees = names.Select((name, i) => new Employee
        {
            FullName = name,
            Position = positions[i / 2],
            DailyWorkHours = 8,
            Description = "Вымышленный сотрудник для демонстрации",
            IsActive = i != 9
        }).ToArray();
        db.AddRange(employees);
        await db.SaveChangesAsync(ct);

        for (var i = 0; i < employees.Length; i++)
        {
            var ownCategory = i / 2;
            foreach (var skill in skills)
            {
                var category = categories.First(c => c.Id == skill.CategoryId);
                var categoryIndex = Array.IndexOf(categories, category);
                if (categoryIndex == ownCategory || skill.Id == skills[16].Id || (i == 1 && categoryIndex < 2))
                {
                    db.Add(new EmployeeSkill
                    {
                        EmployeeId = employees[i].Id,
                        SkillId = skill.Id,
                        SkillLevel = i % 2 == 0 ? 4 : 5
                    });
                }
            }
        }
        await db.SaveChangesAsync(ct);

        var plan = new WorkPlan
        {
            Name = "Меридиан · основной план",
            StartDate = start,
            EndDate = start.AddDays(11),
            Status = WorkStatus.Active
        };
        var currentPlan = new WorkPlan
        {
            Name = "Текущие обязательства",
            StartDate = start,
            EndDate = start.AddDays(11),
            Status = WorkStatus.Active
        };
        db.AddRange(plan, currentPlan);
        await db.SaveChangesAsync(ct);

        var titles = new[]
        {
            "Проверить входящую партию", "Измерить контрольные образцы", "Принять партию изделий",
            "Подготовить линию", "Собрать демонстрационные образцы", "Упаковать заказ",
            "Провести инвентаризацию", "Скомплектовать отгрузку", "Проверить адреса хранения",
            "Составить маршруты", "Сопроводить доставку", "Организовать погрузку",
            "Провести переговоры", "Подготовить презентацию", "Обработать возражения",
            "Проверить договор", "Свести отчётность", "Сертифицировать новую продукцию",
            "Повторная проверка качества", "Срочная инвентаризация"
        };

        for (var i = 0; i < titles.Length; i++)
        {
            var task = new WorkTask
            {
                WorkPlanId = plan.Id,
                Title = titles[i],
                Description = "Демонстрационная задача предприятия «Меридиан»",
                EstimatedHours = i == 19 ? 40 : (i % 4 + 1) * 3,
                AvailableFrom = start,
                Deadline = start.AddDays(i == 19 ? 0 : i < 3 ? 1 : 5),
                Priority = i == 19 || i % 4 == 0 ? Priority.Critical : i % 3 == 0 ? Priority.High : Priority.Normal,
                Status = TaskState.New
            };
            db.Add(task);
            await db.SaveChangesAsync(ct);

            db.Add(new TaskSkill
            {
                TaskId = task.Id,
                SkillId = skills[i % skills.Length].Id,
                RequiredLevel = i == 18 ? 5 : 3
            });
            await db.SaveChangesAsync(ct);
        }

        var current1 = new WorkTask
        {
            WorkPlanId = currentPlan.Id,
            Title = "Текущий аудит качества",
            Description = "Уже выполняемая работа",
            EstimatedHours = 24,
            AvailableFrom = start,
            Deadline = start.AddDays(5),
            Priority = Priority.High,
            Status = TaskState.InProgress
        };
        var current2 = new WorkTask
        {
            WorkPlanId = currentPlan.Id,
            Title = "Подготовка месячного отчёта",
            Description = "Уже выполняемая работа",
            EstimatedHours = 10,
            AvailableFrom = start,
            Deadline = start.AddDays(5),
            Priority = Priority.High,
            Status = TaskState.InProgress
        };
        db.AddRange(current1, current2);
        await db.SaveChangesAsync(ct);

        db.AddRange(
            new TaskAssignment
            {
                TaskId = current1.Id,
                EmployeeId = employees[0].Id,
                AssignedHours = current1.EstimatedHours,
                PlannedStart = current1.AvailableFrom,
                PlannedEnd = current1.Deadline,
                AssignmentStatus = AssignmentKind.Recommended
            },
            new TaskAssignment
            {
                TaskId = current2.Id,
                EmployeeId = employees[1].Id,
                AssignedHours = current2.EstimatedHours,
                PlannedStart = current2.AvailableFrom,
                PlannedEnd = current2.Deadline,
                AssignmentStatus = AssignmentKind.Recommended
            });

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
