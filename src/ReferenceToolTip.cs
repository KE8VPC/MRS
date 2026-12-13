using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MRS;

// Shared-frequency aliases can exceed the screen. Keep all details scrollable.
// The spectrum keeps one instance and swaps its text, so hovering across plan markers
// does not build a new popup on every mouse move.
internal sealed class ReferenceToolTip : ToolTip
{
    private string text;
    private readonly TextBlock block;
    internal ReferenceToolTip(string text)
    {
        this.text=text;
        Background=new SolidColorBrush(Color.FromRgb(16,23,34));
        Foreground=new SolidColorBrush(Color.FromRgb(228,237,248));
        BorderBrush=new SolidColorBrush(Color.FromRgb(113,205,245));
        block=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,MaxWidth=600,FontSize=12,Foreground=Foreground,Margin=new Thickness(6)};
        Content=new ScrollViewer
        {
            MaxHeight=380,MaxWidth=640,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            Content=block
        };
    }
    public override string ToString()=>text;
    internal void SetText(string value)
    {
        if(value==text)return;
        text=value;block.Text=value;((ScrollViewer)Content).ScrollToVerticalOffset(0);
    }
    internal void Scroll(int delta)
    {
        var viewer=(ScrollViewer)Content;
        viewer.ScrollToVerticalOffset(Math.Clamp(viewer.VerticalOffset-delta/120.0*80,0,viewer.ScrollableHeight));
    }
}
