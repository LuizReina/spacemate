using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SpaceMate;

/// <summary>Draws one frame of a pixel-art character.</summary>
public delegate void PixelSprite(PixelFrame f);

/// <summary>A 34 x 44 pixel grid the sprites paint on, plus the state and time being shown.</summary>
public sealed class PixelFrame
{
    public const int W = 34, H = 44;
    public const uint Ink = 0x2B2D42;

    readonly uint[] _px = new uint[W * H];
    readonly WriteableBitmap _bmp = new(W, H, 96, 96, PixelFormats.Bgra32, null);

    public MascotState State { get; private set; }
    public double T { get; private set; }
    /// <summary>Seconds since the state began.</summary>
    public double Ts { get; private set; }
    public uint Accent { get; private set; }
    /// <summary>Offset added to everything painted.</summary>
    public int X, Y;

    public ImageSource Render(PixelSprite sprite, MascotState state, double t, double ts)
    {
        Array.Clear(_px);
        var c = Astronaut.ColorOf(state);
        (State, T, Ts, X, Y) = (state, t, ts, 0, 0);
        Accent = (uint)(c.R << 16 | c.G << 8 | c.B);
        sprite(this);
        X = Y = 0;
        PixelArt.Overlay(this);
        _bmp.WritePixels(new Int32Rect(0, 0, W, H), _px, W * 4, 0);
        return _bmp;
    }

    /// <summary>Animation step counter at the given steps per second.</summary>
    public int Step(double perSecond) => (int)(T * perSecond);

    public void R(int x, int y, int w, int h, uint rgb, byte alpha = 255)
    {
        x += X; y += Y;
        for (int j = Math.Max(0, y); j < Math.Min(H, y + h); j++)
            for (int i = Math.Max(0, x); i < Math.Min(W, x + w); i++)
                _px[j * W + i] = (uint)alpha << 24 | rgb;
    }

    /// <summary>Paints the rectangle and its mirror image around the grid's vertical axis.</summary>
    public void Both(int x, int y, int w, int h, uint rgb)
    {
        R(x, y, w, h, rgb);
        R(W - x - w, y, w, h, rgb);
    }

    /// <summary>Surrounds everything painted so far with a one-pixel outline.</summary>
    public void Outline(uint rgb)
    {
        var src = (uint[])_px.Clone();
        bool On(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && src[y * W + x] != 0;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                if (!On(x, y) && (On(x - 1, y) || On(x + 1, y) || On(x, y - 1) || On(x, y + 1)))
                    _px[y * W + x] = 0xFF000000 | rgb;
    }
}

/// <summary>Colors of a cat; Point covers ears and tail.</summary>
public sealed record CatLook(uint Fur, uint Stripe, uint Chest, uint Muzzle, uint Point, uint Paw, uint Eye, uint Collar);

/// <summary>Body colors of a two-legged critter plus the parts that make it unique.</summary>
public sealed record CritterLook(uint Body, uint Shade, uint Belly, uint Limb, uint Foot,
    Action<PixelFrame> Head, Action<PixelFrame> Face, Action<PixelFrame>? Back = null, uint Keyboard = PixelFrame.Ink);

public static class PixelArt
{
    const uint K = PixelFrame.Ink, White = 0xFFFFFF;

    // ---- shared pieces

    static bool Blinking(PixelFrame f) => f.T % 4.2 < 0.13;
    static int Shake(PixelFrame f) => f.State == MascotState.Error && f.Ts < 1 ? f.Step(20) % 2 : 0;
    static int Hop(PixelFrame f, params int[] heights) => f.Ts < 8 ? -heights[f.Step(8) % heights.Length] : 0;

    /// <summary>Two eyes centered on the grid; x is the left edge of the left eye's 3-pixel box.</summary>
    static void Eyes(PixelFrame f, int x, int y, uint color, uint? shine = null)
    {
        foreach (int b in new[] { x, PixelFrame.W - x - 3 })
        {
            bool left = b == x;
            if (f.State == MascotState.Done) { f.R(b, y + 1, 1, 1, color); f.R(b + 1, y, 1, 1, color); f.R(b + 2, y + 1, 1, 1, color); }
            else if (f.State == MascotState.Error)
                foreach (var (i, j) in new[] { (0, 0), (2, 0), (1, 1), (0, 2), (2, 2) }) f.R(b + i, y - 1 + j, 1, 1, color);
            else if (f.State == MascotState.Sleeping || Blinking(f)) f.R(b, y + 1, 3, 1, color);
            else
            {
                bool up = f.State == MascotState.Thinking;
                int ex = b + (left ? 1 : 0) + (up ? 1 : 0), ey = y - (up ? 2 : 1);
                f.R(ex, ey, 2, f.State == MascotState.NeedsYou ? 4 : 3, color);
                if (shine is uint s) f.R(ex, ey, 1, 1, s);
            }
        }
    }

    static void Keyboard(PixelFrame f, int y, uint color = K)
    {
        f.R(6, y, 22, 5, K);
        f.R(7, y + 1, 20, 3, color);
        for (int i = 0; i < 4; i++) f.R(8 + i * 5, y + 2, 3, 1, (f.Step(9) + i) % 3 != 0 ? f.Accent : 0x0A5A78);
    }

    static void Smoke(PixelFrame f, int x, int y)
    {
        for (int i = 0; i < 3; i++)
        {
            double p = (f.T * 0.5 + i / 3.0) % 1;
            f.R(x - (int)(p * 3), y - (int)(p * 14), 2 + (int)(p * 3), 2 + (int)(p * 3), 0x5A5D70, (byte)(200 * (1 - p)));
        }
    }

    static void Glyph(PixelFrame f, int x, int y, uint color, params string[] rows)
    {
        for (int j = 0; j < rows.Length; j++)
            for (int i = 0; i < rows[j].Length; i++)
                if (rows[j][i] == '#') f.R(x + i, y + j, 1, 1, color);
    }

    /// <summary>State effects drawn over every sprite: z's, thought bubble, "!" badge and sparkles.</summary>
    public static void Overlay(PixelFrame f)
    {
        int n = f.Step(3);
        switch (f.State)
        {
            case MascotState.Sleeping:
                for (int i = 0; i < 2; i++)
                {
                    int q = (n + i * 4) % 8, x = 25 + q / 4 * 2, y = 10 - q;
                    f.R(x - 1, y - 1, 6, 6, K);
                    Glyph(f, x, y, White, "####", "  # ", " #  ", "####");
                }
                break;
            case MascotState.Thinking:
                f.R(25, 0, 9, 5, K); f.R(26, 1, 7, 3, White); f.R(24, 6, 2, 2, K);
                for (int i = 0; i < 3; i++) if (n % 4 > i) f.R(27 + i * 2, 2, 1, 1, f.Accent);
                break;
            case MascotState.NeedsYou:
            case MascotState.Error:
                int u = f.State == MascotState.NeedsYou ? n % 2 : 0;
                f.R(27, u, 7, 9, White); f.R(28, 1 + u, 5, 7, f.Accent);
                Glyph(f, 30, 2 + u, White, "#", "#", "#", " ", "#");
                break;
            case MascotState.Done when f.Ts < 6:
                (int x, int y)[] at = [(2, 11), (31, 3), (2, 32), (31, 29), (8, 2)];
                for (int i = 0; i < at.Length; i++)
                    if ((n + i) % 3 != 0) { f.R(at[i].x - 1, at[i].y, 3, 1, f.Accent); f.R(at[i].x, at[i].y - 1, 1, 3, f.Accent); }
                break;
        }
    }

    // ---- astronaut

    public static void Astronaut(PixelFrame f)
    {
        const uint W = 0xF4F6FB, G = 0xC3CADB, B = 0x4A4E69, Glow = 0xCFF6FF;
        var s = f.State;
        int n = f.Step(s == MascotState.Working ? 9 : 3);
        f.X = Shake(f);
        f.Y = 9 + s switch
        {
            MascotState.Sleeping => f.Step(1) % 2,
            MascotState.Thinking => f.Step(1.5) % 2,
            MascotState.Working or MascotState.NeedsYou => n % 2,
            MascotState.Done => Hop(f, 0, 1, 2, 1),
            _ => 0,
        };

        // backpack, legs, body
        f.R(8, 17, 18, 10, K); f.R(9, 18, 16, 8, 0x8D96AD);
        f.R(11, 25, 5, 8, K); f.R(18, 25, 5, 8, K); f.R(12, 26, 3, 4, W); f.R(19, 26, 3, 4, G); f.R(11, 30, 4, 2, B); f.R(19, 30, 4, 2, B);
        f.R(10, 16, 14, 11, K); f.R(11, 17, 12, 9, W); f.R(20, 17, 3, 9, G);
        f.R(13, 20, 7, 4, K); f.R(14, 21, 2, 2, f.Accent); f.R(17, 21, 2, 1, Glow);

        void ArmDown(int x, int d = 0) { f.R(x - 1, 17 + d, 5, 9, K); f.R(x, 18 + d, 3, 5, W); f.R(x, 23 + d, 3, 2, B); }
        void ArmUp(int x, int y) { f.R(x - 1, y, 5, 12, K); f.R(x, y + 1, 3, 10, W); f.R(x, y, 3, 3, B); }
        if (s == MascotState.Working) { ArmDown(8, n % 2); ArmDown(23, (n + 1) % 2); Keyboard(f, 25); }
        else if (s != MascotState.Done) { ArmDown(7); if (s != MascotState.NeedsYou) ArmDown(24); }

        // antenna, helmet, visor
        f.R(16, -4, 2, 3, K); f.R(15, -6, 4, 3, K); f.R(16, -5, 2, 1, f.Accent);
        f.R(11, -1, 12, 18, K); f.R(9, 1, 16, 14, K); f.R(8, 3, 18, 10, K);
        f.R(11, 0, 12, 16, W); f.R(9, 3, 16, 10, W); f.R(10, 2, 14, 12, W);
        f.R(23, 4, 2, 9, G); f.R(21, 12, 3, 2, G); f.R(12, 14, 11, 2, G);
        bool err = s == MascotState.Error;
        f.R(11, 4, 12, 9, K); f.R(10, 5, 14, 7, K); f.R(11, 5, 12, 7, err ? 0x6B1A2Au : 0x1B2A4A); f.R(11, 9, 12, 3, err ? 0x8C2438u : 0x2F4A70);
        f.R(12, 5, 2, 1, White);
        Eyes(f, 12, 8, Glow);

        if (s == MascotState.NeedsYou) ArmUp(26 + n % 2, 6);
        if (s == MascotState.Done)
        {
            ArmUp(5, 4); ArmUp(26, 6);
            f.R(6, -6, 1, 11, K); f.R(0, -6, 6, 5, K); f.R(1, -5 + n % 2, 5, 3, 0xFF6B35);
        }
    }

    // ---- cats

    public static PixelSprite Cat(CatLook c) => f =>
    {
        const uint Ck = 0x2A1D33, Pink = 0xFF8FA3;
        var s = f.State;
        int n = f.Step(s == MascotState.Working ? 9 : 3);

        if (s == MascotState.Sleeping) // curled up
        {
            int b = f.Step(0.9) % 2, y = 25 - b;
            f.R(6, y + 2, 22, 15 + b, Ck); f.R(8, y, 18, 17 + b, Ck); f.R(7, y + 3, 20, 12 + b, c.Fur); f.R(9, y + 1, 16, 14 + b, c.Fur); f.R(11, y + 2, 3, 2, c.Stripe);
            f.R(4, 36, 18, 5, Ck); f.R(5, 37, 16, 3, c.Point); f.R(5, 37, 3, 3, c.Paw);
            f.R(15, y + 1, 3, 4, Ck); f.R(24, y + 1, 3, 4, Ck); f.R(16, y + 2, 1, 3, Pink); f.R(25, y + 2, 1, 3, Pink);
            f.R(14, y + 4, 14, 11 + b, Ck); f.R(15, y + 5, 12, 9 + b, c.Fur); f.R(18, y + 10, 6, 4 + b, c.Muzzle);
            f.R(17, y + 8, 3, 1, Ck); f.R(22, y + 8, 3, 1, Ck); f.R(20, y + 10, 2, 1, Pink); f.R(14, y + 14 + b, 14, 1, c.Collar);
            return;
        }

        f.X = Shake(f);
        f.Y = s switch { MascotState.Done => Hop(f, 0, 2, 4, 2), MascotState.Thinking or MascotState.NeedsYou => n / 2 % 2, _ => 0 };
        int tail = new[] { 0, 1, 2, 1 }[f.Step(s == MascotState.NeedsYou ? 8 : 3) % 4];
        f.R(24, 36, 6, 4, Ck); f.R(27 + tail, 27, 4, 11, Ck); f.R(25, 37, 4, 2, c.Point); f.R(28 + tail, 28, 2, 9, c.Point); f.R(28 + tail, 28, 2, 2, c.Paw);
        // body
        f.R(9, 24, 16, 17, Ck); f.R(8, 28, 18, 13, Ck); f.R(10, 25, 14, 15, c.Fur); f.R(9, 29, 16, 11, c.Fur); f.R(13, 27, 8, 11, c.Chest);
        f.R(10, 38, 5, 3, c.Paw); f.R(19, 38, 5, 3, c.Paw); f.R(16, 38, 2, 3, Ck);
        // ears, head
        f.Both(7, 7, 6, 7, Ck); f.Both(8, 5, 3, 3, Ck); f.Both(8, 8, 4, 6, c.Point); f.Both(9, 9, 2, 4, Pink);
        f.R(6, 11, 22, 14, Ck); f.R(8, 10, 18, 17, Ck); f.R(7, 12, 20, 12, c.Fur); f.R(9, 11, 16, 15, c.Fur);
        f.R(15, 11, 1, 3, c.Stripe); f.R(18, 11, 1, 3, c.Stripe); f.R(12, 20, 10, 5, c.Muzzle);
        // face
        if (s is MascotState.Done or MascotState.Error) Eyes(f, 10, 17, c.Eye);
        else
            foreach (int x in new[] { 10, 20 })
            {
                if (Blinking(f)) { f.R(x, 18, 4, 1, c.Eye); continue; }
                bool up = s == MascotState.Thinking;
                int h = s == MascotState.NeedsYou ? 5 : 4;
                f.R(x, 20 - h, 4, h, c.Eye);
                f.R(x + (up ? 2 : 1), up ? 16 : 21 - h, 2, up ? 2 : h - 1, Ck);
            }
        f.R(16, 20, 2, 1, Pink);
        if (s == MascotState.NeedsYou) f.R(15, 22, 4, 3, 0xB8405A);
        else { f.R(15, 22, 1, 1, Ck); f.R(18, 22, 1, 1, Ck); f.R(16, 23, 2, 1, Ck); }
        f.R(8, 26, 18, 2, c.Collar); f.R(15, 27, 4, 3, Ck); f.R(16, 28, 2, 1, f.Accent);

        if (s == MascotState.Working)
        {
            Keyboard(f, 36);
            foreach (var (x, d) in new[] { (9, n % 2 * 2), (20, 2 - n % 2 * 2) }) { f.R(x, 32 + d, 5, 4, Ck); f.R(x + 1, 32 + d, 3, 3, c.Paw); }
        }
        if (s == MascotState.NeedsYou) { int q = n % 2; f.R(2 - q, 18, 5, 12, Ck); f.R(3 - q, 19, 3, 10, c.Fur); f.R(3 - q, 18, 3, 3, c.Paw); }
    };

    // ---- critters: shared body and limbs; each one brings its own head, face and back

    static PixelSprite Critter(CritterLook c) => f =>
    {
        var s = f.State;
        int n = f.Step(s == MascotState.Working ? 9 : 3), q = n % 2;

        if (s == MascotState.Sleeping) // loafing, head resting on the body
        {
            f.R(5, 33, 24, 8, c.Body); f.R(3, 35, 28, 6, c.Body); f.R(3, 39, 28, 2, c.Shade);
            f.Both(6, 38, 5, 3, c.Foot);
            f.Y = 14 + f.Step(0.9) % 2;
            c.Head(f);
            f.Outline(K);
            c.Face(f);
            return;
        }

        f.X = Shake(f);
        f.Y = s switch { MascotState.Done => Hop(f, 0, 2, 4, 2), MascotState.Thinking or MascotState.NeedsYou => n / 2 % 2, _ => 0 };
        c.Back?.Invoke(f);
        f.R(10, 25, 14, 13, c.Body); f.R(9, 28, 16, 10, c.Body); f.R(23, 28, 2, 10, c.Shade); f.R(12, 27, 10, 11, c.Belly);
        f.Both(10, 38, 5, 3, c.Foot);

        void Up(int dx, bool left) // raised arm
        {
            int x = left ? 2 - dx : 29 + dx;
            f.R(left ? 3 : 25, 26, 6, 3, c.Limb); f.R(x, 16, 3, 12, c.Limb); f.R(x, 14, 3, 3, c.Foot);
        }
        void Down(bool left) { int x = left ? 6 : 25; f.R(x, 27, 3, 7, c.Limb); f.R(x, 33, 3, 2, c.Foot); }
        if (s == MascotState.Done) { Up(q, true); Up(q, false); }
        else if (s == MascotState.NeedsYou) { Down(true); Up(q, false); }
        else if (s != MascotState.Working) { Down(true); Down(false); }

        c.Head(f);
        f.Outline(K);
        f.R(16, 38, 2, 3, K);
        c.Face(f);

        if (s == MascotState.Working)
        {
            Keyboard(f, 36, c.Keyboard);
            foreach (var (x, d) in new[] { (9, q * 2), (20, 2 - q * 2) }) { f.R(x, 31 + d, 5, 5, K); f.R(x + 1, 31 + d, 3, 4, c.Foot); }
        }
    };

    /// <summary>Open mouth while asking for attention, otherwise a small smile (or frown on error).</summary>
    static void Mouth(PixelFrame f, int y, uint color = K)
    {
        if (f.State == MascotState.NeedsYou) { f.R(15, y, 4, 3, 0xB8405A); return; }
        int ends = f.State == MascotState.Error ? 1 : 0;
        f.R(14, y + ends, 1, 1, color); f.R(19, y + ends, 1, 1, color); f.R(15, y + 1 - ends, 4, 1, color);
    }

    static void RoundHead(PixelFrame f, uint color, uint shade)
    {
        f.R(8, 11, 18, 13, color); f.R(10, 10, 14, 15, color); f.R(24, 13, 2, 11, shade);
    }

    public static PixelSprite Dog { get; } = Critter(new(0xD9913F, 0xB8742C, 0xF5DCB0, 0xD9913F, 0xF5DCB0,
        Head: f => { RoundHead(f, 0xD9913F, 0xB8742C); f.Both(5, 11, 4, 9, 0x9A5C20); f.R(12, 18, 10, 6, 0xF5DCB0); },
        Face: f =>
        {
            Eyes(f, 11, 15, K, White);
            f.R(15, 18, 4, 2, K); f.R(16, 20, 2, 1, K);
            Mouth(f, 21);
            if (f.State is MascotState.Thinking or MascotState.Working or MascotState.Done) f.R(16, 22, 2, 3, 0xFF7A8A);
        },
        Back: f => { int w = f.Step(f.State == MascotState.Sleeping ? 1 : 7) % 2; f.R(25, 35, 4, 2, 0xB8742C); f.R(28 + w, 29, 2, 7, 0xB8742C); }));

    public static PixelSprite Capybara { get; } = Critter(new(0xA8733F, 0x8A5A2E, 0xBF8A52, 0x8A5A2E, 0x5F3C1E,
        Head: f =>
        {
            f.R(8, 11, 18, 14, 0xA8733F); f.Both(8, 9, 3, 3, 0x8A5A2E); f.R(10, 17, 14, 8, 0x8A5A2E);
            f.R(15, 6, 4, 5, 0xFF9A2E); f.R(14, 7, 6, 3, 0xFF9A2E); f.R(17, 5, 3, 1, 0x4CAF50); // the traditional orange
        },
        Face: f =>
        {
            Eyes(f, 10, 14, K, White);
            f.Both(13, 18, 2, 1, K);
            Mouth(f, 21);
            f.R(15, 7, 1, 1, 0xFFD08A);
        }));

    public static PixelSprite Frog { get; } = Critter(new(0x5FBF4A, 0x3F9A35, 0xD8F0A8, 0x5FBF4A, 0x3F9A35,
        Head: f => { f.R(6, 14, 22, 9, 0x5FBF4A); f.R(8, 13, 18, 12, 0x5FBF4A); f.Both(8, 8, 7, 6, 0x5FBF4A); },
        Face: f =>
        {
            if (f.State is not (MascotState.Sleeping or MascotState.Done or MascotState.Error)) f.Both(9, 9, 5, 5, White);
            Eyes(f, 10, 11, K);
            f.Both(8, 18, 3, 2, 0xFF9FB0);
            if (f.State == MascotState.NeedsYou) { f.R(12, 19, 10, 4, K); f.R(14, 21, 6, 2, 0xFF7A8A); }
            else { f.R(12, 21, 10, 1, K); f.Both(11, f.State == MascotState.Error ? 22 : 20, 1, 1, K); }
        }));

    public static PixelSprite Penguin { get; } = Critter(new(0x3B4A70, 0x2E3A5A, White, 0x3B4A70, 0xFF9A2E,
        Head: f => { RoundHead(f, 0x3B4A70, 0x2E3A5A); f.Both(10, 14, 6, 9, White); f.R(11, 16, 12, 8, White); },
        Face: f =>
        {
            Eyes(f, 11, 16, K);
            f.R(14, 19, 6, 2, 0xFF9A2E); f.R(15, 21, 4, f.State == MascotState.NeedsYou ? 2 : 1, 0xD97A12);
            f.R(9, 25, 16, 2, 0xE8485A); if (f.State != MascotState.Sleeping) f.R(20, 27, 3, 5, 0xC93446);
        }));

    public static PixelSprite Duck { get; } = Critter(new(0xFFD84A, 0xE8B52C, 0xFFEB99, 0xE8B52C, 0xFF8A2A,
        Head: f => { RoundHead(f, 0xFFD84A, 0xE8B52C); f.R(16, 7, 2, 3, 0xFFD84A); f.R(18, 6, 2, 2, 0xFFD84A); },
        Face: f =>
        {
            Eyes(f, 11, 14, K, White);
            f.R(12, 18, 10, 3, 0xFF8A2A); f.R(11, 19, 12, 1, 0xFF8A2A);
            if (f.State == MascotState.NeedsYou) f.R(13, 20, 8, 2, 0x9C3B1A);
            f.R(13, f.State == MascotState.NeedsYou ? 22 : 21, 8, 1, 0xD96A12);
        }));

    public static PixelSprite Dino { get; } = Critter(new(0x3FB3A0, 0x2C8A7B, 0xD6F5C8, 0x3FB3A0, 0x2C8A7B,
        Head: f =>
        {
            f.R(9, 10, 16, 8, 0x3FB3A0); f.R(7, 16, 20, 8, 0x3FB3A0); f.R(25, 17, 2, 7, 0x2C8A7B);
            f.R(15, 6, 4, 4, 0xFFB03B); f.R(16, 5, 2, 1, 0xFFB03B); f.Both(10, 8, 3, 2, 0xFFB03B);
        },
        Face: f =>
        {
            Eyes(f, 11, 13, K, White);
            f.Both(13, 17, 1, 1, K);
            int open = f.State == MascotState.NeedsYou ? 3 : 1;
            f.R(9, 20, 16, open, K);
            for (int x = 10; x < 24; x += 4) f.R(x, 20 + open - (open > 1 ? 1 : 0), 2, 1, White);
        },
        Back: f => { f.R(24, 34, 6, 4, 0x2C8A7B); f.R(28, 31 + f.Step(2) % 2, 3, 4, 0x2C8A7B); }));

    public static PixelSprite Caveman { get; } = Critter(new(0xD9923B, 0xB87428, 0xD9923B, 0xE3A878, 0xE3A878,
        Head: f =>
        {
            const uint Hair = 0x5A3420;
            f.R(6, 9, 22, 13, Hair); f.R(8, 7, 18, 3, Hair); f.Both(5, 13, 1, 5, Hair); f.Both(11, 6, 2, 1, Hair);
            f.R(9, 12, 16, 8, 0xE3A878); f.R(8, 19, 18, 6, Hair); f.R(11, 25, 12, 3, Hair);
            f.R(10, 5, 14, 2, 0xFFF5E0); f.Both(8, 3, 3, 3, 0xFFF5E0); f.Both(9, 6, 2, 2, 0xFFF5E0); // bone
        },
        Face: f =>
        {
            f.R(10, 12, 14, 1, 0x3A2014);
            Eyes(f, 11, 15, K);
            f.R(15, 16, 4, 3, 0xC98A58);
            int open = f.State is MascotState.NeedsYou or MascotState.Done ? 3 : 1;
            f.R(13, 21, 8, open, 0x2A1010); f.R(15, 21, 2, 1, White);
            if (f.State is MascotState.Sleeping) return;
            foreach (var (x, y) in new[] { (10, 30), (14, 33), (19, 30), (22, 34), (11, 36), (17, 36) }) f.R(x, y, 2, 1, 0x7A4316); // leopard pelt
        },
        Back: f =>
        {
            if (f.State == MascotState.Working) return;
            if (f.State == MascotState.Done) { f.R(1, 3, 5, 9, 0x8A5A2E); f.R(2, 12, 3, 4, 0x8A5A2E); }
            else { f.R(2, 18, 5, 10, 0x8A5A2E); f.R(4, 28, 3, 6, 0x8A5A2E); f.R(3, 20, 1, 1, 0xB98550); f.R(5, 24, 1, 1, 0xB98550); }
        },
        Keyboard: 0x8D8D94)); // carved in stone, of course

    public static PixelSprite Pineapple { get; } = Critter(new(0xF5B82E, 0xD98F1C, 0xF5B82E, 0xF5B82E, 0x7A4A22,
        Head: f =>
        {
            f.R(8, 12, 18, 13, 0xF5B82E); f.R(10, 11, 14, 1, 0xF5B82E); f.R(24, 12, 2, 13, 0xD98F1C);
            f.R(15, 1, 4, 10, 0x4CAF50); f.Both(11, 4, 3, 7, 0x3B8F40); f.Both(8, 7, 3, 3, 0x4CAF50); f.Both(9, 3, 2, 2, 0x3B8F40);
        },
        Face: f =>
        {
            int bottom = f.State == MascotState.Sleeping ? 24 : 37;
            for (int y = 12; y < bottom; y += 3)
                for (int x = 9 + y / 3 % 2 * 2; x < 25; x += 4) f.R(x, y, 1, 1, 0xB87414);
            // sunglasses; the lenses glint in the state color
            f.R(8, 14, 18, 1, K); f.Both(9, 14, 7, 4, K); f.Both(10, 18, 5, 1, K);
            int g = f.Step(4) % 8;
            foreach (int x in new[] { 10, 19 }) { f.R(x, 15, 2, 1, f.Accent); if (g < 4) f.R(x + 1 + g, 16, 1, 1, White); }
            Mouth(f, 21);
        }));

    // ---- one-off shapes

    public static void Robot(PixelFrame f)
    {
        const uint Teal = 0x5CC4B5, Dark = 0x3BA99C, Red = 0xF25F4C, Metal = 0xCFD6E2, Screen = 0x15243B, Glow = 0x9DFFE9;
        var s = f.State;
        int n = f.Step(s == MascotState.Working ? 9 : 3), q = n % 2;
        f.X = Shake(f);
        f.Y = s switch { MascotState.Done => Hop(f, 0, 1, 2, 1), MascotState.Error or MascotState.Sleeping => 1, _ => n / 2 % 2 };

        void Up(int d, bool left)
        {
            int x = left ? 3 - d : 29 + d;
            f.R(left ? 3 : 23, 26, 8, 2, Metal); f.R(x, 18, 2, 10, Metal); f.R(x - 1, 16, 4, 2, Red); f.R(x - 1, 14, 1, 2, Red); f.R(x + 2, 14, 1, 2, Red);
        }
        void Down(bool left)
        {
            int x = left ? 7 : 25;
            f.R(x, 26, 2, 6, Metal); f.R(x - 1, 32, 4, 2, Red); f.R(x - 1, 34, 1, 2, Red); f.R(x + 2, 34, 1, 2, Red);
        }
        if (s == MascotState.Done) { Up(q, true); Up(q, false); }
        else if (s == MascotState.NeedsYou) { Down(true); Up(q, false); }
        else if (s != MascotState.Working) { Down(true); Down(false); }

        f.R(11, 37, 12, 4, 0x4A4E69);
        f.R(11, 25, 12, 11, Teal); f.R(21, 25, 2, 11, Dark);
        f.R(15, 23, 4, 2, Metal);
        f.R(8, 9, 18, 14, Teal); f.R(9, 8, 16, 1, Teal); f.R(24, 9, 2, 14, Dark); f.Both(6, 13, 2, 5, Red);
        f.R(16, 5, 2, 3, Metal); f.R(15, 3, 4, 2, f.Accent);
        f.Outline(K);

        for (int i = 0; i < 4; i++) f.R(12 + i * 3, 38, 1, 2, (f.Step(4) + i) % 2 == 0 || s != MascotState.Working ? 0x8D99AEu : 0xCFD6E2);
        f.R(13, 27, 8, 5, 0xFFF6DC);
        int needle = s switch { MascotState.Working => f.Step(12) % 5 - 2, MascotState.Sleeping => -3, MascotState.Error => 3, _ => f.Step(1) % 2 };
        f.R(16 + needle, 28, 1, 3, Red);
        for (int i = 0; i < 3; i++) f.R(14 + i * 2, 34, 1, 1, n % 3 == i ? f.Accent : 0x1F6B62);
        f.R(10, 11, 14, 10, s == MascotState.Error ? 0x4A1220 : Screen);
        f.R(10, 11 + f.Step(6) % 10, 14, 1, s == MascotState.Error ? 0x6B1A2Au : 0x213A58);
        uint glow = s == MascotState.Error ? 0xFF8A9A : Glow;
        Eyes(f, 12, 14, glow);
        if (s != MascotState.Sleeping) Mouth(f, 18, glow);
        if (s == MascotState.Working)
        {
            Keyboard(f, 32);
            foreach (var (x, d) in new[] { (8, q), (22, 1 - q) }) f.R(x, 29 + d, 4, 3, Red);
        }
    }

    public static void Alien(PixelFrame f)
    {
        const uint Green = 0x8FD94F, Light = 0xE6EAF4, Mid = 0xC2C9DE, Dark = 0x9AA3C2;
        var s = f.State;
        bool landed = s is MascotState.Sleeping or MascotState.Error;
        int n = f.Step(3), bob = f.Step(s == MascotState.NeedsYou ? 5 : 2) % 2;
        f.X = Shake(f);
        f.Y = landed ? 10 : s == MascotState.Done ? 1 + Hop(f, 0, 1, 2, 1) : bob;

        f.R(16, 3, 2, 3, f.Accent);
        f.R(11, 6, 12, 2, 0xBFE4F7); f.R(9, 8, 16, 4, 0xBFE4F7); f.R(8, 12, 18, 8, 0xBFE4F7);
        f.R(8, 20, 18, 2, Light); f.R(4, 22, 26, 2, Light); f.R(2, 24, 30, 3, Mid); f.R(4, 27, 26, 2, Dark); f.R(10, 29, 14, 2, 0x6B7192);
        if (landed) f.Both(9, 31, 2, 2, 0x6B7192);
        f.Outline(K);

        // passenger
        f.R(13, 8, 8, 1, Green); f.R(12, 9, 10, 7, Green); f.R(14, 16, 6, 2, Green); f.R(13, 18, 8, 2, 0x7D5BD0);
        if (landed || s == MascotState.Done || Blinking(f)) Eyes(f, 13, 12, K);
        else
        {
            int up = s == MascotState.Thinking ? 1 : 0, h = s == MascotState.NeedsYou ? 5 : 4;
            f.Both(13, 11 - up, 3, h, K); f.R(13, 11 - up, 1, 1, White); f.R(18, 11 - up, 1, 1, White);
        }
        f.R(16, 16, 2, 1, K);
        if (s is MascotState.NeedsYou or MascotState.Done) { f.R(23, 10 + n % 2, 2, 3, Green); f.R(22, 13 + n % 2, 2, 6, Green); }
        f.R(10, 9, 1, 6, White);

        for (int i = 0; i < 5; i++)
        {
            bool on = s switch { MascotState.Working => f.Step(8) % 5 == i, MascotState.Error => n % 2 == 0, MascotState.Sleeping => i == 2 && n % 6 < 3, _ => (n + i) % 2 == 0 };
            f.R(4 + i * 6, 25, 2, 1, on ? f.Accent : 0x4A4E69);
        }
        f.X = f.Y = 0;
        if (s == MascotState.Error) Smoke(f, 5, 26);
        if (landed) return;
        for (int y = 33; y < PixelFrame.H; y++) { int half = 5 + (y - 33) / 2; f.R(17 - half, y, half * 2, 1, f.Accent, (byte)(y % 2 == 0 ? 120 : 80)); }
        if (s == MascotState.Working) // beaming up a block of code
        {
            f.Y = 35 + new[] { 2, 1, 0, 1 }[f.Step(4) % 4];
            f.R(14, 0, 6, 6, K); f.R(15, 1, 4, 4, 0xFFD23F); f.R(15, 2, 1, 2, K); f.R(18, 2, 1, 2, K);
        }
    }

    public static void Octopus(PixelFrame f)
    {
        const uint Pink = 0xF272AA, Dark = 0xD64A90, Deep = 0x5C1440;
        var s = f.State;
        int n = f.Step(3);
        double speed = s == MascotState.Working ? 14 : s == MascotState.Sleeping ? 1 : 3;
        f.X = Shake(f);
        f.Y = s switch { MascotState.Done => Hop(f, 0, 1, 2, 1), MascotState.Error => 0, _ => n / 2 % 2 };

        int[] xs = [5, 9, 13, 18, 22, 26];
        for (int i = 0; i < xs.Length; i++)
        {
            uint c = i % 2 == 0 ? Pink : Dark;
            bool left = i < 3;
            if (i == 5 && s is (MascotState.Done or MascotState.NeedsYou) || i == 0 && s == MascotState.Done)
            {
                int x = left ? 2 : 29;
                f.R(left ? 3 : 25, 25, 6, 3, c); f.R(x, 14, 3, 13, c); f.R(x + (left ? -1 : 1) * (f.Step(6) % 2), 10, 3, 5, c);
                continue;
            }
            int w = (int)Math.Round(Math.Sin(f.T * speed + i * 1.3));
            f.R(xs[i], 25, 3, 10, c); f.R(xs[i] + w, 34, 3, 6, c);
        }
        f.R(11, 6, 12, 1, Pink); f.R(9, 7, 16, 2, Pink); f.R(8, 9, 18, 4, Pink); f.R(7, 13, 20, 12, Pink); f.R(8, 25, 18, 2, Pink);
        f.R(25, 13, 2, 12, Dark);
        f.Outline(Deep);

        f.R(10, 10, 2, 3, 0xFFC2DC); f.R(20, 8, 3, 2, 0xC93B80); f.R(24, 11, 1, 2, 0xC93B80);
        if (s is MascotState.Sleeping or MascotState.Done or MascotState.Error || Blinking(f)) Eyes(f, 11, 17, Deep);
        else
        {
            f.Both(10, 14, 5, 6, White);
            int dy = s switch { MascotState.Thinking => 0, MascotState.Working => 3, _ => 1 }, dx = s == MascotState.Thinking ? 1 : 0;
            foreach (int x in new[] { 11, 20 }) { f.R(x + dx, 14 + dy, 3, 3, Deep); f.R(x + dx, 14 + dy, 1, 1, White); }
        }
        f.Both(8, 21, 2, 1, 0xFFB3D0);
        Mouth(f, 22, Deep);
        if (s == MascotState.Working) { f.Y = 0; Keyboard(f, 34); }
    }
}
