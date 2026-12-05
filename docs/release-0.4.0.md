# KeroDesk 0.4.0

The Windows x64 standalone executable includes the art, animation code, Python runtime, and local gesture and face-landmark models. It requires the Windows .NET Framework desktop runtime. This build is unsigned. It was compiled and packaged, with runtime testing and performance benchmarking deferred.

## What's new

- Idle scenes include sitting and leg swinging, a bouncing toy, towel polishing, climbing a ladder to polish higher up, headphones, walking, frog hops, jokes and playful roasts. A visiting pond friend is selected on 1 in 200 eligible idle-scene rolls. Walking and hopping stay within the companion area and the cleaning scenes are animations over the desktop.
- Watch-along recognizes PotPlayer and YouTube in supported browsers when they're in the foreground. It checks the process name and window title without reading the video, audio, browser tabs, or display pixels. It respects reduced motion, focus, camera use, and hiding in fullscreen. Appearance depends on the window title, so some fullscreen or custom browser titles may be missed.
- **Settings** has switches for idle scenes, roasts, listening-scene audio, and watch-along. **Animation** can replay the scenes.
- **Games → Staring contest → Play with webcam** adds a locally processed blink contest. The manual contest is still available. The camera starts only from the game’s explicit camera control.
- **Calendar** can refresh a read-only Google Calendar iCal feed. The address is stored using Windows account-bound encryption. The existing iCal reader supports common events and basic recurrence, so advanced recurring exceptions or unsupported time zones can need attention.
- **Chat** adds editable local memory, per-request consent to include saved memory or up to 20 task titles in a request to Ollama, and support for relative and next-weekday reminders with confirmation.
- **Wardrobe** adds pyjamas, study glasses, witch, dinosaur, winter, holiday, and headset looks. Seasonal and birthday overlays can be switched off. The outfits build on the existing cel rig with recolours and authored accessories.

Kero-chan’s artwork is a layered 2D rig with a front view at runtime. A bespoke full mesh and hand-illustrated turnaround animations for each outfit remain outside this build. The optional Windows installer and separate optimization pass are pending.

See **SHA256SUMS.txt** to verify the executable and **THIRD-PARTY-NOTICES.zip** for runtime notices.
