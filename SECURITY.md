# Security

## Reporting a problem

Please report it privately with **Security → Report a vulnerability** on this repository's GitHub page, not in a public
issue. Include the steps to reproduce it. Only the latest version is supported.

## What the app does and doesn't do

- **No network access and no telemetry.** Nothing leaves the computer.
- **No administrator rights.** It installs to `%USERPROFILE%\.deskpet` and changes only the current user's settings.
- **Chat content is dropped at the door.** AI tools send hooks a JSON description of each event, which can include prompts,
  replies and tool output. `pet-notify` keeps only the session ID, the folder and whether a subagent sent it. It adds the
  tool name and originating app, and stores nothing on disk.
- **Hooks never decide anything.** They print nothing and always succeed, so they can't approve, block or change what an AI
  tool does.
- **Local channel only.** The pet listens on a named pipe that only the same Windows user can open.
- **Settings are backed up before they change.** The backup beside `~/.claude/settings.json` holds everything the original
  does, including any keys you keep there. Delete it when you no longer need it.

## Pets from other people

A pet is data, never code. The app reads one small JSON file and PNG images from the pet's own folder. It refuses paths
that lead elsewhere (including network shares), other image formats, and oversized files. The drawing scripts in `tools`
*are* code, so read a script from someone else before you run it.

## What is out of scope

Programs already running as the same Windows user can send the pet fake events or edit its settings. Windows gives such
programs the same rights as the user, so the app doesn't try to defend against them.
