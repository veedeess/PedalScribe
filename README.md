<p align="center"><img src="source/PedalScribe_logo.png" width="160" alt="PedalScribe logo"></p>

# PedalScribe

PedalScribe is a transcription player for Windows that you control with a foot pedal. Load an audio file, then use the VEC Infinity foot pedal while you type in another program.

**Download** from the [latest release](https://github.com/veedeess/PedalScribe/releases/latest). Pick one:

- **PedalScribe-Setup.exe**: installer. Adds a Start Menu shortcut and an uninstaller. No admin rights needed.
- **PedalScribe.exe**: portable. A single file with nothing to install, so you can run it from anywhere, even a USB stick.

---

## Getting started

1. Install or unpack it:
   - **Installer:** run `PedalScribe-Setup.exe` and click through. You can add a desktop shortcut and put PedalScribe in the **Open with** menu for audio files. Afterwards, start it from the Start Menu. To remove it later, go to **Settings → Apps**.
   - **Portable:** put `PedalScribe.exe` wherever you like (Desktop, Documents…) and double-click it.

   The first time, Windows may show **"Windows protected your PC"**. Click **More info → Run anyway**.
2. Plug in the foot pedal. You can do this before or after opening the program.
3. Open a recording in any of these ways:
   - **File > Open** (Ctrl+O)
   - Drag the file onto the window
   - Right-click the file → **Open with → PedalScribe** (with the installer, it's listed there automatically)

   MP3, WAV, M4A and WMA files all work.
4. Click into your transcription program and use the pedal. The pedal works even when PedalScribe isn't the window in front.

## Foot pedal

| Pedal | Does |
|---|---|
| Left | Rewind |
| Center | Play / Pause |
| Right | Fast-forward |

How the pedals behave is set with the two switches at the top right:

**Play pedal**
- **Tap**: tap to play, tap again to pause.
- **Hold**: plays while the pedal is held down, pauses when you let go.

**RW/FF pedals**
- **Hold**: rewinds or fast-forwards while held, stops when you let go.
- **Tap**: tap once to start rewinding or fast-forwarding, and tap the same pedal again to stop. Tap the other side pedal to switch direction, or tap center to stop right there and play.

If the audio was playing when you rewind or fast-forward, it picks back up from the new spot as soon as you stop. The program remembers your switch settings the next time you open it.

The three pedal boxes at the top right light up as you press each pedal. If they say **No pedal**, check the USB plug. The program reconnects by itself as soon as the pedal is plugged in.

## Markers

Drop numbered markers anywhere in the recording to come back to later.

- **Add a marker:** press **M**, or click the flag button next to the transport buttons. It goes where the playhead is. You can also right-click the waveform → **Add marker here**.
- Markers are numbered automatically (1, 2, 3…). Press a **number key** to jump straight to that marker: **1–9**, and **0** for marker 10.
- **Label a marker:** double-click its flag and type a label (e.g. "Witness sworn in").
- **Rename or delete:** right-click a flag.
- **See them all:** the **Markers** menu lists every marker with its time. Click one to jump there.
- Markers are saved automatically and come back the next time you open the same file. If you delete one, the next new marker reuses its number.

## Keyboard

These only work while PedalScribe is the window in front.

| Key | Does |
|---|---|
| Space or F9 | Play / Pause |
| Left arrow or F7 | Rewind (hold) |
| Right arrow or F8 | Fast-forward (hold) |
| Home / End | Jump to the beginning / end |
| M | Add a marker at the playhead |
| 1–9, 0 | Jump to marker 1–9 (0 = marker 10) |
| Ctrl+O | Open a file |
| Ctrl+1 / Ctrl+3 | Zoom in / out on the waveform |
| Ctrl+F | Fit the whole recording on screen |
| F1 | Show the controls list |

## Mouse

| Action | Does |
|---|---|
| Click the waveform | Jump to that spot |
| Click a marker flag | Jump to that marker |
| Double-click a marker flag | Label it |
| Right-click | Add a marker here / rename or delete a marker |
| Mouse wheel | Zoom in / out |
| Shift + mouse wheel | Scroll left / right |
| On-screen buttons | Start, Rewind (hold), Play/Pause, Fast-forward (hold), End, Add marker (flag) |

## The screen

- **Timecode**: the big green clock is the current position (hours:minutes:seconds.tenths). The total length is shown underneath.
- **Meters**: the L/R bars show how loud the audio is right now.
- **Vol**: playback volume. It goes up to 200% for quiet recordings.
- **RW/FF speed**: how fast rewind and fast-forward move. 5 means five times normal speed. Lower it for small, precise backups and raise it to cover ground quickly.
- **Waveform**: the picture of the recording. The red line is where you are. On long files it takes a few seconds to draw in, but you can start playing right away.

## Troubleshooting

- **"No pedal" showing:** unplug the pedal and plug it back in, or try another USB port. Give it a couple of seconds to show up.
- **A pedal does the wrong thing:** look at the bottom-right corner of the window. It shows a row of numbers each time a pedal is pressed. Note what each pedal shows and pass it along so the setup can be adjusted.
- **No sound:** check the Vol slider and the Windows volume. Make sure your headphones or speakers are the default playback device in Windows sound settings.
- **File won't open:** try converting the recording to MP3 or WAV.

---

Building from source: see [source/BUILDING.md](source/BUILDING.md).
