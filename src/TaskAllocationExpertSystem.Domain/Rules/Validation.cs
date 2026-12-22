using System.ComponentModel.DataAnnotations;
namespace TaskAllocationExpertSystem.Domain;
public static class Rules {
 public static bool IsOpen(WorkTask t)=>t.Status is TaskState.New or TaskState.Planned or TaskState.InProgress;
 public static void Validate(object value) {
  Validator.ValidateObject(value,new ValidationContext(value),true);
  if(value is WorkTask t && t.AvailableFrom>t.Deadline) throw new ValidationException("Дедлайн раньше даты начала.");
  if(value is WorkPlan longPlan && longPlan.EndDate.DayNumber-longPlan.StartDate.DayNumber>730) throw new ValidationException("Период плана не должен превышать 731 день.");
  if(value is WorkPlan p && p.StartDate>p.EndDate) throw new ValidationException("Конец плана раньше начала.");
  foreach(var prop in value.GetType().GetProperties()) {
   if(prop.PropertyType==typeof(string) && prop.GetCustomAttributes(typeof(RequiredAttribute),true).Length>0 && string.IsNullOrWhiteSpace((string?)prop.GetValue(value))) throw new ValidationException("Обязательное поле не заполнено.");
   if(prop.PropertyType==typeof(decimal) && prop.GetValue(value) is decimal number && decimal.Round(number,2)!=number) throw new ValidationException("Для часов допустимо не более двух знаков после запятой.");
   if(prop.PropertyType.IsEnum && !Enum.IsDefined(prop.PropertyType,prop.GetValue(value)!)) throw new ValidationException("Недопустимое значение перечисления.");
  }
 }
}
