param([Parameter(Mandatory=$true)][string]$ConnectionString)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$env:TASKALLOCATION_CONNECTION = $ConnectionString
try {
 dotnet tool restore
 if ($LASTEXITCODE -ne 0) { throw 'Не удалось восстановить dotnet-ef.' }
 dotnet ef database update --project src/TaskAllocationExpertSystem.Infrastructure
 if ($LASTEXITCODE -ne 0) { throw 'Не удалось применить миграции.' }
} finally { Remove-Item Env:TASKALLOCATION_CONNECTION -ErrorAction SilentlyContinue }
