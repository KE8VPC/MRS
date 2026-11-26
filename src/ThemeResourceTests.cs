using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MRS;

internal static class ThemeResourceTests
{
    internal static void Run(Action<bool,string> check)
    {
        var app=Application.Current;
        check(app!=null&&app.Resources.MergedDictionaries.Any(d=>d.Source?.OriginalString.Contains("ClaudeTheme.xaml")==true),"Compiled application resources merge the dark control theme");
        foreach(var type in new[]{typeof(Button),typeof(TabItem),typeof(ComboBox),typeof(TextBox)})
            check(app!.TryFindResource(type) is Style style&&style.TargetType==type,"Compiled dark theme contains "+type.Name+" style");
        var button=new Button{Style=app!.TryFindResource(typeof(Button)) as Style};
        check(button.Background is SolidColorBrush brush&&brush.Color==Color.FromRgb(30,43,61)&&button.Template!=null,"Compiled button style uses dark surface and custom template");
        check(app.TryFindResource("Mrs.PrimaryButton") is Style&&app.TryFindResource("Mrs.DangerButton") is Style,"Compiled theme retains primary and danger button styles");
    }
}
