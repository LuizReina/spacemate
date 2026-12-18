using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SpaceMate;

/// <summary>Asks permission to install the Claude Code hooks, which the app cannot work without.</summary>
public sealed class ConnectWindow : Window
{
    static ConnectWindow? _open;

    public static void Open(Window owner)
    {
        if (_open != null) { _open.Activate(); return; }
        _open = new ConnectWindow { Owner = owner };
        _open.Closed += (_, _) => _open = null;
        _open.Show();
    }

    ConnectWindow()
    {
        Title = "SpaceMate";
        Background = Brush(0x14, 0x19, 0x2B);
        Width = 460;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        ShowRequest();
    }

    void ShowRequest(string? error = null)
    {
        var panel = Page(MascotState.NeedsYou, "Conectar ao Claude Code?");
        panel.Children.Add(new Border
        {
            Background = Brush(0x4A, 0x2E, 0x0A), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 12),
            Child = Text("Sem esta conexão o SpaceMate não funciona: o mascote não tem como saber quando o Claude está pensando, trabalhando ou precisando de você.", bold: true),
        });
        panel.Children.Add(Text("Ao conectar, o SpaceMate adiciona hooks ao arquivo abaixo. Suas outras configurações são mantidas e um backup é salvo ao lado."));
        panel.Children.Add(Text(HooksInstaller.SettingsPath, color: Brush(0x5F, 0xD6, 0xFF)));
        panel.Children.Add(Text("Os avisos incluem seus prompts e os dados das ferramentas, mas vão só para este computador (127.0.0.1). Você pode desconectar quando quiser, clicando com o botão direito no mascote."));
        if (error != null) panel.Children.Add(Text($"Não foi possível conectar: {error}", color: Brush(0xFF, 0x6B, 0x7D)));

        var connect = Button("Conectar", primary: true);
        connect.Click += (_, _) =>
        {
            try { HooksInstaller.Install(App.Port); ShowConnected(); }
            catch (Exception ex) { ShowRequest(ex.Message); }
        };
        var later = Button("Agora não");
        later.Click += (_, _) => Close();
        AddButtons(panel, later, connect);
        Content = panel;
    }

    void ShowConnected()
    {
        var panel = Page(MascotState.Done, "Tudo conectado!");
        panel.Children.Add(Text("Envie um prompt no Claude Code e o mascote da sessão aparece no canto da tela."));
        panel.Children.Add(Text("Para trocar de personagem, clique com o botão direito no mascote e escolha Skins."));
        var close = Button("Fechar", primary: true);
        close.Click += (_, _) => Close();
        AddButtons(panel, close);
        Content = panel;
    }

    static StackPanel Page(MascotState state, string title) => new()
    {
        Margin = new Thickness(24, 16, 24, 20),
        Children =
        {
            new Astronaut { PreviewState = state },
            new TextBlock { Text = title, Foreground = Brushes.White, FontSize = 22, FontWeight = FontWeights.SemiBold,
                            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 12) },
        },
    };

    static TextBlock Text(string text, bool bold = false, Brush? color = null) => new()
    {
        Text = text, Foreground = color ?? Brushes.White, FontSize = 14, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, bold ? 0 : 10),
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
    };

    static Button Button(string text, bool primary = false) => new()
    {
        Content = text, FontSize = 14, Padding = new Thickness(18, 7, 18, 7), Margin = new Thickness(8, 0, 0, 0), IsDefault = primary, IsCancel = !primary,
        FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal,
    };

    static void AddButtons(Panel panel, params Button[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        foreach (var b in buttons) row.Children.Add(b);
        panel.Children.Add(row);
    }

    static SolidColorBrush Brush(byte r, byte g, byte b) => new(Color.FromRgb(r, g, b));
}
