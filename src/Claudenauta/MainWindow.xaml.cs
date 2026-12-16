using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

namespace Claudenauta;

public partial class MainWindow : Window
{
    readonly ObservableCollection<Session> _sessions;
    double _right, _bottom; // anchored corner: the window grows to the left/up

    public MainWindow(ObservableCollection<Session> sessions)
    {
        InitializeComponent();
        _sessions = sessions;
        List.ItemsSource = sessions;
        sessions.CollectionChanged += (_, _) => UpdateEmpty();
        UpdateEmpty();

        var area = SystemParameters.WorkArea;
        _right = area.Right - 16; _bottom = area.Bottom - 8;
        SizeChanged += (_, _) => { Left = _right - ActualWidth; Top = _bottom - ActualHeight; };
        MouseLeftButtonDown += (_, _) => Drag();
    }

    void UpdateEmpty() => Empty.Visibility = _sessions.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Drags the window; returns true when the pointer actually moved it.</summary>
    bool Drag()
    {
        double l = Left, t = Top;
        DragMove();
        _right = Left + ActualWidth; _bottom = Top + ActualHeight;
        return Math.Abs(Left - l) + Math.Abs(Top - t) > 3;
    }

    void Mascot_MouseDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (!Drag() && ((FrameworkElement)sender).DataContext is Session s) ProcessTools.Focus(s);
    }

    void Focus_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is Session s) ProcessTools.Focus(s);
    }

    void Dismiss_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is Session s) _sessions.Remove(s);
    }

    void Gear_MouseDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true; // don't start a window drag
        SkinPicker.Open(this);
    }

    void Skins_Click(object sender, RoutedEventArgs e) => SkinPicker.Open(this);

    void InstallHooks_Click(object sender, RoutedEventArgs e) =>
        MessageBox.Show($"Hooks instalados em:\n{HooksInstaller.Install(App.Port)}\n\n(backup salvo ao lado)", "Claudenauta");

    void UninstallHooks_Click(object sender, RoutedEventArgs e) =>
        MessageBox.Show($"Hooks removidos de:\n{HooksInstaller.Uninstall(App.Port)}", "Claudenauta");

    void Exit_Click(object sender, RoutedEventArgs e) => Close();
}
