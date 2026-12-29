using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Text.RegularExpressions;

namespace KeePassLinkedEntries.UI
{
    internal static class LinkIcon
    {
        public static readonly Color Ink = Color.FromArgb(0x28, 0x78, 0xCF);

        public static readonly string[] Paths = new string[]
        {
            "m11 6 1.5-1.5a5 5 0 0 1 8.415 3.51A5 5 0 0 1 19.5 11.5L18 13",
            "m13 18-1.5 1.5a5 5 0 0 1-8.415-3.51A5 5 0 0 1 4.5 12.5L6 11",
            "m9 15 6-6"
        };

        private const float ViewBox = 24f;
        private const float StrokeWidth = 2f;

        public static Bitmap Render(int size)
        {
            Bitmap image = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics graphics = Graphics.FromImage(image))
            using (Pen pen = new Pen(Ink, StrokeWidth))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.ScaleTransform(size / ViewBox, size / ViewBox);
                foreach (string data in Paths)
                    using (GraphicsPath path = Parse(data))
                        graphics.DrawPath(pen, path);
            }
            return image;
        }

        internal static GraphicsPath Parse(string data)
        {
            MatchCollection tokens = Regex.Matches(data, @"[MmLlAa]|-?(\d+(\.\d+)?|\.\d+)");
            GraphicsPath path = new GraphicsPath();
            PointF at = new PointF();
            char command = ' ';
            int next = 0;
            while (next < tokens.Count)
            {
                if (char.IsLetter(tokens[next].Value[0])) command = tokens[next++].Value[0];
                bool relative = char.IsLower(command);
                char kind = char.ToUpperInvariant(command);
                if (kind == 'M' || kind == 'L')
                {
                    PointF to = new PointF(Number(tokens, next), Number(tokens, next + 1));
                    next += 2;
                    if (relative) to = new PointF(at.X + to.X, at.Y + to.Y);
                    if (kind == 'M')
                    {
                        path.StartFigure();
                        command = relative ? 'l' : 'L';
                    }
                    else path.AddLine(at, to);
                    at = to;
                }
                else if (kind == 'A')
                {
                    float radius = Number(tokens, next);
                    bool large = Number(tokens, next + 3) != 0;
                    bool sweep = Number(tokens, next + 4) != 0;
                    PointF to = new PointF(Number(tokens, next + 5), Number(tokens, next + 6));
                    next += 7;
                    if (relative) to = new PointF(at.X + to.X, at.Y + to.Y);
                    Arc(path, at, to, radius, large, sweep);
                    at = to;
                }
                else throw new FormatException("Unsupported path command.");
            }
            return path;
        }

        private static float Number(MatchCollection tokens, int index)
        {
            return float.Parse(tokens[index].Value, CultureInfo.InvariantCulture);
        }

        private static void Arc(GraphicsPath path, PointF from, PointF to, float radius, bool large, bool sweep)
        {
            double halfX = (from.X - to.X) / 2.0;
            double halfY = (from.Y - to.Y) / 2.0;
            double half = halfX * halfX + halfY * halfY;
            if (half == 0) return;
            double r = Math.Max(radius, Math.Sqrt(half));
            double factor = Math.Sqrt(Math.Max(0, (r * r - half) / half)) * (large == sweep ? -1 : 1);
            double centerX = factor * halfY + (from.X + to.X) / 2.0;
            double centerY = -factor * halfX + (from.Y + to.Y) / 2.0;
            double start = Math.Atan2(from.Y - centerY, from.X - centerX) * 180 / Math.PI;
            double turn = Math.Atan2(to.Y - centerY, to.X - centerX) * 180 / Math.PI - start;
            if (sweep && turn < 0) turn += 360;
            if (!sweep && turn > 0) turn -= 360;
            path.AddArc((float)(centerX - r), (float)(centerY - r), (float)(2 * r), (float)(2 * r), (float)start, (float)turn);
        }
    }
}
