using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpaceMate;

/// <summary>Adds/removes SpaceMate's `http` hooks in Claude Code's user settings.json, keeping every other hook.</summary>
static class HooksInstaller
{
    static readonly string[] Events =
    [
        "SessionStart", "SessionEnd", "UserPromptSubmit", "PreToolUse", "PostToolUse", "PostToolUseFailure",
        "PermissionRequest", "Notification", "Stop", "StopFailure", "Interrupt",
    ];

    public static string SettingsPath => Path.Combine(
        Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR") is { Length: > 0 } dir ? dir
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude"),
        "settings.json");
    static string Url(int port) => $"http://127.0.0.1:{port}/hook";
    const string Marker = "/hook";

    public static string Install(int port) => Rewrite(port, add: true);
    public static string Uninstall(int port) => Rewrite(port, add: false);

    /// <summary>True when every event we listen to has our hook.</summary>
    public static bool IsInstalled(int port)
    {
        try
        {
            var hooks = JsonNode.Parse(File.ReadAllText(SettingsPath))?["hooks"];
            return Events.All(ev => hooks?[ev] is JsonArray groups && groups.Any(g =>
                g?["hooks"] is JsonArray hs && hs.Any(h => h?["url"]?.ToString() == Url(port))));
        }
        catch { return false; } // missing or unreadable settings: offer to connect
    }

    static string Rewrite(int port, bool add)
    {
        var path = SettingsPath;
        var root = File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path))!.AsObject() : new JsonObject();
        if (File.Exists(path)) File.Copy(path, $"{path}.bak-spacemate-{DateTime.Now:yyyyMMdd-HHmmss}");

        var hooks = root["hooks"] as JsonObject ?? new JsonObject();
        root["hooks"] = hooks;

        foreach (var ev in hooks.Select(k => k.Key).ToList())
        {
            if (hooks[ev] is not JsonArray groups) continue;
            foreach (var g in groups.OfType<JsonObject>().ToList())
            {
                if (g["hooks"] is not JsonArray hs) continue;
                foreach (var h in hs.OfType<JsonObject>().Where(IsOurs).ToList()) hs.Remove(h);
                if (hs.Count == 0) groups.Remove(g);
            }
            if (groups.Count == 0) hooks.Remove(ev);
        }

        if (add)
            foreach (var ev in Events)
            {
                if (hooks[ev] is not JsonArray groups) hooks[ev] = groups = [];
                groups.Add(new JsonObject { ["hooks"] = new JsonArray(new JsonObject { ["type"] = "http", ["url"] = Url(port), ["timeout"] = 2 }) });
            }

        if (hooks.Count == 0) root.Remove("hooks");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        return path;

        bool IsOurs(JsonObject h) =>
            h["type"]?.ToString() == "http" && h["url"]?.ToString() is string u && u.StartsWith("http://127.0.0.1:") && u.EndsWith(Marker);
    }
}
