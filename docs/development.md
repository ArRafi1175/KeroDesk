# KeroDesk development status

## Art and animation

The first milestone created Kero-chan’s original frog hoodie, front/side/back sheet, gestures and props, poses, and a starter overlay. Version 0.2.0 adds a revised transparent cel master, runtime vector eyes and mouths, six editable rig layers, and cursor-linked gaze. The grab uses the point where the mouse picked up the character. Head tilt, sleeve lag, leg swing, and the drop spring respond independently.

- **assets/characters/kero-cel.png** is the current 1024 × 1536 transparent master.
- **assets/characters/kero-rig.ora** is the six-part OpenRaster source. **tools/export-rig.ps1** rebuilds it from the runtime masks.
- **turnaround.png**, **expressions.png**, **hands.png**, and **poses.png** are development sheets for the first design. The **kero-master.png** and **kero-source.ora** files preserve that design.
- **assets/branding/pond.svg** is the editable icon mark.

The redraw began with ImageGen. WPF draws the eyelids, pupils, highlights, and mouth with authored geometry. The cutout rig uses WPF transforms and procedural poses. The Animation page lists the available expressions and motions, including walk/run cycles, study props, hand signs, talking, and drag preview. Limb motion is stylised, and a number of emotions share eye and mouth shapes. This build still lacks a fully hand-jointed, underpainted mesh rig, hand-illustrated in-betweens, and the full set of bespoke seasonal outfits.

## Native and offline services

WPF runs the overlay, dashboard, and tray. The local XML profile keeps tasks, settings, progression and history. Calendar import/export covers common VEVENT and VTODO fields and basic daily/weekly recurrence. ICS UIDs are regenerated on export. Timezone identifiers unknown to Windows and custom recurrence patterns may need manual correction. Quiet hours defer due alerts.

The camera worker uses official CPython's embeddable distribution, OpenCV's Windows capture APIs, and the pinned MediaPipe Gesture Recognizer. It receives no frame request until the user starts the camera. It receives a round token only at reveal, requires one stable hand, and sends only a move label to the scoring path. A mirrorable preview is passed over local process pipes. The bundled build excludes the MediaPipe 0.10.35 wheel after diagnostics showed an outbound telemetry attempt. The current 0.10.33 candidate is checked for the known uploader fingerprints and exercised with offline sample input. These checks are narrower than a network trace audit.

The dashboard includes calendar/tasks, Pomodoro timers, nine game entries, local chat, Windows dictation/voice controls, notes and launchers, wellness reminders, wardrobe, achievements and statistics. Optional Ollama uses localhost only, requires a user to select a model and send a message, and has no application tools or file access. Live Ollama, Windows dictation and TTS, IR/USB webcam variations, and native multi-monitor/fullscreen behavior require manual validation. Staring contest currently uses manual input.

## Release status

The 0.3.0 candidate passed live Rock, Paper, and Scissors validation, including report checksum comparison. The 0.4.0 standalone adds idle scenes, foreground-player watch-along, webcam blink detection, additional wardrobe looks, user-approved Ollama memory, and read-only Google Calendar iCal refresh. See [0.4.0 release notes](release-0.4.0.md).

The 0.4.0 executable is compiled and packaged. Runtime tests, clean Windows 10/11 checks, and the CPU, RAM, and GPU optimization pass are deferred. The optional installer, signing, and a fully underpainted mesh/side-view character rig remain open.
