using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Ice;

// Draw only the moving light and particles. The underlying cover stays decoded and cached.
internal sealed class CoverEffect : FrameworkElement
{
    private readonly string id;
    private readonly double sourceWidth, sourceHeight;
    private readonly double alignX, alignY;
    private double seconds;
    private static readonly Brush warm = Halo("#FFD581");
    private static readonly Brush red = Halo("#FF3B1D");
    private static readonly Brush cold = Halo("#ABF9FF");
    private static readonly Brush vapor = Halo("#F7F8FF");
    private static readonly Pen rain = new(new SolidColorBrush(Color.FromArgb(145,192,239,255)), 2);
    private static readonly Geometry beam = Geometry.Parse("M752,177 L-160,-40 L-160,285 Z");
    private static readonly Brush cone = new RadialGradientBrush(Color.FromArgb(135,182,255,255),
        Color.FromArgb(0,136,255,255))
        { Center = new Point(1, .68), GradientOrigin = new Point(1, .68), RadiusX = 1, RadiusY = .6 };

    internal CoverEffect(string id, ImageBrush art)
    {
        this.id = id;
        // FX coordinates refer to original pixels, not the decoded thumbnail size or JPEG print DPI.
        var source = (BitmapSource)art.ImageSource;
        bool thumbnail = id == "ferry" || id == "floor";
        sourceWidth = thumbnail ? 1536 : source.PixelWidth;
        sourceHeight = thumbnail ? 1024 : source.PixelHeight;
        alignX = art.AlignmentX == AlignmentX.Right ? 1 : .5;
        alignY = art.AlignmentY == AlignmentY.Top ? 0 : .5;
        IsHitTestVisible = false;
    }

    internal void Frame(double time)
    {
        seconds = time;
        InvalidateVisual();
    }

    private static Brush Halo(string color)
    {
        var inner = (Color)ColorConverter.ConvertFromString(color);
        var outer = inner;
        outer.A = 0;
        var brush = new RadialGradientBrush(inner, outer);
        brush.Freeze();
        return brush;
    }

    protected override void OnRender(DrawingContext g)
    {
        double w = ActualWidth, h = ActualHeight, t = seconds;
        if (w <= 0 || h <= 0) return;
        // Match the artwork's UniformToFill crop, including the top-aligned PC panoramas.
        double s = Math.Max(w / sourceWidth, h / sourceHeight);
        g.PushTransform(new MatrixTransform(s, 0, 0, s, (w - s * sourceWidth) * alignX,
            (h - s * sourceHeight) * alignY));

        void Light(Brush color, double x, double y, double r, double opacity, double aspect = 1)
        {
            g.PushOpacity(opacity);
            g.DrawEllipse(color, null, new Point(x, y), r, r * aspect);
            g.Pop();
        }
        switch (id)
        {
            case "ferry":
                g.PushTransform(new RotateTransform(6 * Math.Sin(.82 * t), 752, 177));
                g.DrawGeometry(cone, null, beam);
                g.Pop();
                Light(cold, 752, 177, 113 + 26 * Math.Sin(t * 1.6), .88);
                Light(red, 1396, 120, 154, .41 + .18 * Math.Cos(2.7 * t));
                for (int i = 0; i < 92; i++)
                {
                    double y = (i * 311 + t * (650 + i % 5 * 80)) % 1090 - 55;
                    double x = (i * 541 + 200 - .16 * y) % 1540;
                    g.DrawLine(rain, new Point(x,y), new Point(x - 6, y + 28 + i % 22));
                }
                break;
            case "floor":
                double flash = Math.Pow(.5 + .5 * Math.Cos(3.6 * t), 5);
                Light(red, 1132, 269, 37 + 86 * flash, .43 + .38 * flash);
                Light(warm, 1132, 269, 23, flash);
                Light(red, 138, 211, 182, .4 + .18 * Math.Cos(t * 3));
                Light(warm, 504, 599, 265, .38 + .18 * Math.Cos(2.4 * t), 1.7);
                for (int i = 0; i < 37; i++)
                {
                    double y = 980 - (i * 239 + t * (28 + i % 7 * 5)) % 1010;
                    Light(warm, i * 431 % 1455 + 36 * Math.Sin(i + t), y, 5 + i % 5,
                        .39 + .3 * Math.Sin(t * 2 + i));
                }
                break;
            case "restaurant":
                Light(warm, 352, 475, 91 + 23 * Math.Sin(t * 2.4), .78);
                Light(warm, 574, 475, 102 + 17 * Math.Cos(t * 2.1), .73);
                Light(warm, 714, 262, 87, .49 + .21 * Math.Sin(t * 2.2));
                for (int i = 0; i < 22; i++)
                {
                    double p = (i / 22d + t * .35) % 1;
                    Light(vapor, 182 + (i % 2) * 98 + 14 * Math.Cos(p * 6 + t * 2),
                          130 - 104 * p, 9 + 22 * p, (1 - p) * .44, 1.35);
                }
                break;
            case "card-cet6":
                for (int i = 0; i < 24; i++)
                {
                    double a = t * .48 + i * Math.PI / 12;
                    double x = 480 + 384 * Math.Cos(a);
                    double y = 265 + 178 * Math.Sin(a) - (x - 480) * .25;
                    double r = 2 + 13 * Math.Pow(Math.Max(0,Math.Sin(2.7 * t + i * 2.2)), 6);
                    Light(warm, x, y, r * 3, .9);
                    g.DrawEllipse(Brushes.LightYellow, null, new Point(x,y), 1.7, r);
                    g.DrawEllipse(Brushes.LightYellow, null, new Point(x,y), r, 1.7);
                }
                break;
            case "fog":
                double beacon = Math.Pow(.5 + .5 * Math.Cos(t * 3), 3);
                Light(warm, 672, 84, 18 + 57 * beacon, .95);
                Light(vapor, 672, 84, 104, beacon, .035);
                for (int i = 0; i < 10; i++)
                {
                    double x = (i * 199 + t * (24 + i % 3 * 7)) % 1770 - 360;
                    Light(vapor, x, 285 + i * 25 + Math.Sin(t + i) * 16, 296, .25, .19);
                }
                break;
        }
        g.Pop();
    }
}
