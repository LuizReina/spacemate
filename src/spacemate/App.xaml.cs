using System.Collections.ObjectModel;
using System.IO;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Threading;

namespace SpaceMate;

public partial class App : Application
{
    public const int Port = 47821;
    public ObservableCollection<Session> Sessions { get; } = [];

    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);

    static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpaceMate");

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // CLI: SpaceMate.exe --install-hooks | --uninstall-hooks
        if (e.Args.Length > 0) AttachConsole(-1);
        if (e.Args.Contains("--install-hooks")) { Console.WriteLine(HooksInstaller.Install(Port)); Shutdown(); return; }
        if (e.Args.Contains("--uninstall-hooks")) { Console.WriteLine(HooksInstaller.Uninstall(Port)); Shutdown(); return; }

        try { new HookServer(Port, (ev, pid) => Dispatcher.BeginInvoke(() => OnHook(ev, pid))).Start(); }
        catch (SocketException)
        {
            MessageBox.Show($"A porta {Port} já está em uso — o SpaceMate provavelmente já está aberto.", "SpaceMate");
            Shutdown(); return;
        }

        var reaper = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        reaper.Tick += (_, _) => Reap();
        reaper.Start();

        MainWindow = new MainWindow(Sessions);
        MainWindow.Show();
        if (!HooksInstaller.IsInstalled(Port)) ConnectWindow.Open(MainWindow);
    }

    void OnHook(JsonObject ev, int? pid)
    {
        try { ApplyHook(ev, pid); }
        catch { /* an unexpected payload shape must not crash the UI thread */ }
    }

    void ApplyHook(JsonObject ev, int? pid)
    {
        var id = ev["session_id"]?.GetValue<string>();
        if (string.IsNullOrEmpty(id)) return;
        if (ev["hook_event_name"]?.GetValue<string>() == "Notification") LogNotification(ev);

        var s = Sessions.FirstOrDefault(x => x.Id == id);
        if (s == null)
        {
            if (ev["hook_event_name"]?.GetValue<string>() == "SessionEnd") return;
            s = new Session { Id = id };
            Sessions.Add(s);
        }
        if (pid is int p && s.Pid != p) { s.Pid = p; s.ProcessName = ProcessTools.NameOf(p); }
        var before = s.State;
        if (!s.Apply(ev)) { Sessions.Remove(s); return; }
        // no sound when you interrupted it yourself (Esc)
        if (s.State != before && ev["hook_event_name"]?.GetValue<string>() != "Interrupt") Sounds.Play(s.State);
    }

    /// <summary>Drops sessions whose claude process died; ages out stale states.</summary>
    void Reap()
    {
        foreach (var s in Sessions.ToList())
        {
            var idle = DateTime.UtcNow - s.LastEvent;
            bool dead = s.Pid is int p ? ProcessTools.NameOf(p) is not string n || n != s.ProcessName : idle > TimeSpan.FromMinutes(30);
            if (dead) { Sessions.Remove(s); continue; }
            if (s.State == MascotState.Done && idle > TimeSpan.FromMinutes(10)) s.State = MascotState.Sleeping;
        }
    }

    // The Notification payload's type field is undocumented: keep raw samples to confirm it.
    static void LogNotification(JsonObject ev)
    {
        try
        {
            Directory.CreateDirectory(DataDir);
            File.AppendAllText(Path.Combine(DataDir, "notifications.log"), $"{DateTime.Now:s} {ev.ToJsonString()}\n");
        }
        catch { }
    }
}
