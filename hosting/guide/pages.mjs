// Content is written at build time. All pages work without the game runtime.
export const images = {
  school: 'Students heading to school under the cherry trees in 2026 mode',
  bedroom: 'The bedroom at the start of a school day',
  map: 'The full school map with room icons and floor controls',
  touch: 'The touch layout with the stick on the left and Talk on the right',
}

export const pages = {
  about: {
    label: 'Start here', title: 'Play Yandere Simulator in your browser', heading: 'What is Yanix?',
    intro: 'Yanix is an independent browser version of Yandere Simulator. Choose 2026 or 1980s Mode and play on a computer or phone. There’s no installer or account to set up.',
    video: true, caption: 'One minute of gameplay, including the map, conversations and touch controls.',
    body: `<h2>Getting to school</h2>
<p>Choose a year, then <b>New Game / Load Game</b> and a file. To skip setup in 2026, <a href="/?play=1">start in the bedroom</a>. Walk to the door, choose <b>Exit</b>, then <b>School</b>. You can leave the bag empty. Press <kbd>F</kbd> or tap <b>Go to school</b>.</p>
<p>Give the first school visit a little time on Wi-Fi. Your browser fetches several hundred megabytes of scenery, character models and sounds.</p>
<h2>Browser or desktop?</h2>
<table><thead><tr><th scope="col">Feature</th><th>Yanix</th><th>Windows game</th></tr></thead>
<tbody><tr><th>Start</th><td>Open a browser tab</td><td>Download and run the game</td></tr>
<tr><th>Phones</th><td>On-screen controls</td><td>Windows application</td></tr>
<tr><th>Progress</th><td>Browser storage and .yanix backups</td><td>Separate PC saves</td></tr></tbody></table>
<p>Yanix is an unofficial fan project. For the original game by YandereDev, visit the <a href="https://yanderesimulator.com/download/">official download page</a>. The two versions have separate release schedules. Some scenes, mods and interactions may differ.</p>
<h2>Before you switch devices</h2>
<p>Your saves stay in the browser you used to play. <a href="/saves">Download a backup</a> before changing browsers or clearing site data.</p>`,
  },
  mobile: {
    label: 'iPhone & Android', title: 'How to play Yandere Simulator on iPhone and Android', heading: 'Playing on a phone',
    intro: 'Open yanix.app in Safari on iPhone or Chrome on Android. Turn your phone sideways for more room. Your browser needs WebGL 2 and enough memory to load the school.',
    image: 'touch', caption: 'The small line beneath Talk means you can hold the button for more options.',
    body: `<h2>First morning</h2>
<ol><li>Tap <b>2026</b> or <b>1989</b> and pick a save file. For a shorter start, <a href="/?play=1">go straight to the bedroom</a>.</li>
<li>Drag the stick to move to the door. Swipe anywhere on the scene to turn.</li>
<li>Tap <b>Exit</b>, <b>School</b>, then <b>Go to school</b>. Stay in the tab while it loads.</li>
<li>Tap the map and choose a room. Follow the gold line, or open the backpack and choose <b>Walk to class</b>.</li></ol>
<h2>Move a button that’s in the way</h2>
<p>Tap the sliders in the upper left and open <b>Touch layout</b>. Drag a control or choose <b>Left-handed</b>. Tap <b>Save</b>. Portrait and landscape remember different positions.</p>
<h2>If the tab reloads at the gate</h2>
<p>Close other tabs and use <b>Game tools → Graphics → Low power</b> before leaving the bedroom. Open the game directly in your browser if you followed a link inside another app. A phone that loads the bedroom may still run out of memory at school.</p>
<p><a href="/compatibility">Run a browser check</a> or <a href="/saves">move a save to a computer</a>.</p>`,
  },
  mac: {
    label: 'Mac', title: 'Yandere Simulator on Mac', heading: 'Playing on a Mac',
    intro: 'You can play Yandere Simulator on a Mac through Yanix. Open yanix.app in a browser with WebGL 2. You can leave Windows, Wine and the desktop launcher out of the setup.',
    image: 'bedroom', caption: 'Quick start opens the 2026 bedroom. Look for the door to leave for school.',
    body: `<h2>Using a Mac keyboard</h2>
<p>Use the arrows to pick a year and <kbd>E</kbd> to confirm. Press <kbd>Q</kbd> to go back. If your top row changes brightness or volume, hold <kbd>fn</kbd> while pressing <kbd>F1</kbd> for help or <kbd>F2</kbd> for sound.</p>
<p>Click the school scene to capture the pointer. Use a secondary click to aim the camera. On a trackpad, try clicking with two fingers. The game also has <a href="/controls">keyboard shortcuts for the map and inventory</a>.</p>
<h2>Switching between Safari and Chrome</h2>
<p>Each browser keeps its own files. Use <b>Game tools → Saves → Download</b> in the first browser and <b>Import a save file</b> in the other. The same applies to separate Chrome profiles.</p>
<p>See <a href="/compatibility">the Mac test results</a> for school load times and graphics checks.</p>`,
  },
  chromebook: {
    label: 'Chromebook', title: 'Can I play Yandere Simulator on a Chromebook?', heading: 'Playing on a Chromebook',
    intro: 'Try Yanix in Chrome on ChromeOS. You don’t need Linux mode or an Android app. Whether the school loads depends on your Chromebook’s graphics support, available memory and device policies.',
    image: 'map', caption: 'Press Space to open the school map. Use F and R to change floors.',
    body: `<h2>Check your Chromebook first</h2>
<ol><li><a href="/compatibility">Check WebGL 2 and browser support</a>. This takes a few seconds and skips the game download.</li>
<li>Close unused tabs. Try the <a href="/?play=1">bedroom</a> and choose <b>Low power</b> in the graphics menu before going to school.</li>
<li>Walk to the door, press <kbd>E</kbd> to interact and confirm <b>School</b>. Press <kbd>F</kbd> when you’re ready to leave.</li></ol>
<h2>Using a trackpad</h2>
<p>Tap <kbd>Tab</kbd> once to open the weapon wheel, choose a direction and press <kbd>E</kbd>. You can take your hand off the trackpad between steps. Press <kbd>Q</kbd> to cancel.</p>
<h2>Shared devices</h2>
<p>Guest sessions and managed profiles may clear local storage at sign-out. <a href="/saves">Download a backup</a> before you finish. If your administrator has disabled WebGL or access to the site, ask them about the policy.</p>`,
  },
  controls: {
    label: 'Controls', title: 'Yandere Simulator browser controls', heading: 'Controls',
    intro: 'Press F1 to see the keys for the scene you’re in. On a touchscreen, tap the backpack for shortcuts. Choose an action below to see how it works.',
    controls: true,
    body: `<h2>Find a classroom</h2>
<p>Open the map, pick a room and return to the game. The gold line follows your route, even if you take a detour. An arrow by the pin tells you when to change floors. Select the same room again to clear it.</p>
<figure><img src="/guide/map.jpg" width="1200" height="630" loading="lazy" alt="${images.map}"><figcaption>Open Game tools → Map key to match the symbols to room names.</figcaption></figure>
<h2>Read the reputation meter</h2>
<p>The pink arrow points to your current reputation. A number in parentheses is a <a href="/updates#reputation">pending change</a>. For example, <b>+60.0 (−30.0)</b> becomes +30.0 when the change takes effect.</p>
<h2>Change your layout</h2>
<p>Open <b>Game tools → Touch layout</b> to move controls, switch hands or choose Classic. <a href="/mobile">See the touch layout</a>.</p>`,
  },
  saves: {
    label: 'Saves', title: 'Save, transfer and restore progress in Yanix', heading: 'Saves and backups',
    intro: 'Yanix saves progress and photos in your browser profile on the site where you played. To continue on another device, download a .yanix file and import it there.',
    body: `<h2>Move a file without losing progress</h2>
<ol><li>On the original device, open <b>Game tools → Saves</b>. Choose the year and file, then <b>Download</b>.</li>
<li>Move the .yanix file to the new device. Keep a copy somewhere private. It includes your in-game photos.</li>
<li>At the title screen on the new device, open <b>Game tools → Saves → Import a save file</b>.</li>
<li>Check the year and slot before confirming. Importing over a slot replaces its saves, photos and checkpoint. Download the old slot first if you want to keep it.</li></ol>
<h2>Resume a school day</h2>
<p>Open the phone at school and choose <b>Save</b> when available. Pick one of ten manual slots and confirm. The opening event can temporarily prevent saving.</p>
<p>The game also keeps a separate checkpoint after about 20 seconds of quiet play, then roughly every two minutes when you stop moving. From the bedroom that same morning, choose <b>Game tools → Saves → Resume school</b>.</p>
<h2>Where did my saves go?</h2>
<p>Check the browser, profile, website address and year you used. If you played at <a href="https://yanix-browser.vercel.app/" rel="nofollow">yanix-browser.vercel.app</a>, export the file there first. The two addresses have separate storage.</p>
<p>Clearing site data deletes local saves. If the game warns that storage is temporary, download your file before you close or reload the tab.</p>`,
  },
  faq: {
    label: 'FAQ', title: 'Frequently asked questions about playing Yandere Simulator online', heading: 'Common questions',
    intro: 'Yanix runs Yandere Simulator in a browser. You can start without an account, use touch or a keyboard, and keep your progress on the device.',
    body: `<h2>Can I play without downloading anything?</h2>
<p>No installer is needed. The browser still downloads game data as you play. The first visit to school can transfer several hundred megabytes. Use Wi-Fi if your data plan is limited.</p>
<h2>Is Yanix official?</h2>
<p>No. It’s an independent fan project. YandereDev publishes the <a href="https://yanderesimulator.com/download/">original Windows game</a>. Yanix has its own browser controls and save format.</p>
<h2>Can I play 1980s Mode online?</h2>
<p>Yes. Choose <b>1989</b> on the title screen. Quick start goes to the 2026 bedroom, so use the <a href="/">main game link</a> to choose a year.</p>
<h2>Does it work on Linux?</h2>
<p>Use a current browser with graphics acceleration enabled. <a href="/compatibility">Check your browser</a> before loading the school. There’s no need to run a Windows executable.</p>
<h2>Can I play on iOS or Android?</h2>
<p>Yes, on compatible devices. Turn your phone sideways and use the <a href="/mobile">touch controls</a>. The school needs more memory than the bedroom.</p>
<h2>Can I keep only the original voices?</h2>
<p>Yes. Under <b>Game tools → Audio mix → Student voices</b>, choose <b>Original recordings only</b>. The default also uses prerecorded ElevenLabs dialogue. Lines without recordings keep their captions.</p>
<h2>Do my saves sync automatically?</h2>
<p>No. Use <a href="/saves">a .yanix backup</a> to transfer a file. Clearing the browser’s site data removes local progress.</p>`,
  },
  troubleshooting: {
    label: 'Troubleshooting', title: 'Yanix won’t load or keeps crashing', heading: 'Trouble loading?',
    intro: 'Start with the message on the loading screen. Keep your site data intact while troubleshooting. Clearing it deletes local saves and photos.',
    check: true,
    body: `<h2>“WebGL 2 is unavailable”</h2>
<p>Enable graphics acceleration in your browser settings and restart the browser. If the check still fails, try another current browser. On a managed device, graphics settings may be locked.</p>
<h2>“Waiting for browser saves”</h2>
<p>Close older Yanix tabs. Another tab may still have the save database open. If storage is off, use a normal browsing window and allow site data. <a href="/saves">Back up temporary progress</a> before closing the game.</p>
<h2>The bedroom works but school won’t open</h2>
<p>School loads much more data. Stay on a stable connection and choose <b>Retry loading</b> if the download fails. If the browser closes the tab, free up memory and select <b>Low power</b> under Game tools before trying again.</p>
<h2>I can’t hear anyone</h2>
<p>Check the tab’s mute setting and press <kbd>F2</kbd> once to toggle game audio. Open <b>Game tools → Audio mix</b> and check the student voice setting. Some lines have captions only.</p>
<h2>Still stuck?</h2>
<p><a href="https://github.com/vincentes/yanix-browser/issues">Report the problem</a> with your device, browser version, game year, scene and the last button you pressed. Leave save files and private photos out of public reports.</p>`,
  },
  updates: {
    label: 'Updates', title: 'Yanix updates and release notes', heading: 'Updates',
    intro: 'Changes to the browser version of Yandere Simulator. Dates refer to Yanix releases.',
    body: `<h2><time datetime="2027-01-02">January 2, 2027</time></h2>
<figure id="reputation"><img src="/guide/reputation.png" width="610" height="540" alt="Reputation meter under the minimap showing +60.0 with a pending loss of 30 points."><figcaption>The new meter shows pending changes in parentheses. Here the score will drop from +60 to +30.</figcaption></figure>
<ul><li>Added a face at each end of the reputation meter.</li>
<li>Fixed objects that blocked interactions in the theater and infirmary.</li>
<li>Added the <a href="/about">player guide</a> to Game tools. It opens in a new tab so you can <a href="/controls">look up a control</a> while playing.</li>
<li>The browser build now compiles game code ahead of time.</li></ul>
<h2><time datetime="2027-01-01">January 1, 2027</time></h2>
<ul><li>Select dates on the calendar with a mouse or touch. The date confirmation now fits narrower screens.</li>
<li>Moved <b>Resume school</b> to <a href="/saves">Game tools → Saves</a> in the bedroom.</li>
<li>Updated the entrance noticeboards for each year and fixed routes around the school gates.</li></ul>
<p><a href="https://github.com/vincentes/yanix-browser/commits/main/">Browse the code history</a></p>`,
  },
}

pages.compatibility = {
  label: 'Browser check', title: 'Yanix browser requirements and performance tests', heading: 'Will it run?',
  intro: 'Yanix needs WebGL 2, WebAssembly and a browser that can unpack the game files. Run this quick check before you load the school.',
  check: true,
  body: `<h2>Tested on January 2, 2027</h2>
<p>We opened the 2026 bedroom, walked to the door and went to school. The results below are from a Mac with an Apple M5 Pro, 48 GB of memory and macOS 26.4. A real phone will have different limits.</p>
<table class="timings"><thead><tr><th>Browser</th><th>Bedroom</th><th>School</th><th>At gate</th></tr></thead>
<tbody><tr><th>Chrome 159</th><td>2.5 s</td><td>4.5 s</td><td>59 fps</td></tr>
<tr><th>Edge 159</th><td>4.4 s</td><td>9.1 s</td><td>60 fps</td></tr>
<tr><th>Firefox 153</th><td>9.0 s</td><td>15.9 s</td><td>10 fps</td></tr>
<tr><th>Safari 26.4</th><td>8.8 s</td><td>18.9 s</td><td>15 fps</td></tr>
<tr><th>Chrome 159, simulated touch</th><td>1.7 s</td><td>6.9 s</td><td>48 fps</td></tr></tbody></table>
<p>Each row shows one completed run with files served locally. Allow extra time for downloads. We timed Quick start to the bedroom, then departure to the school minimap. At the gate we counted animation frames for five seconds.</p>
<p>Desktop tests used a 1200 × 630 game area. Safari ran in a private window at 2× pixel density. Chrome, Edge and Firefox ran in automated sessions at 1×. The touch test used 844 × 390 at 1.5×. We haven’t measured a physical phone or Chromebook yet.</p>
<h2>Which graphics setting?</h2>
<p>Start with <b>Auto</b>. If the camera stutters near crowds, switch to <b>Low power</b> under Game tools. Choose <b>Full</b> to keep the same level of detail throughout the day.</p>
<p><a href="/troubleshooting">Help with loading errors</a></p>`,
}
