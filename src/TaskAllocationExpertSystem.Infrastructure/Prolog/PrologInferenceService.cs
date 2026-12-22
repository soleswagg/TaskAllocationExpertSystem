using System.ComponentModel;
using System.Diagnostics;
using TaskAllocationExpertSystem.Application;
using TaskAllocationExpertSystem.Domain;

namespace TaskAllocationExpertSystem.Infrastructure.Prolog;

public class PrologInferenceService(
    Settings settings,
    PrologDataBuilder builder,
    PrologResultParser parser) : IPrologInferenceService
{
    public async Task<InferenceResult> InferAsync(
        Snapshot data,
        int planId,
        CancellationToken ct = default)
    {
        var temp = Path.Combine(
            Path.GetTempPath(),
            "task-allocation-" +
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(temp);

        try
        {
            var facts = Path.Combine(
                temp,
                "facts.pl");

            await File.WriteAllTextAsync(
                facts,
                builder.Build(data, planId),
                ct);

            var engine = Path.Combine(
                AppContext.BaseDirectory,
                "Prolog",
                "KnowledgeBase",
                "main.pl");

            if (!File.Exists(engine))
            {
                throw new FileNotFoundException(
                    "Не найдена база знаний Prolog.",
                    engine);
            }

            var executable =
                ResolvePrologExecutable(
                    settings.PrologPath);

            var info = new ProcessStartInfo
            {
                FileName = executable,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            info.ArgumentList.Add("-q");
            info.ArgumentList.Add("-f");
            info.ArgumentList.Add(engine);
            info.ArgumentList.Add("--");
            info.ArgumentList.Add(facts);

            using var process = new Process
            {
                StartInfo = info
            };

            try
            {
                process.Start();
            }
            catch (Win32Exception ex)
            {
                throw new InvalidOperationException(
                    "Не удалось запустить SWI-Prolog. " +
                    "Проверьте установку и путь к swipl.exe " +
                    "в настройках.",
                    ex);
            }

            var stdoutTask =
                process.StandardOutput.ReadToEndAsync(ct);

            var stderrTask =
                process.StandardError.ReadToEndAsync(ct);

            /*
             * В упрощённой версии нет
             * настраиваемых лимитов поиска.
             */
            using var timeout =
                CancellationTokenSource
                    .CreateLinkedTokenSource(ct);

            timeout.CancelAfter(
                TimeSpan.FromSeconds(30));

            try
            {
                await process.WaitForExitAsync(
                    timeout.Token);
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited)
                {
                    try
                    {
                        process.Kill(true);
                    }
                    catch
                    {
                        // Процесс уже мог завершиться.
                    }
                }

                if (ct.IsCancellationRequested)
                    throw;

                throw new InvalidOperationException(
                    "Расчёт Prolog превысил допустимое " +
                    "время выполнения.");
            }

            var stdout =
                await stdoutTask;

            var stderr =
                await stderrTask;

            if (process.ExitCode != 0)
            {
                var details =
                    string.IsNullOrWhiteSpace(stderr)
                        ? "SWI-Prolog завершился с ошибкой."
                        : stderr.Trim();

                throw new InvalidOperationException(
                    "Ошибка Prolog: " + details);
            }

            return parser.Parse(stdout);
        }
        finally
        {
            try
            {
                Directory.Delete(
                    temp,
                    true);
            }
            catch (IOException)
            {
                // Временные файлы не влияют
                // на результат расчёта.
            }
            catch (UnauthorizedAccessException)
            {
                // Аналогично.
            }
        }
    }

    private static string ResolvePrologExecutable(
        string configuredPath)
    {
        if (string.IsNullOrWhiteSpace(
                configuredPath))
        {
            throw new InvalidOperationException(
                "Не указан путь к SWI-Prolog. " +
                "Укажите путь к swipl.exe " +
                "в настройках.");
        }

        var value =
            configuredPath
                .Trim()
                .Trim('"');

        /*
         * Полный путь.
         */
        if (Path.IsPathRooted(value))
        {
            if (File.Exists(value))
                return value;

            throw new InvalidOperationException(
                "SWI-Prolog не найден по указанному пути:\n" +
                value);
        }

        /*
         * Имя программы, например swipl.
         */
        var fileName = value;

        if (OperatingSystem.IsWindows() &&
            !fileName.EndsWith(
                ".exe",
                StringComparison.OrdinalIgnoreCase))
        {
            fileName += ".exe";
        }

        var fromPath =
            FindOnPath(fileName);

        if (fromPath is not null)
            return fromPath;

        /*
         * Стандартные каталоги Windows.
         */
        if (OperatingSystem.IsWindows() &&
            (value.Equals(
                 "swipl",
                 StringComparison.OrdinalIgnoreCase) ||
             value.Equals(
                 "swipl.exe",
                 StringComparison.OrdinalIgnoreCase)))
        {
            var candidates = new[]
            {
                Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.ProgramFiles),
                    "swipl",
                    "bin",
                    "swipl.exe"),

                Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.ProgramFilesX86),
                    "swipl",
                    "bin",
                    "swipl.exe"),

                Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.LocalApplicationData),
                    "swipl",
                    "bin",
                    "swipl.exe")
            };

            foreach (var candidate in candidates)
            {
                if (File.Exists(candidate))
                    return candidate;
            }
        }

        throw new InvalidOperationException(
            $"Не удалось найти SWI-Prolog: \"{configuredPath}\".\n\n" +
            "Установите SWI-Prolog или укажите полный путь " +
            "к swipl.exe в настройках приложения.");
    }

    private static string? FindOnPath(
        string fileName)
    {
        var path =
            Environment.GetEnvironmentVariable(
                "PATH");

        if (string.IsNullOrWhiteSpace(path))
            return null;

        foreach (var directory in path.Split(
                     Path.PathSeparator,
                     StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate =
                    Path.Combine(
                        directory.Trim().Trim('"'),
                        fileName);

                if (File.Exists(candidate))
                    return candidate;
            }
            catch
            {
                // Некорректный элемент PATH
                // пропускаем.
            }
        }

        return null;
    }
}