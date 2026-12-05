using System;
using System.Windows;
using System.Windows.Controls;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        bool timedGestures;
        Move? gestureTarget;
        int gestureScore;
        DateTime gestureReveal, gestureEnd;
        TextBlock gesturePrompt;
        Button[] gestureChoices;
        Button beginGestures;
        bool simon;

        internal bool GestureRoundActive { get { return gestureTarget.HasValue; } }

        void OpenGestureGame(bool timed)
        {
            timedGestures = timed;
            gestureTarget = null;
            gestureScore = 0;
            Layout("Gestures");
        }

        void GestureGame()
        {
            Heading(timedGestures ? "Hand gesture challenge" : "Simon says");
            Copy(timedGestures ? "Match five gestures before time runs out." :
                "Copy Kero-chan when she says “Simon says”. Wait on a trick prompt.");
            gesturePrompt = Copy("Ready?", 23);
            beginGestures = ButtonFor("Start challenge", delegate
            {
                if (GestureRoundActive || camera != null && !cameraReady) return;
                gestureScore = 0;
                NextGesture();
            });
            beginGestures.HorizontalAlignment = HorizontalAlignment.Left;
            page.Children.Add(beginGestures);
            var buttons = new WrapPanel();
            gestureChoices = new Button[3];
            foreach (Move move in Enum.GetValues(typeof(Move)))
            {
                Move selection = move;
                var button = ButtonFor(move.ToString(), delegate { ScoreGesture(selection); });
                gestureChoices[(int)move] = button;
                buttons.Children.Add(button);
            }
            page.Children.Add(buttons);
            CameraControls();
            ActionButton("Back to games", delegate { Layout("Games"); });
            UpdateGestures(DateTime.UtcNow);
        }

        void NextGesture()
        {
            gestureTarget = (Move)random.Next(3);
            simon = timedGestures || random.Next(4) != 0;
            gestureReveal = DateTime.UtcNow.AddMilliseconds(850);
            gestureEnd = gestureReveal.AddSeconds(timedGestures ? 4 : 5);
            cameraDeadline = default(DateTime);
            cameraArmed = false;
            if (camera != null) camera.Arm(0);
            gesturePrompt.Text = "Get ready…";
            if (timedGestures) StartMotion("Ready");
        }

        void UpdateGestures(DateTime now)
        {
            if (gesturePrompt == null || activePage != "Gestures") return;
            bool ready = GestureRoundActive && now >= gestureReveal;
            if (gestureChoices != null)
                foreach (var button in gestureChoices) button.IsEnabled = ready;
            if (beginGestures != null) beginGestures.IsEnabled = !GestureRoundActive && (camera == null || cameraReady);
            if (ready && now >= gestureEnd)
            {
                if (!simon) AdvanceGestures();
                else EndGestures(false, "Time's up.");
                ready = false;
            }
            if (ready)
            {
                string prefix = timedGestures ? "Show " : simon ? "Simon says show " : "Show ";
                string text = prefix + gestureTarget.Value.ToString().ToLowerInvariant() + ".";
                if (gesturePrompt.Text != text)
                {
                    gesturePrompt.Text = text;
                    StartMotion(gestureTarget.Value.ToString());
                }
            }
            UpdateCamera(now, ready);
        }

        void ScoreGesture(Move move)
        {
            DateTime now = DateTime.UtcNow;
            if (!GestureRoundActive || now < gestureReveal || now >= gestureEnd) return;
            if (!simon) { EndGestures(false, "Kero-chan didn't say “Simon says”."); return; }
            if (move != gestureTarget) { EndGestures(false, "That was a different gesture."); return; }
            AdvanceGestures();
        }

        void AdvanceGestures()
        {
            if (++gestureScore >= 5) EndGestures(true, "Five prompts cleared!");
            else NextGesture();
        }

        void EndGestures(bool win, string message)
        {
            CancelGestureRound();
            gesturePrompt.Text = message + "  " + gestureScore + " / 5";
            RecordGame(timedGestures ? "Hand gesture challenge" : "Simon says", win ? "Win" : "Loss", gestureScore + " / 5");
            if (win) StartMotion("Celebrate");
        }

        void CancelGestureRound()
        {
            gestureTarget = null;
            cameraArmed = false;
            if (camera != null) camera.Arm(0);
        }
    }
}
