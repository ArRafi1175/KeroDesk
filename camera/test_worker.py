import unittest
from types import SimpleNamespace

from worker import StableMove, classify


class Gestures(unittest.TestCase):
    def test_canned_gestures_and_invalid_input(self):
        cases = {"Closed_Fist": "Rock", "Open_Palm": "Paper", "Victory": "Scissors", "Thumb_Up": None}
        for name, expected in cases.items():
            with self.subTest(name=name):
                hand = [SimpleNamespace(category_name=name, score=0.99)]
                self.assertEqual(classify([hand], 0.6), expected)
                self.assertIsNone(classify([hand, hand], 0.6))
                self.assertIsNone(classify([], 0.6))
                hand[0].score = 0.4
                self.assertIsNone(classify([hand], 0.6))

    def test_stability_needs_time_and_consecutive_frames(self):
        gate = StableMove(3)
        self.assertIsNone(gate.update("Rock", 1.0))
        self.assertIsNone(gate.update("Rock", 1.1))
        self.assertIsNone(gate.update(None, 1.2))
        self.assertIsNone(gate.update("Paper", 1.3))
        self.assertIsNone(gate.update("Paper", 1.4))
        self.assertEqual(gate.update("Paper", 1.5), "Paper")


if __name__ == "__main__":
    unittest.main()
