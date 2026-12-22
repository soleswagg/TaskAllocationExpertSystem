using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using TaskAllocationExpertSystem.Application;
using TaskAllocationExpertSystem.Infrastructure;
using TaskAllocationExpertSystem.Infrastructure.Prolog;
using TaskAllocationExpertSystem.Wpf.ViewModels;
using TaskAllocationExpertSystem.Wpf.Views;
namespace TaskAllocationExpertSystem.Wpf;
public partial class App:System.Windows.Application {
 public static string SettingsPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TaskAllocationExpertSystem","appsettings.json");
 protected override void OnStartup(StartupEventArgs e) {
  base.OnStartup(e);AppLog.Write("Application startup");
  DispatcherUnhandledException+=(s,args)=>{AppLog.Write("Unhandled "+args.Exception.GetType().Name);MessageBox.Show("Ошибка приложения: "+args.Exception.Message,"Ошибка");args.Handled=true;};
  Settings settings;
  try {settings=JsonSerializer.Deserialize<Settings>(File.ReadAllText(File.Exists(SettingsPath)?SettingsPath:Path.Combine(AppContext.BaseDirectory,"appsettings.json")))??new();}catch(Exception){settings=new();}
  var services=new ServiceCollection();services.AddSingleton(settings);services.AddSingleton<IDataService,DataService>();services.AddSingleton<PrologDataBuilder>();services.AddSingleton<PrologResultParser>();services.AddSingleton<IPrologInferenceService,PrologInferenceService>();services.AddSingleton<IPlanningService,PlanningService>();services.AddSingleton<IExplanationService,ExplanationService>();services.AddSingleton<IProblemAnalysisService,ProblemAnalysisService>();services.AddSingleton<DialogService>();services.AddSingleton<MainViewModel>();services.AddSingleton<MainWindow>();
  var provider=services.BuildServiceProvider();var window=provider.GetRequiredService<MainWindow>();MainWindow=window;window.Show();
 }
}
