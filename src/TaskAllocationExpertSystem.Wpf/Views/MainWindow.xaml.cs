using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using TaskAllocationExpertSystem.Wpf.ViewModels;

namespace TaskAllocationExpertSystem.Wpf.Views;

public partial class MainWindow : Window
{
    readonly MainViewModel vm;

    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        this.vm = vm;
        DataContext = vm;
        vm.PropertyChanged += Changed;
        Columns();
    }

    void Changed(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(vm.SelectedSection))
            Columns();
    }

    void Columns()
    {
        Records.Columns.Clear();
        if (vm.SelectedSection == null) return;

        foreach (var property in Display.Fields(vm.SelectedSection.Type))
        {
            Records.Columns.Add(new DataGridTextColumn
            {
                Header = Display.Label(property),
                Binding = new Binding($"Values[{property.Name}]"),
                Width = new DataGridLength(property.Name == "Description" ? 260 : 160)
            });
        }
    }
}
