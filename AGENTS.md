# Working on GlassChat

## Preserve existing functionality first

GlassChat is a live Dalamud plugin used by FFXIV players. Treat existing behavior, saved settings and chat history as compatibility requirements. This guidance applies throughout the repository.

- Before editing, trace the affected behavior from its entry point to its visible result. Identify what the user wants changed and what must stay the same.
- Make the smallest change that solves the problem. Keep unrelated refactors, formatting, dependency upgrades and default changes out of the patch. Preserve existing local edits.
- Preserve inherited Chat 2 features alongside GlassChat additions. Check shared paths such as normal, minimised and pop-out chat before changing common code.
- If a change would unexpectedly remove a feature, discard data or break an integration, look for a compatible approach. Explain any unavoidable tradeoff and get agreement before introducing it.
- Never use a player's live database or settings for destructive tests. Use disposable copies or synthetic data. Keep private messages, names and tokens out of logs, fixtures and screenshots.

## Code map and invariants

Paths below are relative to GlassChat/ unless stated otherwise.

- **Plugin.cs** owns startup, framework updates, drawing and shutdown. Pair subscriptions with unsubscriptions and release resources on unload and partial startup failure. Ensure background work cannot access disposed objects.
- **GameFunctions/** handles native chat, keybinds and other FFXIV integration. Verify signatures and layouts against the targeted game and Dalamud versions when touching hooks. Preserve original game behavior outside the intended interception and restore native chat on unload.
- **MessageManager.cs**, **Message.cs**, **Chunk.cs** and **Code/** handle capture, message metadata, payloads and routing. Preserve the handoff from framework updates to the pending message worker. Keep game access on the appropriate thread and avoid blocking the frame loop. Check ordering, duplicates and dropped messages.
- **Configuration.cs**, **Util/ChatTwoImport.cs** and **MessageStore.cs** own settings, Chat 2 import and SQLite history. Preserve existing serialized keys, enum values and database records. Provide a migration and test upgrades from previous data when a format must change. Keep GlassChat-specific preferences intact during import.
- **Ui/ChatLog/** splits the chat window across partial classes. **Ui/Handler/** handles input and interactions. **Ui/GlassHost.cs** owns Glasswork rendering and theme caches. Keep ImGui and Glasswork calls on the draw thread, balance style and window stacks, and avoid repeated allocations in per-frame paths.
- **Ipc/**, **IpcManager.cs** and the repository's ipc.md describe plugin integrations. Preserve public channel names, signatures and payloads. Check behavior with optional integrations absent.
- **Http/** contains the optional web server and SvelteKit frontend. Preserve opt-in behavior, authentication and compatibility between server events and the browser client.

## Six Labors licence

ImageSharp 3.2.0 validates the licence at build time. The assembly name is `GlassChat` (case-sensitive). Players need no licence file.

- **Local builds** — Keep the issued file outside the checkout at `%USERPROFILE%\.licenses\SixLabors\sixlabors.lic`. The Windows user variable `SixLaborsLicenseFile` points to that file. If a shell or IDE predates the variable, restart it or refresh the shell with the check below.
- **Initial setup** — After saving the file, set the user variable once with `[Environment]::SetEnvironmentVariable('SixLaborsLicenseFile', "$env:USERPROFILE\.licenses\SixLabors\sixlabors.lic", 'User')`.
- **GitHub Actions** — Store the complete single line from the issued file in the repository Actions secret `SIXLABORS_LICENSE_KEY`, including everything before `Assembly:`. Paste it as issued, without added quotes or escaping. The Build step in `.github/workflows/release.yml` maps it to `SixLaborsLicenseKey`. On renewal, replace both the local file and the secret.
- Keep `sixlabors.lic` ignored. Never print the key, commit it, pass it on a command line or package it in `latest.zip`. If validation fails, check the file path, expiry and assembly name before changing dependencies.

## Build and verify

Run these commands from the repository root with .NET 10 and Dalamud reference assemblies available. The release workflow sets DALAMUD_HOME to the directory containing those assemblies.

```powershell
if (-not $env:SixLaborsLicenseFile) {
    $env:SixLaborsLicenseFile = [Environment]::GetEnvironmentVariable('SixLaborsLicenseFile', 'User')
}
if (-not $env:SixLaborsLicenseFile -or -not (Test-Path -LiteralPath $env:SixLaborsLicenseFile -PathType Leaf)) {
    throw 'Check SixLaborsLicenseFile and the local licence file.'
}
dotnet restore GlassChat.sln --locked-mode
dotnet build GlassChat.sln -c Release --no-restore
```

For frontend changes, run `npm ci`, `npm run check` and `npm run build` in GlassChat/Http/Frontend/. The plugin build extracts GlassChat/websiteBuild.zip. When shipping frontend changes, update that archive from the contents of build/ and verify the extracted Frontend/ layout and behavior.

### Dalamud dev testing

On the maintainer's machine, Dalamud loads **`C:\Github\GlassChat\GlassChat\bin\Release\GlassChat.dll`**. This is `GlassChat\bin\Release\GlassChat.dll` relative to the repository root. Debug builds, isolated test copies and the release ZIP do not update this path.

Before handing off a test build, confirm the Release build succeeded and the registered DLL matches its output. Keep the matching dependencies alongside it. A stale DLL can remain after a failed build. If changes are missing, check the dev plugin path in Dalamud or the latest scan in `%APPDATA%\XIVLauncher\dalamud.log`. Disable the regular installed copy before reloading the dev plugin to avoid loading both.

### Regression checks

There is currently no dedicated automated test project. For code changes, build and select relevant regression checks below. For documentation alone, verify paths, commands and the diff.

- **Lifecycle** — Load, unload and reload. Check native chat restoration, duplicate handlers and errors in the Dalamud log.
- **Chat** — Receive messages, switch tabs, check filters, unread counts, timestamps and clickable payloads. Verify channel selection and tell targeting. Use a controlled recipient for any authorised send test.
- **UI** — Minimise and expand, receive messages while minimised, and check for window movement. Test resizing, dragging, text selection, Ctrl+C, scrolling, theme changes and pop-outs. Check screenshot mode still hides names.
- **Persistence** — Check fresh defaults and an existing profile, restart, verify history and settings, and test Chat 2 import when affected.
- **Web and IPC** — Check disabled and enabled states, authentication, live message delivery, reconnects and affected integrations.

Review the final diff. Report what changed, what was verified and what still needs in-game testing. A successful build alone cannot confirm runtime behavior.

## Releases

Keep version bumps, tags and publishing separate from routine changes unless requested. Follow README.md and .github/workflows/release.yml at the repository root. A matching v-prefixed version tag triggers publication and updates pluginmaster.json on main.
