"""Local webcam worker. Standard output is reserved for the desktop protocol."""

import argparse
import base64
import threading
import time


GESTURES = {"Closed_Fist": "Rock", "Open_Palm": "Paper", "Victory": "Scissors"}


def classify(categories, threshold):
    if len(categories) != 1 or not categories[0]:
        return None
    top = categories[0][0]
    return GESTURES.get(top.category_name) if top.score >= threshold else None

class StableMove:
    def __init__(self, frames):
        self.frames = frames
        self.move = None
        self.count = 0
        self.first = 0.0

    def update(self, move, now):
        if move != self.move or move is None:
            self.move, self.count, self.first = move, 0, now
        if move is None:
            return None
        self.count += 1
        if self.count >= self.frames and now - self.first >= 0.17:
            return move
        return None


def output(kind, value=""):
    print(kind + " " + str(value), flush=True)


def run(args):
    import sys
    from pathlib import Path

    import cv2
    import mediapipe as mp

    vision = mp.tasks.vision
    if args.blink:
        model = Path(__file__).resolve().with_name("face_landmarker.task")
        options = vision.FaceLandmarkerOptions(
            base_options=mp.tasks.BaseOptions(model_asset_path=str(model)),
            running_mode=vision.RunningMode.VIDEO,
            num_faces=1,
            output_face_blendshapes=True,
        )
        tracker_type = vision.FaceLandmarker
    else:
        model = Path(__file__).resolve().with_name("gesture_recognizer.task")
        options = vision.GestureRecognizerOptions(
            base_options=mp.tasks.BaseOptions(model_asset_path=str(model)),
            running_mode=vision.RunningMode.VIDEO,
            num_hands=2,
            min_hand_detection_confidence=args.confidence,
            min_hand_presence_confidence=args.confidence,
            min_tracking_confidence=max(0.3, args.confidence - 0.1),
        )
        tracker_type = vision.GestureRecognizer
    stopped = threading.Event()
    command_lock = threading.Lock()
    armed = 0

    def read_commands():
        nonlocal armed
        try:
            for line in sys.stdin:
                command, _, token = line.strip().partition(" ")
                if command == "STOP":
                    return
                if command == "ARM" and token.isdecimal():
                    with command_lock:
                        armed = int(token)
        finally:
            stopped.set()

    threading.Thread(target=read_commands, daemon=True).start()
    class FixtureCapture:
        def __init__(self, path):
            self.frame = cv2.imread(path)

        def isOpened(self):
            return self.frame is not None

        def set(self, prop, value):
            pass

        def read(self):
            stopped.wait(0.045)
            return self.isOpened(), self.frame

        def release(self):
            self.frame = None

    capture = FixtureCapture(args.fixture_stream) if args.fixture_stream else cv2.VideoCapture(args.device, cv2.CAP_DSHOW)
    try:
        if not capture.isOpened() and not stopped.is_set() and not args.fixture_stream:
            capture.release()
            capture = cv2.VideoCapture(args.device, cv2.CAP_MSMF)
        if not capture.isOpened():
            output("ERROR", "Camera unavailable. Check Windows permissions and close other camera apps.")
            return 2
        capture.set(cv2.CAP_PROP_FRAME_WIDTH, 640)
        capture.set(cv2.CAP_PROP_FRAME_HEIGHT, 480)
        last_status, last_preview, last_timestamp = None, 0.0, -1
        read_failures = 0
        round_id, submitted = 0, False
        stable = StableMove(args.frames)
        started = False
        opened_count, closed_count = 0, 0
        with tracker_type.create_from_options(options) as tracker:
            while not stopped.is_set():
                with command_lock:
                    token = armed
                if token != round_id:
                    round_id, submitted = token, False
                    stable = StableMove(args.frames)
                    opened_count, closed_count = 0, 0
                    last_status = None
                ok, frame = capture.read()
                if not ok or frame is None:
                    read_failures += 1
                    if read_failures >= 20:
                        output("ERROR", "The camera stopped sending frames.")
                        return 3
                    stopped.wait(0.05)
                    continue
                read_failures = 0
                if not started:
                    output("READY")
                    started = True
                now = time.monotonic()
                if now - last_preview >= 0.16:
                    last_preview = now
                    small = cv2.resize(frame, (320, round(320 * frame.shape[0] / frame.shape[1])),
                                       interpolation=cv2.INTER_AREA)
                    ok, jpeg = cv2.imencode(".jpg", small, [cv2.IMWRITE_JPEG_QUALITY, 65])
                    if ok:
                        output("FRAME", base64.b64encode(jpeg).decode("ascii"))
                if round_id == 0 or submitted:
                    continue
                rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
                timestamp = max(last_timestamp + 1, int(now * 1000))
                last_timestamp = timestamp
                image = mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb)
                if args.blink:
                    detected = tracker.detect_for_video(image, timestamp)
                    shapes = detected.face_blendshapes
                    scores = {item.category_name: item.score for item in shapes[0]} if shapes else {}
                    left = scores.get("eyeBlinkLeft")
                    right = scores.get("eyeBlinkRight")
                    if left is None or right is None:
                        opened_count, closed_count = 0, 0
                        status = "FACE_MISSING"
                    else:
                        if max(left, right) < 0.38:
                            opened_count += 1
                        if opened_count >= 3 and min(left, right) >= 0.55:
                            closed_count += 1
                        else:
                            closed_count = 0
                        status = "TRACKING" if opened_count >= 3 else "OPEN_EYES"
                    if status != last_status:
                        output("STATUS", status)
                        last_status = status
                    if closed_count >= 2:
                        output("BLINK", round_id)
                        submitted = True
                    continue
                result = tracker.recognize_for_video(image, timestamp)
                hands = result.hand_landmarks
                move = None
                if len(hands) == 1:
                    move = classify(result.gestures, args.confidence)
                    status = move or "Gesture unclear. Try showing your whole hand."
                elif len(hands) > 1:
                    status = "Show one hand."
                else:
                    status = "No hand detected."
                if status != last_status:
                    output("STATUS", status)
                    last_status = status
                accepted = stable.update(move, now)
                if accepted is not None:
                    output("MOVE", str(round_id) + " " + accepted)
                    submitted = True
    finally:
        capture.release()
    return 0


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--device", type=int, default=0)
    parser.add_argument("--frames", type=int, default=4)
    parser.add_argument("--confidence", type=float, default=0.55)
    parser.add_argument("--probe-model", action="store_true")
    parser.add_argument("--probe-camera", action="store_true")
    parser.add_argument("--fixtures", type=str)
    parser.add_argument("--fixture-stream", type=str)
    parser.add_argument("--blink", action="store_true")
    args = parser.parse_args()
    try:
        if args.probe_model:
            from pathlib import Path
            import cv2
            import mediapipe as mp
            import numpy as np

            options = mp.tasks.vision.GestureRecognizerOptions(
                base_options=mp.tasks.BaseOptions(
                    model_asset_path=str(Path(__file__).resolve().with_name("gesture_recognizer.task"))))
            with mp.tasks.vision.GestureRecognizer.create_from_options(options) as tracker:
                blank = np.zeros((32, 32, 3), dtype=np.uint8)
                result = tracker.recognize(mp.Image(image_format=mp.ImageFormat.SRGB, data=blank))
                if result.hand_landmarks:
                    return 4
                if args.fixtures:
                    for image, expected in (("victory.jpg", "Scissors"), ("thumbs_up.jpg", None),
                                            ("fist.jpg", "Rock"), ("palm.jpg", "Paper")):
                        path = Path(args.fixtures) / image
                        if not path.is_file():
                            continue
                        frame = mp.Image.create_from_file(str(path))
                        result = tracker.recognize(frame)
                        move = classify(result.gestures, args.confidence)
                        output("FIXTURE", f"{image}: {move}")
                        if len(result.hand_landmarks) != 1 or move != expected:
                            return 5
            output("PROBE", cv2.__version__)
            return 0
        if args.probe_camera:
            import cv2

            for backend in (cv2.CAP_DSHOW, cv2.CAP_MSMF):
                capture = cv2.VideoCapture(args.device, backend)
                try:
                    if not capture.isOpened():
                        continue
                    ok, frame = capture.read()
                    if ok and frame is not None:
                        output("CAMERA", f"{frame.shape[1]}x{frame.shape[0]}")
                        return 0
                finally:
                    capture.release()
            output("ERROR", "No frame from this camera device.")
            return 2
        return run(args)
    except Exception as error:
        if args.probe_model:
            import traceback
            traceback.print_exc()
        output("ERROR", "Camera worker could not start or continue (" + type(error).__name__ + ").")
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
