using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TaskAllocationExpertSystem.Domain;
namespace TaskAllocationExpertSystem.Infrastructure;
public class AppDbContext(DbContextOptions<AppDbContext> options):DbContext(options) {
 protected override void OnModelCreating(ModelBuilder b) {
  b.Entity<Employee>().ToTable("employees",t=>t.HasCheckConstraint("ck_employee_hours","daily_work_hours > 0 AND daily_work_hours <= 24"));
  b.Entity<SkillArea>().ToTable("skill_areas");b.Entity<SkillCategory>().ToTable("skill_categories");b.Entity<Skill>().ToTable("skills");
  b.Entity<EmployeeSkill>().ToTable("employee_skills",t=>t.HasCheckConstraint("ck_employee_skill","skill_level BETWEEN 1 AND 5")).HasKey(x=>new{x.EmployeeId,x.SkillId});
  b.Entity<TaskSkill>().ToTable("task_skills",t=>t.HasCheckConstraint("ck_task_skill","required_level BETWEEN 1 AND 5")).HasKey(x=>new{x.TaskId,x.SkillId});
  b.Entity<WorkPlan>().ToTable("work_plans",t=>t.HasCheckConstraint("ck_plan_dates","start_date <= end_date"));
  b.Entity<WorkTask>().ToTable("tasks",t=>{t.HasCheckConstraint("ck_task_hours","estimated_hours > 0");t.HasCheckConstraint("ck_task_dates","available_from <= deadline");});
  b.Entity<WeeklyHours>().ToTable("weekly_hours",t=>t.HasCheckConstraint("ck_weekly","hours BETWEEN 0 AND 24 AND day BETWEEN 0 AND 6")).HasKey(x=>new{x.EmployeeId,x.Day});
  b.Entity<AvailabilityOverride>().ToTable("availability_overrides",t=>t.HasCheckConstraint("ck_override","hours BETWEEN 0 AND 24")).HasKey(x=>new{x.EmployeeId,x.Date});
  b.Entity<TaskAssignment>().ToTable("task_assignments");b.Entity<TaskAssignment>().HasIndex(x=>x.TaskId).IsUnique();
  b.Entity<AssignmentDay>().ToTable("assignment_days",t=>t.HasCheckConstraint("ck_slot_hours","hours > 0")).HasKey(x=>new{x.AssignmentId,x.Date});
  b.Entity<TaskAssignment>().HasMany(x=>x.Days).WithOne().HasForeignKey(x=>x.AssignmentId).OnDelete(DeleteBehavior.Cascade);
  b.Entity<AssignmentRun>().ToTable("assignment_runs");
  b.Entity<AssignmentRunResult>().ToTable("assignment_run_results").HasKey(x=>new{x.RunId,x.TaskId});
  b.Entity<AssignmentRun>().HasMany(x=>x.Results).WithOne().HasForeignKey(x=>x.RunId).OnDelete(DeleteBehavior.Cascade);
  b.Entity<AuditEntry>().ToTable("audit_entries");
  b.Entity<SkillCategory>().HasOne<SkillArea>().WithMany().HasForeignKey(x=>x.AreaId).OnDelete(DeleteBehavior.Restrict);
  b.Entity<Skill>().HasOne<SkillCategory>().WithMany().HasForeignKey(x=>x.CategoryId).OnDelete(DeleteBehavior.Restrict);
  b.Entity<EmployeeSkill>().HasOne<Employee>().WithMany().HasForeignKey(x=>x.EmployeeId).OnDelete(DeleteBehavior.Cascade);
  b.Entity<EmployeeSkill>().HasOne<Skill>().WithMany().HasForeignKey(x=>x.SkillId).OnDelete(DeleteBehavior.Restrict);
  b.Entity<TaskSkill>().HasOne<WorkTask>().WithMany().HasForeignKey(x=>x.TaskId).OnDelete(DeleteBehavior.Cascade);
  b.Entity<TaskSkill>().HasOne<Skill>().WithMany().HasForeignKey(x=>x.SkillId).OnDelete(DeleteBehavior.Restrict);
  b.Entity<WeeklyHours>().HasOne<Employee>().WithMany().HasForeignKey(x=>x.EmployeeId).OnDelete(DeleteBehavior.Cascade);
  b.Entity<AvailabilityOverride>().HasOne<Employee>().WithMany().HasForeignKey(x=>x.EmployeeId).OnDelete(DeleteBehavior.Cascade);
  b.Entity<WorkTask>().HasOne<WorkPlan>().WithMany().HasForeignKey(x=>x.WorkPlanId).OnDelete(DeleteBehavior.Restrict);
  b.Entity<TaskAssignment>().HasOne<Employee>().WithMany().HasForeignKey(x=>x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
  b.Entity<TaskAssignment>().HasOne<WorkTask>().WithMany().HasForeignKey(x=>x.TaskId).OnDelete(DeleteBehavior.Cascade);
  b.Entity<AssignmentRun>().HasOne<WorkPlan>().WithMany().HasForeignKey(x=>x.WorkPlanId).OnDelete(DeleteBehavior.Cascade);
  // History deliberately stores task/employee ids without FKs, so deleting a task preserves old recommendations.
  b.Entity<Employee>().HasIndex(x=>x.FullName);b.Entity<SkillArea>().HasIndex(x=>x.Name).IsUnique();
  b.Entity<SkillCategory>().HasIndex(x=>new{x.AreaId,x.Name}).IsUnique();b.Entity<Skill>().HasIndex(x=>new{x.CategoryId,x.Name}).IsUnique();
  b.Entity<WorkTask>().HasIndex(x=>new{x.WorkPlanId,x.Status});b.Entity<TaskAssignment>().HasIndex(x=>x.EmployeeId);
  foreach(var type in b.Model.GetEntityTypes())foreach(var p in type.GetProperties()) {
   p.SetColumnName(System.Text.RegularExpressions.Regex.Replace(p.Name,"(?<!^)([A-Z])","_$1").ToLowerInvariant());
   if(p.ClrType==typeof(decimal)){p.SetPrecision(12);p.SetScale(2);}
  }
 }
}
public class DesignFactory:IDesignTimeDbContextFactory<AppDbContext> {
 public AppDbContext CreateDbContext(string[] args)=>new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Environment.GetEnvironmentVariable("TASKALLOCATION_CONNECTION")??"Host=localhost;Database=task_allocation;Username=task_app;Password=change_me").Options);
}
