# Installing Desk Pet

Written so that a person or an AI agent can follow it from top to bottom. Run every command in Windows PowerShell
from the folder that contains this file.

## Notes for AI agents

- **Ask before step 3.** It edits the user's personal Claude Code settings and adds a Copilot hook file. Show them the
  preview from step 2 first. If the user already told you to install *and* connect the hooks, that is the go-ahead.
- Don't edit the hook files by hand. `pet-notify.exe` merges, updates and removes only its own entries.
- Don't move or click the user's mouse to test. The commands in step 4 are enough.
- Stop and report if a check fails. Don't delete or replace a settings file to get past an error.

## 1. Check the requirements

- Windows 10 or 11, 64-bit
- .NET SDK, version 9 or later. The pet runs on the newest .NET installed. Prefer version 10: Microsoft no longer sends
  security updates for 9.

```powershell
dotnet --list-sdks
```

A line starting with `9.` or a higher number must be listed. If not, install it (ask the user first), then open a new terminal:

```powershell
winget install Microsoft.DotNet.SDK.10
```

Node.js is needed only to redraw the bundled characters.

## 2. Install the app

This builds the app, copies it to `%USERPROFILE%\.deskpet\app` and starts it. No hooks are touched.

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

Expected last line: `Desk Pet is running from ...`. The pet is **hidden until a chat starts**; only its tray icon shows.

Preview the hook changes. This changes nothing:

```powershell
& "$env:USERPROFILE\.deskpet\app\pet-notify.exe" preview-hooks
```

## 3. Connect the hooks

```powershell
& "$env:USERPROFILE\.deskpet\app\pet-notify.exe" install-hooks
```

| Tool | File | What happens |
|---|---|---|
| Claude Code | `%USERPROFILE%\.claude\settings.json` | Backed up beside the original, then the pet's hooks are merged in |
| Copilot | `%USERPROFILE%\.copilot\hooks\deskpet.json` | Created; used by the **Copilot** session type in VS Code, not **Local** |

It is safe to run again: old entries are replaced, never duplicated. Chats that are already open may need restarting.

Clearing the pet when a reply is stopped by hand needs Claude Code 2.1.335 or later. Older versions show a notice that the
`Interrupt` hook was ignored; everything else works. `claude update` updates the terminal command, while the VS Code
extension and the Claude app update themselves.

## 4. Check that it works

```powershell
Get-Process DeskPet | Select-Object Id, Path
```

```powershell
& "$env:USERPROFILE\.deskpet\app\pet-notify.exe" needs-input --source test --session check
```

The pet appears, waves, and says "Test needs you in ...". Clear it again:

```powershell
& "$env:USERPROFILE\.deskpet\app\pet-notify.exe" cancelled --source test --session check
```

See which app a click would open for commands run from here:

```powershell
& "$env:USERPROFILE\.deskpet\app\pet-notify.exe" where
```

Finally, ask the user to send a short prompt in a new Claude Code or Copilot chat. The pet should appear, then
celebrate when the reply finishes.

## 5. Configure (optional)

The user can right-click the pet or its tray icon. An agent can edit `%USERPROFILE%\.deskpet\settings.json` instead.
Quit the pet first (it saves its own copy), edit, then start it again:

```powershell
Stop-Process -Name DeskPet
```

```powershell
Start-Process "$env:USERPROFILE\.deskpet\app\DeskPet.exe"
```

| Setting | Values | Default |
|---|---|---|
| `Character` | `"pip"`, `"grey-wizard"`, or a folder name in `%USERPROFILE%\.deskpet\characters` | `"pip"` |
| `Size` | `2` small, `3` medium, `4` large | `3` |
| `FollowCursor` | `true` follows the cursor, `false` stays where it was dragged | `false` |
| `ShowWhenIdle` | `true` keeps it visible between chats | `false` |
| `HideFromCapture` | `true` leaves it out of screenshots, recordings and screen shares (Windows 10 version 2004 or later) | `true` |
| `Muted` | `true` turns the sounds off | `false` |
| `X`, `Y` | Where its feet stand, in screen pixels; `null` for the bottom right of the main screen | `null` |

If the file doesn't exist yet, create it with only the settings you need, for example
`{ "Character": "grey-wizard", "FollowCursor": true }`.

Starting with Windows is a switch in the pet's menu. To make your own character, see [CREATING-PETS.md](CREATING-PETS.md).

## Connect another tool

Any tool that can run a command can drive the pet:

```powershell
& "$env:USERPROFILE\.deskpet\app\pet-notify.exe" finished --source build --session nightly --cwd C:\code\my-app
```

Events: `working`, `needs-input`, `finished`, `failed`, `cancelled`. For a tool that sends hook JSON on stdin with
`session_id` (or `sessionId`) and `cwd`, add `--hook --source NAME` and leave out `--session` and `--cwd`.

## Update

Get the new source and repeat step 2. Settings, characters and hooks are kept.

## Uninstall

Removes the hooks and the app, but keeps your characters and settings in `%USERPROFILE%\.deskpet`:

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1 -Uninstall
```

## Troubleshooting

| Problem | What to do |
|---|---|
| Nothing appears after installing | Normal: it hides until a chat starts. Run the `needs-input` check in step 4 |
| "The pet isn't running" | Start `%USERPROFILE%\.deskpet\app\DeskPet.exe` |
| The check works but chats don't trigger it | Start a new chat. For Copilot, choose **Copilot** as the session type. Check that hooks aren't turned off by an organization policy |
| It never appears, even for the check | It may be snoozed: right-click the tray icon and choose **Wake up now** |
| "Hooks not changed" | The Claude settings file isn't plain JSON (a comment or trailing comma, for example). Nothing was written. Show the user the message |
| It is missing from a screenshot | Intended. Right-click it and turn off **Hide from screenshots and sharing** |
| It keeps "working" after a reply was stopped | Copilot doesn't report stopped replies. Right-click the pet and choose **Dismiss chat**; otherwise it clears after 15 minutes. For Claude Code, repeat step 3 and check its version |
| A click says it can't find the window | The app that ran the chat was closed, or is hidden in the tray |
| The build says a file is in use | A hook was running at that moment. Run the installer again |
