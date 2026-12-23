# Planner

Windows-App für die gemeinsame IT-Aufgabenplanung.

## Technik

- .NET 8
- WPF
- Windows x64

## Entwicklung

Voraussetzung ist das .NET 8 SDK.

```powershell
dotnet restore Planner.sln
dotnet build Planner.sln
```

## Windows-Executable erstellen

```powershell
dotnet publish src/Planner/Planner.csproj -c Release -r win-x64 --self-contained true -o artifacts/planner-win-x64
```

Die ausführbare Datei liegt anschließend in `artifacts/planner-win-x64/Planner.exe`.

## Gemeinsame Ablage

Der zentrale Ablageordner wird als Windows-Netzwerkpfad konfiguriert, beispielsweise:

```text
\\server\freigabe\Planner
```

Alle Teammitglieder benötigen auf diesem Ordner die entsprechenden Lese- und Schreibrechte.
