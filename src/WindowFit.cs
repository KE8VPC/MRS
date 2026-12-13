using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
namespace MRS;

// Field (Dec 13): Receivers, Help and About opened taller than the upper TV, hiding their bottom buttons.
// Every secondary window is kept inside the work area of the monitor it opens on.
internal static class WindowFit
{
    internal static void Register()=>EventManager.RegisterClassHandler(typeof(Window),FrameworkElement.LoadedEvent,new RoutedEventHandler((sender,_)=>{if(sender is Window window&&window is not MainWindow)Fit(window);}));
    internal static void Fit(Window window)
    {
        if(window.WindowState!=WindowState.Normal)return;
        var area=WorkArea(window);
        if(area.IsEmpty||area.Width<200||area.Height<200)return;
        Fit(window,area);
    }
    internal static void Fit(Window window,Rect area)
    {
        if(window.SizeToContent!=SizeToContent.Manual&&(window.ActualHeight>area.Height||window.ActualWidth>area.Width))window.SizeToContent=SizeToContent.Manual;
        if(window.MinHeight>area.Height)window.MinHeight=area.Height;
        if(window.MinWidth>area.Width)window.MinWidth=area.Width;
        double height=Math.Min(window.ActualHeight>0?window.ActualHeight:window.Height,area.Height),width=Math.Min(window.ActualWidth>0?window.ActualWidth:window.Width,area.Width);
        if(double.IsFinite(height)&&height>0&&(window.ActualHeight>area.Height||window.Height>area.Height))window.Height=height;
        if(double.IsFinite(width)&&width>0&&(window.ActualWidth>area.Width||window.Width>area.Width))window.Width=width;
        if(!double.IsFinite(window.Top)||!double.IsFinite(window.Left))return;
        if(double.IsFinite(height)&&window.Top+height>area.Bottom)window.Top=Math.Max(area.Top,area.Bottom-height);
        if(window.Top<area.Top)window.Top=area.Top;
        if(double.IsFinite(width)&&window.Left+width>area.Right)window.Left=Math.Max(area.Left,area.Right-width);
        if(window.Left<area.Left)window.Left=area.Left;
    }
    private static Rect WorkArea(Window window)
    {
        var handle=new WindowInteropHelper(window).Handle;
        if(handle==IntPtr.Zero)return Rect.Empty;
        var monitor=MonitorFromWindow(handle,2);
        var info=new MonitorInfo{Size=Marshal.SizeOf<MonitorInfo>()};
        if(monitor==IntPtr.Zero||!GetMonitorInfo(monitor,ref info))return Rect.Empty;
        var transform=PresentationSource.FromVisual(window)?.CompositionTarget?.TransformFromDevice??System.Windows.Media.Matrix.Identity;
        return new Rect(transform.Transform(new Point(info.Work.Left,info.Work.Top)),transform.Transform(new Point(info.Work.Right,info.Work.Bottom)));
    }
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect{public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo{public int Size;public NativeRect Monitor;public NativeRect Work;public uint Flags;}
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
}
