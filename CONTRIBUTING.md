# Contributing

You need Windows 10 or 11 and the .NET SDK, version 9 or later. Node.js 22.2 or later is needed only for the drawing scripts.

    dotnet test tests/PetCore.Tests
    powershell -ExecutionPolicy Bypass -File .\install.ps1

- Keep logic that can be tested without a window in `src/PetCore`, and add a test for it.
- The build runs .NET's security analyzers. Please leave it free of warnings.
- Hooks run inside other people's AI chats: `pet-notify` must stay fast, print nothing in `--hook` mode, and never fail.
- Never pass prompts, replies or tool output on to the pet.
- New pets: follow [CREATING-PETS.md](CREATING-PETS.md) and submit only artwork you have the right to share.
