<a href="https://nirajkhetre.github.io/earmark/"><img src="docs/banner.webp" alt="earmark, an unofficial Windows app for OnePlus, OPPO, realme, Nothing and CMF earbuds, with battery and pop-ups for any other headphones" width="100%"></a>

<h1 align="center">earmark: control OnePlus, OPPO, realme, Nothing and CMF earbuds from Windows</h1>

<p align="center">
  <b>A free, open-source HeyMelody, realme Link and Nothing X alternative for your PC.</b><br>
  Noise cancelling, equalizer, touch controls, battery and game mode for 149 models, around a live 3D view.<br>
  Any other headphones get a live battery and the same pop-ups.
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
  <a href="#supported-earbuds">Supported earbuds</a> ·
  <a href="#features">Features</a> ·
  <a href="#faq">FAQ</a>
</p>

<img src="docs/earmark-window.webp" alt="The earmark window on Windows: switching from noise cancelling to transparency, a bud leaving the ear and going back in, the sound moving from the laptop to a phone, then the ten-band equalizer" width="100%">

HeyMelody, realme Link and Nothing X, the apps for OnePlus, OPPO, realme, Nothing and CMF earbuds, only run on phones. On a laptop you can play music through the buds, but you can't change the noise mode, the sound or the touch controls, or see the battery of each bud. earmark does all of that from Windows, over Bluetooth, with no phone and no account.

## Supported earbuds

| Earbuds | Status |
|---|---|
| **OnePlus Nord Buds 4 Pro** | Works, with its own 3D model. Tested on one pair, firmware 158.158.105. |
| **OnePlus:** Buds, Buds 3, 3V, 4, N, V, Z and Z2; Buds Pro, Pro 2, Pro 2R, Pro 3 and Pro 4; Buds Ace, Ace 2 and Ace 3; Buds Clip, Open Buds and Flow Buds; Nord Buds, Nord Buds CE, 2, 2r, 3, 3r, 3 Pro and 4; Bullets Wireless Z2 ANC and Z3 | Built in, not yet tried on a real pair |
| **OPPO:** Enco X, X2, X3, X3i, X3s and X4; Enco Free, Free2, Free2i, Free3 and Free4; Enco Air, Air Lite, Air2, Air2i, Air2 Pro, Air3, Air3i, Air3s, Air3 Pro, Air4, Air4i, Air4s, Air4 Pro, Air5, Air5s and Air5 Pro; Enco Buds, Buds2, Buds2 Pro, Buds3, Buds3s, Buds3 Pro and Buds3 Pro+; Enco R, R Pro, R2, R3, R3 Pro, R4 and R5; Enco Clip, Clip2, Play, W11, W31, W31 Lite, W51, M31, M33 and O-Free | Built in, not yet tried on a real pair |
| **realme:** Buds Air, Air 2, Air 2 Neo, Air 3, Air 3 Neo, Air 3S, Air 5, Air 5 Pro, Air6, Air6 Pro, Air7, Air7 Pro, Air8, Air8 Pro, Air Neo and Air Pro; Buds T01, T100, T110, T200, T200 Lite, T200x, T300, T310, T500, T500 Pro and its Harry Potter Edition; Buds N1, N1 Pro, Q2, Q2s and Clip; Buds Wireless 2, 2 Neo, 2S, 3, 3 Neo, 5 ANC, 6, 6 ANC, 6 Neo and Pro; TechLife Buds and TechLife Buds T500 Pro; DIZO GoPods, GoPods D and Wireless | Built in, not yet tried on a real pair |
| **Nothing:** Ear (1), (2), (stick), (a), (open), (3) and (3a), and Ear; Headphone (1), (1) Pro and (a) | Built in, not yet tried on a real pair |
| **CMF:** Buds, Buds 2, 2 Plus, 2a, Neo, Pro and Pro 2; Clip Pro, Headphone Pro and Neckband Pro | Built in, not yet tried on a real pair |
| **Any other earbuds or headphones** | Battery and pop-ups only. [What that means](#any-other-headphones) |

OnePlus, OPPO and realme buds speak the same family of protocol, and Nothing and CMF have one of their own. earmark speaks both. It knows which modes, sounds and touches each model has and asks the buds what they support, so you only see what yours can do. Some of the oldest ones only tell their battery. Nothing and CMF get the names Nothing X uses, their own Custom and Advanced curves, Bass Enhance or Ultra Bass, and spatial audio, where the model has them. All models except the Nord Buds 4 Pro share one 3D design, and headphones have another. Buds newer than this list are treated like the recent ones. Nobody has confirmed the other models on real hardware yet, so if you have a pair, [tell us how it goes](https://github.com/nirajkhetre/earmark/issues/new).

### Any other headphones

<img src="docs/headphones.webp" alt="earmark on Windows with a pair of over-ear headphones: their battery as light that fills both cups" width="100%">

Connect any earbuds or headphones to Windows, whoever made them, and earmark shows what they tell about themselves:

- **Google Fast Pair:** headphones that support it tell the battery of each bud and the case. Some also tell their noise mode, and can ring so you can find them.
- **Everything else:** many headphones tell Windows one battery level, and earmark shows that.

You get the same window and pop-ups. Noise modes, sounds and touches can't be changed here: each maker has its own protocol for that. earmark sends other makers' headphones two things only: a question about their noise mode, and the ring when you press it.

## Features

### Pop-ups that tell you what your buds are doing

<img src="docs/earmark-popups.webp" alt="earmark pop-ups at the top of the Windows desktop: buds connected with the battery of each one, noise cancelling levels and the switch to a phone in a small pill, and game mode turning on and off" width="620">

Keep earmark in the tray. A card drops from the top of the screen when the buds connect, when only one is out, when one goes into an ear or the case, and when a battery is low or full. Noise modes and equalizer curves get a small pill. Game mode gets a look of its own. Each has its own sound, and you can turn the sounds or the pop-ups off.

### Everything else

| | |
|---|---|
| <img src="docs/sound.webp" alt="Ten-band equalizer for OnePlus Nord Buds 4 Pro on Windows, with BassWave, 3D audio and shooter sound"> | <img src="docs/touch.webp" alt="Setting a triple tap on the left bud to mute the microphone of a Windows PC"> |
| **Equalizer.** The sounds your buds come with, plus curves you draw, saved on the buds. BassWave, 3D audio and shooter sound where the buds have them. | **Touch controls.** Choose what each touch does on each bud. A tap or a hold can also act on the PC: mute the microphone, take a screenshot, lock it, open an app or press keys. |
| <img src="docs/devices.webp" alt="The Devices view: the earbuds between a Windows laptop that is playing and a connected phone"> | <img src="docs/apps.webp" alt="Per-app rules: noise mode, equalizer and game mode that change with the Windows app in front"> |
| **Two devices.** See whether the PC or the phone is playing, with a pop-up when it switches. Keep the priority on Automatic or pick a device. | **Per-app rules.** Noise, equalizer and game mode follow the app in front, and go back when you leave it. Make the same choice in an app three times, and earmark offers to remember it. |
| <img src="docs/buds.webp" alt="Settings for the buds: auto-pause, game mode, low latency, Swift Pair, Someone's talking and pop-ups"> | <img src="docs/enco.webp" alt="earmark connected to OPPO Enco X4, with adaptive noise control and the battery of each bud and the case"> |
| **The buds.** Auto-pause, game mode, low latency, Swift Pair, voice prompt volume, find my buds. | **Other models.** The same app with OPPO Enco X4: other noise modes and sounds, and the shared 3D design. |

- **Noise control:** every mode your buds have, such as Low, Medium, Max, Smart, Adaptive and Transparency. `Ctrl` + `Alt` + `N` flips between noise cancelling and transparency from anywhere.
- **Someone's talking:** switches to transparency while a person near the PC speaks, then back. Off until you turn it on. It listens with the PC's own microphone, on the PC, and keeps nothing.
- **Battery you can see:** each bud and the case fill with light up to their real level.
- **A live 3D view:** take a bud out, wear it or put it back, and the picture does the same, in light or dark to match your pair.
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

## FAQ

**Is there a HeyMelody app for Windows or PC?**
Not an official one: HeyMelody is made for Android and iOS. earmark is an independent app that covers the same settings on Windows for OnePlus, OPPO and realme earbuds.

**Is there a Nothing X app for Windows or PC?**
Not an official one. earmark controls Nothing and CMF earbuds and headphones from Windows: noise cancelling, equalizer, touches, low lag mode and battery. It was built from protocol notes and still needs someone with a real pair to try it.

**Will it work with my earbuds?**
OnePlus, OPPO, realme, Nothing and CMF earbuds are most likely in the [list above](#supported-earbuds), and get all the controls they have. Any other earbuds or headphones show their battery, with [the same pop-ups](#any-other-headphones). Only the Nord Buds 4 Pro have been tested on a real pair so far, so on other models something may be missing or have another name.

**How do I see the battery of my headphones in Windows?**
Connect them and open earmark. It shows the level of each bud and the case if the headphones support Google Fast Pair, or else the one level that Windows knows.

**How do I change noise cancelling on OnePlus, OPPO, realme, Nothing or CMF earbuds from a laptop?**
Open earmark and pick a level, press `Ctrl` + `Alt` + `N`, or set a rule so it changes with the app you're using.

**Do I still need my phone?**
Not for the settings above. For firmware updates, yes: earmark never sends firmware commands, and they are blocked in the code.

**Earmark can't find my buds.**
Check that they are connected in Windows. If you renamed them, earmark only shows their battery: set the `EARMARK_NAME` environment variable to the new name to get the controls back. That does not work for Nothing and CMF yet: give those their own name back.

**Can I use LHDC or Hi-Res on Windows?**
No. Windows has no LHDC, so the buds play over AAC.

**Is this made by OnePlus, OPPO, realme or Nothing?**
No. It is unofficial and not affiliated with any of them.

## Known limits

- Find my buds, shooter sound, voice prompt volume, turning two devices on or off, choosing a priority device and disconnecting one are built from the protocol notes and not yet confirmed on real buds.
- The ring refuses to start while a bud is in an ear. With other makers' headphones earmark can't tell, so take them off first.
- Touches that act on the PC need earmark running. Without it, those touches do nothing.
- Someone's talking can't tell voices apart, so your own voice counts too. A ringtone or steady knocking can also set it off, and it can miss speech in a loud room.
- For models other than the Nord Buds 4 Pro, the names of the sounds come from protocol notes and may differ from HeyMelody, realme Link or Nothing X.
- Nothing and CMF were tested against a simulated pair only. The button and dial on some CMF cases, the hearing test, Hi-Res codecs and the Ear (note) stay in their own apps. earmark can't tell which of two connected devices has the sound, because these buds don't say.
- The part for other makers' headphones was tested by treating the Nord Buds 4 Pro as an unknown pair. No other make has been tried yet, and neither has the ring.
- Headphones that tell only one level may have it in steps of 10%, and some don't tell any.
- With two pairs connected at once, earmark shows the ones it can control first.
- The case light in the model turns red at 20% or less. That is an estimate, because OnePlus doesn't publish the figure.

## For developers

| Command | What it does |
|---|---|
| `earmark --check` | Protocol checks, no buds needed |
| `earmark --tray` | Starts without opening the window. Start with Windows uses this. |
| `earmark --demo` | Plays every pop-up with made-up buds. Name some to see only those (`--demo noise game-on`), add `silent` for no sound. |
| `earmark --try` | Changes each setting on real buds, confirms it, puts it back. You will hear it. |
| `earmark --listen` | Prints what the connected headphones tell for 20 seconds, and changes nothing. Useful in a bug report. |
| `earmark --shot out.png` | Saves a picture of the real window and quits |

To work on the look with made-up data, run `python -m http.server` here and open `ui.html` or `pop.html`. `pop.check.js` plays every pop-up in every state and lists text that does not fit.

`dotnet publish -c Release --self-contained` makes the single file on the releases page.

- **Protocol (`Buds.cs`).** The buds listen on a Bluetooth serial channel (RFCOMM, service `0000079A-D102-11E1-9B23-00025B00A5A5`). earmark opens it, reads everything once, then waits for pushes. The few things buds don't announce, it asks for every few seconds. Other makers' headphones are heard through [Fast Pair's message stream](https://developers.google.com/nearby/fast-pair/specifications/extensions/messagestream) (service `DF21FE2C-2515-4FDB-8886-F12C4D67927C`), or else through the battery level Windows keeps for hands-free headsets. The window only shows what the buds report, so every change is read back.
- **Nothing and CMF (`Nothing.cs`).** Their own protocol on their own service (`AEAC4A03-DFF5-498F-843A-34487CF133EB`), turned into the same state, so the window and the pop-ups don't know the difference. Only commands on a short list can be sent. `--check` runs it against a simulated pair on a local socket.
- **Models (`Models.cs`).** One line for each model: its noise modes, sounds, switches and touches.
- **Window (`ui.html`, `stage.js`).** WebView2 with plain WebGL2 and no library. The 3D model is built from scratch by `model/build.py` (numpy, scipy, scikit-image) into `buds.bin`, with `common` into `common.bin`, the design the other models share, and with `phones` into `phones.bin`, the headphones; run it again only to change a shape.
- **Pop-ups (`Popup.cs`, `pop.html`).** They load when the buds connect, sleep between cards, never take the focus, and stay away while an exclusive full-screen game or a presentation owns the screen.
- **Sounds (`model/sound.py`).** Composed from scratch with numpy, scipy and ffmpeg into `sounds/`.
- **Website (`index.html`).** GitHub Pages serves this folder as it is, so the site runs the same `stage.js`, `pop.html` and `ui.html` as the app.

## Credits

Written from the protocol notes of [QuickBuds](https://github.com/spizganed/QuickBuds) (GPL-3.0) and [nordbuds](https://github.com/chirag3082/nordbuds) (MIT), and for Nothing and CMF from what [nothing-ear-linux](https://github.com/SebastienDuruz/nothing-ear-linux) (MIT), [something-x](https://github.com/SoaOaoS/something-x) (MIT), [nothing-headphone-a-windows](https://github.com/pechenyka228/nothing-headphone-a-windows) (MIT), [ear-web](https://github.com/radiance-project/ear-web) (AGPL-3.0) and [swift-nothing-ear](https://github.com/bestK1ngArthur/swift-nothing-ear) (GPL-3.0) found out. No code is copied from any of them. The download includes .NET and the WebView2 SDK by Microsoft, under [their own licenses](THIRD-PARTY-NOTICES.txt).

earmark is released under the [MIT license](LICENSE). OnePlus, Nord Buds, OPPO, Enco, HeyMelody, realme, DIZO, Nothing, CMF and Google Fast Pair are trademarks of their owners, named here only to say what the app works with.
