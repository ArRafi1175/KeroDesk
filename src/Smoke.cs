using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        void RunSmoke(string pictures)
        {
            OpenDashboard();
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate
            {
                try
                {
                    Capture(dashboard, pictures, "dashboard");
                    Capture(overlay, pictures, "overlay");
                    Layout("Welcome");
                    Press("Skip setup");
                    Require(!Profile.Load(root).FirstRun, "onboarding persisted");

                    Layout("Tasks");
                    var inputs = page.Children.OfType<TextBox>().ToArray();
                    inputs.Single(input => System.Windows.Automation.AutomationProperties.GetName(input) == "Task").Text = "Read a chapter";
                    inputs.Single(input => System.Windows.Automation.AutomationProperties.GetName(input).StartsWith("Due date")).Text = DateTime.Now.AddMinutes(-5).ToString("g");
                    Press("Save task");
                    Require(Profile.Load(root).Tasks.Count == 1, "task save");
                    lastTick = default(DateTime);
                    Tick(this, EventArgs.Empty);
                    Require(Profile.Load(root).Tasks[0].Reminded, "missed reminder");
                    page.Children.OfType<ListBox>().Single().SelectedIndex = 0;
                    Press("Complete or reopen");
                    Require(Profile.Load(root).Tasks[0].Done, "task completion");

                    Layout("Focus");
                    Press("Start session");
                    Require(profile.FocusUntil > DateTime.UtcNow, "focus start");
                    Press("Pause or resume");
                    Require(profile.FocusRemaining > 0, "focus pause");
                    Press("Pause or resume");
                    Require(profile.FocusUntil > DateTime.UtcNow, "focus resume");
                    UpdateFocus(profile.FocusUntil);
                    Require(Profile.Load(root).FocusSessions == 1, "focus persistence");

                    Layout("Play");
                    Press("Start round");
                    Require(!moveButtons[0].IsEnabled, "countdown lock");
                    var opponent = round.Opponent;
                    round = new Round(opponent, DateTime.UtcNow);
                    UpdateGame(DateTime.UtcNow);
                    Press("Rock");
                    Require(profile.Wins + profile.Losses + profile.Draws == 1, "round result");
                    Capture(dashboard, pictures, "game");

                    Layout("Animation");
                    var animation = page.Children.OfType<ComboBox>().ToArray();
                    animation[0].SelectedItem = "Blushing";
                    Require(preview.Expression == "Blushing", "expression selection");
                    animation[1].SelectedItem = "Hop";
                    Require(preview.Motion == "Hop", "animation selection");
                    animation[1].SelectedItem = "Lift preview";
                    preview.Time = preview.MotionStart + .42;
                    preview.InvalidateVisual();
                    Capture(dashboard, pictures, "animation");
                    CheckRigAndEyes(pictures);
                    Layout("Calendar");
                    Require(page.Children.OfType<System.Windows.Controls.Calendar>().Any(), "calendar control");
                    Layout("Games");
                    Press("Tic-tac-toe");
                    Press("New board");
                    Layout("Games");
                    Press("Guess the number");
                    Press("New number");
                    Layout("Games");
                    Press("Simon says");
                    Press("Start challenge");
                    Require(GestureRoundActive, "gesture challenge countdown");
                    Layout("Games");
                    Require(!GestureRoundActive, "gesture challenge cancelled on navigation");
                    Layout("Tools");
                    var calculation = page.Children.OfType<TextBox>().Single(input =>
                        System.Windows.Automation.AutomationProperties.GetName(input).StartsWith("Calculation"));
                    calculation.Text = "(2 + 3) * 4";
                    Press("Calculate");
                    Require(page.Children.OfType<TextBlock>().Any(text => text.Text == "20"), "calculator");
                    Layout("Achievements");
                    Layout("Wardrobe");
                    Press("Moss hoodie");
                    Layout("Statistics");
                    Layout("Chat");
                    page.Children.OfType<TextBox>().First().Text = "remind me tomorrow at 3 PM to read";
                    Press("Send");
                    Press("Save proposed reminder");
                    Require(Profile.Load(root).Tasks.Any(task => task.Title == "read" && task.Due > DateTime.UtcNow), "chat reminder confirmation");

                    profile.FollowWindowsTheme = false;
                    profile.Dark = false;
                    Layout("Settings");
                    Press("Switch to dark theme");
                    Require(dark, "dark theme");
                    Press("Return to bottom left");
                    Require(double.IsNaN(profile.X) && double.IsNaN(profile.Y), "position reset");
                    Capture(dashboard, pictures, "settings");

                    Toggle();
                    Require(!overlay.IsVisible, "hide overlay");
                    Toggle();
                    Require(overlay.IsVisible, "restore overlay");
                    Layout("About");

                    if (!string.IsNullOrEmpty(pictures))
                        File.WriteAllText(Path.Combine(pictures, "smoke-result.txt"), "All packaged UI smoke checks passed.");
                    Shutdown(0);
                }
                catch (Exception error)
                {
                    if (!string.IsNullOrEmpty(pictures))
                        File.WriteAllText(Path.Combine(pictures, "smoke-result.txt"), error.ToString());
                    Shutdown(1);
                }
            }));
        }

        void CheckRigAndEyes(string pictures)
        {
            var model = new Character { Still = true, Width = 400, Height = 600 };
            var dimensions = new Size(400, 600);
            model.Measure(dimensions);
            model.Arrange(new Rect(dimensions));
            model.UpdateLayout();
            byte[] neutral = PixelsOf(model, null, null);
            foreach (RigJoint joint in Enum.GetValues(typeof(RigJoint)))
            {
                model.SetJointOverride(joint, joint >= RigJoint.Thumb ? 70 : 23);
                Require(!neutral.SequenceEqual(PixelsOf(model, null, null)), "visible pose control " + joint);
                model.ClearJointOverrides();
            }
            var poses = new[] { new Vector(), new Vector(-1, 0), new Vector(1, 0) };
            var names = new[] { "face-neutral", "face-left", "face-right" };
            byte[] centered = null;
            for (int index = 0; index < poses.Length; index++)
            {
                model.Gaze = poses[index];
                model.RenderFrame();
                byte[] pixels = PixelsOf(model, pictures, names[index]);
                if (index == 0) centered = pixels;
                else Require(!centered.SequenceEqual(pixels), "eyes respond to " + names[index]);
            }
            Press("Reset pose");
        }

        static byte[] PixelsOf(Character model, string path, string name)
        {
            model.UpdateLayout();
            var full = new RenderTargetBitmap(400, 600, 96, 96, PixelFormats.Pbgra32);
            full.Render(model);
            var pixels = new byte[400 * 600 * 4];
            full.CopyPixels(pixels, 1600, 0);
            if (!string.IsNullOrEmpty(path))
            {
                var portrait = new CroppedBitmap(full, new Int32Rect(123, 91, 153, 124));
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(portrait));
                using (var stream = File.Create(Path.Combine(path, name + ".png"))) encoder.Save(stream);
            }
            return pixels;
        }

        void Press(string text)
        {
            var buttons = page.Children.OfType<Button>().Concat(
                page.Children.OfType<WrapPanel>().SelectMany(panel => panel.Children.OfType<Button>()));
            var button = buttons.SingleOrDefault(candidate => (string)candidate.Content == text);
            Require(button != null, "button exists: " + text);
            Require(button.IsEnabled && button.Visibility == Visibility.Visible, text);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        static void Require(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException("Smoke check failed: " + label);
        }

        static void Capture(Window window, string path, string name)
        {
            if (string.IsNullOrEmpty(path)) return;
            Directory.CreateDirectory(path);
            window.UpdateLayout();
            var visual = (FrameworkElement)window.Content;
            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(visual.ActualWidth),
                (int)Math.Ceiling(visual.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(Path.Combine(path, name + ".png"))) encoder.Save(stream);
        }
    }
}
