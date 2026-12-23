param(
    [string]$OutputDirectory = "artifacts/planner-win-x64"
)

$ErrorActionPreference = "Stop"

dotnet restore Planner.sln
dotnet build Planner.sln -c Release --no-restore
dotnet run --project tests/Planner.Core.SmokeTests/Planner.Core.SmokeTests.csproj -c Release --no-build
dotnet restore src/Planner/Planner.csproj -r win-x64
dotnet publish src/Planner/Planner.csproj -c Release -r win-x64 --self-contained true --no-restore -o $OutputDirectory

Write-Host "Windows-Executable: $OutputDirectory/Planner.exe"
