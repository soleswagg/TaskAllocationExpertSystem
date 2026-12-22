using System.ComponentModel.DataAnnotations;
namespace TaskAllocationExpertSystem.Domain;
public abstract class Entity { public int Id { get; set; } }
public enum WorkStatus { Draft, Active, Closed }
public enum TaskState { New, Planned, InProgress, Completed, Suspended, Cancelled }
public enum Priority { Low=1, Normal=2, High=3, Critical=4 }
public enum AssignmentKind { Recommended, Manual }
public class Employee : Entity {
 [Display(Name="ФИО"), Required] public string FullName {get;set;}="";
 [Display(Name="Должность")] public string Position {get;set;}="";
 [Display(Name="Описание")] public string Description {get;set;}="";
 [Display(Name="Часов в рабочем дне"),Range(0.25,24)] public decimal DailyWorkHours {get;set;}=8;
 [Display(Name="Активен")] public bool IsActive {get;set;}=true;
 public DateTime CreatedAt {get;set;}=DateTime.UtcNow;
 public DateTime UpdatedAt {get;set;}=DateTime.UtcNow;
 public override string ToString()=>FullName;
}
public class SkillArea : Entity {
 [Display(Name="Область"),Required] public string Name {get;set;}="";
 [Display(Name="Описание")] public string Description {get;set;}="";
 public override string ToString()=>Name;
}
public class SkillCategory : Entity {
 [Display(Name="Область")] public int AreaId {get;set;}
 [Display(Name="Направление"),Required] public string Name {get;set;}="";
 [Display(Name="Описание")] public string Description {get;set;}="";
 public override string ToString()=>Name;
}
public class Skill : Entity {
 [Display(Name="Направление")] public int CategoryId {get;set;}
 [Display(Name="Компетенция"),Required] public string Name {get;set;}="";
 [Display(Name="Описание")] public string Description {get;set;}="";
 public override string ToString()=>Name;
}
public class EmployeeSkill {
 [Display(Name="Сотрудник")] public int EmployeeId {get;set;}
 [Display(Name="Компетенция")] public int SkillId {get;set;}
 [Display(Name="Уровень"),Range(1,5)] public int SkillLevel {get;set;}=3;
}
public class WorkPlan : Entity {
 [Display(Name="Название"),Required] public string Name {get;set;}="";
 [Display(Name="Начало")] public DateOnly StartDate {get;set;}=DateOnly.FromDateTime(DateTime.Today);
 [Display(Name="Окончание")] public DateOnly EndDate {get;set;}=DateOnly.FromDateTime(DateTime.Today.AddDays(6));
 [Display(Name="Статус")] public WorkStatus Status {get;set;}=WorkStatus.Active;
 public DateTime CreatedAt {get;set;}=DateTime.UtcNow;
 public override string ToString()=>Name;
}
public class WorkTask : Entity {
 [Display(Name="План работ")] public int WorkPlanId {get;set;}
 [Display(Name="Название"),Required] public string Title {get;set;}="";
 [Display(Name="Описание")] public string Description {get;set;}="";
 [Display(Name="Трудоёмкость, ч"),Range(0.25,100000)] public decimal EstimatedHours {get;set;}=8;
 [Display(Name="Можно начать")] public DateOnly AvailableFrom {get;set;}=DateOnly.FromDateTime(DateTime.Today);
 [Display(Name="Дедлайн")] public DateOnly Deadline {get;set;}=DateOnly.FromDateTime(DateTime.Today.AddDays(6));
 [Display(Name="Приоритет")] public Priority Priority {get;set;}=Priority.Normal;
 [Display(Name="Статус")] public TaskState Status {get;set;}=TaskState.New;
 public DateTime CreatedAt {get;set;}=DateTime.UtcNow;
 public DateTime UpdatedAt {get;set;}=DateTime.UtcNow;
 public override string ToString()=>Title;
}
public class TaskSkill {
 [Display(Name="Задача")] public int TaskId {get;set;}
 [Display(Name="Компетенция")] public int SkillId {get;set;}
 [Display(Name="Требуемый уровень"),Range(1,5)] public int RequiredLevel {get;set;}=3;
}
// Weekday defaults are employee-specific. Date exceptions override them, including zero-hour leave.
public class WeeklyHours {
 [Display(Name="Сотрудник")] public int EmployeeId {get;set;}
 [Display(Name="День недели")] public DayOfWeek Day {get;set;}
 [Display(Name="Рабочие часы"),Range(0,24)] public decimal Hours {get;set;}=8;
}
public class AvailabilityOverride {
 [Display(Name="Сотрудник")] public int EmployeeId {get;set;}
 [Display(Name="Дата")] public DateOnly Date {get;set;}=DateOnly.FromDateTime(DateTime.Today);
 [Display(Name="Доступно часов"),Range(0,24)] public decimal Hours {get;set;}
}
//public class TaskAssignment : Entity {
// public int TaskId {get;set;}
// public int EmployeeId {get;set;}
// public decimal AssignedHours {get;set;}
// public DateOnly PlannedStart {get;set;}
// public DateOnly PlannedEnd {get;set;}
// public AssignmentKind AssignmentStatus {get;set;}
// public DateTime CreatedAt {get;set;}=DateTime.UtcNow;
// public DateTime UpdatedAt {get;set;}=DateTime.UtcNow;
// public List<AssignmentDay> Days {get;set;}=[];
//}

public class TaskAssignment : Entity
{
    [Display(Name = "Задача")]
    public int TaskId { get; set; }

    [Display(Name = "Сотрудник")]
    public int EmployeeId { get; set; }

    [Display(Name = "Назначенные часы"), Range(0.25, 100000)]
    public decimal AssignedHours { get; set; } = 8;

    [Display(Name = "Начало назначения")]
    public DateOnly PlannedStart { get; set; } =
        DateOnly.FromDateTime(DateTime.Today);

    [Display(Name = "Окончание назначения")]
    public DateOnly PlannedEnd { get; set; } =
        DateOnly.FromDateTime(DateTime.Today);

    public AssignmentKind AssignmentStatus { get; set; } =
        AssignmentKind.Manual;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<AssignmentDay> Days { get; set; } = [];
}

public class AssignmentDay {
 public int AssignmentId {get;set;}
 public DateOnly Date {get;set;}
 public decimal Hours {get;set;}
}
public class AssignmentRun : Entity {
 public int WorkPlanId {get;set;}
 public DateTime CreatedAt {get;set;}=DateTime.UtcNow;
 public string AlgorithmVersion {get;set;}="prolog-dfs-1";
 public string Status {get;set;}="Preview";
 public string Fingerprint {get;set;}="";
 public string Summary {get;set;}="";
 public List<AssignmentRunResult> Results {get;set;}=[];
}
public class AssignmentRunResult {
 public int RunId {get;set;}
 public int TaskId {get;set;}
 public int? EmployeeId {get;set;}
 public double Score {get;set;}
 public string Explanation {get;set;}="";
 public string ResultStatus {get;set;}="";
 public string ScheduleJson {get;set;}="[]";
 public string BeforeJson {get;set;}="null";
}
public class AuditEntry : Entity {
 public DateTime CreatedAt {get;set;}=DateTime.UtcNow;
 public string Action {get;set;}="";
 public string EntityType {get;set;}="";
 public string EntityKey {get;set;}="";
}
