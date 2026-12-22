using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
namespace TaskAllocationExpertSystem.Wpf.ViewModels;
public class Observable:INotifyPropertyChanged {
 public event PropertyChangedEventHandler? PropertyChanged;
 protected void Changed([CallerMemberName]string? name=null)=>PropertyChanged?.Invoke(this,new(name));
 protected bool Set<T>(ref T field,T value,[CallerMemberName]string? name=null){if(EqualityComparer<T>.Default.Equals(field,value))return false;field=value;Changed(name);return true;}
}
public class Command(Func<Task> execute,Func<bool>? can=null):ICommand {
 public event EventHandler? CanExecuteChanged {add=>CommandManager.RequerySuggested+=value;remove=>CommandManager.RequerySuggested-=value;}
 public bool CanExecute(object? parameter)=>can?.Invoke()??true;
 public async void Execute(object? parameter)=>await execute();
}
