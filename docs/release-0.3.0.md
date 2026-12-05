# KeroDesk 0.3.0 candidate

The eye redraw uses a more open upper lid and larger centered irises. Highlights align across both eyes, and distant cursor movement brings the gaze back toward neutral. Animation now uses independently adjustable shoulders, elbows, wrists, hips, knees, ankles, neck, hood, hair, brows, lids, pupils, jaw and gesture fingers. Test the controls in **Animation → Pose controls**.

**kero-articulated.ora** is the editable 21-layer front-view source. Its masked artwork matches the runtime drawings in **src/ArticulatedRig.cs**. Arms and legs use nested joint pivots, with a hand rig that follows the wrist for Rock, Paper, Scissors, Point and Wave. The full overlay retains the original high-resolution cel artwork in the neutral pose.

This is a candidate for validation. A real webcam supplied frames on the development PC, but camera scoring needs a person to perform and confirm all three gestures. The Windows 10 and Windows 11 clean-system checks need fresh test environments. The executable is unsigned.
