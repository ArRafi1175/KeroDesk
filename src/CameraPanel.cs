using System;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        Camera camera;
        Camera closingCamera;
        Image cameraPreview;
        TextBlock cameraLabel;
        Button startRoundButton;
        bool cameraReady, cameraArmed, mirrorCamera = true;
        int cameraToken, cameraDevice;
        DateTime cameraDeadline, cameraOpening;
        string cameraStatus;
        double cameraConfidence = .55;

        void CameraControls()
        {
            if (profile.CameraDisabled || safeMode)
            {
                Copy(safeMode ? "Camera features are disabled in safe mode." : "Camera features are disabled in Settings.");
                return;
            }
            if (Assembly.GetExecutingAssembly().GetManifestResourceInfo(Camera.Package) == null)
            {
                Copy("Camera support is unavailable in this build.");
                return;
            }
            Copy("Webcam");
            var options = new WrapPanel();
            if (camera == null)
            {
                var devices = new ComboBox { Width = 115, Margin = new Thickness(0, 3, 8, 8) };
                for (int index = 0; index < 5; index++) devices.Items.Add("Camera " + (index + 1));
                devices.SelectedIndex = cameraDevice;
                AutomationProperties.SetName(devices, "Camera device");
                devices.SelectionChanged += delegate { cameraDevice = Math.Max(0, devices.SelectedIndex); };
                options.Children.Add(devices);
                var sensitivity = new ComboBox { Width = 138, Margin = new Thickness(0, 3, 8, 8) };
                sensitivity.Items.Add("High sensitivity");
                sensitivity.Items.Add("Standard");
                sensitivity.Items.Add("Strict detection");
                sensitivity.SelectedIndex = cameraConfidence < .5 ? 0 : cameraConfidence > .6 ? 2 : 1;
                AutomationProperties.SetName(sensitivity, "Gesture sensitivity");
                sensitivity.SelectionChanged += delegate { cameraConfidence = new[] { .42, .55, .70 }[Math.Max(0, sensitivity.SelectedIndex)]; };
                options.Children.Add(sensitivity);
                var on = ButtonFor("Turn on camera", StartCamera);
                on.IsEnabled = round == null && !GestureRoundActive;
                options.Children.Add(on);
            }
            else
            {
                options.Children.Add(ButtonFor("Turn off camera", delegate { StopCamera("Camera off."); Layout(activePage); }));
                var mirror = new CheckBox { Content = "Mirror preview", IsChecked = mirrorCamera, Foreground = InkColor,
                    Margin = new Thickness(0, 8, 0, 8) };
                mirror.Click += delegate { mirrorCamera = mirror.IsChecked == true; ApplyMirror(); };
                options.Children.Add(mirror);
            }
            page.Children.Add(options);
            cameraLabel = Copy(cameraStatus ?? "Camera off. Video stays on this PC.");
            if (camera == null) { cameraPreview = null; return; }
            cameraPreview = new Image { Width = 260, Height = 195, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left };
            AutomationProperties.SetName(cameraPreview, "Local webcam preview");
            ApplyMirror();
            page.Children.Add(cameraPreview);
        }

        void ApplyMirror()
        {
            if (cameraPreview == null) return;
            cameraPreview.RenderTransformOrigin = new Point(.5, .5);
            cameraPreview.RenderTransform = new ScaleTransform(mirrorCamera ? -1 : 1, 1);
        }

        string smokeCameraFixture;

        void StartCamera()
        {
            if (profile.CameraDisabled || safeMode || camera != null || round != null || GestureRoundActive) return;
            if (closingCamera != null) { SetCameraStatus("The previous camera session is closing. Try again in a moment."); return; }
            var worker = new Camera(cameraDevice, cameraConfidence > .6 ? 6 : 4, cameraConfidence, smokeCameraFixture);
            camera = worker;
            cameraOpening = DateTime.UtcNow.AddSeconds(22);
            cameraReady = cameraArmed = false;
            cameraStatus = "Opening camera…";
            worker.Message += delegate(string message)
            {
                if (Dispatcher.HasShutdownStarted) return;
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (camera == worker) AcceptCameraMessage(message);
                    if (closingCamera == worker && message == "CLOSED ") closingCamera = null;
                }), DispatcherPriority.Background);
            };
            worker.Start();
            Layout(activePage);
        }

        void AcceptCameraMessage(string message)
        {
            if (message.StartsWith("READY ", StringComparison.Ordinal))
            {
                cameraReady = true;
                UpdateGame(DateTime.UtcNow);
                UpdateGestures(DateTime.UtcNow);
                SetCameraStatus("Camera on. Start a round when you’re ready.");
            }
            else if (message.StartsWith("ERROR ", StringComparison.Ordinal) || message == "CLOSED ")
            {
                StopCamera(message == "CLOSED " ? "The camera closed. Keyboard and mouse are available." : message.Substring(6));
                Layout(activePage);
            }
            else if (message.StartsWith("STATUS ", StringComparison.Ordinal) && cameraArmed)
                SetCameraStatus(message.Substring(7));
            else if (message.StartsWith("MOVE ", StringComparison.Ordinal))
            {
                string[] parts = message.Split(' ');
                int token;
                Move move;
                if (cameraArmed && DateTime.UtcNow < cameraDeadline && (round != null || GestureRoundActive) && parts.Length == 3 && int.TryParse(parts[1], out token) &&
                    token == cameraToken && Enum.TryParse(parts[2], out move) && Enum.IsDefined(typeof(Move), move))
                {
                    SetCameraStatus("Camera on. Detected " + move + ".");
                    if (round != null) FinishRound(move, true); else ScoreGesture(move);
                }
            }
        }

        void SetCameraStatus(string status)
        {
            cameraStatus = status;
            if (cameraLabel != null) cameraLabel.Text = status;
        }

        void StopCamera(string status, bool wait = false)
        {
            EndCameraReviewOnStop();
            var previous = camera;
            camera = null;
            if (previous != null)
            {
                if (closingCamera != null && closingCamera != previous) closingCamera.Stop(true);
                closingCamera = previous;
                previous.Stop(wait);
            }
            else if (wait && closingCamera != null) closingCamera.Stop(true);
            cameraReady = cameraArmed = false;
            if (cameraPreview != null) cameraPreview.Source = null;
            SetCameraStatus(status);
        }

        void UpdateCamera(DateTime now, bool reveal)
        {
            if (camera == null) return;
            if (!cameraReady && now > cameraOpening)
            {
                StopCamera("The camera did not open in time. Try another device or use the keyboard.");
                Layout(activePage);
                return;
            }
            if (cameraPreview != null)
            {
                var bitmap = camera.TakePreview();
                if (bitmap != null) cameraPreview.Source = bitmap;
            }
            if (!cameraReady || !reveal) return;
            if (!cameraArmed && cameraDeadline == default(DateTime))
            {
                cameraArmed = true;
                cameraToken++;
                cameraDeadline = GestureRoundActive ? gestureEnd : now.AddSeconds(8);
                SetCameraStatus("Hold rock, paper or scissors in view.");
                camera.Arm(cameraToken);
            }
            else if (cameraArmed && now >= cameraDeadline)
            {
                cameraArmed = false;
                camera.Arm(0);
                if (reviewingCamera)
                {
                    round = null;
                    gameResult = "No stable gesture. " + ReviewPrompt();
                    Layout("Play");
                }
                else SetCameraStatus("No stable gesture. Choose a move with the keyboard or buttons.");
            }
        }
    }
}
