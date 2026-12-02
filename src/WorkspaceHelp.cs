using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MRS;

internal static class WorkspaceHelp
{
    internal static Button Button(string label,string topic,string guidance)
    {
        var button=new Button{Content=label,HorizontalAlignment=HorizontalAlignment.Left,ToolTip=new TextBlock{Text=guidance,TextWrapping=TextWrapping.Wrap,MaxWidth=460}};
        ToolTipService.SetShowDuration(button,30000);
        button.Click+=(_,_)=>new HelpWindow(Path.Combine(AppContext.BaseDirectory,"Help"),topic){Owner=Window.GetWindow(button)}.Show();
        return button;
    }
    internal static void CompactStatus(TextBlock text)
    {
        text.TextWrapping=TextWrapping.NoWrap;text.TextTrimming=TextTrimming.CharacterEllipsis;
        text.SetBinding(FrameworkElement.ToolTipProperty,new System.Windows.Data.Binding("Text"){Source=text});
    }
}
