<a href="https://nirajkhetre.github.io/earmark/"><img src="docs/banner.webp" alt="earmark: your headphones can do more. Every song tuned as it plays, a live battery and pop-ups, on Windows" width="100%"></a>

<h1 align="center">earmark: get more out of any headphones on Windows</h1>

<p align="center">
  <b>Keep the pair you love. Hear and do more with it.</b><br>
  Sound tuned for your pair and for every song, one laptop playing to two people, a battery you can see, and pop-ups that keep you posted.<br>
  Free, open source, and for any headphones: Bluetooth, USB or on a cable.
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
  <a href="https://youtu.be/Qyw34XbXeIg"><b>Watch the film</b></a> ·
  <a href="#what-any-pair-gets">Features</a> ·
  <a href="#works-super-well-with">Works super well with</a> ·
  <a href="#faq">FAQ</a>
</p>

<img src="docs/earmark-window.webp" alt="The earmark window on Windows: a song on its way to the earbuds, shaped by a curve and compared with the original, the next song getting a curve of its own, then the battery of each bud, transparency, and a bud leaving the ear and going back in" width="100%">

Most headphones can do more than a PC asks of them. Windows sends every song the same way, players turn loud ones down, and the battery is a small number in a menu, if it is there at all. earmark adds what is missing around the pair you already have: a sound that fits it and each song, the volume your player took away, a second pair for a friend, and one good-looking window that shows what your headphones are doing.

<a href="https://youtu.be/Qyw34XbXeIg"><img src="docs/film.webp" alt="Your headphones can do more. Watch the earmark film on YouTube, 34 seconds, with sound" width="100%"></a>

## What any pair gets

### Every song gets its own sound

<img src="docs/music.webp" alt="The Music page of earmark: a song's cover on the left, its sound as coloured strands shaped by a ten-band curve, and the earbud it flows into" width="100%">

Turn on **Music**, and earmark listens to what plays in Spotify, YouTube or any other player and shapes it on its way to your headphones. Your headphones need no equalizer of their own for it.

- **A curve for each song.** It compares the song with how well-balanced music is usually spread from bass to treble, then evens out what sticks out: harshness, boom, thin bass. A song that is balanced already stays as it is. It remembers the song for next time.
- **Your own curve.** Drag across the bands to draw one for this song only.
- **Louder, without clipping.** Players turn loud songs down. *Even* makes everything about equally loud. *Louder* gives back what the player took away, up to 6 dB, while a limiter holds the peaks.
- **Full at low volume.** Ears lose bass first when it's quiet. This gives some of it back as you turn the volume down.
- **Hold to hear the original**, whenever you want to compare.

It is off until you turn it on. It needs no Spotify login, driver or virtual cable. It adds about 40 ms of delay, and leaves calls alone.

### Tuned for your pair

<img src="docs/pair.webp" alt="earmark evening out a pair of headphones: the curve that undoes what a lab measured, on its way into the headphones" width="100%">

Every pair colours sound in its own way: a bit too much bass, a sharp edge in the treble. With **Music** on, earmark can undo that under every song. Press the button next to **Your pair**.

- **Measured in a lab:** curves for 6,032 headphones and earbuds come with the app, from the open [AutoEq](https://github.com/jaakkopasanen/AutoEq) project. earmark picks yours by its name, or you search for it.
- **Not measured, or not to your taste?** Take the listening test with a song you know. Eight times you hear two versions, equally loud and in random order, and pick the better one. The curve that comes out is yours.

### Listen together

<img src="docs/together.webp" alt="One laptop playing to two pairs of headphones at once in earmark, each with its own volume" width="100%">

One laptop, one film, two people. Connect a second pair and press **Play to both**: you hear the same, each at your own volume. Any mix of Bluetooth, USB and cable. Two Bluetooth pairs at once depend on your PC's Bluetooth, so if that stutters, put one of them on a cable.

### Music that stops when they leave

When your headphones run out or disconnect, Windows carries on through the speakers, for everyone to hear. earmark pauses the player instead. You can turn that off.

### A battery you can see

<img src="docs/headphones.webp" alt="earmark on Windows with a pair of over-ear headphones: their battery as light that fills both cups" width="100%">

Your headphones fill with light up to the level they report.

- **With Google Fast Pair:** the battery of each bud and the case. Some pairs also tell their noise mode, and can ring so you can find them.
- **Without it:** the one level that many headphones give Windows. A few give none.
- **On USB or a cable:** there is no level to show, so the window opens on your music instead.

### Pop-ups that tell you what is going on

<img src="docs/earmark-popups.webp" alt="earmark pop-ups at the top of the Windows desktop: earbuds connected with the battery of each one, noise cancelling levels and the switch to a phone in a small pill, game mode, and a pair of over-ear headphones connecting" width="620">

Keep earmark in the tray. A card drops from the top of the screen when your headphones connect or leave, and when their battery is low or full. With pairs that tell more, also when one bud is out, goes into an ear or lands in the case. Noise modes and equalizer curves get a small pill, and game mode gets a look of its own. Each has its own sound, and you can turn the sounds or the pop-ups off.

### And it stays out of the way

- **A live 3D view:** earbuds or headphones, in light or dark to match yours. With pairs that can tell, take a bud out, wear it or put it back, and the picture does the same.
- **Light on your PC:** it waits for your headphones to report changes instead of asking, and stops drawing when you aren't looking.
- **Private:** no account and no telemetry, and earmark itself sends nothing over the internet. Its window is drawn by Microsoft Edge WebView2, a part of Windows, which contacts Microsoft on its own, for example to check the address of the app's built-in page. With Music on, the names of songs and their curves are kept in a file on your PC, up to 3,000 of them.

## Works super well with

These pairs hand their own controls to your PC too, so earmark can stand in for their phone app: noise cancelling, equalizer, touches and more. Over 150 models: 149 by name, and Sony's, which say themselves what they can do.

| Pair | Status |
|---|---|
| **OnePlus Nord Buds 4 Pro** | Tested on a real pair, firmware 158.158.105. It has a 3D model of its own. |
| **OnePlus:** Buds, Buds 3, 3V, 4, N, V, Z and Z2; Buds Pro, Pro 2, Pro 2R, Pro 3 and Pro 4; Buds Ace, Ace 2 and Ace 3; Buds Clip, Open Buds and Flow Buds; Nord Buds, Nord Buds CE, 2, 2r, 3, 3r, 3 Pro and 4; Bullets Wireless Z2 ANC and Z3 | Full controls built in, not yet tried on a real pair |
| **OPPO:** Enco X, X2, X3, X3i, X3s and X4; Enco Free, Free2, Free2i, Free3 and Free4; Enco Air, Air Lite, Air2, Air2i, Air2 Pro, Air3, Air3i, Air3s, Air3 Pro, Air4, Air4i, Air4s, Air4 Pro, Air5, Air5s and Air5 Pro; Enco Buds, Buds2, Buds2 Pro, Buds3, Buds3s, Buds3 Pro and Buds3 Pro+; Enco R, R Pro, R2, R3, R3 Pro, R4 and R5; Enco Clip, Clip2, Play, W11, W31, W31 Lite, W51, M31, M33 and O-Free | Full controls built in, not yet tried on a real pair |
| **realme:** Buds Air, Air 2, Air 2 Neo, Air 3, Air 3 Neo, Air 3S, Air 5, Air 5 Pro, Air6, Air6 Pro, Air7, Air7 Pro, Air8, Air8 Pro, Air Neo and Air Pro; Buds T01, T100, T110, T200, T200 Lite, T200x, T300, T310, T500, T500 Pro and its Harry Potter Edition; Buds N1, N1 Pro, Q2, Q2s and Clip; Buds Wireless 2, 2 Neo, 2S, 3, 3 Neo, 5 ANC, 6, 6 ANC, 6 Neo and Pro; TechLife Buds and TechLife Buds T500 Pro; DIZO GoPods, GoPods D and Wireless | Full controls built in, not yet tried on a real pair |
| **Nothing:** Ear (1), (2), (stick), (a), (open), (3) and (3a), and Ear; Headphone (1), (1) Pro and (a) | Full controls built in, not yet tried on a real pair |
| **CMF:** Buds, Buds 2, 2 Plus, 2a, Neo, Pro and Pro 2; Clip Pro, Headphone Pro and Neckband Pro | Full controls built in, not yet tried on a real pair |
| **Sony:** the WH, WF and WI series, LinkBuds and ULT WEAR that work with the Sony Sound Connect app | Noise cancelling and ambient sound with its level, equalizer with Clear Bass, Speak-to-Chat, DSEE, two devices, touches and more. Checked against recordings of three real pairs (WH-1000XM3, WF-1000XM5 and LinkBuds Clip), not yet tried on one |

**Yours isn't here?** Connect it anyway. Everything under [What any pair gets](#what-any-pair-gets) is for every pair, whoever made it. Only its noise modes and touches stay in the maker's own app, because each maker has its own protocol for that. Over Bluetooth, earmark sends such a pair two things only: a question about its noise mode, and the ring when you press it.

Newer models from the makers above are treated like their recent ones. earmark knows which modes, sounds and touches each model has and asks the pair what it supports, so you only see what yours can do. Some of the oldest ones only tell their battery. Nobody has confirmed the models other than the Nord Buds 4 Pro on real hardware yet, so if you have one, [tell us how it goes](https://github.com/nirajkhetre/earmark/issues/new).

### What these pairs add

| | |
|---|---|
| <img src="docs/sound.webp" alt="A ten-band equalizer for earbuds on Windows, with BassWave, 3D audio and shooter sound"> | <img src="docs/touch.webp" alt="Setting a triple tap on the left bud to mute the microphone of a Windows PC"> |
| **Equalizer.** The sounds your buds come with, plus curves you draw, saved on the buds. BassWave, 3D audio and shooter sound where the buds have them. | **Touch controls.** Choose what each touch does on each bud. A tap or a hold can also act on the PC: mute the microphone, take a screenshot, lock it, open an app or press keys. |
| <img src="docs/devices.webp" alt="The Devices view: the earbuds between a Windows laptop that is playing and a connected phone"> | <img src="docs/apps.webp" alt="Per-app rules: noise mode, equalizer and game mode that change with the Windows app in front"> |
| **Two devices.** See whether the PC or the phone is playing, with a pop-up when it switches. Keep the priority on Automatic or pick a device. | **Per-app rules.** Noise, equalizer and game mode follow the app in front, and go back when you leave it. Make the same choice in an app three times, and earmark offers to remember it. |
| <img src="docs/buds.webp" alt="Settings for the buds: auto-pause, game mode, low latency, Swift Pair, Someone's talking and pop-ups"> | <img src="docs/enco.webp" alt="earmark connected to OPPO Enco X4, with adaptive noise control and the battery of each bud and the case"> |
| **The buds.** Auto-pause, game mode, low latency, Swift Pair, voice prompt volume, find my buds. | **Made for your model.** Each one gets its own modes and names. This is an OPPO Enco X4 with adaptive noise control. |

- **Noise control:** every mode your pair has, such as Low, Medium, Max, Smart, Adaptive and Transparency. `Ctrl` + `Alt` + `N` flips between noise cancelling and transparency from anywhere.
- **Someone's talking:** switches to transparency while a person near the PC speaks, then back. Off until you turn it on. It listens with the PC's own microphone, on the PC, and keeps nothing.

## Install

1. Pair your headphones with Windows as usual, under Bluetooth settings. On USB or a cable, just plug them in.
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

No headphones at hand? `earmark.exe --demo` plays every pop-up with made-up ones.

## FAQ

**Will it work with my headphones?**
It is made for every pair: Bluetooth, USB, or in the headphone socket. They all get [Music and pop-ups](#what-any-pair-gets), Bluetooth pairs also show the battery they report, and [over 150 models](#works-super-well-with) get their noise modes, sounds and touches too. So far it has been used on one real pair, the Nord Buds 4 Pro. If something is missing or odd on yours, [tell us](https://github.com/nirajkhetre/earmark/issues/new) and it can be fixed.

**Does it work with wired headphones or a USB headset?**
Yes, with Music and a pop-up when you plug them in. earmark follows the output that Windows plays to, and goes by what Windows calls it. If Windows takes yours for speakers, open earmark and press **Those are my headphones**. That also helps with a USB sound card or a monitor with a headphone socket. earmark remembers it. If it took speakers for headphones, choose Speakers under **Shown as**.

**How do I make my headphones sound better on a PC?**
Turn on Music. It evens out each song for you, *Your pair* evens out the headphones themselves, and *Louder* gives back the volume your player took away. In Spotify, also set the streaming quality to the highest, because Automatic may pick less.

**Can two people listen to one laptop with their own headphones?**
Yes. Connect both pairs, open **Together** and press **Play to both**. It works with any mix of Bluetooth, USB and cable. Whether two Bluetooth pairs play at once without stutter depends on the Bluetooth in your PC.

**How do I see the battery of my headphones in Windows?**
Connect them by Bluetooth and open earmark. It shows the level of each bud and the case if the headphones support Google Fast Pair, or else the one level that Windows knows. Wireless headsets with a USB stick of their own keep their level to their own app.

**Is there a HeyMelody app for Windows or PC?**
Not an official one: HeyMelody is made for Android and iOS. earmark is an independent app that covers the same settings on Windows for OnePlus, OPPO and realme earbuds.

**Is there a Nothing X app for Windows or PC?**
Not an official one. earmark controls Nothing and CMF earbuds and headphones from Windows: noise cancelling, equalizer, touches, low lag mode and battery. It was built from protocol notes and still needs someone with a real pair to try it.

**Is there a Sony Headphones Connect or Sound Connect app for Windows or PC?**
Not an official one: Sony's app is made for Android and iOS. earmark controls Sony headphones and earbuds from Windows: noise cancelling, ambient sound, equalizer, Speak-to-Chat and more. It was built from open notes and recordings, and still needs someone with a real pair to try it.

**How do I change noise cancelling on Sony, OnePlus, OPPO, realme, Nothing or CMF headphones from a laptop?**
Open earmark and pick a level, press `Ctrl` + `Alt` + `N`, or set a rule so it changes with the app you're using.

**Do I still need my phone?**
Not for the settings above. For firmware updates, yes: earmark never sends firmware commands, and they are blocked in the code.

**earmark can't find my headphones.**
Check that they are connected and that Windows plays to them. If earmark names another output, press **Those are my headphones**. If you renamed a pair from the list above, its own controls are missing: set the `EARMARK_NAME` environment variable to the new name to get the controls back. That does not work for Nothing, CMF and Sony yet: give those their own name back.

**Can I use LHDC or Hi-Res on Windows?**
Not with Windows itself: it has no LHDC. Depending on your pair, the sound goes over AAC, aptX or SBC. [BlueCaster](https://github.com/SeiyaFunaokaJP/BlueCaster), an app by someone else, sends LHDC through a second, separate USB Bluetooth stick. Nobody has tried it together with earmark yet.

**Is this made by a headphone brand?**
No. earmark is independent, and not affiliated with Sony, OnePlus, OPPO, realme, Nothing or any other maker.

## Known limits

- Music has been used on one real pair, the Nord Buds 4 Pro, with Spotify and Chrome. The rest was tested with test players on a virtual sound cable. It can't reach a player that takes the headphones for itself, such as Spotify with exclusive mode on. It hasn't been tried on Windows 10.
- The curve for a measured pair comes from one lab and the pair it had there. Yours, its ear tips and your ears differ a little, which is what the listening test is for.
- Listen together was measured between the laptop's own speakers and a virtual sound cable, where all of it arrived. Two real pairs haven't been tried yet, and neither have two Bluetooth pairs. The second one can be a moment behind, because every pair has its own delay.
- Pausing when the headphones leave was tested with a Windows media player. It needs a player that Windows can pause, and a PC that shows headphones and speakers as separate outputs. On many laptops the headphone socket and the speakers are one and the same, and then earmark can't notice.
- Use the volume of the PC or the buds with Music on. A slider inside a web page, such as YouTube's, makes the song itself quieter, and *Even* or *Louder* turns it up again.
- Find my buds, shooter sound, voice prompt volume, turning two devices on or off, choosing a priority device and disconnecting one are built from the protocol notes and not yet confirmed on real buds.
- The ring refuses to start while a bud is in an ear. With other makers' headphones earmark can't tell, so take them off first.
- Touches that act on the PC need earmark running. Without it, those touches do nothing.
- Someone's talking can't tell voices apart, so your own voice counts too. A ringtone or steady knocking can also set it off, and it can miss speech in a loud room.
- For models other than the Nord Buds 4 Pro, the names of the sounds come from protocol notes and may differ from HeyMelody, realme Link or Nothing X.
- Nothing and CMF were tested against a simulated pair only. The button and dial on some CMF cases, the hearing test, Hi-Res codecs and the Ear (note) stay in their own apps. earmark can't tell which of two connected devices has the sound, because these buds don't say.
- Sony was tested against recordings and a simulated pair only. They don't tell whether a bud is in an ear, so the picture can't show it. Listening modes, the noise cancelling optimizer, automatic power-off and the voice volume stay in Sony's app. On older ones, such as the WH-1000XM4, so does connecting and disconnecting devices. While a listening mode is on, the headphones lock the equalizer.
- The part for other makers' headphones was tested by treating the Nord Buds 4 Pro as an unknown pair. No other make has been tried yet, and neither has the ring.
- Headphones that tell only one level may have it in steps of 10%, and some don't tell any.
- With two Bluetooth pairs connected at once, earmark shows the ones it can control first. While a Bluetooth pair is connected, the window shows that one, and Music still follows the output Windows plays to.
- USB and wired headphones were tested with a virtual sound cable and with what Windows says about this kind of output. No real pair has been tried yet.
- The case light in the model turns red at 20% or less. That is an estimate, because OnePlus doesn't publish the figure.

## For developers

| Command | What it does |
|---|---|
| `earmark --check` | Protocol checks, no buds needed |
| `earmark --tray` | Starts without opening the window. Start with Windows uses this. |
| `earmark --demo` | Plays every pop-up with made-up buds. Name some to see only those (`--demo noise game-on`), add `silent` for no sound. |
| `earmark --try` | Changes each setting on real buds, confirms it, puts it back. You will hear it. |
| `earmark --listen` | Prints what the connected headphones tell for 20 seconds, and changes nothing. Useful in a bug report. |
| `earmark --song 20` | Tunes what plays for 20 seconds and prints what it hears. Add `even` or `louder`, then the name of a measured pair. |
| `earmark --together` | Lists what this PC can play to at the same time |
| `earmark --shot out.png` | Saves a picture of the real window and quits |

To work on the look with made-up data, run `python -m http.server` here and open `ui.html` or `pop.html`. `pop.check.js` plays every pop-up in every state and lists text that does not fit.

`dotnet publish -c Release --self-contained` makes the single file on the releases page.

- **Protocol (`Buds.cs`).** The buds listen on a Bluetooth serial channel (RFCOMM, service `0000079A-D102-11E1-9B23-00025B00A5A5`). earmark opens it, reads everything once, then waits for pushes. The few things buds don't announce, it asks for every few seconds. Other makers' headphones are heard through [Fast Pair's message stream](https://developers.google.com/nearby/fast-pair/specifications/extensions/messagestream) (service `DF21FE2C-2515-4FDB-8886-F12C4D67927C`), or else through the battery level Windows keeps for hands-free headsets. Headphones on USB or a cable are known only by what Windows says about the output it plays to. The window only shows what the buds report, so every change is read back.
- **Nothing and CMF (`Nothing.cs`).** Their own protocol on their own service (`AEAC4A03-DFF5-498F-843A-34487CF133EB`), turned into the same state, so the window and the pop-ups don't know the difference. Only commands on a short list can be sent. `--check` runs it against a simulated pair on a local socket.
- **Sony (`Sony.cs`).** Their protocol in both of its versions (`956C7B26-D49A-4BA8-B03F-B17D393CB6E2` and `96CC203E-5068-46AD-B32D-E316F5E069BA`). Every message is confirmed, and they list their own features, so there is no table of models. Only commands on a short list can be sent, and a firmware question from the headphones is never answered. `--check` replays what real pairs were recorded saying.
- **Music (`Song.cs`, `Tuner.cs`).** Takes one app's sound from Windows with process loopback, measures its bands and its loudness (ITU-R BS.1770), and plays it through ten filters and a look-ahead limiter. The app's own sound is turned down by 100 dB meanwhile. If earmark ever crashes, a second small process gives it back. The balance it aims for follows [Pestana et al., 2013](https://joshreiss.github.io/documents/2013/Pestana%20Ma%20Reiss%20-%20AES135.pdf), measured on decades of hit songs.
- **Your pair (`Pairs.cs`, `pairs.txt`).** One line for each measured pair: ten gains that undo its own sound. The listening test starts with big steps in bass, voices, treble and warmth, and ends with small ones.
- **Together (`Together.cs`).** Takes the sound of the output Windows plays to and sends it to a second one. The two clocks drift apart, so it plays a hair faster or slower to keep up.
- **Models (`Models.cs`).** One line for each model: its noise modes, sounds, switches and touches.
- **Window (`ui.html`, `stage.js`).** WebView2 with plain WebGL2 and no library. The 3D model is built from scratch by `model/build.py` (numpy, scipy, scikit-image) into `buds.bin`, with `common` into `common.bin`, the design the other models share, and with `phones` into `phones.bin`, the headphones; run it again only to change a shape.
- **Pop-ups (`Popup.cs`, `pop.html`).** They load when the buds connect, sleep between cards, never take the focus, and stay away while an exclusive full-screen game or a presentation owns the screen.
- **Sounds (`model/sound.py`).** Composed from scratch with numpy, scipy and ffmpeg into `sounds/`.
- **Website (`index.html`).** GitHub Pages serves this folder as it is, so the site runs the same `stage.js`, `pop.html` and `ui.html` as the app.

## Credits

Written from the protocol notes of [QuickBuds](https://github.com/spizganed/QuickBuds) (GPL-3.0) and [nordbuds](https://github.com/chirag3082/nordbuds) (MIT), and for Nothing and CMF from what [nothing-ear-linux](https://github.com/SebastienDuruz/nothing-ear-linux) (MIT), [something-x](https://github.com/SoaOaoS/something-x) (MIT), [nothing-headphone-a-windows](https://github.com/pechenyka228/nothing-headphone-a-windows) (MIT), [ear-web](https://github.com/radiance-project/ear-web) (AGPL-3.0) and [swift-nothing-ear](https://github.com/bestK1ngArthur/swift-nothing-ear) (GPL-3.0) found out. Sony's part is written from what [SonyHeadphonesClient](https://github.com/mos9527/SonyHeadphonesClient) (MIT) by mos9527 and [the original](https://github.com/Plutoberth/SonyHeadphonesClient) (MIT) by Plutoberth found out, and checked against the recordings that come with it. No code is copied from any of them. The curves of measured pairs come from [AutoEq](https://github.com/jaakkopasanen/AutoEq) (MIT) by Jaakko Pasanen, and from the people whose measurements it collects. The music in the film is [Horizons](https://freemusicarchive.org/music/beat-mekanik/single/horizons-1/) by JMHBM (Beat Mekanik), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), shortened. The download includes .NET and the WebView2 SDK by Microsoft, under [their own licenses](THIRD-PARTY-NOTICES.txt).

earmark is released under the [MIT license](LICENSE). OnePlus, Nord Buds, OPPO, Enco, HeyMelody, realme, DIZO, Nothing, CMF, Sony, LinkBuds, DSEE and Google Fast Pair are trademarks of their owners, named here only to say what the app works with.
