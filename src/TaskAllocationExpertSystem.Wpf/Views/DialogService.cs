using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using TaskAllocationExpertSystem.Application;
using TaskAllocationExpertSystem.Domain;
using TaskAllocationExpertSystem.Wpf.ViewModels;

namespace TaskAllocationExpertSystem.Wpf.Views;

public class DialogService
{
    Window Owner => System.Windows.Application.Current.MainWindow;

    public object? Edit(object value, Snapshot data, string title)
    {
        var clone = JsonSerializer.Deserialize(
            JsonSerializer.Serialize(value, value.GetType()),
            value.GetType())!;

        var dialog = new EntityEditor(clone, data, title)
        {
            Owner = Owner
        };

        return dialog.ShowDialog() == true ? dialog.Value : null;
    }

    public bool Confirm(string text) =>
        MessageBox.Show(
            Owner,
            text,
            "Подтверждение",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question) == MessageBoxResult.Yes;

    public void Error(Exception ex)
    {
        TaskAllocationExpertSystem.Infrastructure.AppLog.Write(
            "Operation failed: " + ex.GetType().Name);

        var message = ex switch
        {
            Npgsql.NpgsqlException =>
                "Нет соединения с PostgreSQL. Проверьте службу, адрес, имя базы и учётные данные.",

            Microsoft.EntityFrameworkCore.DbUpdateException =>
                "Не удалось сохранить запись. Проверьте заполнение полей и связи между записями.",

            _ => ex.Message
        };

        MessageBox.Show(
            Owner,
            message,
            "Операция не выполнена",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    public bool Configure(Settings settings)
    {
        var dialog = new Window
        {
            Title = "Настройки подключения",
            Width = 620,
            Height = 300,
            Owner = Owner,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        var panel = new StackPanel
        {
            Margin = new Thickness(24)
        };

        dialog.Content = panel;

        TextBox Field(string label, string value)
        {
            panel.Children.Add(new TextBlock
            {
                Text = label
            });

            var box = new TextBox
            {
                Text = value,
                Margin = new Thickness(0, 4, 0, 14)
            };

            panel.Children.Add(box);

            return box;
        }

        var connection = Field(
            "Строка подключения PostgreSQL",
            settings.ConnectionString);

        var prolog = Field(
            "Путь к SWI-Prolog",
            settings.PrologPath);

        var save = new Button
        {
            Content = "Сохранить",
            IsDefault = true
        };

        panel.Children.Add(save);

        save.Click += (_, _) =>
        {
            try
            {
                if (string.IsNullOrWhiteSpace(connection.Text))
                    throw new InvalidOperationException(
                        "Укажите строку подключения PostgreSQL.");

                if (string.IsNullOrWhiteSpace(prolog.Text))
                    throw new InvalidOperationException(
                        "Укажите путь к SWI-Prolog.");

                _ = new Npgsql.NpgsqlConnectionStringBuilder(
                    connection.Text);

                settings.ConnectionString = connection.Text.Trim();
                settings.PrologPath = prolog.Text.Trim();

                var directory = Path.GetDirectoryName(App.SettingsPath);

                if (!string.IsNullOrWhiteSpace(directory))
                    Directory.CreateDirectory(directory);

                File.WriteAllText(
                    App.SettingsPath,
                    JsonSerializer.Serialize(
                        settings,
                        new JsonSerializerOptions
                        {
                            WriteIndented = true
                        }));

                dialog.DialogResult = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    dialog,
                    ex.Message,
                    "Проверьте настройки",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        };

        return dialog.ShowDialog() == true;
    }
}