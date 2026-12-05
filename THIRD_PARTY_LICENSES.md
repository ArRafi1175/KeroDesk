# KeroDesk third-party components

The Windows application uses the operating system's installed .NET Framework, WPF, System.Speech, Segoe UI, and Georgia. It does not redistribute font files or a managed .NET runtime. The camera payload bundles the following runtime components, and the executable can export the full third-party notices from About.

- [CPython 3.13.17](https://www.python.org/downloads/release/python-31317/) Windows x64 embeddable distribution. Its PSF and bundled-component terms are copied from the archive.
- [MediaPipe 0.10.33](https://pypi.org/project/mediapipe/0.10.33/) and Google's [Gesture Recognizer](https://developers.google.com/edge/mediapipe/solutions/vision/gesture_recognizer) float16 model. MediaPipe's Apache 2.0 source licence and the official model card are in the notice archive.
- [OpenCV Contrib 4.12.0.88](https://pypi.org/project/opencv-contrib-python/4.12.0.88/) via the Windows wheel. The separate FFmpeg video I/O plug-in is omitted. DirectShow and Media Foundation are used for device capture.
- Numpy and MediaPipe's Python imports are pinned in **camera/requirements.txt**, including Certifi, SoundDevice, and Matplotlib. Package licence and notice files are collected for redistribution. KeroDesk's camera worker opens video only and does not use SoundDevice to open audio.
- Test photos are obtained from the upstream MediaPipe example and are neither embedded in the executable nor included in the release folder.

The supplied inspiration image remains a project input and is excluded from the executable. Kero-chan's artwork, KeroDesk's icon, and the synthesized chimes were created for this project.

The optional staring contest bundles the MediaPipe Face Landmarker float16 task model, version 1, from the [official distribution](https://developers.google.com/edge/mediapipe/solutions/vision/face_landmarker). It is processed on-device and no webcam media or face landmarks are written to disk.
