# InfoKiosk

A Windows desktop kiosk application for news, weather, sports scores, and calendar information.

## Requirements

- Windows 10 or later
- Visual Studio 2022/2026 with the .NET desktop development workload, or the .NET 10 SDK
- Microsoft Edge WebView2 Runtime (normally installed with Windows/Edge)

## Build and run

1. Clone this repository.
2. Open `WidgetPoC\WidgetPoC.slnx` in Visual Studio.
3. Restore NuGet packages, then build and run the `WidgetPoC` project.

From PowerShell, you can also build and test with:

```powershell
dotnet build .\WidgetPoC\WidgetPoC.csproj
dotnet test .\WidgetPoC\WidgetPoC.Tests\WidgetPoC.Tests.csproj
```

The app runs on Windows and targets `net10.0-windows`.

## Local settings

The app works with built-in defaults. To customize it, copy `WidgetPoC\appsettings.example.json` to `WidgetPoC\appsettings.json` and change the settings for your machine, including the display index, favorite teams, and weather location. Local settings and saved preferences are intentionally ignored by Git; do not commit personal settings or credentials.

## Project layout

- `WidgetPoC\` — WPF application and assets
- `WidgetPoC\WidgetPoC.Tests\` — xUnit test project
- `WidgetPoC\WidgetPoC.slnx` — solution
