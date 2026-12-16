# Persian Layout Fix (Windows)

A tiny tray app that converts selected text between Persian and English keyboard layouts.
Right now it is Windows-only. The browser extension and KDE/Linux widget live in the
separate [persian-layout-fix](https://github.com/Ebaharloo/persian-layout-fix) repo. This Windows
repo used to be named `PersianLayoutFix`; it was renamed to `persian-layout-fix-windows` so the
platform is clear.

## What it does

Select text in Notepad, Word, a browser field, etc., then press the hotkey
(default **Alt+Shift+P**). The text is converted and typed back.

- **Auto direction:** Persian text becomes English, otherwise English becomes Persian.
- **Forced direction:** right-click the tray icon and pick a direction, then press the hotkey
  within 2 seconds.
- **Clipboard untouched:** the normal path reads the selection directly and types the result
  back. Your clipboard is not changed.

## Install

Download `PersianLayoutFix-Setup.zip` from the latest release, extract it, and run
`Setup.cmd`. Or build it yourself:

```cmd
dotnet build PersianLayoutFix.csproj -c Release
```

## Settings

Right-click the tray icon for Settings:

- Hotkey modifiers and key.
- **Beep on success / error** (on by default).
- **Clipboard fallback** (off by default): turn this on only for apps that block direct
  selection reading. It copies, converts, pastes, then restores your clipboard.

Run the app as Administrator if Windows blocks simulated keystrokes in an admin app.

## Tests

```cmd
dotnet run --project tests/ConverterTests/ConverterTests.csproj
```

Checks mapping, direction and speed (200,000 characters convert in a few milliseconds).

## License

MIT. See [LICENSE.txt](LICENSE.txt).
