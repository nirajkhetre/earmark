<a href="https://nirajkhetre.github.io/earmark/"><img src="docs/banner.webp" alt="earmark, an unofficial app that controls OnePlus Nord Buds 4 Pro from Windows: noise control, equalizer, touch and battery" width="100%"></a>

<h1 align="center">earmark: control OnePlus Nord Buds 4 Pro from Windows</h1>

<p align="center">
  <b>A free, open-source HeyMelody alternative for your PC.</b><br>
  Noise cancelling, equalizer, BassWave, touch controls, battery and game mode, around a live 3D model of your buds.
</p>

<p align="center">
  <a href="https://github.com/nirajkhetre/earmark/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/nirajkhetre/earmark?style=flat-square&color=5fc3d0&labelColor=1c1e22"></a>
  <img alt="Windows 10 and 11" src="https://img.shields.io/badge/Windows-10%20%C2%B7%2011-1c1e22?style=flat-square">
  <img alt=".NET 9" src="https://img.shields.io/badge/.NET-9-1c1e22?style=flat-square">
  <a href="LICENSE"><img alt="MIT license" src="https://img.shields.io/github/license/nirajkhetre/earmark?style=flat-square&color=5fc3d0&labelColor=1c1e22"></a>
</p>

<p align="center">
  <a href="https://github.com/nirajkhetre/earmark/releases/latest/download/earmark.exe"><b>Download for Windows</b></a> ·
  <a href="https://nirajkhetre.github.io/earmark/"><b>Try it in your browser</b></a> ·
  <a href="#features">Features</a> ·
  <a href="#supported-earbuds">Supported earbuds</a> ·
  <a href="#faq">FAQ</a>
</p>

<img src="docs/earmark-window.webp" alt="The earmark window on Windows: switching from noise cancelling to transparency, a bud leaving the ear and going back in, then the ten-band equalizer" width="100%">

HeyMelody, the app that OnePlus and OPPO earbuds use, only runs on phones. On a laptop you can play music through the buds, but you can't change the noise mode, the sound or the touch controls, or see the battery of each bud. earmark does all of that from Windows, over Bluetooth, with no phone and no account.

## Features

### Pop-ups that tell you what your buds are doing

<img src="docs/earmark-popups.webp" alt="earmark pop-ups at the top of the Windows desktop: buds connected with the battery of each one, noise cancelling levels in a small pill, and game mode turning on and off" width="620">

Keep earmark in the tray. A card drops from the top of the screen when the buds connect, when only one is out, when one goes into an ear or the case, and when a battery is low or full. Noise modes and equalizer curves get a small pill. Game mode gets a look of its own. Each has its own sound, and you can turn the sounds or the pop-ups off.

### Everything else

| | |
|---|---|
| <img src="docs/sound.webp" alt="Ten-band equalizer for OnePlus Nord Buds 4 Pro on Windows, with BassWave, 3D audio and shooter sound"> | <img src="docs/touch.webp" alt="Changing the double tap on the left OnePlus bud from a Windows PC"> |
| **Equalizer.** Balanced, Bass and Serenade, plus up to three ten-band curves you draw, saved on the buds. BassWave, 3D audio and shooter sound. | **Touch controls.** Choose what tap, double tap, triple tap, hold and slide do on each bud. |
| <img src="docs/apps.webp" alt="Per-app rules: noise mode, equalizer and game mode that change with the Windows app in front"> | <img src="docs/buds.webp" alt="Settings for the buds: auto-pause, game mode, low latency, two devices, Swift Pair, pop-ups and voice prompts"> |
| **Per-app rules.** Noise, equalizer and game mode follow the app in front, and go back when you leave it. | **The buds.** Auto-pause, game mode, low latency, two devices, Swift Pair, voice prompt volume, find my buds. |

- **Noise control:** Low, Medium, Max, Smart, Off and Transparency. `Ctrl` + `Alt` + `N` flips between noise cancelling and transparency from anywhere.
- **Battery you can see:** each bud and the case fill with light up to their real level.
- **A live 3D model:** take a bud out, wear it or put it back, and the model does the same. Radiant Gray or Raven Black, to match your pair.
- **Light on your PC:** it waits for the buds to report changes instead of asking, and stops drawing when you aren't looking.
- **Private:** no account and no telemetry. The app talks to your buds and to nothing else.

## Install

1. Pair the buds with Windows as usual, under Bluetooth settings.
2. [Download earmark.exe](https://github.com/nirajkhetre/earmark/releases/latest/download/earmark.exe) and open it. There is nothing to install; the first start takes a few seconds.

You need 64-bit Windows 10 or 11. The file isn't signed with a paid certificate, so Windows may warn you the first time: choose **More info**, then **Run anyway**.

Closing the window keeps earmark in the tray, next to the clock. Right-click the icon there to start it with Windows or to quit.

### Build it yourself

With the [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) and [Git](https://git-scm.com/download/win):

```
git clone https://github.com/nirajkhetre/earmark.git
cd earmark
dotnet build -c Release
bin\Release\net9.0-windows\win-x64\earmark.exe
```

No buds at hand? `earmark.exe --demo` plays every pop-up with made-up ones.

## Supported earbuds

| Earbuds | Status |
|---|---|
| OnePlus Nord Buds 4 Pro | Works (tested on one pair, firmware 158.158.105) |
| Other OnePlus Buds and Nord Buds | Planned |
| OPPO Enco | Planned |

OnePlus and OPPO buds share HeyMelody and speak the same family of protocol, but each model has its own list of modes and settings, so each one has to be checked on real hardware. If you have a pair and want to help, [open an issue](https://github.com/nirajkhetre/earmark/issues/new) with the model name. Until then, [QuickBuds](https://github.com/spizganed/QuickBuds) supports many more models.

## FAQ

**Is there a HeyMelody app for Windows or PC?**
Not an official one: HeyMelody is made for Android and iOS. earmark is an independent app that covers the same settings on Windows for the Nord Buds 4 Pro.

**How do I change noise cancelling on OnePlus Nord Buds 4 Pro from a laptop?**
Open earmark and pick a level, press `Ctrl` + `Alt` + `N`, or set a rule so it changes with the app you're using.

**Do I still need my phone?**
Not for the settings above. For firmware updates, yes: earmark never sends firmware commands, and they are blocked in the code.

**Earmark can't find my buds.**
Check that they are connected in Windows. If you renamed them, set the `EARMARK_NAME` environment variable to the new name.

**Can I use LHDC or Hi-Res on Windows?**
No. Windows has no LHDC, so the buds play over AAC.

**Is this made by OnePlus or OPPO?**
No. It is unofficial and not affiliated with either.

## Known limits

- Find my buds, two devices and voice prompt volume are built from the protocol notes and not yet confirmed on real buds.
- The ring refuses to start while a bud is in an ear.
- The case light in the model turns red at 20% or less. That is an estimate, because OnePlus doesn't publish the figure.

## For developers

| Command | What it does |
|---|---|
| `earmark --check` | Protocol checks, no buds needed |
| `earmark --tray` | Starts without opening the window. Start with Windows uses this. |
| `earmark --demo` | Plays every pop-up with made-up buds. Name some to see only those (`--demo noise game-on`), add `silent` for no sound. |
| `earmark --try` | Changes each setting on real buds, confirms it, puts it back. You will hear it. |
| `earmark --shot out.png` | Saves a picture of the real window and quits |

To work on the look with made-up data, run `python -m http.server` here and open `ui.html` or `pop.html`. `pop.check.js` plays every pop-up in every state and lists text that does not fit.

`dotnet publish -c Release --self-contained` makes the single file on the releases page.

- **Protocol (`Buds.cs`).** The buds listen on a Bluetooth serial channel (RFCOMM, service `0000079A-D102-11E1-9B23-00025B00A5A5`). earmark opens it, reads everything once, then waits for pushes; it never polls. The window only shows what the buds report, so every change is read back.
- **Window (`ui.html`, `stage.js`).** WebView2 with plain WebGL2 and no library. The 3D model is built from scratch by `model/build.py` (numpy, scipy, scikit-image) into `buds.bin`; run it again only to change the shape.
- **Pop-ups (`Popup.cs`, `pop.html`).** They load when the buds connect, sleep between cards, never take the focus, and stay away while an exclusive full-screen game or a presentation owns the screen.
- **Sounds (`model/sound.py`).** Composed from scratch with numpy, scipy and ffmpeg into `sounds/`.
- **Website (`index.html`).** GitHub Pages serves this folder as it is, so the site runs the same `stage.js`, `pop.html` and `ui.html` as the app.

## Credits

Written from the protocol notes of [QuickBuds](https://github.com/spizganed/QuickBuds) (GPL-3.0) and [nordbuds](https://github.com/chirag3082/nordbuds) (MIT). No code is copied from either. The download includes .NET and the WebView2 SDK by Microsoft, under [their own licenses](THIRD-PARTY-NOTICES.txt).

earmark is released under the [MIT license](LICENSE). OnePlus, Nord Buds, OPPO, Enco and HeyMelody are trademarks of their owners, named here only to say what the app works with.
