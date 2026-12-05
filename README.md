# KeroDesk 0.4.1

A Windows desktop companion with an offline animated character, games, task reminders, a study timer, and optional integrations.

- Use **Settings** for idle scenes, playful roasts, optional music, and PotPlayer/YouTube watch-along.
- Use **Play** for Rock Paper Scissors, or **Games** for the webcam or manual staring contest and other mini-games.
- Use **Calendar** to import an iCal file or connect a read-only Google Calendar feed. **Chat** supports optional Ollama and local, user-approved memory.

The standalone Windows x64 package includes the camera runtime and models. See [release notes](docs/release-0.4.1.md) for feature details and what remains open.

## Build locally

Use Windows x64 with the .NET Framework desktop runtime and Python 3.13 for packaging.

1. Create a virtual environment with `python -m venv .venv`.
2. Run `./.venv/Scripts/python.exe -m pip install -r camera/requirements.txt`.
3. Run `./tools/fetch-camera-inputs.ps1` to download the pinned upstream assets.
4. Run `./tools/build-camera.ps1 -SkipChecks` and then `./tools/build.ps1 -WithCamera` for a build without runtime checks.
5. When ready to test, use `./tools/test-release.ps1` and the clean-system Windows helpers.

The manual **Build KeroDesk** GitHub Actions workflow packages an executable and its dependency notices. The repository tracks the project source and original KeroDesk assets.
