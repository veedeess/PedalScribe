PedalScribe
===========
Transcription player with foot pedal control.
Load an audio file, then control it with the VEC Infinity foot pedal
while you type in another program.


GETTING STARTED
---------------
There are two versions. Pick one:
  PedalScribe-Setup.exe   Installer. Adds a Start Menu shortcut and an
                          uninstaller. No admin rights needed.
  PedalScribe.exe         Portable. A single file, nothing to install.
                          Run it from anywhere, even a USB stick.

1. Installer: run PedalScribe-Setup.exe and click through. You can add a
   desktop shortcut and put PedalScribe in the "Open with" menu for audio
   files. Afterwards, start it from the Start Menu. To remove it later,
   go to Settings > Apps.
   Portable: put PedalScribe.exe wherever you like and double-click it.
   - The first time, Windows may show "Windows protected your PC".
     Click "More info", then "Run anyway".
2. Plug in the foot pedal. You can do this before or after opening the program.
3. Open a recording in any of these ways:
   - File > Open (Ctrl+O)
   - Drag the file onto the window
   - Right-click the file > Open with > PedalScribe
   MP3, WAV, M4A and WMA files all work.
4. Click into your transcription program and use the pedal.
   The pedal works even when PedalScribe isn't the window in front.


FOOT PEDAL
----------
  Left pedal    Rewind
  Center pedal  Play / Pause
  Right pedal   Fast-forward

How the pedals behave is set with the two switches at the top right:

  PLAY PEDAL      Tap   Tap to play, tap again to pause.
                  Hold  Plays while the pedal is held down,
                        pauses when you let go.

  RW/FF PEDALS    Hold  Rewinds / fast-forwards while held,
                        stops when you let go.
                  Tap   Tap once to start rewinding / fast-forwarding,
                        tap the same pedal again to stop.
                        Tap the other side pedal to switch direction.
                        Tap center to stop right there and play.

If the audio was playing when you rewind or fast-forward, it picks
back up from the new spot as soon as you stop.

The program remembers your switch settings the next time you open it.

The three pedal boxes at the top right light up as you press each pedal.
If they say "No pedal", check the USB plug. The program reconnects
by itself as soon as the pedal is plugged in.


MARKERS
-------
Drop numbered markers anywhere in the recording to come back to later.

  Add a marker    Press M, or click the flag button next to the
                  transport buttons. It goes where the playhead is.
                  You can also right-click the waveform > Add marker here.
  Jump to one     Markers are numbered 1, 2, 3... automatically.
                  Press a number key to jump to that marker
                  (1-9, and 0 for marker 10).
  Label one       Double-click its flag and type a label,
                  e.g. "Witness sworn in".
  Rename/delete   Right-click a flag.
  See them all    The Markers menu lists every marker with its time.
                  Click one to jump there.

Markers are saved automatically and come back the next time you open
the same file. If you delete one, the next new marker reuses its number.


KEYBOARD
--------
(These only work while PedalScribe is the window in front.)

  Space or F9          Play / Pause
  Left arrow or F7     Rewind (hold)
  Right arrow or F8    Fast-forward (hold)
  Home                 Jump to the beginning
  End                  Jump to the end
  M                    Add a marker at the playhead
  1-9, 0               Jump to marker 1-9 (0 = marker 10)
  Ctrl+O               Open a file
  Ctrl+1 / Ctrl+3      Zoom in / out on the waveform
  Ctrl+F               Fit the whole recording on screen
  F1                   Show the controls list


MOUSE
-----
  Click the waveform     Jump to that spot
  Click a marker flag    Jump to that marker
  Double-click a flag    Label the marker
  Right-click            Add a marker here / rename or delete a marker
  Mouse wheel            Zoom in / out
  Shift + mouse wheel    Scroll left / right
  On-screen buttons      Start, Rewind (hold), Play/Pause,
                         Fast-forward (hold), End, Add marker (flag)


THE SCREEN
----------
  Timecode     The big green clock is the current position
               (hours:minutes:seconds.tenths). The total length
               is shown underneath.
  Meters       L/R bars show how loud the audio is right now.
  Vol          Playback volume. It goes up to 200% for quiet recordings.
  RW/FF speed  How fast rewind / fast-forward move.
               5 = five times normal speed. Lower it for small,
               precise backups. Raise it to cover ground quickly.
  Waveform     The picture of the recording. The red line is where
               you are. On long files it takes a few seconds to draw
               in, but you can start playing right away.


TROUBLESHOOTING
---------------
  "No pedal" showing
      Unplug the pedal and plug it back in, or try another USB port.
      Give it a couple of seconds to show up.

  A pedal does the wrong thing
      Look at the bottom-right corner of the window. It shows a row of
      numbers each time a pedal is pressed. Note what each pedal shows
      and pass it along so the setup can be adjusted.

  No sound
      Check the Vol slider and the Windows volume. Make sure your
      headphones or speakers are the default playback device in
      Windows sound settings.

  File won't open
      Try converting the recording to MP3 or WAV.
