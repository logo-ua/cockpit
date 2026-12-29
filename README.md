<p><img src="docs/icon.png" width="96" height="96" alt=""></p>

# COCKPIT

**English** | [Українська](README.uk.md)

An instrument panel for your Windows desktop. Processor, graphics card, memory, drives, network, clock and weather, right on the desktop, under your icons.

### [Download COCKPIT-Setup.exe](https://logo-ua.github.io/cockpit/download/COCKPIT-Setup.exe)

Version 2.1.1, 2.4 MB. Windows 10 and 11, 64-bit.<br>
Website with a live demo: **[logo-ua.github.io/cockpit](https://logo-ua.github.io/cockpit/)**

[![COCKPIT: an instrument panel for the Windows desktop](docs/shots/slim-en.webp)](https://logo-ua.github.io/cockpit/)

## Installing

1. **Open COCKPIT-Setup.exe.** Windows may say that it does not know the publisher, because the installer has no paid signature. Press “More info”, then “Run anyway”.
2. **Press Install.** Choose a language and press the one big button. Administrator rights are not needed.
3. **Look at the desktop.** The panel is already there. Its settings are in the menu of the icon next to the clock.

If the browser refuses to keep an `.exe` file, take [the same installer in a ZIP archive](https://logo-ua.github.io/cockpit/download/COCKPIT-Setup.zip).

## What it can do

- **Under the icons.** The panel takes the place of the wallpaper. Icons and windows stay on top of it.
- **Not in the way of games.** When a game fills the screen or the screen is locked, the panel stops.
- **No drivers of its own.** The readings come from Windows and the driver of the graphics card, without administrator rights. What a computer does not report is not shown: not every one gives the temperature of the processor, for example.
- **Warning lights.** The panel tells you when the processor, the graphics card or a drive runs hot, and when memory or a drive is almost full.
- **Made yours.** The large number, the accent colour, your logo, the size, the monitor and room for icons on the left.
- **Weather.** The city is found by itself, or you set your own.
- **Open source.** The code is published under the MIT License.

## What goes online

The panel asks Open-Meteo for the weather. If no city is set, ipapi.co or geojs.io finds it by your IP address. Nothing else goes online.

Made by [Gamer Centre](https://logo.ua). News: [t.me/Gamer_Centre](https://t.me/Gamer_Centre).

## Source code

In version 2.0 the program was called METRIQ, and before that “Панель приладів” (Instrument panel).

### Building

Download the code and double-click `build.cmd`. It takes the C# compiler that Windows already has and puts the program into the `out` folder, from where it can be started at once (`out\PanelPK.exe`).

The compiler has to see the libraries of .NET Framework 4.7.2 itself: `build.cmd` takes them from Windows. To build on another system, use `tools/build.sh <folder with these libraries>` (it needs `dotnet-sdk-8.0`; the libraries themselves are in the archive `DASH-source.zip`, folder `dash/net472`, which is not part of this repository). At the end `tools/check_api.py` checks that the program does not call anything that a real Windows lacks. In version 2.0 this was exactly why the sensors of the processor, the graphics card and the drives were silent.

To get `COCKPIT-Setup.exe` as well, install the free [NSIS](https://nsis.sourceforge.io) and run `build.cmd` again: it will find it. On Linux the installer is packed by `setup/pack.sh`.

### What is where

| File | What is in it |
|---|---|
| `web/index.html`, `web/panel.css` | markup and styles of the panel |
| `web/panel.js` | drawing of the instruments, movement of the digits, weather |
| `web/words.js` | the words of the panel in five languages |
| `web/settings` | the settings and “About” window, already built from `ui` |
| `ui` | the source code of that window (Svelte); `ui/src/dash` is the look shared by all Gamer Centre programs |
| `src/host.cs` | sensors, the place under the desktop icons, settings, start |
| `src/window.cs` | the settings window: frame, moving, talking to the page |
| `src/speech.cs`, `src/words.cs` | the language of the program and its words |
| `src/fon.cs` | the ordinary Windows wallpaper: set our own, bring back the previous one |
| `src/setup.cs` | what the program does when the installer asks |
| `src/cockpit.rc`, `src/cockpit.res` | icon, version, manifest; `.res` is made from `.rc` |
| `setup` | the installer shared by all Gamer Centre programs: the script `setup.nsi` and the window `gc.dll` (code in `gc.cpp`) |
| `native` | what draws the window of the installer: colours, shapes, font |
| `lib` | Microsoft WebView2, which shows pages in the windows of the program |
| `build.rsp` | compiler options and the list of files |
| `tools` | building outside Windows, the check of calls, the list of licences |

### Changing things

- The look of the panel is entirely in the `web` folder. `web/index.html` also opens in an ordinary browser: the instruments and the clock are there, only without sensors.
- The settings window is built from the `ui` folder with [Node.js](https://nodejs.org): `npm ci`, then `npm run build`. `npm run dev` shows it in a browser.
- A new file in the `web` folder has to be added to `setup/files.nsh`, otherwise it will not get into the installer.
- Windows and WebView2 obey only the thread in which they were created. `Ui.Begin()` sets this thread up at the very beginning, before the first window. Return everything that has finished in another thread through `Ui.Post`, otherwise the engine answers “CoreWebView2 can only be accessed from the UI thread” and the program closes.
- The compiler in Windows only knows C# 5, without `$"…"`, `?.` and `nameof`.
- The version number is in `src/setup.cs` (`Setup.Version`), at the beginning of `src/host.cs` (`AssemblyVersion`, `AssemblyFileVersion`), in `src/cockpit.rc` and in `build.cmd`.

### Languages

English, Ukrainian, Russian, Romanian, Hebrew. The choice is kept in `HKCU\Software\Gamer Centre\COCKPIT`, value `Language` (`en`, `uk`, `ru`, `ro`, `he`); without it the program speaks English. In Hebrew the settings window goes from right to left, while the instruments on the panel stay as they are.

### How the program talks to its pages

The program sends JSON to the panel. The field `t` says what it is:

| `t` | When | What is inside |
|---|---|---|
| `cfg` | the page has loaded or the settings have changed | all the settings and the language |
| `show` | the panel has taken its place | nothing, the page begins to start up |
| `data` | every second | readings of the sensors |
| `pause` | a full-screen game or a locked screen | `v`: `true` or `false` |
| `fon` | a picture for the wallpaper is needed | nothing, the page gives a PNG |

The panel answers with a string: `ready` (it has loaded), `drawn` (it has drawn empty instruments) or `fon <number> <of how many> <base64>` (a part of the picture).

The settings window receives `state` (all the settings, language, version, monitors), `about` (open “About”), `focus`, `error`, and asks with an object that has the field `do`: `set`, `autostart`, `language`, `pick`, `drop`, `visit`, `licenses`, `minimize`, `close`, `quit`. The full list is at the beginning of `ui/src/bridge.svelte.ts`.

An example of `data`, shortened. Where there is no sensor, there is `null`:

```json
{
  "t": "data",
  "cpu": { "name": "…", "load": 34.2, "clock": 4812, "power": 71.5, "temp": null },
  "gpu": { "name": "…", "load": 41, "clock": 2475, "power": 132.4, "temp": 56, "used": 5463080960, "total": 12878610432 },
  "ram": { "used": 19541958656, "total": 34137042944, "load": 57.24 },
  "disks": [{ "name": "C: …", "used": 61.3, "temp": 44, "act": 3.1 }],
  "net": { "d": 1250000, "u": 84000 },
  "all": [{ "name": "Processor", "s": [["id", "name", 34.2, "%", 2.1, 97.8]] }]
}
```

Units: per cent, megahertz, watts, degrees Celsius, bytes, bytes per second. In the `all` list the last two numbers of a row are the lowest and the highest value since the start.

### Command line

- `COCKPIT-Setup.exe /S` installs without a window, `/LANG=uk` chooses the language
- `uninstall.exe /S` removes the program without a window and leaves the settings, `/FORGET` removes them too
- `PanelPK.exe --quit`, `--settle [update]`, `--leave [forget]` are for the installer: close the panel; turn on the wallpaper and start with Windows; bring everything back as it was

### Where it lives on a computer

Inside, the program still has its very first name, so an update loses nothing:

- Program: `%LOCALAPPDATA%\Programs\PanelPK`
- Settings, logo and the log `panel.log`: `%LOCALAPPDATA%\PanelPK`

### If the panel does not start

The page is drawn by Microsoft Edge WebView2. When it does not respond, the program starts over by itself, each time with a clean folder (`engine`, `engine-2`…), and after four failures it says what is wrong and tries again once a minute. While the installer is waiting, the installer shows the reason: the program leaves it in the file `trouble.txt` next to `panel.log`. When the panel has taken its place, it gives the installer a sign with the event `PanelPK-shown`.

### Third-party parts

Their licences are gathered in [`licenses.txt`](licenses.txt): Microsoft WebView2, the fonts Exo 2 and Rubik, Phosphor icons, Svelte. The file is made by `tools/licenses.py`.

### Licence

The code of COCKPIT is under the [MIT License](LICENSE): you may use it, change it and pass it on, as long as that text stays with it. Third-party parts keep their own licences, listed above.
