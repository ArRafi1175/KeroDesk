using System;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KeroDesk
{
    internal sealed partial class Character
    {
        static readonly Lazy<BitmapSource> WatchArtwork = new Lazy<BitmapSource>(LoadWatchArtwork);
        static readonly Rect WatchBounds = new Rect(0, 0, 1254, 1254);
        static readonly Geometry WatchReach = Shape("M647,662 C661,641 674,618 703,611 C721,580 752,549 783,546 C809,543 845,562 853,593 L862,629 866,660 810,666 762,690 747,710 Q712,685 647,662 Z");
        static readonly Geometry WatchKernel = Shape("M807,643 Q808,630 827,625 Q839,624 853,633 Q869,642 854,658 Q841,674 827,666 Q815,665 807,653 Z");
        static readonly Geometry WatchSeated = Exclude(new RectangleGeometry(WatchBounds), WatchReach);
        static readonly Geometry WatchReachEmpty = Exclude(WatchReach, WatchKernel);

        internal bool WatchSustained;
        internal double WatchReturnAge;
        internal bool WatchFacingRight = true;

        static BitmapSource LoadWatchArtwork()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("KeroDesk.WatchRear.png"))
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.StreamSource = stream;
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.DecodePixelWidth = 768;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
        }

        const double WatchBeatLength = 7.4;

        internal int WatchFrameInterval(double now)
        {
            double elapsed = Math.Max(0, now - MotionStart);
            double beat = elapsed % WatchBeatLength;
            return elapsed < .8 || (beat >= 1.65 && beat < 5.9) ? 32 : 110;
        }

        static double WatchPulse(double time, double start, double rise, double stop, double fall)
        {
            return Ease((time - start) / rise) * (1 - Ease((time - stop) / fall));
        }

        void PaintWatchPose(DrawingContext dc, double characterScale, double elapsed, double turnAge, double opacity)
        {
            if (opacity <= 0) return;
            double size = Math.Min(characterScale * 1115, ActualWidth * .98);
            double scale = size / WatchBounds.Width;
            double turnWidth = .43 + .57 * Ease((turnAge - .37) / .37);
            double beat = elapsed % WatchBeatLength;
            int variation = (int)(elapsed / WatchBeatLength) % 4;
            double snackTime = variation == 1 && beat > 3.5 ? beat - 2.0 : beat;
            double reach = variation == 2 ? 0 : WatchPulse(snackTime, 1.75, .55, 2.87, .62);
            double chew = variation == 2 ? 0 : WatchPulse(snackTime, 2.35, .15, 4.05, .55);
            double lean = variation == 2 ? WatchPulse(beat, 2.0, .55, 4.2, .65) : 0;
            double bob = .56 * Math.Sin(elapsed * 1.9) + chew * .8 * Math.Sin(beat * 21) + 4.5 * lean;

            dc.PushOpacity(opacity);
            dc.PushTransform(new TranslateTransform(ActualWidth / 2, ActualHeight - size));
            dc.PushTransform(new ScaleTransform((WatchFacingRight ? 1 : -1) * turnWidth * scale, scale));
            dc.PushTransform(new TranslateTransform(-627, 0));
            dc.PushTransform(new RotateTransform(bob, 608, 1200));
            var artwork = WatchArtwork.Value;
            if (reach < .003)
            {
                dc.DrawImage(artwork, WatchBounds);
            }
            else
            {
                dc.PushClip(WatchSeated);
                dc.DrawImage(artwork, WatchBounds);
                dc.Pop();
                dc.PushTransform(new TranslateTransform(-7 * reach, -24 * reach));
                dc.PushTransform(new RotateTransform(-43 * reach, 700, 709));
                dc.PushClip(snackTime < 2.52 ? WatchReach : WatchReachEmpty);
                dc.DrawImage(artwork, WatchBounds);
                dc.Pop();
                dc.Pop();
                dc.Pop();
            }
            dc.Pop();
            dc.Pop();
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }
    }
}
