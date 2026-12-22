using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using TaskAllocationExpertSystem.Application;
using TaskAllocationExpertSystem.Domain;
using TaskAllocationExpertSystem.Wpf.ViewModels;
namespace TaskAllocationExpertSystem.Wpf.Views;
public class EntityEditor:Window {
 public object Value {get;}
 readonly Dictionary<PropertyInfo,Control> controls=[];
 public EntityEditor(object value,Snapshot data,string title) {
  Value=value;Title=title;Width=620;Height=690;WindowStartupLocation=WindowStartupLocation.CenterOwner;
  var root=new DockPanel{Margin=new Thickness(24)};Content=root;
  var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(actions,Dock.Bottom);root.Children.Add(actions);
  var save=new Button{Content="Сохранить",IsDefault=true};save.Click+=Save;actions.Children.Add(save);var cancel=new Button{Content="Отмена",IsCancel=true};actions.Children.Add(cancel);
  var panel=new StackPanel();root.Children.Add(new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  foreach(var p in Display.Fields(value.GetType())) {
   panel.Children.Add(new TextBlock{Text=Display.Label(p)});Control control;var options=Display.Options(p,data);
   if(options!=null)control=new ComboBox{ItemsSource=options,SelectedValuePath="Key",SelectedValue=p.GetValue(value)};
   else if(p.PropertyType==typeof(bool))control=new CheckBox{IsChecked=(bool)p.GetValue(value)!,Margin=new Thickness(0,8,0,14)};
   else if(p.PropertyType==typeof(DateOnly))control=new DatePicker{SelectedDate=((DateOnly)p.GetValue(value)!).ToDateTime(TimeOnly.MinValue),Margin=new Thickness(0,8,0,14)};
   else control=new TextBox{Text=Convert.ToString(p.GetValue(value),CultureInfo.CurrentCulture),AcceptsReturn=p.Name=="Description",MinHeight=p.Name=="Description"?70:32};
   if(value is not Entity && p.Name.EndsWith("Id") && (int)(p.GetValue(value)??0)>0)control.IsEnabled=false;
   if(value is WeeklyHours wh && wh.EmployeeId>0 && p.Name=="Day")control.IsEnabled=false;
   if(value is AvailabilityOverride av && av.EmployeeId>0 && p.Name=="Date")control.IsEnabled=false;
   controls[p]=control;panel.Children.Add(control);
  }
 }
 void Save(object sender,RoutedEventArgs e) {
  try {
   foreach(var(p,c)in controls) {
    object? v=c switch {ComboBox combo=>combo.SelectedValue,CheckBox check=>check.IsChecked??false,DatePicker date=>date.SelectedDate is DateTime d?DateOnly.FromDateTime(d):throw new InvalidOperationException("Выберите дату."),TextBox text=>Convert.ChangeType(text.Text,p.PropertyType,CultureInfo.CurrentCulture),_=>null};
    if(v==null)throw new InvalidOperationException("Заполните поле: "+Display.Label(p));p.SetValue(Value,v);
   }
   Rules.Validate(Value);DialogResult=true;
  }catch(Exception ex){MessageBox.Show(this,ex.InnerException?.Message??ex.Message,"Проверьте данные");}
 }
}
