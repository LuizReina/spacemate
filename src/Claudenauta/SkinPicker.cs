using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Claudenauta;

/// <summary>Grid of animated skin previews; clicking one applies it to every mascot right away.</summary>
public sealed class SkinPicker : Window
{
    static SkinPicker? _open;

    static readonly Brush CardBg = new SolidColorBrush(Color.FromRgb(0x24, 0x2B, 0x40));
    static readonly Brush Selected = new SolidColorBrush(Color.FromRgb(0x5F, 0xD6, 0xFF));

    readonly Dictionary<Skin, Border> _cards = [];

    public static void Open(Window owner)
    {
        if (_open != null) { _open.Activate(); return; }
        _open = new SkinPicker { Owner = owner };
        _open.Closed += (_, _) => _open = null;
        _open.Show();
    }

    SkinPicker()
    {
        Title = "Skins";
        Background = new SolidColorBrush(Color.FromRgb(0x14, 0x19, 0x2B));
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;

        var grid = new UniformGrid { Columns = 4, Margin = new Thickness(10) };
        foreach (var skin in Skins.All)
        {
            var card = new Border
            {
                Background = CardBg, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(2),
                Margin = new Thickness(6), Padding = new Thickness(8, 4, 8, 8), Cursor = Cursors.Hand,
                Child = new StackPanel
                {
                    Children =
                    {
                        new Astronaut { Skin = skin, PreviewState = MascotState.Done, Width = 96, Height = 127 },
                        new TextBlock { Text = skin.Name, Foreground = Brushes.White, FontSize = 13, FontWeight = FontWeights.SemiBold,
                                        HorizontalAlignment = HorizontalAlignment.Center },
                    },
                },
            };
            card.MouseLeftButtonUp += (_, _) => { Skins.Current = skin; Highlight(); };
            _cards[skin] = card;
            grid.Children.Add(card);
        }
        Content = grid;
        Highlight();
    }

    void Highlight()
    {
        foreach (var (skin, card) in _cards)
            card.BorderBrush = skin == Skins.Current ? Selected : Brushes.Transparent;
    }
}
