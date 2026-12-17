using System.Windows;
namespace MRS;

internal static class SquelchText
{
    internal static string Label(double margin,bool hold)=>hold?"Squelch: fixed level (Hold level)":margin<1.5?"Squelch: open (no squelch)":
        $"Squelch: {margin:0.#} dB above noise floor · "+(margin<7?"weak signals":margin<13?"normal":"strong only");
    // Converts an old manual threshold to the gap above the measured floor (3..30 dB, 0.5 dB steps).
    internal static double Migrate(double manualThresholdDb,double floorDb)=>Math.Clamp(Math.Round((manualThresholdDb-floorDb)*2)/2,3,30);
}

internal static class BandModeDefaults
{
    internal static ChannelSettings Apply(ChannelSettings channel)
    {
        long hz=channel.Frequency;
        string? mode=hz>=88000000&&hz<108000000?"WFM":
            hz>=535000&&hz<1705000||hz>=118000000&&hz<137000000?"AM":null;
        if(mode==null && UsBandPlan.Channels.Any(c=>Math.Abs(c.Frequency-hz)<=2500 &&
            (c.Name.StartsWith("NOAA")||c.Name.StartsWith("FRS/")||c.Name.StartsWith("GMRS")||c.Name.StartsWith("MURS")||
            c.Source==UsBandPlan.MarineSource&&!c.Name.Contains("DSC")&&!c.Name.Contains("AIS"))))mode="NFM";
        return mode==null||mode==channel.Mode?channel:channel with { Mode=mode, Bandwidth=ChannelSettings.DefaultWidth(mode) };
    }
}

public partial class MainWindow
{
    private bool reflectingReceiverAuto;
    private void ApplyBandMode(long hz)
    {
        if(AutoBandMode.IsChecked!=true)return;
        var channel=BandModeDefaults.Apply(SelectedChannel(hz));
        bool prior=updatingControls; updatingControls=true;
        try { FmMode.SelectedIndex=Array.IndexOf(ReceiveDemodulator.Modes,channel.Mode); PopulateBandwidth(channel.Width); }
        finally { updatingControls=prior; }
    }
    private void InitializeReceiverRefinements()
    {
        void Pitch() { receiver.CwPitchHz=CwPitch.Value; CwPitchLabel.Text=$"CW pitch: {CwPitch.Value:0} Hz"; }
        CwPitch.ValueChanged+=(_,_)=>Pitch(); SliderWheel.Enable(CwPitch,10,false); Pitch();
        // 0.60.0 (owner, Dec 16): one Squelch slider = dB above the measured noise floor (always tracking).
        // 0 = open (RF squelch bypassed). Hold level = the old fixed-threshold (manual) mode with the RF slider.
        void Reflect(ActivityOptions options)
        {
            reflectingReceiverAuto=true;
            try
            {
                bool open=RfSquelchEnabled.IsChecked!=true&&options.AutoSquelch;
                ReceiverAutoSquelch.IsChecked=options.AutoSquelch; ReceiverHoldLevel.IsChecked=!options.AutoSquelch;
                ReceiverAutoMargin.Value=open?0:options.MarginDb; ReceiverAutoLines.IsChecked=options.ShowLines;
                ReceiverAutoMarginLabel.Text=SquelchText.Label(open?0:options.MarginDb,!options.AutoSquelch);
                RfSquelchLabel.Visibility=RfSquelchSlider.Visibility=options.AutoSquelch?Visibility.Collapsed:Visibility.Visible;
                ReceiverAutoMargin.IsEnabled=options.AutoSquelch;
            }
            finally { reflectingReceiverAuto=false; }
        }
        void Update()
        {
            if(reflectingReceiverAuto)return;
            bool hold=ReceiverHoldLevel.IsChecked==true;double value=ReceiverAutoMargin.Value;
            bool open=!hold&&value<1.5;
            if(!hold&&!open&&value<3){reflectingReceiverAuto=true;try{ReceiverAutoMargin.Value=value=3;}finally{reflectingReceiverAuto=false;}}
            RfSquelchEnabled.IsChecked=!open;
            ActivityControls.SetReceiverAuto(!hold,open?ActivityControls.Options.MarginDb:value,ReceiverAutoLines.IsChecked==true);
            Reflect(ActivityControls.Options);
        }
        ActivityControls.Changed+=Reflect;
        ReceiverHoldLevel.Checked+=(_,_)=>Update(); ReceiverHoldLevel.Unchecked+=(_,_)=>Update();
        ReceiverAutoMargin.ValueChanged+=(_,_)=>Update(); SliderWheel.Enable(ReceiverAutoMargin,.5);
        // One-time move to the one-slider model: an automatic or bypassed squelch switches now; a manual threshold
        // is converted to a gap above the floor once the floor is measured (ProcessActivity, SquelchText.Migrate).
        if(ActivityControls.Options.SquelchModel<1&&(ActivityControls.Options.AutoSquelch||RfSquelchEnabled.IsChecked!=true))
            ActivityControls.SetSquelchModel(true,ActivityControls.Options.MarginDb);
        Reflect(ActivityControls.Options);
        ReceiverAutoLines.Checked+=(_,_)=>Update(); ReceiverAutoLines.Unchecked+=(_,_)=>Update();
        ReceiverRecalibrate.Click+=(_,_)=>ResetActivity("Recalibrating receiver noise floor.");
    }
}
