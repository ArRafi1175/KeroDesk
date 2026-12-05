# Verification

The release test script runs the production executable from a new folder containing only a copy of KeroDesk.exe. All test runs use temporary profile data. Run **tools/test-release.ps1** to reproduce the checks.

| Check | Coverage |
| --- | --- |
| Core self-test | All Rock Paper Scissors outcomes, early and duplicate reveal rejection, profile round-trip and recovery, weekly recurrence and DST gaps/overlaps, iCalendar round-trip, expert game logic, calculator |
| WPF smoke | First-run flow, due reminders, task completion, focus pause/resume, game keyboard/button readiness, gesture challenge setup, calendar, wardrobe, animation selection, typed reminder proposal/confirmation, theme and overlay controls |
| Camera recognizer | Scissors detected from Google's example, thumbs-up rejected, simulated model labels for Rock/Paper and multi-hand rejection, consecutive-frame stability |
| Packaged camera integration | Starts embedded runtime, decodes a prerecorded preview frame, applies reveal gate, scores a Scissors round, stops worker and clears preview |
| Performance | First WPF render, ten-second idle CPU and working set, and render callback rate during a dance animation |

The camera fixture test exercises the exact worker process, image pipeline, command protocol, WPF preview, scoring, and cleanup. It excludes physical device capture. This host reported no frames when probed via DirectShow and Media Foundation. The source tests do not establish clean-machine compatibility, sustained performance, compositor frame presentation, Windows notification delivery, real hardware gesture accuracy, or voice and Ollama integration.

The character, game, character animation, and settings screenshots were rendered from the running build. The screenshots exercise representative UI states and are distinct from manual hardware testing.
