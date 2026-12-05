using System;
using System.Windows;
using System.Windows.Media;

namespace KeroDesk
{
    internal enum RigJoint
    {
        Neck, Hood, Bangs, LeftHair, RightHair, Waist, LeftShoulder, LeftElbow, LeftWrist,
        RightShoulder, RightElbow, RightWrist, LeftHip, LeftKnee, LeftAnkle, RightHip, RightKnee, RightAnkle,
        LeftLid, RightLid, LeftBrow, RightBrow, LeftPupilX, LeftPupilY, RightPupilX, RightPupilY, Jaw,
        Thumb, Index, Middle, Ring, Little
    }

    internal sealed partial class Character
    {
        static readonly Geometry Waist = Shape("M306,890 H720 L711,1035 696,1080 333,1080 307,1030 Z");
        static readonly Geometry Torso = Shape("M307,548 H712 L723,644 658,665 730,879 727,939 H287 L270,873 367,678 288,640 Z");
        static readonly Geometry LeftUpper = Shape("M296,599 L386,657 344,763 300,842 166,818 164,750 Z");
        static readonly Geometry LeftLower = Shape("M163,768 Q222,753 309,810 L306,896 263,983 134,980 109,897 Z");
        static readonly Geometry LeftHand = Shape("M110,930 L189,920 245,952 221,1051 102,1070 Z");
        static readonly Geometry RightUpper = Shape("M720,599 L637,657 679,763 727,843 860,822 860,749 Z");
        static readonly Geometry RightLower = Shape("M861,768 Q800,753 716,805 L717,900 760,983 894,981 917,896 Z");
        static readonly Geometry RightHand = Shape("M914,932 L835,922 778,952 801,1052 922,1065 Z");
        static readonly Geometry LeftThigh = Shape("M299,1020 H498 L465,1100 440,1185 326,1202 296,1160 Z");
        static readonly Geometry LeftShin = Shape("M328,1128 L452,1141 423,1298 401,1381 262,1367 267,1248 Z");
        static readonly Geometry LeftFoot = Shape("M240,1316 H435 L449,1536 H237 Z");
        static readonly Geometry RightThigh = Shape("M507,1020 H709 L724,1162 695,1201 581,1187 550,1097 Z");
        static readonly Geometry RightShin = Shape("M694,1128 L570,1141 597,1298 619,1381 761,1367 753,1248 Z");
        static readonly Geometry RightFoot = Shape("M585,1316 H776 L786,1536 H575 Z");
        static readonly Geometry Hood = Shape("M153,9 H843 V568 L721,570 661,544 613,561 512,585 415,553 319,560 151,525 Z");
        static readonly Geometry FaceAndHair = Shape("M209,305 Q283,229 369,185 Q498,115 580,162 Q704,207 781,388 L786,453 Q747,496 706,515 L632,547 533,537 458,552 399,544 335,518 273,489 217,435 Z");
        static readonly Geometry RightHair = Shape("M687,269 Q762,323 790,416 L781,471 722,512 674,535 626,548 639,509 675,459 697,397 690,348 Z");
        static readonly Geometry Bangs = Shape("M305,230 Q439,122 547,150 Q611,153 657,209 L627,274 594,235 591,292 552,332 511,357 482,346 474,365 451,331 408,365 372,336 331,344 Z");
        static readonly Geometry HoodShell = Exclude(Hood, FaceAndHair);
        static readonly Geometry StrapL = Shape("M368,579 L395,578 405,659 419,737 416,808 394,820 369,812 377,749 375,702 Z");
        static readonly Geometry StrapR = Shape("M616,579 L647,577 652,671 645,724 651,798 627,811 606,799 616,729 618,676 Z");
        static readonly Geometry MainTorso = Exclude(Exclude(Torso, StrapL), StrapR);
        static readonly Geometry Palm = Shape("M-31,15 Q-33,-9 -21,-23 Q6,-30 30,-20 Q38,-13 34,20 L27,45 H-21 Z");
        static readonly Geometry PalmShade = Shape("M-27,33 Q3,48 30,29 L27,44 H-21 Z");
        static readonly Brush HandShade = Paint("#E8AC92");

        readonly double[] jointOverrides = new double[Enum.GetValues(typeof(RigJoint)).Length];
        bool poseEditing;

        public void SetJointOverride(RigJoint joint, double value)
        {
            jointOverrides[(int)joint] = value;
            poseEditing = true;
            InvalidateVisual();
        }

        public void ClearJointOverrides()
        {
            Array.Clear(jointOverrides, 0, jointOverrides.Length);
            poseEditing = false;
            InvalidateVisual();
        }

        double Offset(RigJoint joint) { return jointOverrides[(int)joint]; }

        static Geometry Exclude(Geometry a, Geometry b)
        {
            var result = new CombinedGeometry(GeometryCombineMode.Exclude, a, b);
            result.Freeze();
            return result;
        }

        void ArticulateBody(DrawingContext dc, string motion, double time, double envelope,
                            double leftArm, double rightArm, double leftLeg, double rightLeg)
        {
            double elbow = 0, wrist = 0, knee = 0, ankle = 0, waist = 0;
            string gesture = null;
            switch (motion)
            {
                case "Pond walk":
                case "Walk":
                case "Run":
                    elbow = Math.Sin(time * (motion == "Run" ? 16 : 8) + .9) * 14;
                    wrist = -elbow * .28;
                    knee = -elbow * 2.1;
                    ankle = elbow * .55;
                    waist = elbow * .14;
                    break;
                case "Wave":
                    elbow = -32;
                    wrist = Math.Sin(time * 16) * 31;
                    gesture = "Paper";
                    break;
                case "Rock": case "Paper": case "Scissors":
                    elbow = -35;
                    wrist = -12;
                    gesture = motion;
                    break;
                case "Facepalm":
                    elbow = -61;
                    wrist = -25;
                    gesture = "Paper";
                    break;
                case "Point":
                    elbow = -19;
                    wrist = -16;
                    gesture = "Point";
                    break;
                case "Lift preview": case "Picked up":
                    elbow = Math.Sin(time * 8) * 10 + DragLean * .35;
                    wrist = -elbow * .5;
                    knee = Math.Sin(time * 8 + .9) * 13;
                    ankle = knee * .75;
                    waist = -DragLean * .28;
                    break;
                case "Dance":
                    elbow = Math.Sin(time * 7.6 + .65) * 25;
                    wrist = -elbow * .6;
                    knee = elbow * .7;
                    ankle = -knee * .45;
                    waist = -elbow * .18;
                    break;
                case "Sit": case "Sleep": case "Swing legs":
                    knee = motion == "Swing legs" ? Math.Sin(time * 6 + .6) * 21 : 29;
                    ankle = -knee * .55;
                    waist = -3;
                    break;
                case "Polish": case "Ladder":
                    elbow = -28 + Math.Sin(time * 4.5 + .4) * 19;
                    wrist = -elbow * .44;
                    break;
                case "Toy time":
                    elbow = -17 + Math.Cos(time * 4.2) * 16;
                    wrist = elbow * .48;
                    break;
                case "Clap":
                    elbow = -18 + 11 * Math.Cos(time * 24 + .2);
                    wrist = elbow * -.35;
                    break;
                case "Stretch": case "Celebrate": case "Hop":
                    elbow = Math.Sin(time * 10) * 7;
                    knee = Math.Sin(time * 8) * 13;
                    ankle = -knee * .65;
                    break;
            }
            bool rightOnly = gesture != null;
            bool raisedGesture = gesture != null && (envelope > .20 || poseEditing);
            elbow *= envelope; wrist *= envelope; knee *= envelope; ankle *= envelope; waist *= envelope;
            if (!poseEditing && leftArm == 0 && rightArm == 0 && leftLeg == 0 && rightLeg == 0 && elbow == 0 && wrist == 0 &&
                knee == 0 && ankle == 0 && waist == 0)
            {
                PaintPart(dc, GroundedBody, 0, 0, 0);
                return;
            }

            dc.PushTransform(new RotateTransform(waist + Offset(RigJoint.Waist), 510, 932));
            Limb(dc, LeftThigh, LeftShin, LeftFoot, new Point(418, 1043), new Point(377, 1164), new Point(335, 1337),
                leftLeg + Offset(RigJoint.LeftHip), knee + Offset(RigJoint.LeftKnee), ankle + Offset(RigJoint.LeftAnkle), null, false);
            Limb(dc, RightThigh, RightShin, RightFoot, new Point(598, 1043), new Point(643, 1165), new Point(690, 1338),
                rightLeg + Offset(RigJoint.RightHip), -knee + Offset(RigJoint.RightKnee), -ankle + Offset(RigJoint.RightAnkle), null, true);
            PaintPart(dc, Waist, 0, 0, 0);
            dc.Pop();

            Limb(dc, LeftUpper, LeftLower, LeftHand, new Point(336, 652), new Point(250, 803), new Point(185, 952),
                leftArm + Offset(RigJoint.LeftShoulder), (rightOnly ? 0 : -elbow) + Offset(RigJoint.LeftElbow),
                (rightOnly ? 0 : -wrist) + Offset(RigJoint.LeftWrist), null, false);
            Limb(dc, RightUpper, RightLower, RightHand, new Point(686, 652), new Point(772, 803), new Point(836, 952),
                rightArm + Offset(RigJoint.RightShoulder), elbow + Offset(RigJoint.RightElbow), wrist + Offset(RigJoint.RightWrist),
                raisedGesture ? gesture : poseEditing && HasFingerPose() ? "Custom" : null, true);
            if (motion == "Picked up" || motion == "Lift preview" || motion == "Dance" || motion == "Run")
            {
                PaintPart(dc, MainTorso, 0, 0, 0);
                PaintPart(dc, StrapL, Math.Sin(time * 9) * 3.5 * envelope, 382, 583);
                PaintPart(dc, StrapR, Math.Sin(time * 9 + .8) * 3.5 * envelope, 636, 583);
            }
            else PaintPart(dc, Torso, 0, 0, 0);
        }

        void Limb(DrawingContext dc, Geometry upper, Geometry lower, Geometry end, Point root, Point middle, Point tip,
                  double a, double b, double c, string gesture, bool right)
        {
            dc.PushTransform(new RotateTransform(a, root.X, root.Y));
            dc.PushTransform(new RotateTransform(b, middle.X, middle.Y));
            dc.PushTransform(new RotateTransform(c, tip.X, tip.Y));
            if (gesture == null) PaintPart(dc, end, 0, 0, 0);
            else
            {
                dc.PushTransform(new TranslateTransform(tip.X, tip.Y + 4));
                dc.PushTransform(new RotateTransform(right ? 163 : -163));
                DrawHand(dc, gesture);
                dc.Pop();
                dc.Pop();
            }
            dc.Pop();
            PaintPart(dc, lower, 0, 0, 0);
            dc.Pop();
            PaintPart(dc, upper, 0, 0, 0);
            dc.Pop();
        }

        bool HasFingerPose()
        {
            for (int index = (int)RigJoint.Thumb; index <= (int)RigJoint.Little; index++)
                if (jointOverrides[index] != 0) return true;
            return false;
        }

        void DrawHand(DrawingContext dc, string gesture)
        {
            for (int finger = 4; finger >= 0; finger--)
            {
                bool open = gesture == "Paper" || gesture == "Custom" || finger == 1 && (gesture == "Scissors" || gesture == "Point") ||
                            finger == 2 && gesture == "Scissors";
                double curl = Math.Max(0, Math.Min(1, (open ? 0 : .88) + jointOverrides[(int)RigJoint.Thumb + finger] / 100));
                double x = -29 + finger * 14;
                double y = finger == 0 ? 8 : -18;
                double length = finger == 0 || finger == 4 ? 44 : finger == 2 ? 67 : 58;
                dc.PushTransform(new TranslateTransform(x, y));
                dc.PushTransform(new RotateTransform((finger - 2) * 9 + (finger == 0 ? -20 : 0)));
                dc.DrawRoundedRectangle(Skin, Outline, new Rect(-8, -length * (.54 - .33 * curl), 16, length * .57), 8, 8);
                dc.PushTransform(new TranslateTransform(0, -length * (.49 - .32 * curl)));
                dc.PushTransform(new RotateTransform(curl * 130));
                dc.DrawRoundedRectangle(Skin, Outline, new Rect(-7.5, -length * .50, 15, length * .54), 7, 7);
                dc.Pop();
                dc.Pop();
                dc.Pop();
                dc.Pop();
            }
            dc.DrawGeometry(Skin, Outline, Palm);
            dc.DrawGeometry(HandShade, null, PalmShade);
        }

        void ArticulateHead(DrawingContext dc, double tilt, double time, string motion)
        {
            double hood = Offset(RigJoint.Hood) + tilt * .10;
            if (hood == 0) PaintPart(dc, Head, 0, 0, 0);
            else
            {
                PaintPart(dc, HoodShell, hood, 512, 537);
                PaintPart(dc, FaceAndHair, -hood * .27, 514, 503);
            }
            double sway = Math.Abs(tilt) > 1 ? Math.Sin(time * 8) * tilt * .17 : 0;
            double left = Offset(RigJoint.LeftHair) - sway;
            double right = Offset(RigJoint.RightHair) + sway;
            double bangs = Offset(RigJoint.Bangs) + sway * .45;
            if (left != 0) PaintPart(dc, LooseHair, left, 316, 304);
            if (right != 0) PaintPart(dc, RightHair, right, 687, 305);
            if (bangs != 0) PaintPart(dc, Bangs, bangs, 506, 183);
            DrawFace(dc, motion);
        }
    }
}
