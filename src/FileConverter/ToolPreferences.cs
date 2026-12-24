using System.Windows;
using System.Windows.Controls;
using static FileConverter.ToolWindow;

namespace FileConverter;

internal sealed class ToolPreferences : Window
{
    public ToolPreferences()
    {
        Title = "즐겨찾기와 우클릭 메뉴";
        Width = 510;
        Height = Math.Min(680, SystemParameters.WorkArea.Height);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var prefs = Preferences.Load();
        var root = new DockPanel { Margin = new(16) };
        var save = ActionButton("설정 저장", () =>
        {
            try { prefs.Save(); DialogResult = true; }
            catch (Exception e) { MessageBox.Show(this, e.Message); }
        });
        Clay.Apply(this, save);
        Content = Clay.Card(root);
        DockPanel.SetDock(save, Dock.Bottom);
        root.Children.Add(save);
        var list = new StackPanel();
        root.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        list.Children.Add(new TextBlock { Text = "즐겨찾기와 우클릭 메뉴", FontSize = 19, FontWeight = FontWeights.Bold });
        list.Children.Add(new TextBlock { Text = "★ 도구를 탭 맨 앞에 표시합니다. 우클릭에서 숨겨도 앱에서는 계속 사용할 수 있습니다.", TextWrapping = TextWrapping.Wrap, Margin = new(0, 8, 0, 16) });
        foreach (var v in Verbs.All)
        {
            var row = new DockPanel { Margin = new(0, 4, 0, 4) };
            var star = new CheckBox { Content = "★", Width = 53, IsChecked = prefs.Stars.Contains(v.Id) };
            var visible = new CheckBox { Content = "우클릭", Width = 80, IsChecked = !prefs.Hidden.Contains(v.Id) };
            star.Click += (_, _) => { if (star.IsChecked == true) prefs.Stars.Add(v.Id); else prefs.Stars.Remove(v.Id); };
            visible.Click += (_, _) => { if (visible.IsChecked == true) prefs.Hidden.Remove(v.Id); else prefs.Hidden.Add(v.Id); };
            row.Children.Add(star);
            row.Children.Add(visible);
            if (Extra.Custom(v))
            {
                var del = ActionButton("삭제", () =>
                {
                    prefs.Recipes.Remove(v.Id);
                    prefs.Hidden.Remove(v.Id);
                    prefs.Stars.Remove(v.Id);
                    list.Children.Remove(row);
                });
                DockPanel.SetDock(del, Dock.Right);
                row.Children.Add(del);
            }
            row.Children.Add(new TextBlock { Text = v.Label, TextWrapping = TextWrapping.Wrap });
            list.Children.Add(row);
        }
    }
}
