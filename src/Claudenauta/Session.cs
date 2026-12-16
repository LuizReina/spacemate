using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

namespace Claudenauta;

public enum MascotState { Sleeping, Thinking, Working, NeedsYou, Done, Error }

public sealed class Session : INotifyPropertyChanged
{
    public required string Id { get; init; }

    string _cwd = "";
    public string Cwd { get => _cwd; set { _cwd = value; Raise(); Raise(nameof(Project)); Raise(nameof(Tooltip)); } }
    public string Project => string.IsNullOrEmpty(Cwd) ? "?" : Path.GetFileName(Cwd.TrimEnd('\\', '/'));

    MascotState _state = MascotState.Sleeping;
    public MascotState State
    {
        get => _state;
        set
        {
            if (_state == value) return;
            _state = value; StateSince = DateTime.UtcNow;
            Raise(); Raise(nameof(StateLabel)); Raise(nameof(Tooltip));
        }
    }
    public DateTime StateSince { get; private set; } = DateTime.UtcNow;

    string _detail = "";
    public string Detail { get => _detail; set { _detail = value; Raise(); Raise(nameof(Tooltip)); } }

    public DateTime LastEvent { get; set; } = DateTime.UtcNow;
    public int? Pid { get; set; }
    public string? ProcessName { get; set; }

    public string StateLabel => State switch
    {
        MascotState.Sleeping => "dormindo",
        MascotState.Thinking => "pensando",
        MascotState.Working => "trabalhando",
        MascotState.NeedsYou => "precisa de você!",
        MascotState.Done => "concluído",
        MascotState.Error => "erro",
        _ => ""
    };

    public string Tooltip => $"{Project} — {StateLabel}" + (Detail.Length > 0 ? $"\n{Detail}" : "") + $"\n{Cwd}";

    /// <summary>Applies a hook event. Returns false when the session ended.</summary>
    public bool Apply(JsonObject e)
    {
        LastEvent = DateTime.UtcNow;
        if (e["cwd"]?.GetValue<string>() is { Length: > 0 } cwd && cwd != Cwd) Cwd = cwd;
        var tool = e["tool_name"]?.GetValue<string>() ?? "";

        switch (e["hook_event_name"]?.GetValue<string>())
        {
            case "SessionStart": State = MascotState.Sleeping; Detail = ""; break;
            case "UserPromptSubmit": State = MascotState.Thinking; Detail = ""; break;
            case "PreToolUse": State = MascotState.Working; Detail = tool; break;
            case "PostToolUse":
            case "PostToolUseFailure": State = MascotState.Thinking; break;
            case "PermissionRequest": State = MascotState.NeedsYou; Detail = $"aprovar: {tool}"; break;
            case "Notification": ApplyNotification(e); break;
            case "Stop": State = MascotState.Done; Detail = ""; break;
            case "StopFailure": State = MascotState.Error; Detail = "turno terminou com erro de API"; break;
            case "Interrupt": State = MascotState.Done; Detail = "interrompido"; break;
            case "SessionEnd": return false;
        }
        return true;
    }

    void ApplyNotification(JsonObject e)
    {
        // The field carrying the notification type is not documented; accept the likely names.
        var type = (e["notification_type"] ?? e["type"] ?? e["matcher"])?.ToString() ?? "";
        var msg = e["message"]?.ToString() ?? "";
        bool needsUser = type is "permission_prompt" or "elicitation_dialog" or "elicitation_url_dialog" or "agent_needs_input"
            || (type == "" && msg.Contains("permission", StringComparison.OrdinalIgnoreCase));
        if (needsUser) { State = MascotState.NeedsYou; if (msg.Length > 0) Detail = msg; }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    void Raise([CallerMemberName] string? n = null) => PropertyChanged?.Invoke(this, new(n));
}
