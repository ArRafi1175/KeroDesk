using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        string ActiveOutfit()
        {
            if (!profile.SeasonalLooks || (profile.Outfit != "Moss" && !string.IsNullOrEmpty(profile.Outfit))) return profile.Outfit;
            var today = DateTime.Today;
            if (today.ToString("MM-dd", CultureInfo.InvariantCulture) == profile.Birthday) return "Birthday";
            if (today.Month == 10 && today.Day >= 28) return "Witch";
            if (today.Month == 12 && today.Day >= 23 && today.Day <= 28) return "Holiday";
            return "Moss";
        }
    }

    internal sealed partial class Character
    {
        static readonly Lazy<BitmapSource> Pajamas = new Lazy<BitmapSource>(() => Recolor(18, -24, 32));
        static readonly Lazy<BitmapSource> WitchLook = new Lazy<BitmapSource>(() => Recolor(-41, -62, -12));
        static readonly Lazy<BitmapSource> WinterLook = new Lazy<BitmapSource>(() => Recolor(-13, -1, 26));
        static readonly Lazy<BitmapSource> HolidayLook = new Lazy<BitmapSource>(() => Recolor(47, -41, -18));
        static readonly Brush HatPurple = Paint("#463953");
        static readonly Brush Velvet = Paint("#A24F50");

        BitmapSource CostumeArtwork()
        {
            switch (Outfit)
            {
                case "Berry": return Berry.Value;
                case "Rain": return Rain.Value;
                case "Pajamas": return Pajamas.Value;
                case "Witch": return WitchLook.Value;
                case "Winter": return WinterLook.Value;
                case "Holiday": return HolidayLook.Value;
                default: return Artwork;
            }
        }

        void DrawCostume(DrawingContext dc)
        {
            switch (Outfit)
            {
                case "Study":
                    if (!Glasses)
                    {
                        dc.DrawRoundedRectangle(null, Outline, new Rect(372, 367, 108, 61), 19, 19);
                        dc.DrawRoundedRectangle(null, Outline, new Rect(537, 354, 108, 61), 19, 19);
                        dc.DrawGeometry(null, Outline, Shape("M480,389 Q508,375 537,382"));
                    }
                    break;
                case "Headset":
                    dc.DrawGeometry(null, Rung, Shape("M251,340 C286,72 735,71 771,340"));
                    dc.DrawRoundedRectangle(Iris, Outline, new Rect(213, 307, 91, 137), 30, 30);
                    dc.DrawRoundedRectangle(Iris, Outline, new Rect(733, 306, 91, 135), 30, 30);
                    dc.DrawGeometry(null, Outline, Shape("M779,414 Q763,477 661,469"));
                    dc.DrawEllipse(Iris, null, new Point(659, 469), 24, 13);
                    break;
                case "Pajamas":
                    dc.DrawRoundedRectangle(Paper, Outline, new Rect(333, 257, 355, 73), 32, 32);
                    dc.DrawGeometry(null, Fine, Shape("M408,300 q23,-22 56,0 M553,300 q23,-22 56,0"));
                    break;
                case "Witch":
                    dc.DrawGeometry(HatPurple, Outline, Shape("M245,253 Q508,193 753,262 Q698,293 620,299 Q449,323 245,277 Z"));
                    dc.DrawGeometry(HatPurple, Outline, Shape("M352,258 Q396,173 579,54 L557,152 652,253 Q528,282 352,258 Z"));
                    dc.DrawGeometry(Gold, Outline, Shape("M375,247 Q485,233 630,240 L644,257 Q492,270 365,267 Z"));
                    break;
                case "Dino":
                    dc.DrawGeometry(PondLight, Outline, Shape("M690,212 L739,158 757,238 802,208 803,280 847,268 825,331 804,317 751,256 Z"));
                    break;
                case "Winter":
                    dc.DrawGeometry(Towel, Outline, Shape("M345,515 Q499,566 669,503 L675,565 Q495,619 345,565 Z"));
                    dc.DrawRoundedRectangle(Towel, Outline, new Rect(550, 565, 81, 206), 13, 13);
                    for (int index = 0; index < 4; index++)
                        dc.DrawLine(Fine, new Point(565 + index * 16, 757), new Point(565 + index * 16, 773));
                    break;
                case "Holiday":
                    dc.DrawGeometry(Velvet, Outline, Shape("M348,240 Q392,108 521,76 Q621,64 685,179 L637,221 Q607,170 568,171 L657,248 Z"));
                    dc.DrawEllipse(Paper, Outline, new Point(671, 202), 37, 34);
                    dc.DrawRoundedRectangle(Paper, Outline, new Rect(335, 229, 339, 52), 25, 25);
                    break;
                case "Birthday":
                    dc.DrawGeometry(ToyGold, Outline, Shape("M437,246 L524,89 602,240 Q522,268 437,246 Z"));
                    dc.DrawEllipse(ToyRed, Outline, new Point(525, 88), 23, 22);
                    dc.DrawLine(Fine, new Point(481, 165), new Point(570, 181));
                    dc.DrawLine(Fine, new Point(464, 203), new Point(585, 218));
                    break;
            }
        }
    }
}
