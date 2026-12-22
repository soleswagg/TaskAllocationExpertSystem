using System.Collections;
using System.Collections.ObjectModel;
using System.Windows.Input;
using TaskAllocationExpertSystem.Application;
using TaskAllocationExpertSystem.Domain;
using TaskAllocationExpertSystem.Wpf.Views;

namespace TaskAllocationExpertSystem.Wpf.ViewModels;

public class MainViewModel : Observable
{
    readonly IDataService data;
    readonly IPlanningService planner;
    readonly IExplanationService explanations;
    readonly IProblemAnalysisService analysis;
    readonly DialogService dialogs;
    readonly Settings settings;

    CancellationTokenSource? cancellation;

    public Snapshot Snapshot { get; private set; } = new();

    PlanningPreview? preview;

    public ObservableCollection<Section> Sections { get; } =
    [
        new("Сотрудники", typeof(Employee)),
        new("Области деятельности", typeof(SkillArea)),
        new("Направления", typeof(SkillCategory)),
        new("Компетенции", typeof(Skill)),
        new("Навыки сотрудников", typeof(EmployeeSkill)),
        new("Планы работ", typeof(WorkPlan)),
        new("Задачи", typeof(WorkTask)),
        new("Требования задач", typeof(TaskSkill)),
        new("Назначения", typeof(TaskAssignment))
    ];

    Section? section;

    public Section? SelectedSection
    {
        get => section;
        set
        {
            if (Set(ref section, value))
            {
                SelectedRow = null;
                RefreshRows();
            }
        }
    }

    EntityRow? row;

    public EntityRow? SelectedRow
    {
        get => row;
        set
        {
            Set(ref row, value);
            Changed(nameof(Details));
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public ObservableCollection<EntityRow> Rows { get; } = [];

    public ObservableCollection<WorkPlan> Plans { get; } = [];

    WorkPlan? plan;

    public WorkPlan? SelectedPlan
    {
        get => plan;
        set
        {
            if (Set(ref plan, value))
            {
                preview = null;
                Recommendations.Clear();

                RefreshRows();
                Rebuild();

                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public ObservableCollection<RecommendationRow> Recommendations { get; } = [];

    RecommendationRow? recommendation;

    public RecommendationRow? SelectedRecommendation
    {
        get => recommendation;
        set
        {
            Set(ref recommendation, value);
            Changed(nameof(RecommendationDetails));
        }
    }

    public string RecommendationDetails =>
        SelectedRecommendation?.Explanation
        ?? "Выберите задачу, чтобы увидеть обоснование решения.";

    public ObservableCollection<SkillTreeNode> SkillTree { get; } = [];

    public ObservableCollection<ProblemRow> Problems { get; } = [];

    public ObservableCollection<EmployeeLoadRow> Loads { get; } = [];

    string search = "";

    public string Search
    {
        get => search;
        set
        {
            Set(ref search, value);
            RefreshRows();
        }
    }

    bool high;
    bool unfinished;
    bool problemOnly;

    public bool HighOnly
    {
        get => high;
        set
        {
            Set(ref high, value);
            RefreshRows();
        }
    }

    public bool UnfinishedOnly
    {
        get => unfinished;
        set
        {
            Set(ref unfinished, value);
            RefreshRows();
        }
    }

    public bool ProblemOnly
    {
        get => problemOnly;
        set
        {
            Set(ref problemOnly, value);
            RefreshRows();
        }
    }

    public ObservableCollection<Option> EmployeeFilters { get; } = [];

    Option? filter;

    public Option? EmployeeFilter
    {
        get => filter;
        set
        {
            Set(ref filter, value);
            RefreshRows();
        }
    }

    bool busy;

    public bool IsBusy
    {
        get => busy;
        set
        {
            Set(ref busy, value);
            Changed(nameof(IsNotBusy));
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public bool IsNotBusy => !IsBusy;

    string status =
        "Откройте настройки и подключитесь к PostgreSQL.";

    public string Status
    {
        get => status;
        set => Set(ref status, value);
    }

    public string Dashboard { get; private set; } = "";

    public ICommand ConnectCommand { get; }

    public ICommand SettingsCommand { get; }

    public ICommand AddCommand { get; }

    public ICommand EditCommand { get; }

    public ICommand DeleteCommand { get; }

    public ICommand RefreshCommand { get; }

    public ICommand CalculateCommand { get; }

    public ICommand AcceptCommand { get; }

    public ICommand CancelCommand { get; }

    public ICommand DeactivateCommand { get; }

    public MainViewModel(
        IDataService data,
        IPlanningService planner,
        IExplanationService explanations,
        IProblemAnalysisService analysis,
        DialogService dialogs,
        Settings settings)
    {
        this.data = data;
        this.planner = planner;
        this.explanations = explanations;
        this.analysis = analysis;
        this.dialogs = dialogs;
        this.settings = settings;

        bool Ready() => !IsBusy;

        ConnectCommand = new Command(
            () => Guard(async () =>
            {
                await data.InitializeAsync(true);
                await Reload();

                Status =
                    "Соединение установлено. Данные загружены.";
            }),
            Ready);

        SettingsCommand = new Command(
            () =>
            {
                if (dialogs.Configure(settings))
                {
                    preview = null;

                    Status =
                        "Настройки сохранены. Подключитесь заново.";
                }

                return Task.CompletedTask;
            },
            Ready);

        RefreshCommand =
            new Command(
                () => Guard(Reload),
                Ready);

        AddCommand =
            new Command(
                () => Edit(true),
                () => Ready() && SelectedSection != null);

        EditCommand =
            new Command(
                () => Edit(false),
                () => Ready() && SelectedRow != null);

        DeleteCommand =
            new Command(
                () => Guard(async () =>
                {
                    if (SelectedRow != null &&
                        dialogs.Confirm(
                            "Удалить выбранную запись?"))
                    {
                        await DeleteEntity(SelectedRow.Entity);
                        await Reload();
                    }
                }),
                () => Ready() && SelectedRow != null);

        DeactivateCommand =
            new Command(
                () => Guard(async () =>
                {
                    if (SelectedRow?.Entity is Employee employee)
                    {
                        employee.IsActive = !employee.IsActive;

                        await data.SaveAsync(employee);
                        await Reload();
                    }
                }),
                () => Ready() &&
                      SelectedRow?.Entity is Employee);

        CalculateCommand =
            new Command(
                () => Guard(async () =>
                {
                    if (SelectedPlan == null)
                        return;

                    cancellation = new CancellationTokenSource();

                    try
                    {
                        Status =
                            "Prolog проверяет компетенции, загрузку, приоритеты и дедлайны…";

                        preview =
                            await planner.CalculateAsync(
                                SelectedPlan.Id,
                                cancellation.Token);

                        ShowPreview(preview);

                        Status =
                            "Расчёт завершён. Проверьте рекомендации и нажмите «Принять и сохранить».";
                    }
                    finally
                    {
                        cancellation.Dispose();
                        cancellation = null;
                    }
                }),
                () => Ready() && SelectedPlan != null);

        AcceptCommand =
            new Command(
                () => Guard(async () =>
                {
                    if (preview == null)
                        return;

                    if (!dialogs.Confirm(
                            "Сохранить рассчитанное распределение?"))
                        return;

                    await planner.AcceptAsync(preview);

                    await Reload();

                    Status =
                        "Распределение сохранено в PostgreSQL.";
                }),
                () => Ready() && preview != null);

        CancelCommand =
            new Command(
                () =>
                {
                    cancellation?.Cancel();
                    return Task.CompletedTask;
                },
                () => IsBusy && cancellation != null);

        SelectedSection = Sections[0];
    }

    async Task Guard(Func<Task> action)
    {
        if (IsBusy)
            return;

        IsBusy = true;

        try
        {
            await action();
        }
        catch (Exception ex)
        {
            Status =
                "Операция не выполнена: " + ex.Message;

            dialogs.Error(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    async Task Edit(bool create) =>
        await Guard(async () =>
        {
            if (SelectedSection == null)
                return;

            var entity =
                create
                    ? Activator.CreateInstance(
                        SelectedSection.Type)!
                    : SelectedRow!.Entity;

            if (create &&
                entity is WorkTask task &&
                SelectedPlan != null)
            {
                task.WorkPlanId = SelectedPlan.Id;
                task.AvailableFrom = SelectedPlan.StartDate;
                task.Deadline = SelectedPlan.EndDate;
            }
            if (create && entity is TaskAssignment assignment)
            {
                var availableTask = Snapshot.Tasks.FirstOrDefault(t =>
                    t.WorkPlanId == SelectedPlan?.Id &&
                    Rules.IsOpen(t) &&
                    !Snapshot.Assignments.Any(a => a.TaskId == t.Id));

                if (availableTask != null)
                {
                    assignment.TaskId = availableTask.Id;
                    assignment.AssignedHours = availableTask.EstimatedHours;
                    assignment.PlannedStart = availableTask.AvailableFrom;
                    assignment.PlannedEnd = availableTask.Deadline;
                }

                var employee = Snapshot.Employees
                    .FirstOrDefault(e => e.IsActive);

                if (employee != null)
                    assignment.EmployeeId = employee.Id;

                assignment.AssignmentStatus = AssignmentKind.Manual;
            }
            var edited =
                dialogs.Edit(
                    entity,
                    Snapshot,
                    SelectedSection.Name);

            if (edited != null)
            {
                await SaveEntity(edited);
                await Reload();
            }
        });

    async Task SaveEntity(object value)
    {
        var method =
            typeof(IDataService)
                .GetMethod(
                    nameof(IDataService.SaveAsync))!
                .MakeGenericMethod(value.GetType());

        await (Task)method.Invoke(
            data,
            [value, CancellationToken.None])!;
    }

    async Task DeleteEntity(object value)
    {
        var method =
            typeof(IDataService)
                .GetMethod(
                    nameof(IDataService.DeleteAsync))!
                .MakeGenericMethod(value.GetType());

        await (Task)method.Invoke(
            data,
            [value, CancellationToken.None])!;
    }

    async Task Reload()
    {
        var selectedPlanId = SelectedPlan?.Id;

        Snapshot = await data.LoadAsync();

        Plans.Clear();

        foreach (var p in Snapshot.Plans)
            Plans.Add(p);

        var newSelectedPlan =
            Plans.FirstOrDefault(
                p => p.Id == selectedPlanId)
            ?? Plans.FirstOrDefault();

        if (!ReferenceEquals(
                SelectedPlan,
                newSelectedPlan))
        {
            SelectedPlan = newSelectedPlan;
        }

        EmployeeFilters.Clear();

        EmployeeFilters.Add(
            new Option(0, "Все сотрудники"));

        foreach (var employee in Snapshot.Employees)
        {
            EmployeeFilters.Add(
                new Option(
                    employee.Id,
                    employee.FullName));
        }

        EmployeeFilter =
            EmployeeFilters.FirstOrDefault();

        preview = null;

        Recommendations.Clear();

        Rebuild();
        RefreshRows();
    }

    IEnumerable Records() =>
        SelectedSection?.Type.Name switch
        {
            nameof(Employee) =>
                Snapshot.Employees,

            nameof(SkillArea) =>
                Snapshot.Areas,

            nameof(SkillCategory) =>
                Snapshot.Categories,

            nameof(Skill) =>
                Snapshot.Skills,

            nameof(EmployeeSkill) =>
                Snapshot.EmployeeSkills,

            nameof(WorkPlan) =>
                Snapshot.Plans,

            nameof(WorkTask) =>
                Snapshot.Tasks,

            nameof(TaskSkill) =>
                Snapshot.Requirements,

            nameof(TaskAssignment) =>
                Snapshot.Assignments,
            _ =>
                Array.Empty<object>()
        };

    void RefreshRows()
    {
        Rows.Clear();

        if (SelectedSection == null)
            return;

        var problemIds =
            Problems
                .Select(x => x.TaskId)
                .ToHashSet();

        foreach (var entity in Records())
        {
            if (entity is WorkTask task)
            {
                if (SelectedPlan != null &&
                    task.WorkPlanId != SelectedPlan.Id)
                    continue;

                if (HighOnly &&
                    task.Priority < Priority.High)
                    continue;

                if (UnfinishedOnly &&
                    !Rules.IsOpen(task))
                    continue;

                if (ProblemOnly &&
                    !problemIds.Contains(task.Id))
                    continue;

                if (EmployeeFilter?.Key is int employeeId &&
                    employeeId != 0 &&
                    !Snapshot.Assignments.Any(
                        a =>
                            a.TaskId == task.Id &&
                            a.EmployeeId == employeeId))
                    continue;
            }

            var values =
                Display.Fields(entity.GetType())
                    .ToDictionary(
                        p => p.Name,
                        p => Display.Format(
                            p,
                            entity,
                            Snapshot));

            if (entity is WorkTask workTask)
            {
                var assignment =
                    Snapshot.Assignments
                        .FirstOrDefault(
                            x => x.TaskId == workTask.Id);

                values["Assignee"] =
                    assignment == null
                        ? "Не назначена"
                        : Snapshot.Employees
                            .FirstOrDefault(
                                x =>
                                    x.Id ==
                                    assignment.EmployeeId)
                            ?.FullName
                          ?? "";

                values["Problems"] =
                    string.Join(
                        "; ",
                        Problems
                            .Where(
                                x =>
                                    x.TaskId ==
                                    workTask.Id)
                            .Select(
                                x => x.Message));
            }

            if (!string.IsNullOrWhiteSpace(Search) &&
                !values.Values.Any(
                    v =>
                        v.Contains(
                            Search,
                            StringComparison
                                .CurrentCultureIgnoreCase)))
                continue;

            Rows.Add(
                new EntityRow(
                    entity,
                    values));
        }

        Changed(nameof(Details));
    }

    public string Details
    {
        get
        {
            if (SelectedRow == null)
                return "Выберите запись.";

            if (SelectedRow.Entity is Employee employee)
            {
                var skills =
                    Snapshot.EmployeeSkills
                        .Where(
                            x =>
                                x.EmployeeId ==
                                employee.Id)
                        .Select(
                            x =>
                                $"{Snapshot.Skills.FirstOrDefault(s => s.Id == x.SkillId)?.Name}: {x.SkillLevel}/5");

                var tasks =
                    Snapshot.Assignments
                        .Where(
                            x =>
                                x.EmployeeId ==
                                employee.Id)
                        .Select(
                            x =>
                            {
                                var task =
                                    Snapshot.Tasks
                                        .FirstOrDefault(
                                            t =>
                                                t.Id ==
                                                x.TaskId);

                                return task == null
                                    ? ""
                                    : $"{task.Title} · {x.AssignedHours} ч · {Display.EnumText(task.Priority)}";
                            });

                return
                    $"{employee.FullName}\n" +
                    $"Компетенции: {string.Join(", ", skills)}\n" +
                    $"Активные назначения: {string.Join("; ", tasks.Where(x => !string.IsNullOrWhiteSpace(x)))}";
            }

            if (SelectedRow.Entity is WorkTask taskEntity)
            {
                var skills =
                    Snapshot.Requirements
                        .Where(
                            x =>
                                x.TaskId ==
                                taskEntity.Id)
                        .Select(
                            x =>
                                $"{Snapshot.Skills.FirstOrDefault(s => s.Id == x.SkillId)?.Name}: от {x.RequiredLevel}/5");

                var assignment =
                    Snapshot.Assignments
                        .FirstOrDefault(
                            x =>
                                x.TaskId ==
                                taskEntity.Id);

                var taskEmployee =
                    assignment == null
                        ? "Не назначена"
                        : Snapshot.Employees
                            .FirstOrDefault(
                                x =>
                                    x.Id ==
                                    assignment.EmployeeId)
                            ?.FullName
                          ?? "";

                return
                    $"{taskEntity.Title}\n" +
                    $"{taskEntity.Description}\n" +
                    $"Требования: {string.Join(", ", skills)}\n" +
                    $"Исполнитель: {taskEmployee}\n" +
                    $"Трудоёмкость: {taskEntity.EstimatedHours} ч";
            }

            return string.Join(
                "\n",
                SelectedRow.Values.Select(
                    x =>
                        $"{x.Key}: {x.Value}"));
        }
    }

    void Rebuild()
    {
        Problems.Clear();

        foreach (var p in analysis.Analyze(Snapshot))
        {
            Problems.Add(
                new ProblemRow(
                    p.TaskId,
                    Snapshot.Tasks
                        .FirstOrDefault(
                            t =>
                                t.Id ==
                                p.TaskId)
                        ?.Title
                        ?? p.TaskId.ToString(),

                    Snapshot.Employees
                        .FirstOrDefault(
                            e =>
                                e.Id ==
                                p.EmployeeId)
                        ?.FullName
                        ?? "—",

                    explanations.Explain(
                        [p.Code]),

                    p.Message));
        }

        Loads.Clear();

        foreach (var employee in Snapshot.Employees)
        {
            var capacity =
                SelectedPlan == null
                    ? 0
                    : Snapshot.PlanCapacity(
                        employee.Id,
                        SelectedPlan.StartDate,
                        SelectedPlan.EndDate);

            var used =
                Snapshot.UsedHours(
                    employee.Id);

            var free =
                Math.Max(
                    0,
                    capacity - used);

            var taskCount =
                Snapshot.Assignments.Count(
                    a =>
                        a.EmployeeId ==
                        employee.Id &&
                        Snapshot.Tasks.Any(
                            t =>
                                t.Id ==
                                a.TaskId &&
                                Rules.IsOpen(t)));

            Loads.Add(
                new EmployeeLoadRow(
                    employee.FullName,
                    employee.Position,
                    $"{capacity:0.##} ч",
                    $"{used:0.##} ч",
                    $"{free:0.##} ч",
                    taskCount,
                    employee.IsActive
                        ? "Активен"
                        : "Неактивен"));
        }

        SkillTree.Clear();

        foreach (var area in Snapshot.Areas)
        {
            SkillTree.Add(
                new SkillTreeNode(
                    area.Name,

                    Snapshot.Categories
                        .Where(
                            c =>
                                c.AreaId ==
                                area.Id)

                        .Select(
                            c =>
                                new SkillTreeNode(
                                    c.Name,

                                    Snapshot.Skills
                                        .Where(
                                            s =>
                                                s.CategoryId ==
                                                c.Id)

                                        .Select(
                                            s =>
                                                new SkillTreeNode(
                                                    s.Name,
                                                    []))

                                        .ToList()))

                        .ToList()));
        }

        UpdateDashboard();
    }

    void ShowPreview(PlanningPreview result)
    {
        Recommendations.Clear();
        Problems.Clear();

        var selectedPlan =
            result.Before.Plans.Single(
                p =>
                    p.Id ==
                    result.PlanId);

        foreach (var decision in
                 result.Result.Decisions
                     .OrderBy(
                         x => x.Task))
        {
            var task =
                result.Before.Tasks.First(
                    t =>
                        t.Id ==
                        decision.Task);

            var employee =
                decision.Employee is int employeeId
                    ? result.Before.Employees
                        .FirstOrDefault(
                            e =>
                                e.Id ==
                                employeeId)
                    : null;

            var load =
                employee == null
                    ? "—"
                    : $"{result.Before.UsedHours(employee.Id) + task.EstimatedHours:0.##} / " +
                      $"{result.Before.PlanCapacity(employee.Id, selectedPlan.StartDate, selectedPlan.EndDate):0.##} ч";

            var status =
                employee == null
                    ? "Нет кандидата"
                    : "Назначить";

            var explanation =
                explanations.Explain(
                    decision.Reasons);

            var rejected =
                string.Join(
                    "\n",
                    decision.Rejections
                        .Where(
                            r =>
                                r.Reasons.Count > 0)
                        .Select(
                            r =>
                                $"{result.Before.Employees.FirstOrDefault(e => e.Id == r.Employee)?.FullName ?? "?"}: " +
                                $"{explanations.Explain(r.Reasons)}"));

            if (!string.IsNullOrWhiteSpace(rejected))
            {
                explanation +=
                    "\n\nПочему другие не подходят:\n" +
                    rejected;
            }

            Recommendations.Add(
                new RecommendationRow(
                    task.Id,
                    task.Title,
                    employee?.FullName
                        ?? "Не назначена",
                    decision.Employee == null
                        ? "—"
                        : $"{decision.Score:P0}",
                    load,
                    task.Deadline.ToString(
                        "dd.MM.yyyy"),
                    status,
                    explanation));

            if (decision.Employee == null)
            {
                Problems.Add(
                    new ProblemRow(
                        task.Id,
                        task.Title,
                        "—",
                        explanations.Explain(
                            decision.Reasons),
                        explanation));
            }
        }

        UpdateDashboard();
        RefreshRows();
    }

    void UpdateDashboard()
    {
        var tasks =
            Snapshot.Tasks
                .Where(
                    t =>
                        SelectedPlan == null ||
                        t.WorkPlanId ==
                        SelectedPlan.Id)
                .ToList();

        Dashboard =
            $"Сотрудников: {Snapshot.Employees.Count}  •  " +
            $"Задач в плане: {tasks.Count}  •  " +
            $"Назначено: {tasks.Count(t => Snapshot.Assignments.Any(a => a.TaskId == t.Id))}  •  " +
            $"Проблем: {Problems.Select(p => p.TaskId).Distinct().Count()}";

        Changed(nameof(Dashboard));
    }
}