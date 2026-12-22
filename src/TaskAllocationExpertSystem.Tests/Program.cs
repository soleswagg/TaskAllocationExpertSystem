using System.ComponentModel.DataAnnotations;
using TaskAllocationExpertSystem.Application;
using TaskAllocationExpertSystem.Domain;
using TaskAllocationExpertSystem.Infrastructure.Prolog;

var failures = 0;
var passed = 0;

async Task Test(string name, Func<Task> test)
{
    try
    {
        await test();
        Console.WriteLine($"PASS {name}");
        passed++;
    }
    catch (Exception ex)
    {
        failures++;
        Console.WriteLine($"FAIL {name}: {ex.Message}");
    }
}

void Check(bool condition, string message)
{
    if (!condition)
        throw new Exception(message);
}

var settings = new Settings
{
    PrologPath = Environment.GetEnvironmentVariable("SWIPL_PATH") ?? "swipl"
};

var engine = new PrologInferenceService(
    settings,
    new PrologDataBuilder(),
    new PrologResultParser());

var start = new DateOnly(2026, 9, 21); // Monday
var end = start.AddDays(4);             // Friday

Snapshot EmptySnapshot() => new()
{
    Plans =
    [
        new()
        {
            Id = 1,
            Name = "Diagnostic plan",
            StartDate = start,
            EndDate = end,
            Status = WorkStatus.Active
        }
    ]
};

Employee EmployeeOf(
    int id,
    string name,
    decimal hours = 8,
    bool active = true) =>
    new()
    {
        Id = id,
        FullName = name,
        DailyWorkHours = hours,
        IsActive = active
    };

Skill SkillOf(int id, string name) =>
    new()
    {
        Id = id,
        Name = name,
        CategoryId = 1
    };

WorkTask TaskOf(
    int id,
    decimal hours = 8,
    Priority priority = Priority.Normal,
    DateOnly? availableFrom = null,
    DateOnly? deadline = null,
    TaskState status = TaskState.New) =>
    new()
    {
        Id = id,
        WorkPlanId = 1,
        Title = $"Task {id}",
        AvailableFrom = availableFrom ?? start,
        Deadline = deadline ?? end,
        EstimatedHours = hours,
        Priority = priority,
        Status = status
    };

void AddSkill(
    Snapshot s,
    int employeeId,
    int skillId,
    int level) =>
    s.EmployeeSkills.Add(new()
    {
        EmployeeId = employeeId,
        SkillId = skillId,
        SkillLevel = level
    });

void Require(
    Snapshot s,
    int taskId,
    int skillId,
    int level) =>
    s.Requirements.Add(new()
    {
        TaskId = taskId,
        SkillId = skillId,
        RequiredLevel = level
    });

void Assign(
    Snapshot s,
    int assignmentId,
    int taskId,
    int employeeId,
    decimal hours,
    DateOnly from,
    DateOnly to,
    AssignmentKind kind = AssignmentKind.Recommended)
{
    s.Assignments.Add(new()
    {
        Id = assignmentId,
        TaskId = taskId,
        EmployeeId = employeeId,
        AssignedHours = hours,
        PlannedStart = from,
        PlannedEnd = to,
        AssignmentStatus = kind
    });
}

Snapshot OneEmployee(
    decimal dailyHours = 8,
    int skillLevel = 5)
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "Alice", dailyHours));
    s.Skills.Add(SkillOf(1, "Analysis"));
    AddSkill(s, 1, 1, skillLevel);
    return s;
}

async Task<InferenceResult> Solve(
    Snapshot snapshot,
    int planId = 1) =>
    await engine.InferAsync(snapshot, planId);

Decision DecisionOf(
    InferenceResult result,
    int taskId) =>
    result.Decisions.Single(
        x => x.Task == taskId);

void ExpectEmployee(
    InferenceResult result,
    int taskId,
    int employeeId)
{
    var d = DecisionOf(result, taskId);

    Check(
        d.Employee == employeeId,
        $"Task {taskId}: expected employee {employeeId}, got {d.Employee?.ToString() ?? "none"}");
}

void ExpectUnassigned(
    InferenceResult result,
    int taskId)
{
    var d = DecisionOf(result, taskId);

    Check(
        d.Employee == null,
        $"Task {taskId}: expected no employee, got {d.Employee}");
}

void ExpectReason(
    InferenceResult result,
    int taskId,
    int employeeId,
    string reason)
{
    var d = DecisionOf(result, taskId);

    var rejection = d.Rejections
        .SingleOrDefault(x => x.Employee == employeeId);

    Check(
        rejection != null,
        $"Task {taskId}: no rejection record for employee {employeeId}");

    Check(
        rejection!.Reasons.Contains(reason),
        $"Task {taskId}, employee {employeeId}: expected reason '{reason}', got [{string.Join(", ", rejection.Reasons)}]");
}

void ExpectSelectedReasons(
    InferenceResult result,
    int taskId,
    params string[] reasons)
{
    var d = DecisionOf(result, taskId);

    foreach (var reason in reasons)
    {
        Check(
            d.Reasons.Contains(reason),
            $"Task {taskId}: expected selected reason '{reason}'");
    }
}

void ExpectScorePositive(
    InferenceResult result,
    int taskId)
{
    Check(
        DecisionOf(result, taskId).Score > 0,
        $"Task {taskId}: expected positive score");
}

//
// 1. Domain validation
//

await Test("01. Invalid employee hours are rejected", () =>
{
    try
    {
        Rules.Validate(
            new Employee
            {
                FullName = "X",
                DailyWorkHours = 0
            });

        throw new Exception("Validation did not reject zero hours");
    }
    catch (ValidationException)
    {
        return Task.CompletedTask;
    }
});

await Test("02. Invalid task interval is rejected", () =>
{
    try
    {
        Rules.Validate(
            TaskOf(
                1,
                availableFrom: start.AddDays(2),
                deadline: start));

        throw new Exception("Validation did not reject reversed task interval");
    }
    catch (ValidationException)
    {
        return Task.CompletedTask;
    }
});

await Test("03. Invalid skill level is rejected", () =>
{
    try
    {
        Rules.Validate(
            new EmployeeSkill
            {
                EmployeeId = 1,
                SkillId = 1,
                SkillLevel = 6
            });

        throw new Exception("Validation did not reject skill level 6");
    }
    catch (ValidationException)
    {
        return Task.CompletedTask;
    }
});

//
// 2. Basic competency logic
//

await Test("04. Exact skill level is sufficient", async () =>
{
    var s = OneEmployee(skillLevel: 4);
    s.Tasks.Add(TaskOf(1));
    Require(s, 1, 1, 4);

    var r = await Solve(s);

    ExpectEmployee(r, 1, 1);
    ExpectSelectedReasons(r, 1, "skill_match", "required_skill_levels_met");
});

await Test("05. Higher skill level is sufficient", async () =>
{
    var s = OneEmployee(skillLevel: 5);
    s.Tasks.Add(TaskOf(1));
    Require(s, 1, 1, 4);

    var r = await Solve(s);

    ExpectEmployee(r, 1, 1);
    ExpectScorePositive(r, 1);
});

await Test("06. One level below requirement is rejected", async () =>
{
    var s = OneEmployee(skillLevel: 3);
    s.Tasks.Add(TaskOf(1));
    Require(s, 1, 1, 4);

    var r = await Solve(s);

    ExpectUnassigned(r, 1);
    ExpectReason(r, 1, 1, "insufficient_level");
});

await Test("07. Missing required skill is rejected", async () =>
{
    var s = OneEmployee(skillLevel: 5);
    s.Tasks.Add(TaskOf(1));
    Require(s, 1, 1, 4);
    s.EmployeeSkills.Clear();

    var r = await Solve(s);

    ExpectUnassigned(r, 1);
    ExpectReason(r, 1, 1, "missing_skill");
});

await Test("08. Multiple required skills must all be present", async () =>
{
    var s = OneEmployee(skillLevel: 5);
    s.Skills.Add(SkillOf(2, "Planning"));
    s.Tasks.Add(TaskOf(1));
    Require(s, 1, 1, 5);
    Require(s, 1, 2, 5);

    var r = await Solve(s);

    ExpectUnassigned(r, 1);
    ExpectReason(r, 1, 1, "missing_skill");
});

await Test("09. Multiple required skills with sufficient levels pass", async () =>
{
    var s = OneEmployee(skillLevel: 5);
    s.Skills.Add(SkillOf(2, "Planning"));
    AddSkill(s, 1, 2, 4);
    s.Tasks.Add(TaskOf(1));
    Require(s, 1, 1, 5);
    Require(s, 1, 2, 4);

    var r = await Solve(s);

    ExpectEmployee(r, 1, 1);
});

//
// 3. Employee state
//

await Test("10. Inactive employee is never selected", async () =>
{
    var s = OneEmployee(skillLevel: 5);
    s.Employees[0].IsActive = false;
    s.Tasks.Add(TaskOf(1));
    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectUnassigned(r, 1);
    ExpectReason(r, 1, 1, "inactive");
});

await Test("11. Inactive employee is not preferred over active employee", async () =>
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "Inactive", active: false));
    s.Employees.Add(EmployeeOf(2, "Active"));
    s.Skills.Add(SkillOf(1, "Analysis"));
    AddSkill(s, 1, 1, 5);
    AddSkill(s, 2, 1, 5);
    s.Tasks.Add(TaskOf(1));
    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectEmployee(r, 1, 2);
    ExpectReason(r, 1, 1, "inactive");
});

//
// 4. Capacity
//

await Test("12. Task exactly fits one workday", async () =>
{
    var s = OneEmployee();
    s.Tasks.Add(TaskOf(
        1,
        hours: 8,
        deadline: start));

    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectEmployee(r, 1, 1);
});

await Test("13. Task exceeding one-day deadline capacity is rejected", async () =>
{
    var s = OneEmployee();
    s.Tasks.Add(TaskOf(
        1,
        hours: 8.01m,
        deadline: start));

    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectUnassigned(r, 1);
    ExpectReason(r, 1, 1, "deadline_impossible");
});

await Test("14. Task fits across two working days", async () =>
{
    var s = OneEmployee();
    s.Tasks.Add(TaskOf(
        1,
        hours: 16,
        availableFrom: start,
        deadline: start.AddDays(1)));

    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectEmployee(r, 1, 1);
});

await Test("15. Task just exceeds two-day capacity", async () =>
{
    var s = OneEmployee();
    s.Tasks.Add(TaskOf(
        1,
        hours: 16.01m,
        availableFrom: start,
        deadline: start.AddDays(1)));

    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectUnassigned(r, 1);
    ExpectReason(r, 1, 1, "deadline_impossible");
});

await Test("16. Weekend does not add capacity", async () =>
{
    var friday = new DateOnly(2026, 9, 25);
    var monday = new DateOnly(2026, 9, 28);

    var s = EmptySnapshot();
    s.Plans[0].StartDate = friday;
    s.Plans[0].EndDate = monday;
    s.Employees.Add(EmployeeOf(1, "Alice"));
    s.Skills.Add(SkillOf(1, "Analysis"));
    AddSkill(s, 1, 1, 5);

    s.Tasks.Add(TaskOf(
        1,
        hours: 16,
        availableFrom: friday,
        deadline: monday));

    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectEmployee(r, 1, 1);
});

await Test("17. Weekend-only interval has zero capacity", async () =>
{
    var saturday = new DateOnly(2026, 9, 26);
    var sunday = new DateOnly(2026, 9, 27);

    var s = EmptySnapshot();
    s.Plans[0].StartDate = saturday;
    s.Plans[0].EndDate = sunday;
    s.Employees.Add(EmployeeOf(1, "Alice"));
    s.Skills.Add(SkillOf(1, "Analysis"));
    AddSkill(s, 1, 1, 5);

    s.Tasks.Add(TaskOf(
        1,
        hours: 0.25m,
        availableFrom: saturday,
        deadline: sunday));

    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectUnassigned(r, 1);
});

await Test("18. Employee daily hours affect capacity", async () =>
{
    var s = OneEmployee(dailyHours: 4);
    s.Tasks.Add(TaskOf(
        1,
        hours: 5,
        deadline: start));

    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectUnassigned(r, 1);
});

//
// 5. Existing workload
//

await Test("19. Existing workload reduces free capacity", async () =>
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "Alice"));
    s.Employees.Add(EmployeeOf(2, "Bob"));
    s.Skills.Add(SkillOf(1, "Analysis"));
    AddSkill(s, 1, 1, 5);
    AddSkill(s, 2, 1, 5);

    s.Tasks.Add(TaskOf(
        1,
        hours: 8,
        deadline: start));

    s.Tasks.Add(new()
    {
        Id = 2,
        WorkPlanId = 99,
        Title = "Existing",
        AvailableFrom = start,
        Deadline = end,
        EstimatedHours = 40,
        Status = TaskState.InProgress
    });

    Assign(s, 2, 2, 1, 40, start, end);

    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectEmployee(r, 1, 2);
});

await Test("20. Completed task does not consume active workload", async () =>
{
    var s = OneEmployee();
    s.Tasks.Add(TaskOf(
        1,
        hours: 8,
        deadline: start));

    s.Tasks.Add(new()
    {
        Id = 2,
        WorkPlanId = 99,
        Title = "Completed",
        AvailableFrom = start,
        Deadline = end,
        EstimatedHours = 40,
        Status = TaskState.Completed
    });

    Assign(s, 2, 2, 1, 40, start, end);

    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectEmployee(r, 1, 1);
});

await Test("21. Cancelled task does not consume active workload", async () =>
{
    var s = OneEmployee();
    s.Tasks.Add(TaskOf(
        1,
        hours: 8,
        deadline: start));

    s.Tasks.Add(new()
    {
        Id = 2,
        WorkPlanId = 99,
        Title = "Cancelled",
        AvailableFrom = start,
        Deadline = end,
        EstimatedHours = 40,
        Status = TaskState.Cancelled
    });

    Assign(s, 2, 2, 1, 40, start, end);

    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectEmployee(r, 1, 1);
});

await Test("22. In-progress task consumes workload", async () =>
{
    var s = OneEmployee();
    s.Tasks.Add(TaskOf(
        1,
        hours: 8,
        deadline: start));

    s.Tasks.Add(new()
    {
        Id = 2,
        WorkPlanId = 99,
        Title = "In progress",
        AvailableFrom = start,
        Deadline = end,
        EstimatedHours = 40,
        Status = TaskState.InProgress
    });

    Assign(s, 2, 2, 1, 40, start, end);

    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectUnassigned(r, 1);
});

//
// 6. Assignment exclusion
//

await Test("23. Current recommended tasks are reconsidered", async () =>
{
    var s = OneEmployee();
    s.Tasks.Add(TaskOf(
        1,
        hours: 8,
        deadline: start));

    Require(s, 1, 1, 5);

    Assign(
        s,
        1,
        1,
        1,
        8,
        start,
        start,
        AssignmentKind.Recommended);

    var r = await Solve(s);

    ExpectEmployee(r, 1, 1);
});

await Test("24. Manual assignment is not replaced by Prolog", async () =>
{
    var s = OneEmployee();
    s.Tasks.Add(TaskOf(
        1,
        hours: 8,
        deadline: start));

    Require(s, 1, 1, 5);

    Assign(
        s,
        1,
        1,
        1,
        8,
        start,
        start,
        AssignmentKind.Manual);

    var r = await Solve(s);

    Check(
        r.Decisions.All(x => x.Task != 1),
        "Manual task unexpectedly appeared in movable Prolog decisions");
});

//
// 7. Priority
//

await Test("25. Higher priority receives scarce capacity", async () =>
{
    var s = OneEmployee();
    s.Tasks.Add(TaskOf(
        1,
        hours: 8,
        priority: Priority.Low,
        deadline: start));

    s.Tasks.Add(TaskOf(
        2,
        hours: 8,
        priority: Priority.Critical,
        deadline: start));

    Require(s, 1, 1, 5);
    Require(s, 2, 1, 5);

    var r = await Solve(s);

    ExpectEmployee(r, 2, 1);
    ExpectUnassigned(r, 1);
});

await Test("26. Same-priority tasks are both considered", async () =>
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "Alice"));
    s.Employees.Add(EmployeeOf(2, "Bob"));
    s.Skills.Add(SkillOf(1, "Analysis"));
    AddSkill(s, 1, 1, 5);
    AddSkill(s, 2, 1, 5);

    s.Tasks.Add(TaskOf(
        1,
        hours: 8,
        priority: Priority.Normal,
        deadline: start));

    s.Tasks.Add(TaskOf(
        2,
        hours: 8,
        priority: Priority.Normal,
        deadline: start));

    Require(s, 1, 1, 5);
    Require(s, 2, 1, 5);

    var r = await Solve(s);

    Check(
        r.Decisions.Count == 2,
        "Expected two decisions");

    Check(
        r.Decisions.Count(x => x.Employee != null) == 2,
        "Both tasks should fit on two employees");
});

await Test("27. Priority must not consume capacity from a non-overlapping earlier task", async () =>
{
    var s = OneEmployee();

    s.Tasks.Add(TaskOf(
        1,
        hours: 8,
        priority: Priority.Low,
        availableFrom: start,
        deadline: start));

    s.Tasks.Add(TaskOf(
        2,
        hours: 8,
        priority: Priority.Critical,
        availableFrom: start.AddDays(2),
        deadline: start.AddDays(2)));

    Require(s, 1, 1, 5);
    Require(s, 2, 1, 5);

    var r = await Solve(s);

    /*
     * This is a diagnostic test.
     * A correct date-aware allocator can assign both tasks,
     * because they use different working days.
     */
    Check(
        r.Decisions.Count(x => x.Employee != null) == 2,
        "DIAGNOSTIC: non-overlapping tasks were treated as if they shared the same capacity");
});

//
// 8. Deadline/window logic
//

await Test("28. Task available-from date limits its capacity window", async () =>
{
    var s = OneEmployee();

    s.Tasks.Add(TaskOf(
        1,
        hours: 8,
        availableFrom: start.AddDays(1),
        deadline: start.AddDays(1)));

    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectEmployee(r, 1, 1);
});

await Test("29. Impossible task window is rejected even when plan has free hours later", async () =>
{
    var s = OneEmployee();

    s.Tasks.Add(TaskOf(
        1,
        hours: 9,
        availableFrom: start,
        deadline: start));

    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectUnassigned(r, 1);
});

await Test("30. Existing workload after task deadline must not block earlier task", async () =>
{
    var s = OneEmployee();

    s.Tasks.Add(TaskOf(
        1,
        hours: 8,
        availableFrom: start,
        deadline: start));

    s.Tasks.Add(new()
    {
        Id = 2,
        WorkPlanId = 99,
        Title = "Future workload",
        AvailableFrom = start.AddDays(2),
        Deadline = start.AddDays(4),
        EstimatedHours = 8,
        Status = TaskState.InProgress
    });

    Assign(
        s,
        2,
        2,
        1,
        8,
        start.AddDays(2),
        start.AddDays(4));

    Require(s, 1, 1, 5);

    var r = await Solve(s);

    /*
     * Diagnostic:
     * the existing task is after the target deadline.
     * It should not consume Monday's capacity.
     */
    ExpectEmployee(r, 1, 1);
});

//
// 9. Candidate competition and scoring
//

await Test("31. Qualified candidate with more free capacity is preferred", async () =>
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "Loaded"));
    s.Employees.Add(EmployeeOf(2, "Free"));
    s.Skills.Add(SkillOf(1, "Analysis"));
    AddSkill(s, 1, 1, 5);
    AddSkill(s, 2, 1, 5);

    s.Tasks.Add(TaskOf(
        1,
        hours: 8,
        deadline: end));

    s.Tasks.Add(new()
    {
        Id = 2,
        WorkPlanId = 99,
        Title = "Existing",
        AvailableFrom = start,
        Deadline = end,
        EstimatedHours = 24,
        Status = TaskState.InProgress
    });

    Assign(s, 2, 2, 1, 24, start, end);
    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectEmployee(r, 1, 2);
});

await Test("32. Skill levels at or above the requirement are valid", async () =>
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "Level 5"));
    s.Employees.Add(EmployeeOf(2, "Level 4"));
    s.Skills.Add(SkillOf(1, "Analysis"));
    AddSkill(s, 1, 1, 5);
    AddSkill(s, 2, 1, 4);

    s.Tasks.Add(TaskOf(
        1,
        hours: 8,
        deadline: end));

    Require(s, 1, 1, 4);

    var r = await Solve(s);

    Check(
        DecisionOf(r, 1).Employee is 1 or 2,
        "A qualified employee was not selected");
});

await Test("33. Qualified employee with zero remaining capacity is rejected", async () =>
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "Full"));
    s.Employees.Add(EmployeeOf(2, "Available"));
    s.Skills.Add(SkillOf(1, "Analysis"));
    AddSkill(s, 1, 1, 5);
    AddSkill(s, 2, 1, 5);

    s.Tasks.Add(TaskOf(
        1,
        hours: 8,
        deadline: start));

    s.Tasks.Add(new()
    {
        Id = 2,
        WorkPlanId = 99,
        Title = "Existing",
        AvailableFrom = start,
        Deadline = start,
        EstimatedHours = 8,
        Status = TaskState.InProgress
    });

    Assign(s, 2, 2, 1, 8, start, start);

    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectEmployee(r, 1, 2);
    ExpectReason(r, 1, 1, "insufficient_time");
});

//
// 10. Explanation consistency
//

await Test("34. Missing skill is reported in every relevant rejection", async () =>
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "A"));
    s.Employees.Add(EmployeeOf(2, "B"));
    s.Skills.Add(SkillOf(1, "Analysis"));
    s.Tasks.Add(TaskOf(1));
    Require(s, 1, 1, 5);

    AddSkill(s, 2, 1, 5);

    var r = await Solve(s);

    ExpectEmployee(r, 1, 2);
    ExpectReason(r, 1, 1, "missing_skill");
});

await Test("35. Insufficient level is distinct from missing skill", async () =>
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "Low"));
    s.Skills.Add(SkillOf(1, "Analysis"));
    AddSkill(s, 1, 1, 2);
    s.Tasks.Add(TaskOf(1));
    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectUnassigned(r, 1);
    ExpectReason(r, 1, 1, "insufficient_level");

    var d = DecisionOf(r, 1);
    Check(
        !d.Rejections.Single(x => x.Employee == 1).Reasons.Contains("missing_skill"),
        "Insufficient level was incorrectly also reported as missing skill");
});

await Test("36. Inactive and missing skill reasons can coexist", async () =>
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "Inactive", active: false));
    s.Skills.Add(SkillOf(1, "Analysis"));
    s.Tasks.Add(TaskOf(1));
    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectUnassigned(r, 1);
    ExpectReason(r, 1, 1, "inactive");
    ExpectReason(r, 1, 1, "missing_skill");
});

//
// 11. Empty and edge cases
//

await Test("37. No employees produces no assignment", async () =>
{
    var s = EmptySnapshot();
    s.Skills.Add(SkillOf(1, "Analysis"));
    s.Tasks.Add(TaskOf(1));
    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectUnassigned(r, 1);
});

await Test("38. No skills with a task that requires none is assignable", async () =>
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "Alice"));
    s.Tasks.Add(TaskOf(1));

    var r = await Solve(s);

    ExpectEmployee(r, 1, 1);
});

await Test("39. No skills with a task requiring a skill is impossible", async () =>
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "Alice"));
    s.Skills.Add(SkillOf(1, "Analysis"));
    s.Tasks.Add(TaskOf(1));
    Require(s, 1, 1, 1);

    var r = await Solve(s);

    ExpectUnassigned(r, 1);
    ExpectReason(r, 1, 1, "missing_skill");
});

await Test("40. Fractional quarter-hour task fits", async () =>
{
    var s = OneEmployee();
    s.Tasks.Add(TaskOf(
        1,
        hours: 0.25m,
        deadline: start));

    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectEmployee(r, 1, 1);
});

await Test("41. Fractional task just above capacity is rejected", async () =>
{
    var s = OneEmployee();
    s.Tasks.Add(TaskOf(
        1,
        hours: 8.01m,
        deadline: start));

    Require(s, 1, 1, 5);

    var r = await Solve(s);

    ExpectUnassigned(r, 1);
});

//
// 12. Many-task allocation
//

await Test("42. Five tasks fit across two employees", async () =>
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "Alice"));
    s.Employees.Add(EmployeeOf(2, "Bob"));
    s.Skills.Add(SkillOf(1, "Analysis"));
    AddSkill(s, 1, 1, 5);
    AddSkill(s, 2, 1, 5);

    for (var i = 1; i <= 5; i++)
    {
        s.Tasks.Add(TaskOf(
            i,
            hours: 8,
            priority: Priority.Normal,
            deadline: end));

        Require(s, i, 1, 5);
    }

    var r = await Solve(s);

    Check(
        r.Decisions.Count == 5,
        "Expected five task decisions");

    Check(
        r.Decisions.Count(x => x.Employee != null) == 5,
        "All five tasks should fit into 80 total employee-hours");
});

await Test("43. Eleven full-day tasks exceed two employees over five days", async () =>
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "Alice"));
    s.Employees.Add(EmployeeOf(2, "Bob"));
    s.Skills.Add(SkillOf(1, "Analysis"));
    AddSkill(s, 1, 1, 5);
    AddSkill(s, 2, 1, 5);

    for (var i = 1; i <= 11; i++)
    {
        s.Tasks.Add(TaskOf(
            i,
            hours: 8,
            priority: Priority.Normal,
            deadline: end));

        Require(s, i, 1, 5);
    }

    var r = await Solve(s);

    Check(
        r.Decisions.Count == 11,
        "Expected eleven decisions");

    Check(
        r.Decisions.Count(x => x.Employee != null) == 10,
        "Exactly ten full-day tasks should fit into 80 employee-hours");
});

await Test("44. Ten full-day tasks exactly fill two employees", async () =>
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "Alice"));
    s.Employees.Add(EmployeeOf(2, "Bob"));
    s.Skills.Add(SkillOf(1, "Analysis"));
    AddSkill(s, 1, 1, 5);
    AddSkill(s, 2, 1, 5);

    for (var i = 1; i <= 10; i++)
    {
        s.Tasks.Add(TaskOf(
            i,
            hours: 8,
            priority: Priority.Normal,
            deadline: end));

        Require(s, i, 1, 5);
    }

    var r = await Solve(s);

    Check(
        r.Decisions.All(x => x.Employee != null),
        "All ten tasks should fit exactly");
});

//
// 13. Greedy allocation diagnostics
//

await Test("45. Rare skill should not be stolen by an earlier flexible task", async () =>
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "Specialist"));
    s.Employees.Add(EmployeeOf(2, "Generalist"));

    s.Skills.Add(SkillOf(1, "Special"));
    s.Skills.Add(SkillOf(2, "General"));

    AddSkill(s, 1, 1, 5);
    AddSkill(s, 1, 2, 5);
    AddSkill(s, 2, 2, 5);

    /*
     * Critical task requires the rare Special skill.
     * Normal task can use either employee.
     */
    s.Tasks.Add(TaskOf(
        1,
        hours: 8,
        priority: Priority.Critical,
        deadline: start));

    s.Tasks.Add(TaskOf(
        2,
        hours: 8,
        priority: Priority.Normal,
        deadline: start));

    Require(s, 1, 1, 5);
    Require(s, 2, 2, 5);

    var r = await Solve(s);

    ExpectEmployee(r, 1, 1);
    ExpectEmployee(r, 2, 2);
});

await Test("46. Two identical candidates should still yield a deterministic result", async () =>
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "Alice"));
    s.Employees.Add(EmployeeOf(2, "Bob"));
    s.Skills.Add(SkillOf(1, "Analysis"));
    AddSkill(s, 1, 1, 5);
    AddSkill(s, 2, 1, 5);

    s.Tasks.Add(TaskOf(1, hours: 8, deadline: end));
    Require(s, 1, 1, 5);

    var r1 = await Solve(s);
    var r2 = await Solve(s);

    Check(
        DecisionOf(r1, 1).Employee == DecisionOf(r2, 1).Employee,
        "Identical input produced different employee selections");
});

await Test("47. Lower-priority task can use a different employee after high-priority task", async () =>
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "A"));
    s.Employees.Add(EmployeeOf(2, "B"));
    s.Skills.Add(SkillOf(1, "Analysis"));
    AddSkill(s, 1, 1, 5);
    AddSkill(s, 2, 1, 5);

    s.Tasks.Add(TaskOf(
        1,
        hours: 8,
        priority: Priority.Critical,
        deadline: start));

    s.Tasks.Add(TaskOf(
        2,
        hours: 8,
        priority: Priority.Low,
        deadline: start));

    Require(s, 1, 1, 5);
    Require(s, 2, 1, 5);

    var r = await Solve(s);

    Check(
        r.Decisions.Count(x => x.Employee != null) == 2,
        "Both tasks should be assigned");
});

//
// 14. Plan boundaries and isolation
//

await Test("48. Task outside selected plan is not a Prolog decision", async () =>
{
    var s = EmptySnapshot();
    s.Employees.Add(EmployeeOf(1, "Alice"));
    s.Skills.Add(SkillOf(1, "Analysis"));
    AddSkill(s, 1, 1, 5);

    s.Tasks.Add(TaskOf(1));
    s.Tasks.Add(new()
    {
        Id = 2,
        WorkPlanId = 2,
        Title = "Other plan",
        AvailableFrom = start,
        Deadline = end,
        EstimatedHours = 8
    });

    Require(s, 1, 1, 5);

    var r = await Solve(s);

    Check(
        r.Decisions.Count == 1 &&
        r.Decisions[0].Task == 1,
        "Tasks from another plan leaked into Prolog decisions");
});

await Test("49. Generated facts contain one employee predicate per employee", () =>
{
    var s = OneEmployee();
    s.Employees.Add(EmployeeOf(2, "Bob"));
    s.Tasks.Add(TaskOf(1));
    Require(s, 1, 1, 5);

    var text = new PrologDataBuilder().Build(s, 1);

    var employeeLines = text
        .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
        .Count(x => x.StartsWith("employee("));

    Check(
        employeeLines == 2,
        $"Expected 2 employee facts, got {employeeLines}");

    return Task.CompletedTask;
});

await Test("50. Generated facts contain employee skill facts", () =>
{
    var s = OneEmployee(skillLevel: 4);
    s.Tasks.Add(TaskOf(1));
    Require(s, 1, 1, 4);

    var text = new PrologDataBuilder().Build(s, 1);

    Check(
        text.Contains("employee_skill(1,1,4)."),
        "employee_skill fact was not generated");

    return Task.CompletedTask;
});

await Test("51. Generated facts contain task requirement facts", () =>
{
    var s = OneEmployee();
    s.Tasks.Add(TaskOf(1));
    Require(s, 1, 1, 5);

    var text = new PrologDataBuilder().Build(s, 1);

    Check(
        text.Contains("task_skill(1,1,5)."),
        "task_skill fact was not generated");

    return Task.CompletedTask;
});

await Test("52. Generated facts contain task capacity", () =>
{
    var s = OneEmployee();
    s.Tasks.Add(TaskOf(
        1,
        hours: 8,
        deadline: start));

    Require(s, 1, 1, 5);

    var text = new PrologDataBuilder().Build(s, 1);

    Check(
        text.Contains("task_capacity(1,1,800)."),
        "Expected 8-hour task capacity represented as 800 units");

    return Task.CompletedTask;
});

//
// 16. Large mixed scenario
//

await Test("53. Large mixed scenario has explainable results", async () =>
{
    var s = EmptySnapshot();

    for (var i = 1; i <= 8; i++)
    {
        s.Employees.Add(
            EmployeeOf(
                i,
                $"Employee {i}",
                hours: i == 8 ? 4 : 8,
                active: i != 7));
    }

    s.Skills.Add(SkillOf(1, "Analysis"));
    s.Skills.Add(SkillOf(2, "Planning"));
    s.Skills.Add(SkillOf(3, "Testing"));

    AddSkill(s, 1, 1, 5);
    AddSkill(s, 1, 2, 4);

    AddSkill(s, 2, 1, 4);
    AddSkill(s, 2, 2, 5);

    AddSkill(s, 3, 1, 3);
    AddSkill(s, 3, 3, 5);

    AddSkill(s, 4, 2, 5);
    AddSkill(s, 4, 3, 4);

    AddSkill(s, 5, 1, 5);
    AddSkill(s, 5, 3, 5);

    AddSkill(s, 6, 2, 4);
    AddSkill(s, 6, 3, 5);

    AddSkill(s, 7, 1, 5); // inactive
    AddSkill(s, 8, 1, 5);

    for (var i = 1; i <= 20; i++)
    {
        var priority =
            i % 7 == 0 ? Priority.Critical :
            i % 5 == 0 ? Priority.High :
            i % 3 == 0 ? Priority.Normal :
            Priority.Low;

        var task = TaskOf(
            i,
            hours: i % 4 == 0 ? 4 : 8,
            priority: priority,
            availableFrom: start.AddDays(i % 3),
            deadline: end);

        s.Tasks.Add(task);

        if (i % 3 == 0)
        {
            Require(s, i, 2, 4);
        }
        else if (i % 3 == 1)
        {
            Require(s, i, 1, 4);
        }
        else
        {
            Require(s, i, 3, 4);
        }
    }

    /*
     * Existing workload on several employees.
     */
    s.Tasks.Add(new()
    {
        Id = 100,
        WorkPlanId = 99,
        Title = "Existing 1",
        AvailableFrom = start,
        Deadline = end,
        EstimatedHours = 24,
        Status = TaskState.InProgress
    });

    s.Tasks.Add(new()
    {
        Id = 101,
        WorkPlanId = 99,
        Title = "Existing 2",
        AvailableFrom = start,
        Deadline = end,
        EstimatedHours = 16,
        Status = TaskState.InProgress
    });

    Assign(s, 100, 100, 1, 24, start, end);
    Assign(s, 101, 101, 2, 16, start, end);

    var r = await Solve(s);

    Check(
        r.Decisions.Count == 20,
        $"Expected 20 decisions, got {r.Decisions.Count}");

    foreach (var d in r.Decisions)
    {
        Check(
            d.Employee != null ||
            d.Rejections.Count == 8,
            $"Task {d.Task}: unassigned result does not explain all employees");

        if (d.Employee != null)
        {
            Check(
                d.Reasons.Count > 0,
                $"Task {d.Task}: assigned result has no explanation");
        }
    }
});

await Test("54. Stress scenario with many tasks does not crash Prolog", async () =>
{
    var s = EmptySnapshot();

    for (var i = 1; i <= 20; i++)
    {
        s.Employees.Add(EmployeeOf(i, $"E{i}"));
        s.Skills.Add(SkillOf(i, $"Skill{i}"));
        AddSkill(s, i, i, 5);
    }

    for (var i = 1; i <= 100; i++)
    {
        s.Tasks.Add(TaskOf(
            i,
            hours: 1,
            priority: i % 10 == 0 ? Priority.Critical : Priority.Normal,
            deadline: end));

        var skill = ((i - 1) % 20) + 1;
        Require(s, i, skill, 3);
    }

    var r = await Solve(s);

    Check(
        r.Decisions.Count == 100,
        $"Expected 100 decisions, got {r.Decisions.Count}");
});

//
// Summary
//

Console.WriteLine();
Console.WriteLine("========================================");
Console.WriteLine("DIAGNOSTIC TEST SUMMARY");
Console.WriteLine("========================================");
Console.WriteLine($"PASS: {passed}");
Console.WriteLine($"FAIL: {failures}");
Console.WriteLine();

if (failures > 0)
{
    Console.WriteLine("FAILURES ABOVE ARE THE IMPORTANT PART.");
    Console.WriteLine("Tests marked DIAGNOSTIC are designed to reveal");
    Console.WriteLine("limitations of the simplified allocation algorithm.");
}

return failures == 0 ? 0 : 1;
