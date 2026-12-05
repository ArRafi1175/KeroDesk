using System;
using System.Windows;
using System.Windows.Media;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        double nextIdleScene = 90;
        bool automaticScene;
        bool automaticIdleSpeech;
        readonly string[] idleJokes = {
            "What’s a frog’s favorite shoe? Croaks.",
            "I tried to write a joke about a lily pad, but it just sat there.",
            "What does a pond use to stay in touch? Frogmail.",
            "I told the ladder to take it one step at a time. It took that personally."
        };
        readonly string[] idleRoasts = {
            "That to-do list is old enough to get its own to-do list.",
            "I admire your commitment to keeping every tab emotionally supported.",
            "You call it procrastinating. I call it a strategic lily-pad break.",
            "You’ve got a whole computer and I’m still the one doing the cleaning."
        };

        bool IdleScenesAllowed(DateTime now)
        {
            return profile.IdleScenes && watchingApp == null && !safeMode && !actor.Still && overlay.IsVisible && !systemBusy &&
                !overlay.IsMouseOver && !down.HasValue && !dragging && (dashboard == null || !dashboard.IsActive) &&
                camera == null && faceCamera == null && profile.FocusUntil == default(DateTime) &&
                profile.FocusRemaining <= 0 && !IsQuiet(now.ToLocalTime());
        }

        static bool DesktopInactive()
        {
            var input = new LastInput { Size = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(LastInput)) };
            return GetLastInputInfo(ref input) && unchecked((uint)Environment.TickCount - input.Tick) >= 90000;
        }

        void CancelAutomaticScene()
        {
            automaticScene = false;
            System.Media.SoundPlayer tune;
            if (actor.Motion == "Listening" && sounds.TryGetValue("idle music", out tune)) tune.Stop();
            if (automaticIdleSpeech)
            {
                automaticIdleSpeech = false;
                speechUntil = 0;
                bubble.Visibility = Visibility.Collapsed;
            }
            actor.Motion = "Idle";
            actor.Expression = "Neutral";
            actor.InvalidateVisual();
        }

        void ObserveIdleScene(double seconds, DateTime now)
        {
            if (!automaticScene) return;
            if (!actor.IsActive(seconds) || !IdleScenesAllowed(now) || !DesktopInactive())
                CancelAutomaticScene();
        }

        void PickIdleScene(DateTime now)
        {
            double seconds = clock.Elapsed.TotalSeconds;
            if (seconds < nextIdleScene || actor.IsActive(seconds) || !IdleScenesAllowed(now) || !DesktopInactive()) return;
            nextIdleScene = seconds + random.Next(105, 226);
            int roll = random.Next(200);
            bool dialogue = profile.DialogueMinutes > 0 && profile.Personality != "Quiet" &&
                seconds - interaction >= profile.DialogueMinutes * 60;
            string scene;
            string line = null;
            if (roll == 0)
            {
                scene = "Pond visitor";
                if (dialogue) line = "Shh. My friend finally stopped by.";
            }
            else
            {
                var scenes = new[] { "Sit", "Toy time", "Polish", "Ladder", "Listening", "Pond walk", "Frog hop",
                    "Swing legs", "Read", "Bubbles", "Stretch", "Snack" };
                scene = scenes[(roll - 1) % scenes.Length];
                int hour = now.ToLocalTime().Hour;
                if ((hour >= 23 || hour < 6) && roll % 5 == 0) scene = "Sleep";
                if (dialogue && roll % 6 == 1)
                {
                    bool roast = profile.IdleRoasts && roll % 2 == 1 && random.Next(2) == 0;
                    var lines = roast ? idleRoasts : idleJokes;
                    line = lines[random.Next(lines.Length)];
                    scene = "Talk";
                }
            }
            actor.Expression = scene == "Listening" ? "Happy" : "Neutral";
            actor.MotionStart = seconds;
            actor.Motion = scene;
            automaticScene = true;
            if (scene == "Listening" && profile.IdleMusicAudio) PlaySound("idle music");
            if (line != null)
            {
                Say(line);
                automaticIdleSpeech = true;
            }
        }
    }

    internal sealed partial class Character
    {
        static readonly Brush ToyRed = Paint("#BF715B");
        static readonly Brush ToyGold = Paint("#E3AD60");
        static readonly Brush PondGreen = Paint("#849D61");
        static readonly Brush PondLight = Paint("#C8D1A4");
        static readonly Brush Towel = Paint("#A3BEC0");
        static readonly Brush Wood = Paint("#A07854");
        static readonly Pen Rung = Line("#8C654A", 20);
        static readonly Pen WaterMark = Line("#A3BEC0", 6);

        static double Ease(double value)
        {
            value = Math.Max(0, Math.Min(1, value));
            return value * value * (3 - 2 * value);
        }

        static void Frog(DrawingContext dc, Point foot, double size, int facing, bool visitor)
        {
            dc.PushTransform(new TranslateTransform(foot.X, foot.Y));
            dc.PushTransform(new ScaleTransform(size * facing, size));
            Brush back = visitor ? ToyGold : PondGreen;
            dc.DrawEllipse(back, Outline, new Point(-111, -26), 47, 26);
            dc.DrawEllipse(back, Outline, new Point(102, -26), 46, 26);
            dc.DrawEllipse(back, Outline, new Point(0, -83), 133, 77);
            dc.DrawEllipse(back, Outline, new Point(-73, -157), 43, 40);
            dc.DrawEllipse(back, Outline, new Point(63, -156), 41, 40);
            dc.DrawEllipse(EyeWhite, null, new Point(-68, -157), 26, 26);
            dc.DrawEllipse(EyeWhite, null, new Point(73, -157), 23, 24);
            dc.DrawEllipse(Pupil, null, new Point(-58, -156), 12, 15);
            dc.DrawEllipse(Pupil, null, new Point(80, -155), 12, 15);
            dc.DrawEllipse(PondLight, null, new Point(9, -58), 74, 34);
            dc.DrawGeometry(null, Outline, Shape("M-46,-105 Q13,-68 66,-104"));
            dc.Pop();
            dc.Pop();
        }

        void DrawIdleForeground(DrawingContext dc, string motion, double t, double envelope)
        {
            if (motion == "Toy time")
            {
                double bounce = Math.Pow(Math.Abs(Math.Sin(t * 4.2)), .9);
                double x = 780 + Math.Sin(t * 2) * 100;
                double y = 1390 - 350 * bounce * envelope;
                dc.DrawEllipse(ToyRed, Outline, new Point(x, y), 60, 60);
                dc.DrawEllipse(ToyGold, Fine, new Point(x + 10, y - 17), 38, 12);
                dc.DrawEllipse(Light, null, new Point(x - 18, y - 23), 12, 7);
            }
            else if (motion == "Polish" || motion == "Ladder")
            {
                double x = 748 + 118 * Math.Sin(t * 4.5);
                double y = 850 + 93 * Math.Cos(t * 3.05);
                if (motion == "Ladder" && (t < 2.7 || t > 9.6)) return;
                dc.PushTransform(new RotateTransform(12 * Math.Sin(t * 4.5), x, y));
                dc.DrawRoundedRectangle(Towel, Outline, new Rect(x - 55, y - 35, 110, 83), 11, 11);
                dc.DrawLine(WaterMark, new Point(x - 38, y + 34), new Point(x + 38, y + 34));
                dc.Pop();
                for (int index = 0; index < 3; index++)
                {
                    double a = (t * .7 + index / 3.0) % 1;
                    var sparkle = new Point(x + 135 + index * 33, y - 77 - a * 100);
                    dc.DrawLine(WaterMark, sparkle - new Vector(15, 0), sparkle + new Vector(15, 0));
                    dc.DrawLine(WaterMark, sparkle - new Vector(0, 15), sparkle + new Vector(0, 15));
                }
            }
            else if (motion == "Watch along")
            {
                dc.DrawGeometry(ToyRed, Outline, Shape("M391,929 L624,929 595,1131 432,1131 Z"));
                dc.DrawRoundedRectangle(Paper, Fine, new Rect(404, 914, 205, 49), 14, 14);
                for (int kernel = 0; kernel < 7; kernel++) dc.DrawEllipse(ToyGold, Fine, new Point(429 + 25 * kernel, 914 - 15 * (kernel % 2)), 16, 14);
            }
            else if (motion == "Listening")
            {
                dc.DrawGeometry(null, Rung, Shape("M251,340 C283,64 746,67 777,342"));
                dc.DrawRoundedRectangle(Iris, Outline, new Rect(211, 300, 93, 135), 31, 31);
                dc.DrawRoundedRectangle(Iris, Outline, new Rect(729, 307, 93, 135), 31, 31);
                double y = 370 - 120 * ((t * .7) % 1);
                dc.DrawEllipse(Gold, null, new Point(890, y + 52), 17, 11);
                dc.DrawLine(Rung, new Point(902, y + 46), new Point(902, y - 36));
            }
        }

        static void DrawLadder(DrawingContext dc)
        {
            for (int rung = 0; rung < 6; rung++)
            {
                double y = 815 + rung * 117;
                dc.DrawLine(Rung, new Point(576, y), new Point(840, y));
            }
            dc.DrawRoundedRectangle(Wood, Outline, new Rect(559, 742, 35, 790), 11, 11);
            dc.DrawRoundedRectangle(Wood, Outline, new Rect(823, 742, 35, 790), 11, 11);
        }
    }
}
