using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace MRS;

public partial class MainWindow
{
    private async Task VerifyCompactMapWorkspaces()
    {
        double oldWidth=Width,oldHeight=Height;var oldTab=WorkspaceTabs.SelectedItem;
        var rows=new List<string>();
        try
        {
            foreach(var size in new[]{new Size(1040,740),new Size(1366,768)})
            {
                Width=size.Width;Height=size.Height;
                foreach(var aviation in new[]{true,false})
                {
                    if(aviation){Aviation.ShowMapForTest();WorkspaceTabs.SelectedItem=AviationTab;}
                    else SelectWorkspace(foxTab!);
                    UpdateLayout();await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);UpdateLayout();
                    double viewport=aviation?Aviation.MapViewportHeight:foxMap.ViewportHeight;
                    string name=(aviation?"aviation":"fox")+"-"+(int)size.Width;
                    rows.Add(name+": map viewport "+viewport.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" DIP");
                    var image=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);image.Render(this);
                    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using(var output=File.Create(Path.Combine(AppContext.BaseDirectory,"ui-compact-"+name+".png")))png.Save(output);
                    if(viewport<160)throw new IOException(name+": map canvas too short: "+viewport);
                }
            }
            File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"compact-map-layout.txt"),rows);
        }
        finally{Width=oldWidth;Height=oldHeight;WorkspaceTabs.SelectedItem=oldTab;UpdateLayout();}
    }
}
