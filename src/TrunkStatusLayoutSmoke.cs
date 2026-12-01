using System.Windows;
namespace MRS;

public partial class MainWindow
{
    private void VerifyFollowingStatusLayout()
    {
        var oldWidth=Width;var oldHeight=Height;
        var p25Text=FollowingCallSummary.Text;var dmrText=DmrFollowingCallSummary.Text;
        var p25Visible=FollowingCallSummary.Visibility;var dmrVisible=DmrFollowingCallSummary.Visibility;
        try
        {
            foreach(var size in new[]{new Size(1040,740),new Size(1366,768)})
            {
                Width=size.Width;Height=size.Height;
                FollowingCallSummary.Visibility=DmrFollowingCallSummary.Visibility=Visibility.Collapsed;
                UpdateLayout();double header=HeaderPanel.ActualHeight;
                double tabsY=SidebarTabs.TransformToAncestor(this).Transform(new Point()).Y;
                foreach(var state in new[]{1,2,3,0})
                {
                    FollowingCallSummary.Text="Following P25 · TG 54757 · 853.225000 MHz · control Receiver A · "+new string('P',300);
                    DmrFollowingCallSummary.Text="Following Capacity Plus · TG 12345 · slot 2 · CC 6 · "+new string('D',300);
                    FollowingCallSummary.Visibility=(state&1)!=0?Visibility.Visible:Visibility.Collapsed;
                    DmrFollowingCallSummary.Visibility=(state&2)!=0?Visibility.Visible:Visibility.Collapsed;
                    UpdateLayout();
                    if(Math.Abs(HeaderPanel.ActualHeight-header)>.1||Math.Abs(SidebarTabs.TransformToAncestor(this).Transform(new Point()).Y-tabsY)>.1||Math.Abs(FollowingStatusHost.ActualHeight-26)>.1)
                        throw new InvalidOperationException("Trunk activity changed header height or navigation position at "+size);
                    if(FollowingCallSummary.TextWrapping!=TextWrapping.NoWrap||FollowingCallSummary.TextTrimming!=TextTrimming.CharacterEllipsis||DmrFollowingCallSummary.TextWrapping!=TextWrapping.NoWrap||DmrFollowingCallSummary.TextTrimming!=TextTrimming.CharacterEllipsis)
                        throw new InvalidOperationException("Trunk activity must remain a single trimmed line");
                }
            }
        }
        finally
        {
            Width=oldWidth;Height=oldHeight;
            FollowingCallSummary.Text=p25Text;DmrFollowingCallSummary.Text=dmrText;
            FollowingCallSummary.Visibility=p25Visible;DmrFollowingCallSummary.Visibility=dmrVisible;
            UpdateLayout();
        }
    }
}
