using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows;
using Microsoft.Win32;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        static readonly Move[] ReviewOrder = { Move.Rock, Move.Paper, Move.Scissors };
        readonly List<string> liveCameraEvidence = new List<string>();
        bool reviewingCamera;
        System.Windows.Controls.Button beginCameraReview;
        bool liveReviewComplete;
        int reviewDevice;

        void CameraReviewControls()
        {
            beginCameraReview = null;
            if (safeMode || profile.CameraDisabled || smokeCameraFixture != null ||
                Assembly.GetExecutingAssembly().GetManifestResourceInfo(Camera.Package) == null) return;
            if (liveReviewComplete && !reviewingCamera)
            {
                ActionButton("Save webcam test report", SaveCameraReview);
                ActionButton("Test another camera", ResetCameraReview);
                return;
            }
            if (!reviewingCamera)
            {
                if (camera != null)
                {
                    beginCameraReview = ButtonFor("Validate webcam", delegate
                    {
                        liveCameraEvidence.Clear();
                        reviewingCamera = true;
                        reviewDevice = cameraDevice;
                        gameResult = ReviewPrompt();
                        Layout("Play");
                    });
                    beginCameraReview.HorizontalAlignment = HorizontalAlignment.Left;
                    page.Children.Add(beginCameraReview);
                }
                return;
            }
            Copy("During validation, use your hand to score each round.");
            ActionButton("Cancel webcam test", ResetCameraReview);
        }

        string ReviewPrompt()
        {
            return "Webcam test " + (liveCameraEvidence.Count + 1) + " of 3  ·  Show " +
                ReviewOrder[liveCameraEvidence.Count] + " after the countdown.";
        }

        void ResetCameraReview()
        {
            reviewingCamera = liveReviewComplete = false;
            liveCameraEvidence.Clear();
            round = null;
            cameraArmed = false;
            cameraDeadline = default(DateTime);
            if (camera != null) camera.Arm(0);
            gameResult = null;
            Layout("Play");
        }

        void ReviewResult(Move move, Move opponent, int result, DateTime now)
        {
            Move expected = ReviewOrder[liveCameraEvidence.Count];
            if (move != expected)
                gameResult = "Detected " + move + ". " + ReviewPrompt();
            else
            {
                liveCameraEvidence.Add(now.ToString("o", CultureInfo.InvariantCulture) + "  " + move +
                    "  ·  opponent " + opponent + "  ·  result " + (result > 0 ? "win" : result < 0 ? "loss" : "draw"));
                StartMotion(opponent.ToString());
                if (liveCameraEvidence.Count == ReviewOrder.Length)
                {
                    reviewingCamera = false;
                    liveReviewComplete = true;
                    StopCamera("Camera stopped after validation.");
                    gameResult = "All three webcam rounds passed. Save the test report below.";
                }
                else gameResult = move + " passed. " + ReviewPrompt();
            }
            Layout("Play");
        }

        void SaveCameraReview()
        {
            if (!liveReviewComplete || closingCamera != null)
            {
                gameResult = "Wait for the camera worker to close before saving the report.";
                if (gameReadout != null) gameReadout.Text = gameResult;
                return;
            }
            var dialog = new SaveFileDialog { FileName = "KeroDesk-webcam-validation.txt", Filter = "Text report (*.txt)|*.txt" };
            if (dialog.ShowDialog(dashboard) != true) return;
            try
            {
                string file = Assembly.GetExecutingAssembly().Location;
                string hash;
                using (var sha = SHA256.Create())
                using (var stream = File.OpenRead(file))
                    hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                var lines = new List<string> {
                    "KeroDesk physical webcam gesture validation",
                    "Executable SHA-256: " + hash,
                    "Windows: " + Environment.OSVersion,
                    "Capture device index: " + reviewDevice,
                    "Preview decoded and worker closed: yes",
                    "Source: live camera worker. No frames retained."
                };
                lines.AddRange(liveCameraEvidence);
                File.WriteAllLines(dialog.FileName, lines);
                gameResult = "Webcam validation report saved.";
                if (gameReadout != null) gameReadout.Text = gameResult;
            }
            catch (IOException) { ReportSaveError(); }
            catch (UnauthorizedAccessException) { ReportSaveError(); }
        }

        void EndCameraReviewOnStop()
        {
            if (!reviewingCamera) return;
            reviewingCamera = false;
            liveCameraEvidence.Clear();
            round = null;
            gameResult = "Webcam validation stopped. Turn on the camera to restart.";
        }

        bool CameraPreviewAvailable() { return cameraPreview != null && cameraPreview.Source != null; }
    }
}
