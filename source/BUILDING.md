# Building PedalScribe

A minimal transcription player for Windows. It has a dark waveform view and supports the VEC Infinity IN-USB-3 foot pedal.

## Automatic builds (GitHub)

To publish a new version, change the number in `source/version.txt` (for example 5 → 6) and push to `main`. GitHub then builds the portable `PedalScribe.exe` and the installer `PedalScribe-Setup.exe` on Windows, and publishes both as release `v6` with `README.txt` attached. The installer is made with Inno Setup from `installer.iss`, using a pinned compiler downloaded during the build.

Pushing a tag like `v6` does the same thing. So does **Actions → Build and release → Run workflow** with a version filled in. Leave the version blank there for a test build without a release.

## Build (one time)

1. Install the .NET 8 SDK: `winget install Microsoft.DotNet.SDK.8`
2. Double-click **build.bat**.
3. You get `dist\PedalScribe.exe`. It's a single self-contained file, so copy it anywhere. The PC you run it on doesn't need .NET installed.

## Controls

| Action | Foot pedal | Keyboard | Mouse |
|---|---|---|---|
| Play / pause | Center (see Play pedal below) | Space or F9 | ▶ button |
| Rewind (hold) | Left | Left arrow or F7 | ◀◀ button (hold) |
| Fast-forward (hold) | Right | Right arrow or F8 | ▶▶ button (hold) |
| Jump to start / end | | Home / End | ⏮ ⏭ buttons |
| Jump to a spot | | | Click the waveform |
| Zoom | | Ctrl+1 / Ctrl+3, Ctrl+F to fit | Mouse wheel (Shift+wheel scrolls) |

* **Play pedal: Tap / Hold** (switch in the top-right). Tap means tap the center pedal to play and tap again to pause. Hold means it plays only while the center pedal is held down and pauses when you let go. The choice is remembered between launches. Space and F9 always toggle.
* **RW/FF pedals: Tap / Hold** (switch next to it). Hold, the default, moves while the pedal is held. Tap means tap once to start rewinding or fast-forwarding and tap the same pedal again to stop. Tapping the other pedal switches direction, tapping center stops and plays, and it stops by itself at the start or end of the file. The keyboard and on-screen buttons always work as hold.
* While RW/FF is held, playback pauses and the playhead moves at the **RW/FF speed** (5× by default). When you let go, playback resumes from the new spot if it was playing before.
* The pedal also works when another program (Word, Eclipse) is the active window. The keyboard shortcuts only work while PedalScribe is the active window.
* Open files with File > Open (Ctrl+O), by dragging a file onto the window, or with "Open with…". It plays MP3, WAV, M4A and WMA.
* Volume goes up to 200% for quiet recordings.

## Foot pedal notes

* The app finds the pedal by its USB ID, `05F3:00FF` (VEC / PI Engineering). No driver or other software is needed, and it reconnects on its own if the pedal is unplugged.
* The three boxes in the top-right light up as each pedal is pressed. The far right of the status bar shows the raw bytes the pedal sends.
* If a pedal does the wrong thing, write down the raw bytes shown for each pedal. That's enough to fix the mapping in `FootPedal.cs`.

## Files

* `MainForm.cs`: window layout and transport logic (play/pause, hold-to-RW/FF)
* `AudioEngine.cs`: decoding and playback (NAudio, WaveOut)
* `WaveformPeaks.cs`: background waveform analysis (min/max/RMS pyramid)
* `WaveformView.cs`: the waveform, time ruler and playhead
* `Controls.cs`: transport buttons, timecode readout, level meter, pedal indicator
* `FootPedal.cs`: USB HID reader for the VEC Infinity pedal
* `Theme.cs`: dark colors, dark title bar and menus
