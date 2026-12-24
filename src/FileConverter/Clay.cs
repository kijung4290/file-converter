using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace FileConverter;

internal static class Clay
{
    public static void Apply(Window window, Button primary)
    {
        window.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/FileConverter;component/Clay.xaml", UriKind.Relative) });
        window.FontFamily = new FontFamily("Pretendard, Malgun Gothic");
        window.FontSize = 14;
        window.UseLayoutRounding = true;
        window.Background = new SolidColorBrush(Color.FromRgb(236, 238, 242));
        window.Foreground = new SolidColorBrush(Color.FromRgb(36, 49, 70));
        primary.Style = (Style)window.FindResource("Primary");
    }

    public static Border Card(UIElement child) => new()
    {
        Child = child, CornerRadius = new(18), Margin = new(14, 6, 14, 8),
        Background = new SolidColorBrush(Color.FromRgb(248, 249, 251)),
        BorderBrush = Brushes.White, BorderThickness = new(1),
        Effect = new DropShadowEffect { Color = Color.FromRgb(75, 96, 130), BlurRadius = 12, ShadowDepth = 3, Opacity = .16 }
    };
}
