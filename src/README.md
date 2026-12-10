# GetUp

Tiny WinUI 3 (unpackaged, modern Mica title bar) app that lists installed
packages WinGET can update, grouped into **Update Available** and **Up to
Date**, and can silently update everything with one click.

## Build

```powershell
cd src
dotnet publish -c Release
..\release\GetUp.exe
```

`release\` at the project root contains the framework-dependent build:
`GetUp.exe` plus its DLLs (~36 MB total, unpackaged — not single-file,
since WinUI 3's native components must sit next to the exe in this mode).
Neither runtime is bundled, so the target machine (Windows 10 1809+)
needs the .NET 8 runtime and the Windows App Runtime 2.x installed:

```powershell
winget install --id Microsoft.DotNet.DesktopRuntime.8
winget install --id Microsoft.WindowsAppRuntime.2
```

The settings live in `GetUp.csproj` (mirrored in
`Properties/PublishProfiles/win-x64-framework-dependent.pubxml`).

## How it works

- On startup it runs `winget list` and parses the table using the header
  line's column offsets, keeping packages whose source is `winget`.
- Packages with an "Available" version sit under **{n} Stale** and
  show `current ⭢ latest` (latest in accent color); the rest show just
  their version under **{n} Fresh**. Both lists are alphabetical.
  When nothing is stale the Stale section is hidden entirely and the
  Fresh header instead carries a **Check Now** button that re-runs the
  scan (spinner on the button itself while checking).
- **Update All** (right-aligned on the Stale header) upgrades stale
  packages one by one (`winget upgrade --id … --exact --silent --accept-package-agreements --accept-source-agreements`),
  with the button itself showing a spinner and an `Updating {%}` label,
  and a per-row spinner on the package currently being updated — then re-scans.
