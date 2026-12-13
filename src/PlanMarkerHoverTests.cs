using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace MRS;

// Field (Dec 13): the NIFOG IR 13 marker showed as an empty green square, and hovering it showed nothing.
internal static class PlanMarkerHoverTests
{
    internal static void Run(Action<bool,string> check)
    {
        check(SpectrumView.PlanLabelVisible(38,true)&&!SpectrumView.PlanLabelVisible(38,false)&&!SpectrumView.PlanLabelVisible(10,true)&&SpectrumView.PlanLabelVisible(42,false),
            "Single-frequency plan boxes (sized to their own name) draw short names such as IR 13; squeezed ranges still stay blank");
        var view=new SpectrumView();view.Measure(new Size(1000,500));view.Arrange(new Rect(0,0,1000,500));
        view.SetRf(155752500,960000);view.Configure(new DisplaySettings{SnapMode=0,ShowNifogPlan=true});
        view.UpdateLayout();new RenderTargetBitmap(1000,500,96,96,PixelFormats.Pbgra32).Render(view);
        var boxes=view.PlanPointBounds;
        check(boxes.Length>0,"Rendering records the hover area of each single-frequency plan box");
        if(boxes.Length==0)return;
        var box=boxes.OrderBy(b=>Math.Abs(b.Left-516)).First();double mid=box.Top+box.Height/2;
        view.SetPointer(new Point(box.Left+1,mid));string? atLine=view.ToolTip?.ToString();var first=view.ToolTip;
        view.SetPointer(new Point(box.Right-2,mid));string? atRight=view.ToolTip?.ToString();
        check(box.Width>20&&atLine!=null&&atLine.Contains("VCALL10")&&atRight==atLine,
            $"Hovering anywhere on a plan marker's box (not just within 8 px of its line) shows that marker's details (box {box.Width:0} px)");
        check(first is ReferenceToolTip&&ReferenceEquals(first,view.ToolTip),"Plan details reuse one tooltip while the pointer moves, so the popup is not rebuilt on every move");
        check(first is ReferenceToolTip {IsOpen:false},"Plan details are only opened by hand when the mouse is really over the on-screen spectrum, never in tests or off-screen");
        view.SetRf(159472500,960000);view.SetPointer(new Point(box.Right-2,mid));
        check(view.ToolTip?.ToString()?.Contains("VCALL10")!=true,"Box hover areas from an earlier view are ignored after retuning, before the next repaint");
        view.SetPointer(null);
        check(view.ToolTip==null&&first is ReferenceToolTip {IsOpen:false},"Leaving the spectrum clears and closes the plan details");
    }
}
