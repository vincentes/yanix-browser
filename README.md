# Yanix Browser

[Play Yandere Simulator](https://yanix-browser.vercel.app/) · [Quick start in the bedroom](https://yanix-browser.vercel.app/?play=1)

Open the game in a desktop browser with WebGL 2 enabled. Choose a year, select **New Game / Load Game**, then choose a save file. There is no sign-in or access key.

Use the **arrow keys** to move through menus, **E** to confirm, and **Q** to go back. On the Save Files screen, select an existing file and press **R** or click **Details** to see its stats. Walk with **WASD**, hold **Shift** to run, and use the mouse to look around. **F1** opens help and **F2** toggles sound.

Saves and photos stay in the browser profile on the site where you play. Clearing site data deletes them. If site storage is blocked, the game warns you before you start. The first visit to school downloads several hundred megabytes.

## Source

- `BrowserCheck/` contains the .NET game code. Its `wwwroot/` directory contains the renderer, input handlers, menus and styles.
- `hosting/` contains the public player, browser storage, static deployment tools and browser tests.
- The Python modules in the project root read a local installation for development and prepare game data for a release.

## Build

The source tree excludes the installed game, assembly backup, generated asset packs and player saves. To compile the browser code without game data, install the .NET SDK for the net10.0 target and Node.js, then run the following commands from the repository root.

```sh
npm --prefix hosting ci --ignore-scripts --no-audit --no-fund
work="$(mktemp -d)"
dotnet publish BrowserCheck/BrowserCheck.csproj -c Release -o "$work/published"
node hosting/build.mjs "$work/published/wwwroot" "$work/site"
```

To play a local build, supply your own installation. The Mac reader expects `YandereSimulator_Data` at the path defined by `DATA` in `serve.py` and a sibling `../DisplayPatch/` directory containing `theme.ini`, `Art/` and `Backup/Assembly-CSharp.dll`. With Python 3.12, FFmpeg and Chrome installed, set up the reader and launch the local game.

```sh
python3.12 -m venv .venv
.venv/bin/python -m pip install -r requirements.txt
./Play\ Browser.command
```

See [hosting and deployment](hosting/README.md) for a complete static release. To check an existing site with an empty Chrome profile, run `.venv/bin/python hosting/smoke.py https://yanix-browser.vercel.app/ --school`.

The game and its assets belong to their respective creators. The Three.js license is in [vendor](BrowserCheck/wwwroot/vendor/three-LICENSE.txt).
