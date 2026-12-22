$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
dotnet restore TaskAllocationExpertSystem.sln
if ($LASTEXITCODE -ne 0) { throw 'Не удалось загрузить зависимости.' }
dotnet build TaskAllocationExpertSystem.sln --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Ошибка сборки.' }
dotnet run --project src/TaskAllocationExpertSystem.Wpf --no-build
