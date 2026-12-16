using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace Claudenauta;

static class ProcessTools
{
    // ---- TCP owner lookup -------------------------------------------------

    [DllImport("iphlpapi.dll")]
    static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool sort, int af, int tableClass, uint reserved);

    const int AF_INET = 2, TCP_TABLE_OWNER_PID_ALL = 5;

    [StructLayout(LayoutKind.Sequential)]
    struct TcpRow { public uint State, LocalAddr, LocalPort, RemoteAddr, RemotePort, Pid; }

    static int NetPort(uint p) => (int)(((p & 0xFF) << 8) | ((p >> 8) & 0xFF));

    /// <summary>PID owning the client side of a loopback connection to <paramref name="serverPort"/>.</summary>
    public static int? TcpClientOwner(int clientPort, int serverPort)
    {
        int size = 0;
        GetExtendedTcpTable(IntPtr.Zero, ref size, false, AF_INET, TCP_TABLE_OWNER_PID_ALL, 0);
        var buf = Marshal.AllocHGlobal(size);
        try
        {
            if (GetExtendedTcpTable(buf, ref size, false, AF_INET, TCP_TABLE_OWNER_PID_ALL, 0) != 0) return null;
            int n = Marshal.ReadInt32(buf);
            int rowSize = Marshal.SizeOf<TcpRow>();
            for (int i = 0; i < n; i++)
            {
                var r = Marshal.PtrToStructure<TcpRow>(buf + 4 + i * rowSize);
                if (NetPort(r.LocalPort) == clientPort && NetPort(r.RemotePort) == serverPort) return (int)r.Pid;
            }
            return null;
        }
        finally { Marshal.FreeHGlobal(buf); }
    }

    // ---- Process tree ------------------------------------------------------

    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr snap, ref ProcessEntry e);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr snap, ref ProcessEntry e);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct ProcessEntry
    {
        public uint Size, Usage, Pid; public IntPtr HeapId; public uint ModuleId, Threads, ParentPid; public int PriBase; public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string ExeFile;
    }

    /// <summary>The process and its ancestors, nearest first: (pid, exe name).</summary>
    public static List<(int Pid, string Name)> Ancestry(int pid)
    {
        var map = new Dictionary<int, (int Parent, string Name)>();
        var snap = CreateToolhelp32Snapshot(0x2, 0);
        try
        {
            var e = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>() };
            if (Process32FirstW(snap, ref e))
                do map[(int)e.Pid] = ((int)e.ParentPid, e.ExeFile); while (Process32NextW(snap, ref e));
        }
        finally { CloseHandle(snap); }

        var chain = new List<(int, string)>();
        for (int p = pid; map.TryGetValue(p, out var x) && chain.Count < 16; p = x.Parent)
        {
            chain.Add((p, x.Name));
            if (x.Parent == p) break;
        }
        return chain;
    }

    public static string? NameOf(int pid)
    {
        try { using var p = Process.GetProcessById(pid); return p.HasExited ? null : p.ProcessName; }
        catch { return null; }
    }

    // ---- Focus ---------------------------------------------------------------

    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);

    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc cb, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, System.Text.StringBuilder s, int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    delegate bool EnumWindowsProc(IntPtr h, IntPtr l);

    static void Activate(IntPtr h)
    {
        if (IsIconic(h)) ShowWindow(h, 9 /* SW_RESTORE */);
        SetForegroundWindow(h);
    }

    /// <summary>
    /// Names a VS Code window title may show for <paramref name="cwd"/>, best first: the folder itself, then,
    /// walking up, each folder's name, its same-named workspace, then its other .code-workspace files.
    /// </summary>
    static List<string> VsCodeNames(string cwd)
    {
        var names = new List<string>();
        for (var d = new DirectoryInfo(cwd.TrimEnd('\\', '/')); d != null; d = d.Parent)
        {
            if (d.Parent == null) break;
            names.Add(d.Name);
            names.Add(d.Name + " (Workspace)");
            try { names.AddRange(d.GetFiles("*.code-workspace").Select(f => Path.GetFileNameWithoutExtension(f.Name) + " (Workspace)")); } catch { }
        }
        return names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Visible VS Code window already showing the project at <paramref name="cwd"/>, if any.</summary>
    static IntPtr FindVsCodeWindow(string cwd)
    {
        var codePids = Process.GetProcessesByName("Code").Select(p => { using (p) return p.Id; }).ToHashSet();
        var windows = new List<(IntPtr H, string[] Parts)>();
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || GetWindowThreadProcessId(h, out uint pid) == 0 || !codePids.Contains((int)pid)) return true;
            var sb = new System.Text.StringBuilder(512);
            GetWindowTextW(h, sb, sb.Capacity);
            // Default title: "[file - ]<folder | name (Workspace)> - Visual Studio Code"
            if (sb.Length > 0) windows.Add((h, sb.ToString().Split(" - ")));
            return true;
        }, IntPtr.Zero);

        foreach (var name in VsCodeNames(cwd))
            foreach (var w in windows)
                if (w.Parts.Any(p => p.Equals(name, StringComparison.OrdinalIgnoreCase))) return w.H;
        return IntPtr.Zero;
    }

    /// <summary>Brings the session's host to the front: the VS Code window already showing the project (else `code &lt;cwd&gt;`), otherwise the nearest ancestor window.</summary>
    public static void Focus(Session s)
    {
        var chain = s.Pid is int pid ? Ancestry(pid) : [];
        bool vscode = chain.Any(c => c.Name.Equals("Code.exe", StringComparison.OrdinalIgnoreCase));
        if (vscode || chain.Count == 0)
        {
            if (s.Cwd.Length == 0) return;
            var w = FindVsCodeWindow(s.Cwd);
            if (w != IntPtr.Zero) Activate(w);
            else
                Process.Start(new ProcessStartInfo("cmd.exe", $"/c code \"{s.Cwd}\"") { CreateNoWindow = true, UseShellExecute = false });
            return;
        }
        foreach (var (p, _) in chain)
        {
            try
            {
                using var proc = Process.GetProcessById(p);
                var h = proc.MainWindowHandle;
                if (h == IntPtr.Zero) continue;
                Activate(h);
                return;
            }
            catch { }
        }
    }
}
