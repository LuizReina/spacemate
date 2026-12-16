using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Claudenauta;

/// <summary>Vector astronaut drawn each frame; pose and effects depend on the bound Session's state.</summary>
public sealed class Astronaut : FrameworkElement
{
    // Drawing space is 100 x 120 units, scaled to the element size.
    const double W = 100, H = 132, Top = 12;

    static readonly Color Ink = Color.FromRgb(0x2B, 0x2D, 0x42);
    static readonly Brush InkBrush = Freeze(new SolidColorBrush(Ink));
    static readonly Pen InkPen = Freeze(new Pen(InkBrush, 1.8) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
    static readonly Brush Suit = Freeze(new LinearGradientBrush(Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xD9, 0xDE, 0xE8), 90));
    static readonly Brush Pack = Freeze(new SolidColorBrush(Color.FromRgb(0xB8, 0xBF, 0xCE)));
    static readonly Brush Boot = Freeze(new SolidColorBrush(Color.FromRgb(0x4A, 0x4E, 0x69)));
    static readonly Brush Glow = Freeze(new SolidColorBrush(Color.FromRgb(0xCF, 0xF6, 0xFF)));
    static readonly Brush Orange = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0x6B, 0x35)));

    public static Color ColorOf(MascotState s) => s switch
    {
        MascotState.Sleeping => Color.FromRgb(0x8D, 0x99, 0xAE),
        MascotState.Thinking => Color.FromRgb(0x9B, 0x5D, 0xE5),
        MascotState.Working => Color.FromRgb(0x00, 0xBB, 0xF9),
        MascotState.NeedsYou => Color.FromRgb(0xFF, 0x8C, 0x00),
        MascotState.Done => Color.FromRgb(0x2E, 0xC4, 0x7D),
        MascotState.Error => Color.FromRgb(0xEF, 0x23, 0x3C),
        _ => Colors.Gray,
    };

    readonly double _phase = Random.Shared.NextDouble() * 10;
    TimeSpan _lastFrame;

    public Astronaut()
    {
        Width = 135; Height = 178;
        Loaded += (_, _) => CompositionTarget.Rendering += OnFrame;
        Unloaded += (_, _) => CompositionTarget.Rendering -= OnFrame;
    }

    void OnFrame(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if ((now - _lastFrame).TotalMilliseconds < 33) return; // ~30 fps is plenty
        _lastFrame = now;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var session = DataContext as Session;
        var state = session?.State ?? MascotState.Sleeping;
        double t = Environment.TickCount64 / 1000.0 + _phase;
        double ts = session == null ? t : (DateTime.UtcNow - session.StateSince).TotalSeconds; // time in state
        var accent = ColorOf(state);
        var accentBrush = new SolidColorBrush(accent);

        dc.PushTransform(new ScaleTransform(ActualWidth / W, ActualHeight / H));
        // transparent hit area so the whole mascot is clickable
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, W, H));
        dc.PushTransform(new TranslateTransform(0, Top));

        // ---- pose parameters per state
        double bob, tilt = 0, shakeX = 0, armL, armR;
        switch (state)
        {
            case MascotState.Sleeping: bob = Math.Sin(t * 0.8) * 3; tilt = 10 + Math.Sin(t * 0.8) * 3; armL = 25 + Math.Sin(t) * 5; armR = -25 - Math.Sin(t) * 5; break;
            case MascotState.Thinking: bob = Math.Sin(t * 1.5) * 2; tilt = -6 + Math.Sin(t * 0.9) * 3; armL = 14; armR = -14; break;
            case MascotState.Working: bob = Math.Sin(t * 7) * 1.2; armL = 40 + Math.Sin(t * 16) * 12; armR = -40 - Math.Sin(t * 16 + 1.3) * 12; break;
            case MascotState.NeedsYou: bob = Math.Sin(t * 3) * 2; armL = 15; armR = -150 + Math.Sin(t * 9) * 28; break;
            case MascotState.Done: bob = -Math.Abs(Math.Sin(t * 4)) * 9 * Math.Max(0, 1 - ts / 8) + Math.Sin(t * 1.5) * 2; armL = 165; armR = -145 + Math.Sin(t * 6) * 10; break;
            default: /* Error */ bob = 0; tilt = -8; shakeX = ts < 1.5 ? Math.Sin(t * 50) * 2 : 0; armL = 55; armR = -55; break;
        }

        dc.PushTransform(new TranslateTransform(shakeX, bob));
        dc.PushTransform(new RotateTransform(tilt, 50, 70));

        // backpack, legs
        dc.DrawRoundedRectangle(Pack, InkPen, new Rect(27, 57, 46, 30), 7, 7);
        DrawLeg(dc, 37); DrawLeg(dc, 52);

        var handL = DrawArm(dc, 35, 63, armL);
        // body + chest panel
        dc.DrawRoundedRectangle(Suit, InkPen, new Rect(32, 57, 36, 34), 11, 11);
        dc.DrawRoundedRectangle(InkBrush, null, new Rect(41, 67, 18, 11), 2.5, 2.5);
        double led = state is MascotState.Working or MascotState.NeedsYou ? 0.45 + 0.55 * Math.Abs(Math.Sin(t * 5)) : 1;
        dc.DrawEllipse(new SolidColorBrush(accent) { Opacity = led }, null, new Point(45.5, 72.5), 2.6, 2.6);
        dc.DrawRectangle(Glow, null, new Rect(50, 70, 6, 1.6));
        dc.DrawRectangle(Glow, null, new Rect(50, 73.4, 4, 1.6));
        var handR = DrawArm(dc, 65, 63, armR);
        if (state == MascotState.Working) DrawConsole(dc, t);

        DrawHelmet(dc, state, t, accent);

        if (state == MascotState.Done) DrawFlag(dc, handL, t);

        dc.Pop(); dc.Pop();

        DrawOverlay(dc, state, t, ts, accentBrush);
        dc.Pop(); dc.Pop();
    }

    static void DrawLeg(DrawingContext dc, double x)
    {
        dc.DrawRoundedRectangle(Suit, InkPen, new Rect(x, 86, 11, 16), 4, 4);
        dc.DrawRoundedRectangle(Boot, InkPen, new Rect(x - 1, 98, 13, 6), 3, 3);
    }

    /// <summary>Arm hanging from the shoulder rotated by angle (deg, clockwise from straight down). Returns hand position.</summary>
    static Point DrawArm(DrawingContext dc, double sx, double sy, double angle)
    {
        dc.PushTransform(new RotateTransform(angle, sx, sy));
        dc.DrawRoundedRectangle(Suit, InkPen, new Rect(sx - 4.5, sy - 3, 9, 22), 4.5, 4.5);
        dc.DrawEllipse(Boot, InkPen, new Point(sx, sy + 20), 4.6, 4.6);
        dc.Pop();
        double a = angle * Math.PI / 180;
        return new Point(sx - Math.Sin(a) * 20, sy + Math.Cos(a) * 20);
    }

    static void DrawHelmet(DrawingContext dc, MascotState state, double t, Color accent)
    {
        // antenna
        dc.DrawLine(InkPen, new Point(50, 15), new Point(50, 6));
        double blink = state is MascotState.NeedsYou or MascotState.Error ? (Math.Sin(t * 8) > 0 ? 1 : 0.25) : 1;
        dc.DrawEllipse(new SolidColorBrush(accent) { Opacity = blink }, InkPen, new Point(50, 5), 3.2, 3.2);

        dc.DrawEllipse(Suit, InkPen, new Point(50, 37), 24, 23);

        var visorTop = state == MascotState.Error ? Color.FromRgb(0x6B, 0x1A, 0x2A) : Color.FromRgb(0x1B, 0x2A, 0x4A);
        var visor = new LinearGradientBrush(visorTop, Color.FromRgb(0x3A, 0x50, 0x6B), 90);
        dc.DrawRoundedRectangle(visor, InkPen, new Rect(31, 26, 38, 25), 12, 12);
        dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round },
            new Point(36, 31), new Point(42, 29));

        // eyes
        double ey = state == MascotState.Thinking ? 35 : 39;
        double ex = state == MascotState.Thinking ? 2 : 0;
        var eyePen = new Pen(Glow, 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        bool blinking = (t % 4.2) < 0.13;
        foreach (var x in new[] { 43.0 + ex, 57.0 + ex })
        {
            switch (state)
            {
                case MascotState.Sleeping:
                    dc.DrawLine(eyePen, new Point(x - 3, ey + 1), new Point(x + 3, ey + 1)); break;
                case MascotState.Done:
                    dc.DrawLine(eyePen, new Point(x - 3, ey + 1.5), new Point(x, ey - 1.5));
                    dc.DrawLine(eyePen, new Point(x, ey - 1.5), new Point(x + 3, ey + 1.5)); break;
                case MascotState.Error:
                    dc.DrawLine(eyePen, new Point(x - 2.5, ey - 2.5), new Point(x + 2.5, ey + 2.5));
                    dc.DrawLine(eyePen, new Point(x + 2.5, ey - 2.5), new Point(x - 2.5, ey + 2.5)); break;
                default:
                    if (blinking) dc.DrawLine(eyePen, new Point(x - 2.5, ey), new Point(x + 2.5, ey));
                    else dc.DrawEllipse(Glow, null, new Point(x, ey), state == MascotState.NeedsYou ? 3.4 : 2.6, state == MascotState.NeedsYou ? 4.2 : 3.4);
                    break;
            }
        }
    }

    static void DrawConsole(DrawingContext dc, double t)
    {
        // floating keyboard/console in front of the body
        dc.DrawRoundedRectangle(InkBrush, InkPen, new Rect(24, 80, 52, 10), 3, 3);
        var screen = new SolidColorBrush(ColorOf(MascotState.Working)) { Opacity = 0.5 + 0.5 * Math.Abs(Math.Sin(t * 3)) };
        for (int i = 0; i < 4; i++)
            dc.DrawRectangle(screen, null, new Rect(29 + i * 11, 83.5, 8, 3));
    }

    static void DrawFlag(DrawingContext dc, Point hand, double t)
    {
        var top = new Point(hand.X, hand.Y - 40);
        dc.DrawLine(new Pen(InkBrush, 1.6), new Point(hand.X, hand.Y + 4), top);
        double wave = Math.Sin(t * 5) * 2;
        dc.PushTransform(new ScaleTransform(1.35, 1.35, top.X, top.Y));
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(top, true, true);
            c.BezierTo(new Point(top.X - 7, top.Y - 3 + wave), new Point(top.X - 13, top.Y + 3 - wave), new Point(top.X - 20, top.Y + wave), true, false);
            c.LineTo(new Point(top.X - 20, top.Y + 13 + wave), true, false);
            c.BezierTo(new Point(top.X - 13, top.Y + 16 - wave), new Point(top.X - 7, top.Y + 10 + wave), new Point(top.X, top.Y + 13), true, false);
        }
        dc.DrawGeometry(Orange, InkPen, g);
        // tiny needle-tower silhouette on the flag
        double cx = top.X - 10, cy = top.Y + 6.5 + wave * 0.5;
        dc.DrawLine(new Pen(Brushes.White, 1.2), new Point(cx, cy - 4), new Point(cx, cy + 5));
        dc.DrawEllipse(Brushes.White, null, new Point(cx, cy - 1.5), 3.5, 1.2);
        dc.Pop();
    }

    void DrawOverlay(DrawingContext dc, MascotState state, double t, double ts, Brush accent)
    {
        switch (state)
        {
            case MascotState.Sleeping:
                for (int i = 0; i < 3; i++)
                {
                    double p = (t * 0.35 + i / 3.0) % 1;
                    var z = Text("z", 8 + p * 6, InkBrush);
                    dc.PushOpacity(Math.Max(0, 1 - p));
                    dc.DrawText(z, new Point(74 + p * 10, 22 - p * 22));
                    dc.Pop();
                }
                break;

            case MascotState.Thinking:
                dc.DrawEllipse(Brushes.White, InkPen, new Point(71, 17), 1.8, 1.8);
                dc.DrawEllipse(Brushes.White, InkPen, new Point(76, 11), 2.6, 2.6);
                dc.DrawRoundedRectangle(Brushes.White, InkPen, new Rect(74, 0, 24, 11), 5.5, 5.5);
                for (int i = 0; i < 3; i++)
                {
                    double on = ((int)(t * 3) % 4) > i ? 1 : 0.25;
                    dc.DrawEllipse(new SolidColorBrush(ColorOf(MascotState.Thinking)) { Opacity = on }, null, new Point(80 + i * 6, 5.5), 1.8, 1.8);
                }
                break;

            case MascotState.NeedsYou:
                double pulse = (t * 1.2) % 1;
                dc.DrawEllipse(null, new Pen(new SolidColorBrush(ColorOf(MascotState.NeedsYou)) { Opacity = 1 - pulse }, 2.5),
                    new Point(50, 60), 30 + pulse * 18, 36 + pulse * 18);
                Badge(dc, accent, "!", 1 + 0.12 * Math.Sin(t * 8));
                break;

            case MascotState.Error:
                Badge(dc, accent, "!", 1);
                break;

            case MascotState.Done when ts < 6:
                for (int i = 0; i < 5; i++)
                {
                    double a = i * 1.256 + t * 0.6, r = 38 + Math.Sin(t * 3 + i) * 4;
                    var p = new Point(50 + Math.Cos(a) * r, 55 + Math.Sin(a) * r * 0.9);
                    Sparkle(dc, p, 2.5 + Math.Abs(Math.Sin(t * 5 + i)) * 1.5, new SolidColorBrush(ColorOf(MascotState.Done)));
                }
                break;
        }
    }

    void Badge(DrawingContext dc, Brush fill, string text, double scale)
    {
        dc.PushTransform(new ScaleTransform(scale, scale, 86, 12));
        dc.DrawEllipse(fill, new Pen(Brushes.White, 2), new Point(86, 12), 10, 10);
        var ft = Text(text, 15, Brushes.White, FontWeights.Black);
        dc.DrawText(ft, new Point(86 - ft.Width / 2, 12 - ft.Height / 2));
        dc.Pop();
    }

    static void Sparkle(DrawingContext dc, Point p, double r, Brush b)
    {
        var pen = new Pen(b, 1.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawLine(pen, new Point(p.X - r, p.Y), new Point(p.X + r, p.Y));
        dc.DrawLine(pen, new Point(p.X, p.Y - r), new Point(p.X, p.Y + r));
    }

    FormattedText Text(string s, double size, Brush b, FontWeight? weight = null) =>
        new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight ?? FontWeights.Bold, FontStretches.Normal),
            size, b, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    static T Freeze<T>(T f) where T : Freezable { f.Freeze(); return f; }
}
