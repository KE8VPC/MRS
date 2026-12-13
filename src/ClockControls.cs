using System.Globalization;
using System.IO;
using System.Windows.Input;
namespace MRS;

// Header clock: UTC or local time, chosen by clicking the clock (UI audit #24). The choice is kept in the data folder.
public partial class MainWindow
{
    private bool clockLocal;
    private string ClockPreferencePath=>Path.Combine(dataFolder,"clock-local.txt");
    private void InitializeClock()
    {
        try{clockLocal=File.Exists(ClockPreferencePath);}catch{clockLocal=false;}
        ClockLabel.Cursor=Cursors.Hand;UpdateClockTip();
        ClockLabel.MouseLeftButtonUp+=(_,_)=>
        {
            clockLocal=!clockLocal;
            try{if(clockLocal)File.WriteAllText(ClockPreferencePath,"local");else if(File.Exists(ClockPreferencePath))File.Delete(ClockPreferencePath);}catch(Exception ex){Log("Clock preference: "+ex.Message);}
            UpdateClockTip();ClockLabel.Text=ClockText(DateTimeOffset.UtcNow);
        };
    }
    private void UpdateClockTip()=>ClockLabel.ToolTip=clockLocal?"Local time. Click to show UTC.":"UTC. Click to show local time.";
    internal string ClockText(DateTimeOffset utc)=>clockLocal
        ?utc.ToLocalTime().ToString("yyyy-MM-dd  HH:mm:ss",CultureInfo.InvariantCulture)+" local"
        :utc.ToUniversalTime().ToString("yyyy-MM-dd  HH:mm:ss 'UTC'",CultureInfo.InvariantCulture);
}
