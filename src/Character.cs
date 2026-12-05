using System;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KeroDesk
{
    internal sealed partial class Character : FrameworkElement
    {
        static readonly BitmapSource Artwork = LoadArtwork();
        static readonly Rect Bounds = new Rect(0, 0, 1024, 1536);
        static readonly Geometry Head = Shape("M0,0 H1024 V574 H0 Z");
        static readonly Geometry GroundedBody = Shape("M0,570 H1024 V1536 H0 Z");
        static readonly Geometry LooseHair = Shape("M198,302 L318,283 357,325 366,412 396,454 429,480 447,537 406,559 324,513 245,495 189,429 Z");
        static readonly Geometry EyeShape = Shape("M-40,-3 C-24,-25 12,-26 38,0 C28,21 0,29 -21,20 Q-34,15 -40,-3 Z");
        static readonly Geometry ClosedEye = Shape("M-35,1 Q-4,-11 34,2");
        static readonly Geometry EyeLiner = Shape("M-41,-4 C-24,-27 12,-27 38,0");
        static readonly Geometry Lashes = Shape("M-35,-10 L-42,-15 M-29,-15 L-33,-21");
        static readonly Geometry MouthPatch = Shape("M485,443 Q510,440 542,441 L547,465 Q516,480 482,469 Z");
        static readonly Brush Effects = Paint("#7592AE");
        static readonly Brush Gold = Paint("#D8A54D");
        public static readonly string[] Expressions = {
            "Neutral", "Happy", "Excited", "Smug", "Evil grin", "Laughing", "Angry", "Extremely angry", "Annoyed",
            "Disappointed", "Confused", "Thinking", "Surprised", "Embarrassed", "Blushing", "Sleepy", "Sleeping",
            "Crying", "Fake crying", "Suspicious", "Determined", "Bored", "Mischievous", "Despair", "Deadpan",
            "Proud", "Caring", "Pouting", "Celebrating"
        };
        static readonly Geometry LeftEyePatch = Shape("M379,369 Q412,355 452,374 Q476,380 476,400 Q468,429 441,429 Q409,427 393,400 Z");
        static readonly Geometry RightEyePatch = Shape("M543,380 Q573,354 640,349 L638,373 Q613,419 589,420 Q561,421 545,400 Z");
        static readonly Brush Skin = Paint("#FAD1B7");
        static readonly Brush EyeWhite = Paint("#FFEBDA");
        static readonly Brush Iris = Paint("#51372B");
        static readonly Brush Pupil = Paint("#281C18");
        static readonly Pen UpperLid = Line("#2B201A", 5.8);
        static readonly Brush Light = Paint("#FFF7EC");
        static readonly Brush Blush = Paint("#E8957D");
        static readonly Brush MouthInside = Paint("#693B3C");
        static readonly Brush BookCover = Paint("#8D5145");
        static readonly Brush Paper = Paint("#F4EFDF");
        static readonly Brush Screen = Paint("#647D43");
        static readonly Pen Outline = Line("#2E221C", 4.5);
        static readonly Pen Fine = Line("#38291F", 3.5);
        static readonly Pen BlushLine = Line("#DF9379", 3.3);

        static readonly Lazy<BitmapSource> Berry = new Lazy<BitmapSource>(delegate { return Recolor(10, -35, 0); });
        static readonly Lazy<BitmapSource> Rain = new Lazy<BitmapSource>(delegate { return Recolor(-35, -11, 43); });
        public string Outfit = "Moss";
        public bool Glasses;
        public bool Still;
        public double Time;
        internal long RenderCount { get; private set; }
        public string Expression = "Neutral";
        public string Motion = "Idle";
        public double MotionStart;
        public Vector Gaze;
        public double DragLean;
        public Point GrabAnchor = new Point(512, 410);

        string renderedExpression;
        bool renderedStill;
        Vector renderedGaze;
        string renderedOutfit;
        bool renderedGlasses;

        public bool IsActive(double now)
        {
            return Motion == "Picked up" || (Motion == "Watch along" && WatchSustained) || (Motion != "Idle" && now - MotionStart < Duration(Motion));
        }

        public void RenderFrame()
        {
            if (!Still || renderedStill != Still || renderedExpression != Expression || renderedGaze != Gaze || renderedOutfit != Outfit || renderedGlasses != Glasses) InvalidateVisual();
        }

        public Point ArtPoint(Point local)
        {
            double scale = ArtScale;
            return scale <= 0 ? new Point(512, 410) : new Point(
                (local.X - (ActualWidth - 1024 * scale) / 2) / scale, (local.Y - ActualHeight + 1536 * scale) / scale);
        }

        double ArtScale { get { return Math.Min(ActualWidth / 1024, ActualHeight / 1536); } }

        static Brush Paint(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        static Pen Line(string hex, double width)
        {
            var pen = new Pen(Paint(hex), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            pen.Freeze();
            return pen;
        }

        static Geometry Shape(string path)
        {
            var geometry = Geometry.Parse(path);
            geometry.Freeze();
            return geometry;
        }

        static BitmapSource LoadArtwork()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("KeroDesk.Character.png"))
            {
                var art = new BitmapImage();
                art.BeginInit();
                art.StreamSource = stream;
                art.CacheOption = BitmapCacheOption.OnLoad;
                art.DecodePixelWidth = 768;
                art.EndInit();
                art.Freeze();
                return art;
            }
        }

        static BitmapSource Recolor(int red, int green, int blue)
        {
            var source = new FormatConvertedBitmap(Artwork, PixelFormats.Bgra32, null, 0);
            int stride = source.PixelWidth * 4;
            var bytes = new byte[stride * source.PixelHeight];
            source.CopyPixels(bytes, stride, 0);
            for (int pixel = 0; pixel < bytes.Length; pixel += 4)
            {
                int b = bytes[pixel], g = bytes[pixel + 1], r = bytes[pixel + 2];
                if (bytes[pixel + 3] == 0 || g <= r || r < b || g - b < 10) continue;
                double blend = Math.Min(1, (g - r) / 8.0) * Math.Min(1, (g - b) / 25.0);
                bytes[pixel] = Channel(b, blue * blend);
                bytes[pixel + 1] = Channel(g, green * blend);
                bytes[pixel + 2] = Channel(r, red * blend);
            }
            var result = BitmapSource.Create(source.PixelWidth, source.PixelHeight, 96, 96, PixelFormats.Bgra32, null, bytes, stride);
            result.Freeze();
            return result;
        }

        static byte Channel(int start, double shift)
        {
            return (byte)Math.Max(0, Math.Min(255, start + shift));
        }

        static double Duration(string motion)
        {
            switch (motion)
            {
                case "Hop": return .66;
                case "Settle": return .66;
                case "Wake": return 1.2;
                case "Lift preview": return 2.1;
                case "Wave": return 2.3;
                case "Walk": return 2.8;
                case "Run": return 2.4;
                case "Dance": return 3.4;
                case "Celebrate": return 2.3;
                case "Stretch": return 2.8;
                case "Clap": return 1.8;
                case "Fall": return 1.2;
                case "Sit": return 9;
                case "Sleep": return 17;
                case "Toy time": return 9;
                case "Polish": return 8;
                case "Ladder": return 12;
                case "Listening": return 11;
                case "Watch along": return 16;
                case "Turn back": return .78;
                case "Pond walk": return 8;
                case "Frog hop": return 11;
                case "Pond visitor": return 13;
                case "Talk": return 8;
                case "Ready": return 3;
                case "Rock":
                case "Paper":
                case "Scissors": return 2.2;
                default: return 3.6;
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            RenderCount++;
            renderedStill = Still;
            renderedExpression = Expression;
            renderedGaze = Gaze;
            renderedOutfit = Outfit;
            renderedGlasses = Glasses;
            double scale = ArtScale;
            if (scale <= 0) return;
            double t = Math.Max(0, Time - MotionStart);
            string motion = !Still && IsActive(Time) ? Motion : "Idle";
            double watchMix = 0;
            bool watching = motion == "Watch along" || motion == "Turn back";
            if (watching)
            {
                double turnAge = motion == "Turn back" ? Math.Max(0, WatchReturnAge - t) :
                    WatchSustained ? t : Math.Min(t, Math.Max(0, Duration(motion) - t));
                double turn = Ease(turnAge / .34);
                watchMix = Ease((turnAge - .34) / .08);
                PaintWatchPose(dc, scale, motion == "Turn back" ? 0 : t, turnAge, watchMix);
                if (watchMix >= .999) return;
                dc.PushOpacity(1 - watchMix);
                dc.PushTransform(new ScaleTransform(1 - .57 * turn, 1 - .26 * turn,
                    ActualWidth / 2, ActualHeight));
            }
            double breath = Still ? 0 : Math.Sin(Time * 2.15);
            double envelope = Math.Min(1, t * 5) * Math.Min(1, Math.Max(0, Duration(motion) - t) * 5);
            double lift = 0, tilt = 0, headTilt = breath * .72, squash = 1 + .003 * breath;
            double leftArm = 0, rightArm = 0, leftLeg = 0, rightLeg = 0;
            double shift = 0, zoom = 1;
            double sceneIn = Ease(t / .65) * Ease((Duration(motion) - t) / .65);
            if (motion == "Frog hop")
            {
                dc.PushTransform(new TranslateTransform((ActualWidth - 1024 * scale) / 2, ActualHeight - 1536 * scale));
                dc.PushTransform(new ScaleTransform(scale, scale));
                double jump = Math.Abs(Math.Sin(t * 4)) * 180 * sceneIn;
                double x = 512 + 315 * Math.Sin(t * 1.36) * sceneIn;
                dc.PushOpacity(sceneIn);
                Frog(dc, new Point(x, 1515 - jump), 1.28, Math.Cos(t * 1.36) < 0 ? -1 : 1, false);
                dc.Pop(); dc.Pop(); dc.Pop();
                if (sceneIn >= .999) return;
                dc.PushOpacity(1 - sceneIn);
            }
            switch (motion)
            {
                case "Toy time":
                    rightArm = -22 * envelope + Math.Sin(t * 4.2) * 12 * envelope;
                    headTilt = 4 * envelope;
                    break;
                case "Polish":
                case "Ladder":
                    rightArm = (-32 + Math.Sin(t * 4.5) * 13) * envelope;
                    leftArm = (-9 + Math.Cos(t * 4) * 6) * envelope;
                    if (motion == "Ladder")
                    {
                        double climb = Ease((t - 1.2) / 2.1) * Ease((11.1 - t) / 1.5);
                        zoom = 1 - .39 * sceneIn;
                        lift = -530 * climb;
                        shift = 170 * sceneIn;
                        leftLeg = 13 * Math.Sin(t * 8) * (1 - climb) * sceneIn;
                        rightLeg = -leftLeg;
                    }
                    break;
                case "Listening":
                    headTilt = Math.Sin(t * 4.4) * 5 * envelope;
                    tilt = headTilt * .28;
                    rightArm = Math.Cos(t * 4.4) * 9 * envelope;
                    break;
                case "Pond walk":
                    zoom = 1 - .25 * sceneIn;
                    shift = 230 * Math.Sin(t * .9) * sceneIn;
                    double step = Math.Sin(t * 10.2) * envelope;
                    leftLeg = step * 18;
                    rightLeg = -leftLeg;
                    leftArm = -leftLeg * .65;
                    rightArm = -leftArm;
                    lift = -Math.Abs(step) * 30;
                    break;
                case "Pond visitor":
                    zoom = 1 - .12 * sceneIn;
                    shift = -90 * sceneIn;
                    headTilt = -5 * sceneIn;
                    break;
                case "Lift preview":
                case "Picked up":
                    lift = -30 * (1 - Math.Exp(-t * 12));
                    tilt = (motion == "Lift preview" ? 8 * Math.Sin(t * 5) * envelope : DragLean) + Math.Sin(t * 8) * 2 * Math.Exp(-t);
                    headTilt = -tilt * .34;
                    leftArm = -Math.Max(0, tilt) * .47 - Math.Sin(t * 6) * 2.1;
                    rightArm = -Math.Min(0, tilt) * .47 + Math.Sin(t * 6 + .6) * 2.1;
                    leftLeg = -tilt * .48 + Math.Sin(t * 6.8) * 4;
                    rightLeg = -tilt * .58 + Math.Sin(t * 6.8 + 1) * 4;
                    break;
                case "Settle":
                    tilt = DragLean * Math.Cos(t * 17) * Math.Exp(-t * 7);
                    squash += Math.Sin(t * 22) * -.045 * Math.Exp(-t * 6);
                    headTilt -= tilt * .4;
                    leftLeg = rightLeg = -tilt * .4;
                    break;
                case "Hop":
                case "Celebrate":
                    double phase = motion == "Hop" ? Math.Min(1, t / .66) : (t * 1.45) % 1;
                    lift = -Math.Sin(phase * Math.PI) * (motion == "Hop" ? 116 : 95 * envelope);
                    squash -= Math.Sin(phase * Math.PI * 2) * .025;
                    leftArm = -7 * envelope; rightArm = 7 * envelope;
                    break;
                case "Ready":
                    rightArm = (Math.Sin(t * Math.PI * 6) * 10 - 18) * envelope;
                    break;
                case "Rock":
                case "Paper":
                case "Scissors":
                    rightArm = -21 * envelope;
                    break;
                case "Wave":
                    rightArm = (-22 + Math.Sin(t * 14) * 12) * envelope;
                    headTilt -= 3 * envelope;
                    break;
                case "Walk":
                case "Run":
                    double stride = Math.Sin(t * (motion == "Run" ? 16 : 8)) * envelope;
                    lift = -Math.Abs(stride) * (motion == "Run" ? 36 : 18);
                    leftLeg = stride * 13; rightLeg = -leftLeg;
                    leftArm = -leftLeg * .7; rightArm = -rightLeg * .7;
                    tilt = 3 * stride;
                    break;
                case "Dance":
                    tilt = Math.Sin(t * 7.6) * 9 * envelope;
                    leftArm = -tilt * 1.6; rightArm = tilt * 1.6;
                    leftLeg = rightLeg = -tilt * .75;
                    headTilt = -tilt * .6;
                    lift = -Math.Abs(tilt) * 5;
                    break;
                case "Stretch":
                    leftArm = 22 * envelope; rightArm = -22 * envelope;
                    squash += envelope * .045; headTilt = -3 * envelope;
                    break;
                case "Clap":
                    leftArm = (-14 + 9 * Math.Cos(t * 24)) * envelope;
                    rightArm = -leftArm;
                    break;
                case "Fall":
                    tilt = Math.Sin(t * 2.6) * 17 * envelope;
                    lift = -Math.Sin(t * 4.5) * 35 * envelope;
                    headTilt -= tilt * .35;
                    break;
                case "Read":
                case "Study":
                case "Laptop":
                case "Snack":
                case "Drink":
                case "Bubbles":
                    headTilt = 4 + Math.Sin(t * 2.7) * 2 * envelope;
                    rightArm = -14 * envelope;
                    leftArm = 13 * envelope;
                    break;
                case "Swing legs":
                    leftLeg = Math.Sin(t * 6) * 11 * envelope;
                    rightLeg = Math.Sin(t * 6 + 1.4) * 11 * envelope;
                    squash -= .055 * envelope;
                    break;
                case "Look around":
                    headTilt = Math.Sin(t * 3) * 7 * envelope;
                    break;
                case "Yawn":
                    headTilt = -5 * envelope;
                    rightArm = -18 * envelope;
                    break;
                case "Point":
                    rightArm = -39 * envelope;
                    headTilt = 4 * envelope;
                    break;
                case "Facepalm":
                    rightArm = -45 * envelope;
                    headTilt = 8 * envelope;
                    break;
                case "Cry":
                    tilt = Math.Sin(t * 20) * 2 * envelope;
                    headTilt = 6 * envelope;
                    rightArm = -15 * envelope;
                    break;
                case "Sit":
                case "Sleep":
                    squash -= .07 * envelope;
                    headTilt = 8 * envelope;
                    leftLeg = 9 * envelope; rightLeg = -leftLeg;
                    break;
                case "Wake":
                    lift = -Math.Sin(t * Math.PI / 1.2) * 66;
                    headTilt = Math.Sin(t * 13) * 11 * envelope;
                    break;
            }

            dc.PushTransform(new TranslateTransform((ActualWidth - scale * 1024) / 2, ActualHeight - scale * 1536));
            dc.PushTransform(new ScaleTransform(scale, scale));
            if (motion == "Ladder")
            {
                dc.PushOpacity(sceneIn);
                DrawLadder(dc);
                dc.Pop();
            }
            if (motion == "Pond visitor")
            {
                dc.PushOpacity(sceneIn);
                double approach = Ease(t / 2.4) * Ease((13 - t) / 2.0);
                Frog(dc, new Point(980 - 74 * approach, 1517 - 67 * Math.Abs(Math.Sin(t * 5)) * (1 - approach)), .82, -1, true);
                dc.Pop();
            }
            dc.PushTransform(new TranslateTransform(shift, lift));
            dc.PushTransform(new ScaleTransform(zoom, squash * zoom, 512, 1536));
            Point pivot = motion == "Picked up" ? GrabAnchor : new Point(512, 1120);
            dc.PushTransform(new RotateTransform(tilt, pivot.X, pivot.Y));
            ArticulateBody(dc, motion, t, envelope, leftArm, rightArm, leftLeg, rightLeg);
            dc.PushTransform(new RotateTransform(headTilt + Offset(RigJoint.Neck), 512, 560));
            ArticulateHead(dc, tilt, t, motion);
            DrawCostume(dc);
            dc.Pop();
            DrawProp(dc, motion, lift);
            DrawIdleForeground(dc, motion, t, envelope);
            dc.Pop();
            dc.Pop();
            dc.Pop();
            dc.Pop();
            dc.Pop();
            if (motion == "Frog hop") dc.Pop();
            if (watching) { dc.Pop(); dc.Pop(); }
        }

        void PaintPart(DrawingContext dc, Geometry mask, double angle, double x, double y)
        {
            if (angle != 0) dc.PushTransform(new RotateTransform(angle, x, y));
            dc.PushClip(mask);
            dc.DrawImage(CostumeArtwork(), Bounds);
            dc.Pop();
            if (angle != 0) dc.Pop();
        }

        void DrawFace(DrawingContext dc, string motion)
        {
            string expression = motion == "Picked up" || motion == "Lift preview" || motion == "Wake" ? "Surprised" :
                motion == "Sleep" ? "Sleeping" : motion == "Yawn" ? "Sleepy" : motion == "Cry" ? "Crying" : Expression;
            double blinkAt = Time % 4.8;
            double blink = Still ? 0 : Math.Max(0, 1 - Math.Abs(blinkAt - 4.51) / .105);
            double openness;
            switch (expression)
            {
                case "Sleepy": case "Sleeping": case "Laughing": case "Crying": case "Fake crying":
                    openness = .17; break;
                case "Surprised": case "Excited": case "Despair": case "Confused":
                    openness = 1.22; break;
                case "Annoyed": case "Angry": case "Suspicious": case "Smug": case "Bored": case "Deadpan":
                    openness = .56; break;
                case "Happy": case "Celebrating": case "Caring":
                    openness = .45; break;
                default:
                    openness = 1.06; break;
            }
            openness *= 1 - blink * .92;
            double leftOpening = Math.Max(.08, openness + Offset(RigJoint.LeftLid) / 100);
            double rightOpening = Math.Max(.08, openness + Offset(RigJoint.RightLid) / 100);
            dc.DrawGeometry(Skin, null, LeftEyePatch);
            dc.DrawGeometry(Skin, null, RightEyePatch);
            Eye(dc, 428, 388, 1, leftOpening, leftOpening < .28);
            Eye(dc, 592, 379, -1, rightOpening, rightOpening < .28);
            if (Glasses)
            {
                dc.DrawRoundedRectangle(null, Outline, new Rect(373, 365, 105, 62), 19, 19);
                dc.DrawRoundedRectangle(null, Outline, new Rect(541, 354, 105, 62), 19, 19);
                dc.DrawGeometry(null, Outline, Shape("M478,390 Q506,375 541,383"));
            }
            if (motion == "Look around" || motion == "Point")
                dc.DrawLine(BlushLine, new Point(433, 446), new Point(441, 439));
            DrawBrow(dc, 445, 345, Offset(RigJoint.LeftBrow));
            DrawBrow(dc, 583, 334, Offset(RigJoint.RightBrow));
            if (Offset(RigJoint.Jaw) != 0)
            {
                dc.DrawGeometry(Skin, null, MouthPatch);
                dc.DrawEllipse(MouthInside, Fine, new Point(517, 454), 13, 4 + Math.Abs(Offset(RigJoint.Jaw)) / 6);
                return;
            }
            if (motion == "Talk")
            {
                dc.DrawGeometry(Skin, null, MouthPatch);
                dc.DrawEllipse(MouthInside, Fine, new Point(516, 454), 13,
                    3 + Math.Abs(Math.Sin((Time - MotionStart) * 9)) * 8);
            }
            else if (expression != "Neutral")
            {
                dc.DrawGeometry(Skin, null, MouthPatch);
                switch (expression)
                {
                    case "Surprised": case "Despair": case "Sleepy":
                        dc.DrawEllipse(MouthInside, Fine, new Point(516, 455), 12, 15);
                        break;
                    case "Annoyed": case "Disappointed": case "Suspicious": case "Angry": case "Extremely angry":
                        dc.DrawGeometry(null, Fine, Shape("M492,463 Q513,449 538,458"));
                        break;
                    case "Happy": case "Laughing": case "Excited": case "Celebrating": case "Evil grin":
                        dc.DrawGeometry(MouthInside, Fine, Shape("M490,448 Q518,456 543,446 Q540,476 520,476 Q503,477 490,448 Z"));
                        if (expression == "Evil grin") dc.DrawGeometry(Light, null, Shape("M492,450 Q516,454 541,447 L538,455 Q516,462 497,457 Z"));
                        break;
                    case "Pouting": case "Thinking": case "Deadpan": case "Bored":
                        dc.DrawGeometry(null, Fine, Shape("M505,459 Q519,455 531,459"));
                        break;
                    case "Crying": case "Fake crying":
                        dc.DrawGeometry(MouthInside, Fine, Shape("M493,470 Q506,431 527,443 Q546,452 542,472 Z"));
                        dc.DrawGeometry(Effects, null, Shape("M412,407 Q420,429 410,449 Q406,454 398,447 Q401,428 412,407 Z"));
                        dc.DrawGeometry(Effects, null, Shape("M607,397 Q611,419 620,438 Q616,448 607,442 Q602,422 607,397 Z"));
                        break;
                    default:
                        dc.DrawGeometry(null, Fine, Shape("M494,456 Q512,466 536,453"));
                        break;
                }
            }
            if (expression == "Blushing" || expression == "Embarrassed" || expression == "Caring")
            {
                dc.DrawEllipse(Blush, null, new Point(432, 442), 19, 5);
                dc.DrawEllipse(Blush, null, new Point(598, 434), 19, 5);
                dc.DrawLine(BlushLine, new Point(430, 448), new Point(440, 435));
                dc.DrawLine(BlushLine, new Point(598, 440), new Point(608, 427));
            }
            if (expression == "Proud" || expression == "Celebrating")
                dc.DrawGeometry(Gold, null, Shape("M748,254 L755,278 778,284 753,289 746,313 740,290 718,283 741,277 Z"));
            if (expression == "Confused" || expression == "Embarrassed")
                dc.DrawGeometry(Effects, Fine, Shape("M704,293 Q681,325 701,337 Q730,340 704,293 Z"));
            if (expression == "Angry" || expression == "Extremely angry" || expression == "Determined")
            {
                dc.DrawLine(Outline, new Point(431, 347), new Point(457, 360));
                dc.DrawLine(Outline, new Point(576, 347), new Point(607, 329));
            }
        }

        static void DrawBrow(DrawingContext dc, double x, double y, double offset)
        {
            if (offset == 0) return;
            dc.DrawEllipse(Skin, null, new Point(x, y), 20, 7);
            dc.DrawLine(Fine, new Point(x - 17, y + offset), new Point(x + 16, y - 3 + offset));
        }

        void Eye(DrawingContext dc, double x, double y, double side, double openness, bool closed)
        {
            dc.PushTransform(new TranslateTransform(x, y));
            dc.PushTransform(new ScaleTransform(side, 1));
            if (closed)
                dc.DrawGeometry(null, Outline, ClosedEye);
            else
            {
                dc.PushTransform(new ScaleTransform(1, openness));
                var eye = EyeShape;
                dc.DrawGeometry(EyeWhite, null, eye);
                dc.PushClip(eye);
                double horizontal = Offset(side == 1 ? RigJoint.LeftPupilX : RigJoint.RightPupilX);
                double vertical = Offset(side == 1 ? RigJoint.LeftPupilY : RigJoint.RightPupilY);
                double focusX = Math.Max(-15, Math.Min(15, Gaze.X * 8 + horizontal));
                double focusY = Math.Max(-10, Math.Min(10, Gaze.Y * 5 + vertical));
                var pupil = new Point(side * focusX, 1 + focusY);
                dc.DrawEllipse(Iris, null, pupil, 19, 22);
                dc.DrawEllipse(Pupil, null, new Point(pupil.X, pupil.Y - 2), 12.5, 15.5);
                dc.DrawEllipse(Light, null, new Point(pupil.X - side * 6, pupil.Y - 8), 4.3, 4.3);
                dc.Pop();
                dc.DrawGeometry(null, UpperLid, EyeLiner);
                dc.DrawGeometry(null, Fine, Lashes);
                dc.Pop();
            }
            dc.Pop();
            dc.Pop();
        }

        static void DrawProp(DrawingContext dc, string motion, double lift)
        {
            switch (motion)
            {
                case "Read":
                case "Study":
                    dc.DrawGeometry(BookCover, Outline, Shape("M340,746 Q435,726 512,767 Q589,727 684,746 L674,906 Q585,884 512,924 Q435,884 350,906 Z"));
                    dc.DrawGeometry(Paper, Fine, Shape("M353,739 Q439,719 512,763 Q584,719 671,739 L666,879 Q581,865 512,904 Q443,865 359,879 Z"));
                    dc.DrawLine(Fine, new Point(512, 765), new Point(512, 902));
                    break;
                case "Laptop":
                    dc.DrawRoundedRectangle(Screen, Outline, new Rect(364, 722, 296, 174), 16, 16);
                    dc.DrawEllipse(Paper, null, new Point(513, 804), 19, 15);
                    dc.DrawRoundedRectangle(Iris, Fine, new Rect(345, 892, 334, 18), 6, 6);
                    break;
                case "Drink":
                    dc.DrawEllipse(null, Outline, new Point(613, 797), 45, 37);
                    dc.DrawRoundedRectangle(Paper, Outline, new Rect(496, 749, 114, 119), 14, 14);
                    break;
                case "Snack":
                    dc.DrawRoundedRectangle(BookCover, Outline, new Rect(483, 752, 136, 132), 22, 22);
                    dc.DrawEllipse(Paper, Fine, new Point(550, 821), 30, 26);
                    break;
                case "Bubbles":
                    dc.DrawLine(Fine, new Point(635, 765), new Point(669, 638));
                    dc.DrawEllipse(null, Fine, new Point(674, 623), 23, 26);
                    dc.DrawEllipse(null, Fine, new Point(741, 566 + lift), 27, 27);
                    dc.DrawEllipse(null, Fine, new Point(789, 497 + lift), 33, 33);
                    break;
            }
        }
    }
}
