# Desk Pet

A small desktop character that reacts to your AI chats. It stays hidden until a chat starts, shows the AI working,
and tells you when a reply finishes, fails or needs you. It then waits until you click it.

| Pip | Grey Wizard |
|---|---|
| ![Pip: idle, working, finished, needs input and failed](docs/pip.png) | ![Grey Wizard: idle, working, finished, needs input and failed](docs/grey-wizard.png) |

For Windows 10 and 11. Works with Claude Code, GitHub Copilot, and anything else that can run a command.

- **Install:** see [INSTALLATION.md](INSTALLATION.md). You can also ask an AI agent to follow it for you.
- **Make your own character:** see [CREATING-PETS.md](CREATING-PETS.md).

## Using it

- **Click** it to dismiss the alert and open the app the chat is running in: VS Code, the Claude app, a terminal and so on.
- **Right-click** it, or its tray icon, for the menu:
  - **Dismiss chat** to stop showing the current chat until it has news.
  - **Snooze** for 2, 5, 10, 30 or 60 minutes. It hides and stays silent, then shows whatever is still waiting.
  - **Movement:** stay where you drag it, or follow the cursor. A follower stops beside the cursor and holds still when you
    reach for it.
  - **Hide from screenshots and sharing** (on by default) leaves the pet and its menu out of captures, while you still see it.
    Its tray icon stays visible.
  - Mute, show when idle, size, character (Pip or the Grey Wizard), test reactions, reset position, start with Windows, quit.
- With several chats, it shows the most urgent one: needs input, failed, finished, working. A badge appears when two or
  more are active.

## Privacy

Only the event, tool name, session ID, folder and originating app reach the pet, through a channel open only to your
Windows account. Prompts and replies are never passed on, and nothing leaves your computer. See [SECURITY.md](SECURITY.md).

## Source

| Folder | Contents |
|---|---|
| `src/DeskPet` | The pet: window, menu, sounds, characters |
| `src/PetNotify` | The command that hooks run |
| `src/PetCore` | Shared logic: chat tracking, finding the originating app, following, hook setup |
| `tests/PetCore.Tests` | `dotnet test tests/PetCore.Tests` |
| `tools` | Scripts that draw the bundled characters |

See [CONTRIBUTING.md](CONTRIBUTING.md) to help out. Released under the [MIT License](LICENSE).
