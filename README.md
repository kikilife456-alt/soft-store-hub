# Soft Store Hub

Open-source FiveM server launcher for Windows.

Soft Store Hub is a lightweight Windows launcher for saved FiveM servers. It provides server cards, server metadata, logo caching, Build/Pure/Pool preparation, automatic FiveM update recovery, and a controlled way to close running FiveM processes before joining another server.

This repository contains the source code and build assets. Compiled executables and personal server data are intentionally excluded.

## Features

- Add and save FiveM IP addresses, join codes, and web-connect URLs.
- Fetch server name, player count, Build, Pure Mode, Pool Sizes, and logos.
- Cache user data per Windows account under `%APPDATA%\Soft Stores Hub`.
- Start FiveM with the server-specific Build/Pure/Pool settings when available.
- Detect an invalid FiveM client version and attempt the normal FiveM update flow before retrying once.
- Wait for a previous FiveM process to finish closing before sending a new join command.
- Confirm before closing all FiveM processes from the launcher.
- Validate update packages with HTTPS and SHA-256 before installing them.

## Requirements

- Windows 10 or newer.
- .NET Framework 4.x developer tools with `csc.exe`.
- FiveM installed in the standard per-user location, or discoverable from a running FiveM process.

## Build from source

1. Install the .NET Framework Developer Pack or a Visual Studio installation that provides the .NET Framework C# compiler.
2. Open a normal Command Prompt in this folder.
3. Run:

   ```bat
   compile.bat
   ```

The script creates `SoftHub.exe`. Build output is ignored by Git and is not committed to the repository.

## First run and user data

On first launch the application creates its own configuration and server list under:

```text
%APPDATA%\Soft Stores Hub
```

The repository does not contain the original developer's server list, local settings, cached logos, or compiled binaries. Add your own server entries through the application.

## Project layout

- `Launcher.cs` - main form, FiveM launch flow, metadata/update handling.
- `UI/` - WinForms controls, theme, server cards, details panel, and dialogs.
- `compile.bat` - reproducible local build command.
- `app_icon.ico` and `app_logo.png` - application branding assets.

## Contributing

Pull requests and issue reports are welcome. Please include:

- Windows version and FiveM build.
- Steps to reproduce the issue.
- Relevant launcher status text or a redacted log excerpt.
- Confirmation that personal server IPs, tokens, and local paths have been removed.

Do not upload crash dumps, credentials, personal configuration files, or private server information without redacting them first.

## License

The project is released under the MIT License. See [LICENSE](LICENSE).

FiveM and related names are trademarks of their respective owners. This project is an independent community launcher and is not affiliated with or endorsed by Cfx.re or Rockstar Games.
