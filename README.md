# Planner

Native Windows-App für die gemeinsame IT-Aufgabenplanung im Stil eines Notion-Aufgabenplaners.

## Funktionen

- Aufgaben mit Titel, Beschreibung, verantwortlicher Person, Priorität, Fälligkeit, Aufgabenart und Status
- Sortierung nach Fälligkeit, Priorität, Verantwortlichem, Aufgabenart, Status und Titel
- Filter nach Suche, Verantwortlichem, Priorität, Aufgabenart, Status, eigenen Aufgaben und überfälligen Aufgaben
- Datei- und Link-Anhänge pro Aufgabe
- Gemeinsame SQLite-Datenbank und gemeinsame Dateiablage in einem zentralen Windows-Ordner
- Teaminvitation über Windows-Benutzernamen; der erste Benutzer wird Administrator

## Technik

- .NET 8 und WPF
- Windows x64
- SQLite über `Microsoft.Data.Sqlite`
- Getrennter, testbarer .NET-Kern in `src/Planner.Core`

## Erste Einrichtung

1. Einen zentralen Ordner auf einem Windows-Dateiserver oder Netzwerklaufwerk bereitstellen, beispielsweise `\\server\freigabe\Planner`.
2. Allen Teammitgliedern Lese- und Schreibrechte auf diesem Ordner geben.
3. `Planner.exe` auf den Windows-Arbeitsplätzen starten.
4. Beim ersten Start den zentralen Ablageordner auswählen.
5. Über **Einstellungen / Team** weitere Windows-Benutzer einladen. Die Anmeldung erfolgt mit dem Windows-Benutzernamen, beispielsweise `DOMAIN\benutzer`.

Der Ordner enthält automatisch `planner.db` und den Unterordner `attachments`.

## Build und Tests

Voraussetzung ist das .NET 8 SDK.

```powershell
dotnet restore Planner.sln
dotnet build Planner.sln -c Release
dotnet run --project tests/Planner.Core.SmokeTests/Planner.Core.SmokeTests.csproj -c Release
```

## Windows-Executable erstellen

```powershell
.\build-windows.ps1
```

Alternativ:

```powershell
dotnet publish src/Planner/Planner.csproj -c Release -r win-x64 --self-contained true -o artifacts/planner-win-x64
```

Die selbstständige ausführbare Datei liegt anschließend in `artifacts/planner-win-x64/Planner.exe`. Ein vorheriges Installieren von .NET auf den Zielrechnern ist nicht erforderlich.

## Mehrbenutzerbetrieb

Alle Clients verwenden denselben zentralen Ordner. SQLite benötigt dabei eine zuverlässige Sperrung des Dateisystems; der Dateiserver und das SMB-Protokoll müssen diese unterstützen. Für einen großen Team-Kreis mit häufig gleichzeitigen Schreibzugriffen sollte die Datenhaltung auf eine zentrale SQL-Datenbank umgestellt werden.
