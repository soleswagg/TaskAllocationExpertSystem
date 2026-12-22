param([string]$Executable = (Join-Path $PSScriptRoot '..\..\TaskAllocationExpertSystem-Windows\TaskAllocationExpertSystem.Wpf.exe'))
$ErrorActionPreference = 'Stop'
$process = Start-Process -FilePath (Resolve-Path $Executable) -PassThru
try {
 Start-Sleep -Seconds 5
 $process.Refresh()
 if ($process.HasExited) { throw 'Приложение завершилось при запуске.' }
 if ($process.MainWindowHandle -eq 0) { throw 'Главное окно не обнаружено.' }
 Write-Host "PASS: главное окно открыто: $($process.MainWindowTitle)"
} finally {
 if (-not $process.HasExited) { $null = $process.CloseMainWindow() }
}
