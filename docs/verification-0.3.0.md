# KeroDesk 0.3.0 candidate verification

| Check | Status |
| --- | --- |
| Core logic and packaged WPF smoke | Run from a folder containing only a copy of KeroDesk.exe |
| Rig and eye motion | Smoke test checks visible changes from each of the 32 pose controls and renders centered, left and right gaze |
| Recognition and packaged scoring | Prerecorded Scissors round with preview decoding, countdown gating, one scored move and worker shutdown |
| Physical webcam capture | Confirmed on this Windows host. Camera indexes 0 and 1 returned live frames at 640 × 480 and 1280 × 720 respectively. The probe did not save frames. |
| Physical Rock, Paper and Scissors rounds | Passed. The live report contains Rock vs Paper (loss), Paper vs Paper (draw), and Scissors vs Scissors (draw). All scores were recalculated, and the report SHA-256 matches the executable and checksum file. |
| Clean Windows 10 | Pending access to a fresh install or clean VM |
| Clean Windows 11 | Pending access to a fresh install or clean VM |

The interactive **Play → Turn on camera → Validate webcam** workflow asks for one live round each of Rock, Paper and Scissors. Only a matching move received from the camera after the countdown advances the test. The report records the candidate executable's SHA-256, Windows build, and scoring outcomes. The camera is stopped at completion. The report contains no images.

The clean-system helper takes the expected Windows generation, refuses the wrong OS, requires the operator to attest to a fresh image, and exercises the same standalone executable under that Windows install. Copy both PowerShell test scripts next to the executable and run the helper from a clean-system PowerShell session. The resulting JSON records the Windows build and executable hash alongside the automated reports. Physical capture and gesture play are separate checks.
