namespace MRS;
internal static class TuneSnap
{
    internal static long Apply(double hz,int mode,long step,IEnumerable<long> channels,double tolerance)
    {
        long raw=(long)Math.Clamp(Math.Round(hz),0,long.MaxValue);if(mode==0)return raw;if(mode==3)step=500;if(mode==4)return RoundBandAware(hz);step=Math.Clamp(step,1,100000000);
        if(mode==2){var nearest=channels.Where(c=>c>0&&Math.Abs(c-hz)<=tolerance).OrderBy(c=>Math.Abs(c-hz)).ThenBy(c=>c).Cast<long?>().FirstOrDefault();if(nearest is {} center)return center;}
        return (long)(Math.Round((decimal)raw/step,0,MidpointRounding.AwayFromZero)*step);
    }
    // Licenses: VHF/UHF to the nearest 0.0005 MHz, 700/800 MHz to 0.00025 MHz. No 6.25/12.5 kHz grid is forced.
    internal static long RoundBandAware(double hz){long step=hz>=700000000?250:500;return (long)(Math.Round((decimal)Math.Max(0,hz)/step,0,MidpointRounding.AwayFromZero)*step);}
    internal const double SignalSearchHz=7500,SignalMinimumDb=8;
    // Measured carrier center near a click: power-weighted centroid of the contiguous occupied bins around
    // the strongest bin within ±7.5 kHz. Null (normal snapping) below 30 MHz, when bins are too coarse,
    // or when nothing stands at least 8 dB above the frame's noise floor.
    internal static double? SignalCenter(float[] bins,double start,double span,double hz)
    {
        int n=bins.Length;if(n<16||span<=0||hz<30000000)return null;double width=span/n;if(width>SignalSearchHz/3)return null;
        var sorted=bins.Order().ToArray();double floor=sorted[n/5];
        double? Pass(double around)
        {
            int lo=Math.Max(0,(int)Math.Floor((around-SignalSearchHz-start)/width)),hi=Math.Min(n-1,(int)Math.Ceiling((around+SignalSearchHz-start)/width));if(hi-lo<2)return null;
            int peak=lo;for(int i=lo;i<=hi;i++)if(bins[i]>bins[peak])peak=i;
            if(bins[peak]<floor+SignalMinimumDb)return null;double edge=Math.Max(floor+SignalMinimumDb/2,bins[peak]-12);
            int a=peak,b=peak;while(a>lo&&bins[a-1]>=edge)a--;while(b<hi&&bins[b+1]>=edge)b++;
            double sum=0,weighted=0;for(int i=a;i<=b;i++){double p=Math.Pow(10,(bins[i]-floor)/10);sum+=p;weighted+=p*(start+(i+.5)*width);}
            return sum>0?weighted/sum:null;
        }
        // Second pass recenters the window on the first estimate so an off-center click sees the whole carrier.
        return Pass(hz) is double first?Pass(first)??first:null;
    }
}
public partial class MainWindow
{
    private void InitializeTuneSnap()
    {
        var combo=new System.Windows.Controls.ComboBox{Width=145,ItemsSource=new[]{"Snap off","Snap: tuning step","Snap: bandplan","Snap: 500 Hz","Snap: signal center"},SelectedIndex=Spectrum.Settings.SnapMode,ToolTip="Spectrum and waterfall clicks: nearest visible channel within 8 pixels, otherwise selected tuning step. 500 Hz gives fourth decimal 0/5. Signal center measures the carrier near the click (above 30 MHz) and rounds to 0.0005 MHz, or 0.00025 MHz at 700/800 MHz; with no clear carrier it rounds the click. Saved entries are never changed. Entry boxes retain full precision. \"Snap: tuning step\" uses the Step size. Snap pauses when its step is wider than a quarter of the view."};bool sync=false;
        combo.SelectionChanged+=(_,_)=>{if(!sync)Spectrum.Configure(Spectrum.Settings with{SnapMode=combo.SelectedIndex});};
        NavigationStepSize.SelectionChanged+=(_,_)=>{if(sync)return;if(NavigationStepSize.SelectedItem is System.Windows.Controls.ComboBoxItem item&&long.TryParse(item.Tag?.ToString(),out long value))Spectrum.Configure(Spectrum.Settings with{SnapStepHz=value});};
        Spectrum.SettingsChanged+=s=>{sync=true;combo.SelectedIndex=s.SnapMode;foreach(System.Windows.Controls.ComboBoxItem item in NavigationStepSize.Items)if(long.TryParse(item.Tag?.ToString(),out long value)&&value==s.SnapStepHz)NavigationStepSize.SelectedItem=item;sync=false;};RfNavigationControls.Children.Add(combo);
    }
}
