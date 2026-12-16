using System.IO;
using System.Text.Json.Nodes;
using System.Windows.Media;

namespace Claudenauta;

public enum Accessory { None, CatEars, Crown, Headphones }

/// <summary>A mascot look: suit palette plus an optional accessory. State colors stay the same in every skin.</summary>
public sealed class Skin
{
    public string Id { get; }
    public string Name { get; }
    public Accessory Accessory { get; }
    public Brush Suit { get; }
    public Brush Pack { get; }
    public Brush Boot { get; }
    public Brush Ink { get; }
    public Pen InkPen { get; }
    public Brush Glow { get; }
    /// <summary>Flag color; also used for accessory details.</summary>
    public Brush Flag { get; }
    public Color VisorTop { get; }
    public Color VisorBottom { get; }

    public Skin(string id, string name, string suitLight, string suitDark, string pack, string boot, string ink,
                string visorTop, string visorBottom, string flag, string glow = "#CFF6FF", Accessory accessory = Accessory.None)
    {
        Id = id; Name = name; Accessory = accessory;
        Suit = Freeze(new LinearGradientBrush(C(suitLight), C(suitDark), 90));
        Pack = Brush(pack); Boot = Brush(boot); Ink = Brush(ink); Glow = Brush(glow); Flag = Brush(flag);
        InkPen = Freeze(new Pen(Ink, 1.8) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
        VisorTop = C(visorTop); VisorBottom = C(visorBottom);
    }

    static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    static Brush Brush(string hex) => Freeze(new SolidColorBrush(C(hex)));
    static T Freeze<T>(T f) where T : System.Windows.Freezable { f.Freeze(); return f; }
}

public static class Skins
{
    public static IReadOnlyList<Skin> All { get; } =
    [
        new("classic", "Clássico", "#FFFFFF", "#D9DEE8", "#B8BFCE", "#4A4E69", "#2B2D42", "#1B2A4A", "#3A506B", "#FF6B35"),
        new("mars",    "Marte",    "#FFC6A5", "#E07A4F", "#A9503A", "#4A2A22", "#3A1E1A", "#3A1410", "#7A3A20", "#FFD23F", "#FFE6C7"),
        new("noir",    "Lunar Noir", "#5A5F70", "#2E313D", "#1E2029", "#C9A227", "#0E0F14", "#2E2406", "#7A6014", "#C9A227", "#FFE9A8"),
        new("nebula",  "Nebulosa", "#F6E3FF", "#C9A2EC", "#8E5CC9", "#4B2A7B", "#2B1B45", "#1B1040", "#5B2E8A", "#FF6FB5", "#FFD6F5"),
        new("glacier", "Glacial",  "#F4FCFF", "#BFE6F5", "#8CC8E0", "#2E5C78", "#1E3A4F", "#0E3048", "#2A7A9E", "#5FD6FF"),
        new("cat",     "Gato Espacial", "#FFE9CF", "#F2B880", "#D98A4E", "#6B3E1E", "#3B2414", "#2A1A30", "#5A3A58", "#FF8FA3", accessory: Accessory.CatEars),
        new("royal",   "Majestade", "#FFF6D8", "#E8C860", "#B8902E", "#6A1E3A", "#3A2410", "#3A1030", "#7A2A5A", "#FFC83D", "#FFF1C2", Accessory.Crown),
        new("dj",      "DJ Orbital", "#E6FFF4", "#9EE6C8", "#4BB58C", "#1F3D33", "#16302A", "#0A0A12", "#2A2A3A", "#00D69A", "#B8FFE6", Accessory.Headphones),
    ];

    static readonly string SettingsFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Claudenauta", "settings.json");

    static Skin _current = Load();

    public static Skin Current
    {
        get => _current;
        set { _current = value; Save(); }
    }

    static Skin Load()
    {
        try
        {
            var id = JsonNode.Parse(File.ReadAllText(SettingsFile))?["skin"]?.GetValue<string>();
            return All.FirstOrDefault(s => s.Id == id) ?? All[0];
        }
        catch { return All[0]; }
    }

    static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
            File.WriteAllText(SettingsFile, new JsonObject { ["skin"] = _current.Id }.ToJsonString());
        }
        catch { /* a read-only profile just means the choice isn't remembered */ }
    }
}
