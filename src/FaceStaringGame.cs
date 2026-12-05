using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        Camera faceCamera;

        void FaceStaringGame()
        {
            GamePage("Webcam staring contest");
            Copy("Face the camera with both eyes open. Kero-chan blinks after a random wait. The camera turns off when you leave.");
            var info = Copy("Camera off", 20);
            var contest = Copy("");
            var previewImage = new Image
            {
                Width = 360, MaxWidth = 400, Height = 255, Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Left, RenderTransformOrigin = new Point(.5, .5),
                RenderTransform = new ScaleTransform(-1, 1)
            };
            System.Windows.Automation.AutomationProperties.SetName(previewImage, "Live webcam preview");
            var device = new ComboBox { ItemsSource = new[] { "Camera 1", "Camera 2", "Camera 3", "Camera 4", "Camera 5" },
                SelectedIndex = Math.Max(0, Math.Min(cameraDevice, 4)), Width = 180, HorizontalAlignment = HorizontalAlignment.Left };
            page.Children.Add(device);
            var watch = new Stopwatch();
            var pump = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };
            DateTime openingDeadline = default(DateTime);
            bool ready = false, tracking = false;
            int token = 0, goal = 0;
            var start = ButtonFor("Start contest", delegate { });
            start.IsEnabled = false;
            Button power = null;
            Action stop = delegate
            {
                watch.Reset();
                ready = tracking = false;
                var previous = faceCamera;
                faceCamera = null;
                if (previous != null) previous.Dispose();
                pump.Stop();
                previewImage.Source = null;
                power.Content = "Turn on camera";
                device.IsEnabled = true;
                start.IsEnabled = false;
            };
            Action<bool> finish = delegate(bool won)
            {
                double seconds = watch.Elapsed.TotalSeconds;
                watch.Stop();
                if (faceCamera != null) faceCamera.Arm(0);
                contest.Text = won ? "Kero-chan blinked first. You win!" : "You blinked after " + seconds.ToString("0.0") + " seconds.";
                RecordGame("Staring contest", won ? "Win" : "Loss", "Camera · " + seconds.ToString("0.0") + " seconds");
                info.Text = "Camera on";
                start.IsEnabled = ready;
            };
            start.Click += delegate
            {
                if (!ready || faceCamera == null || previewImage.Source == null) return;
                tracking = false;
                token = token == int.MaxValue ? 1 : token + 1;
                goal = random.Next(5, 16);
                contest.Text = "Look straight at the camera…";
                watch.Restart();
                start.IsEnabled = false;
                faceCamera.Arm(token);
            };
            power = ButtonFor("Turn on camera", delegate
            {
                if (faceCamera != null)
                {
                    stop();
                    info.Text = "Camera off";
                    return;
                }
                var worker = new Camera(Math.Max(0, device.SelectedIndex), 4, .55, null, true);
                faceCamera = worker;
                openingDeadline = DateTime.UtcNow.AddSeconds(22);
                device.IsEnabled = false;
                power.Content = "Turn off camera";
                info.Text = "Opening camera…";
                worker.Message += line => Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (faceCamera != worker) return;
                    if (line.StartsWith("ERROR ", StringComparison.Ordinal) || line == "CLOSED ")
                    {
                        stop();
                        info.Text = line == "CLOSED " ? "Camera closed." : line.Substring(6);
                    }
                    else if (line == "READY ")
                    {
                        ready = true;
                        info.Text = "Camera on";
                    }
                    else if (line == "STATUS TRACKING" && watch.IsRunning)
                    {
                        if (!tracking) watch.Restart();
                        tracking = true;
                        contest.Text = "Stare…";
                    }
                    else if ((line == "STATUS FACE_MISSING" || line == "STATUS OPEN_EYES") && watch.IsRunning)
                    {
                        tracking = false;
                        watch.Restart();
                        contest.Text = "Keep your face and both open eyes visible.";
                    }
                    else if (line == "BLINK " + token && watch.IsRunning && tracking)
                        finish(false);
                }), DispatcherPriority.Background);
                worker.Start();
                pump.Start();
            });
            ActionButton("Play in manual mode", StaringGame);
            var actions = new WrapPanel();
            actions.Children.Add(power);
            actions.Children.Add(start);
            page.Children.Add(actions);
            page.Children.Add(previewImage);
            pump.Tick += delegate
            {
                if (faceCamera == null) return;
                var image = faceCamera.TakePreview();
                if (image != null) previewImage.Source = image;
                if (!ready && DateTime.UtcNow >= openingDeadline)
                {
                    stop();
                    info.Text = "Camera timed out. Try another device or manual mode.";
                }
                else if (watch.IsRunning && tracking && watch.Elapsed.TotalSeconds >= goal) finish(true);
                else if (watch.IsRunning && !tracking && watch.Elapsed.TotalSeconds >= 10)
                {
                    watch.Reset();
                    faceCamera.Arm(0);
                    start.IsEnabled = true;
                    contest.Text = "The camera couldn't see both eyes. Adjust the lighting or use manual mode.";
                }
                else if (!watch.IsRunning && ready && previewImage.Source != null) start.IsEnabled = true;
            };
            endGame = stop;
        }
    }
}
