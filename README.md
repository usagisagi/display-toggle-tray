# DisplayToggleTray

**English** | [日本語](README.ja.md) | [简体中文](README.zh-CN.md)

![Icon](icon.png)

A tiny Windows tray app to enable / disable individual extended displays
from a right-click menu. No administrator rights required.
Each display in the menu has a sequential number (1. 2. 3. ...). The number
is fixed per display and does not change when other displays are toggled.

## Usage

1. Launch the app and an icon appears in the notification area
   (there is no window).
2. Right-click the icon to list the connected displays by name.
   Checked items are the currently active displays.
3. Click an item to enable / disable that display only.
4. Double-click the icon to enable all displays (this restores the last
   saved extended-desktop topology).
5. Choose `Exit` from the menu to quit.

The last remaining active display cannot be disabled, so the screen can
never go completely blank by accident.

## About the SmartScreen warning

This app is not code-signed, so Windows may show "Windows protected your PC"
(Microsoft Defender SmartScreen) the first time you run a downloaded exe.
In that case, choose "More info" → "Run anyway".
You can also remove the warning by checking "Unblock" in the file's
Properties, or by running `Unblock-File` in PowerShell
(needed only once per version).

## Build

Requires the .NET 8 SDK (Windows).

```powershell
cd src
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
```

The output is `src/bin/Release/net8.0-windows/win-x64/publish/DisplayToggleTray.exe`.
To start it with Windows, place a shortcut to the exe in the
`shell:startup` folder.

## How it works

It uses the Windows CCD API (`QueryDisplayConfig` / `SetDisplayConfig`
in user32.dll).

- **Disable**: the target display's paths are removed from the currently
  active paths, and the rest is re-applied with
  `SDC_USE_SUPPLIED_DISPLAY_CONFIG`.
- **Enable**: `QDC_ALL_PATHS` also returns combinations that do not
  physically exist, so each candidate path is first checked with
  `SDC_VALIDATE` and only a candidate that validates is applied.
  If no candidate validates, `SDC_TOPOLOGY_EXTEND` restores the last
  saved extended topology.
- Applied configurations are saved with `SDC_SAVE_TO_DATABASE`.
  A combination Windows has never seen can fail with
  `ERROR_GEN_FAILURE (31)`; enabling that combination once in Windows
  display settings saves it, after which toggling works.

> Note: on Windows 11 24H2, NirSoft MultiMonitorTool's `/enable` and
> `/disable` commands have been reported to stop working. That is why
> this app talks to the CCD API directly.

## Known limitations

- Clone (mirrored) topologies are not supported. Extended desktops only.
- The enable fallback (`SDC_TOPOLOGY_EXTEND`) restores the whole saved
  topology, not just the target display. If several displays were
  disabled individually, enabling one of them this way returns to the
  configuration as it was when it was saved.
- Display names come from the EDID friendly name. If a name cannot be
  obtained, `Display <id>` is shown instead.

## License

MIT License. See [LICENSE](LICENSE).
