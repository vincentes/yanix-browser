# Hosting the browser game

[Play online](https://yanix.app/) or [go straight to the bedroom](https://yanix.app/?play=1). On macOS, double-click **Play Hosted Browser.command** in the repository root. Use a current desktop browser with WebGL 2, a keyboard and a mouse. See [the latest browser checks](https://yanix.app/compatibility) for test results. Use the arrow keys, **E** to confirm and **Q** to go back.

The public site starts automatically. Each browser profile stores its own saves and photos in IndexedDB. Clearing site data removes that progress. If the browser blocks storage, the game displays a warning and lets you play until you reload or close the tab. The local Mac and Windows versions keep separate saves. Original recordings play first. Additional dialogue uses prerecorded ElevenLabs clips. Lines without an audio file keep their captions.

The player runs WebAssembly and WebGL in the browser. Vercel serves static files. The Python reader and installed game are needed only to prepare a release. The export excludes personal saves, private photos and speech services. Game resources are public and download as needed. The first visit to school can transfer hundreds of megabytes.

## Mobile loading and recovery

Touch devices and iPads using desktop mode automatically select the smaller scene textures. The same models, navigation data, UI and save format are used on every device. If a scene download keeps failing, check your connection and tap **Retry loading**. A temporary graphics interruption pauses play until the browser restores the display.

The export step generates mobile variants using Pillow. For a complete export made before mobile support, run `python hosting/mobile_packs.py "$work/export"` on a private staging copy before packing. The verifier reads mobile packets with the actual game reader and compares every non-image buffer with the desktop build.

Run `python hosting/test_recovery.py "$DEPLOYED_URL"` for the Chrome recovery test. Add `--webkit` for WebKit. Both use a temporary touch profile and interrupt the student download before testing graphics recovery.

## Prerecorded student dialogue

The static build picks up a local `hosting/voice-audio` directory or the directory named by `YANIX_VOICE_PACK`. It can also run with only original recordings. Check the voice count from `hosting/verify.mjs` before publishing. The audio pack stays outside Git and is separate from the game's original resource catalog. Each take is an immutable, same-origin file, fetched only for the matching speaker and caption.

To refresh the script, use the game install and a private working directory. The following commands read the school controllers and show how many takes are missing from the build machine’s cache. They do not spend credits.

```sh
umask 077
speech="$(mktemp -d)"
.venv/bin/python EngineTests/run.py voicebank "$speech/modern.json"
.venv/bin/python EngineTests/run.py voicebank "$speech/classic.json" --classic
.venv/bin/python -m hosting.elevenlabs "$speech/modern.json" "$speech/classic.json"
```

For paid rendering, add `--render --batch NAME --limit CREDITS` to the last command with a fixed batch name and cumulative credit limit. Use the same name for all passes. The tool reads the API key from the build Mac’s keychain or `ELEVENLABS_API_KEY`. Each request is reserved in a private ledger before transmission. Failed or interrupted attempts retain their reservation. The default take choices live in `hosting/voice-takes.json`. To try alternate reads, supply `--retakes FILE` with a JSON object mapping cue hashes to take numbers. Use the same choices for rendering and packing.

To package cached audio without contacting ElevenLabs, add `--pack hosting/voice-audio` to the dry run. This also makes the local WASM preview use the pack on restart, without a key or live synthesis. A partial pack is supported. The packer fits long lines into their scripted time slots and skips silent stage directions. It requires FFmpeg for timing adjustments. Only referenced clips and a hash index enter the public release. Keep the cache, scripts, key and ledger on the build machine. Run `node hosting/test_voice_bank.mjs` and `python -m unittest hosting.test_elevenlabs` for offline checks.

## Build a release

Run these commands in the repository root on the build Mac with the installed game, DisplayPatch backup, .NET 10 SDK, Node.js, FFmpeg with libopus, Chrome, and the existing Python environment. Keep the sources and game files unchanged during export. Allocate several gigabytes for temporary files.

```sh
set -eu
umask 077
work="$(mktemp -d "${TMPDIR:-/tmp}/yanix.XXXXXXXX")"
echo "$work"
npm --prefix hosting ci --ignore-scripts --no-audit --no-fund
dotnet publish BrowserCheck/BrowserCheck.csproj -c Release \
    -p:DebugType=None -p:DebugSymbols=false -p:PathMap="$PWD=/_/" \
    -o "$work/published"
.venv/bin/python hosting/export.py "$work/export" --web "$work/published/wwwroot"
node hosting/pack.mjs "$work/export" "$work/site"
node hosting/build.mjs "$work/published/wwwroot" "$work/site"
node hosting/verify.mjs "$work/export" "$work/site"
.venv/bin/python hosting/test_storage.py
node hosting/test_runtime.mjs
```

Use a new working directory for each release. An interrupted export can resume in its existing directory if the inputs are unchanged. The packer groups small resources and splits larger ones into chunks up to 4 MiB. File names are SHA-256 digests, so unchanged chunks can be reused. The verifier reconstructs each resource and compares it with the exported data.

For a local preview, run `python3 -m http.server 8090 --bind 127.0.0.1 --directory "$work/site/.vercel/output/static"`. Run `.venv/bin/python hosting/smoke.py http://127.0.0.1:8090/ --school` in a second terminal from the repository root. Run `.venv/bin/python hosting/test_startup.py http://127.0.0.1:8090/` to test two open tabs, storage permissions, missing WebGL and recovery from interrupted downloads.

## Touch checks

With the preview running, use `.venv/bin/python hosting/test_touch.py http://127.0.0.1:8090/` for the Chrome walkthrough. It uses touch input from the title through school and checks simultaneous movement, camera controls, menu transitions and rotation. For a WebKit check of the title and home, install the Playwright WebKit browser and add `--webkit`. These tests use isolated mobile browser profiles. Physical devices may have tighter memory limits.

## Publish to Vercel

Set `VERCEL_PROJECT` to your own project name. Use the signed-in Vercel CLI from the same shell as the build. Link only the isolated staging directory. The `--prod` command updates the live site.

```sh
(
    cd "$work/site"
    vercel link --yes --project "$VERCEL_PROJECT"
    vercel deploy --prebuilt --prod --yes
)
.venv/bin/python hosting/smoke.py "$DEPLOYED_URL" --school
```

Set `DEPLOYED_URL` to your new production URL. The smoke test uses an empty Chrome profile. It checks startup, title controls, the bedroom, school, the minimap, browser saves and network requests. To exercise a full save and restore, use `--restore` in place of `--school`. This takes about four minutes because the game disables saving during the opening event. The test saves through the school phone, reloads the page and restores the character’s position through the home phone.


## Player guides

The build renders static articles from `hosting/guide/pages.mjs` and `translations.mjs`. Keep translated page keys in sync. Use a fresh output directory for each build. The public URLs, language links and sitemap come from the same entries. The local Python static file server needs an extension rewrite for these routes, so run the guide test against a Vercel deployment or equivalent server.

```sh
python hosting/test_guides.py https://yanix.app
node hosting/guide/referrals.mjs 1d
```

The second command reads aggregate production requests with known assistant referral hosts using the signed-in Vercel CLI. Requests are not unique players. Search features that share a referrer with ordinary search cannot be distinguished here. Check the queries and pages in Google Search Console and Bing Webmaster Tools separately.

Before publishing, check that the directory containing the verification files belongs to the site's owner. For a fork, change the origin, verification file and IndexNow key in the guide builder before deploying.
