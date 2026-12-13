using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MRS;
public sealed class SpectrumView : FrameworkElement
{
    internal CsvBandPlans? FilePlans;
    private CsvPlanMarker[] CsvVisible=>FilePlans?.Visible(Start,Start+Span,settings).Where(m=>m.Low!=m.High||settings.ShowChannelMarkers).ToArray()??[];

    private readonly WaterfallHistory history = new();
    private float[]? current, peak;
    private Point? pointer;
    private Point? dragOrigin;
    private FrequencyViewport dragView;
    private bool dragged;
    private bool resizingSplit;
    private bool OnDivider(Point p)=>p.X>=52&&Math.Abs(p.Y-(WaterTop-7))<=5;
    private FrequencyItem? adjustingMarker;
    private long adjustedHz;
    public event Action<Guid,long,long>? MarkerMoveRequested;
    internal bool BeginMarkerAdjustment(Point point)
    {
        if(!rf||InteractionLocked||FrequencyAt(point) is not {} hz)return false;
        var near=markers.Where(m=>InView(m.FrequencyHz)&&Math.Abs(m.FrequencyHz-hz)/Span*(ActualWidth-72)<=6).ToArray();
        if(near.Length!=1)return false;
        adjustingMarker=near[0];adjustedHz=near[0].FrequencyHz;dragOrigin=null;InvalidateVisual();return true;
    }
    internal void PreviewMarkerAdjustment(Point point)
    {if(adjustingMarker!=null&&FrequencyAt(point) is {} hz){adjustedHz=Math.Max(1,(long)Math.Round(hz));InvalidateVisual();}}
    internal void FinishMarkerAdjustment(bool commit)
    {
        var item=adjustingMarker;adjustingMarker=null;InvalidateVisual();
        if(commit&&item!=null&&!InteractionLocked&&adjustedHz!=item.FrequencyHz)MarkerMoveRequested?.Invoke(item.Id,item.FrequencyHz,adjustedHz);
    }
    private double captureStart, captureSpan = 24000, usableSpan = 24000, lastFrame, lastRender;
    private ChannelSettings? channel;
    private double autoLow = -100, autoHigh = 0;
    private bool rf;
    // Preserve room for the plot, axis and waterfall in compact receiver windows.
    // Settings remain enabled; reference rows return when the panel grows.
    private bool HasUs => settings.ShowBandPlan && (UsBandPlan.VisibleBands(Start,Start+Span).Any() || settings.ShowChannelMarkers&&UsBandPlan.VisibleChannels(Start,Start+Span).Any());
    private bool HasArrl => settings.ShowArrlPlan && ArrlPlan.Visible(Start,Start+Span).Any();
    private bool HasNifog => settings.ShowNifogPlan && NifogPlan.Visible(Start,Start+Span).Any();
    private bool HasTv => settings.ShowTvPlan && TvBandPlan.Visible(Start,Start+Span).Any();
    private double RequestedPlanHeight => FilePlans!=null ? (CsvVisible.Length>0?44:0) : (HasUs?44:0)+(HasArrl?62:0)+(HasNifog?44:0)+(HasTv?44:0);
    // The compact strip is one row tall unless a second row is in use (UI audit #6).
    private int usedLanes=2,shownLanes=2;
    private double PlanHeight => rf&&!settings.HidePlans&&ActualHeight>=240 ? (settings.ExpandPlans&&FilePlans==null?Math.Min(RequestedPlanHeight,ActualHeight*.4):Math.Min(FilePlans!=null&&shownLanes<=1?23:44,RequestedPlanHeight)) : 0;
    private double MpxReferenceHeight => !rf && basebandName == "MPX" ? 42 : 0;
    private double PlotHeight => Math.Max(24, (ActualHeight - PlanHeight - MpxReferenceHeight - 62) * settings.SpectrumFraction);
    private double PlotTop => 16 + MpxReferenceHeight + (settings.BandPlanAtBottom ? 0 : PlanHeight);
    private double PlanTop => settings.BandPlanAtBottom ? 16 + PlotHeight + 38 : 16;
    private double WaterTop => 16 + PlotHeight + 38 + PlanHeight + MpxReferenceHeight;
    private bool InPlan(Point p) => PlanHeight > 0 && p.Y >= PlanTop && p.Y < PlanTop + PlanHeight;
    private string basebandName = "Audio";
    private string receiveMode = "NFM";
    internal void SetReceiveMode(string mode) { receiveMode = mode; InvalidateVisual(); }
    private bool canTune = true;
    internal bool InteractionLocked {get;set;}
    private double? activityFloor,activityTrigger;
    private Birdie[] birdies=[];
    internal void SetBirdies(IEnumerable<Birdie> values){birdies=values.ToArray();InvalidateVisual();}
    internal void SetActivityLevels(double? floor,double? trigger){activityFloor=floor;activityTrigger=trigger;InvalidateVisual();}
    private DisplaySettings settings = new();
    private IReadOnlyList<FrequencyItem> markers = [];
    private double UsableStart => captureStart + (captureSpan - usableSpan) / 2;
    private double DisplayStart => rf ? Math.Max(0, UsableStart) : UsableStart;
    private FrequencyViewport View => new(DisplayStart, FullSpan, settings.Zoom, settings.Pan);
    private double Start => View.Start;
    private double Span => View.Span;
    public DisplaySettings Settings => settings;
    internal double VisibleSpan => Span;
    internal int BinCount => current?.Length ?? 0;
    // Remote sweep: a copy of the averaged RF spectrum with its capture placement.
    internal (float[] Bins,double Start,double Span,double Usable)? Snapshot()=>rf&&current is {} bins?((float[])bins.Clone(),captureStart,captureSpan,usableSpan):null;
    internal double VisibleCenter => Start + Span / 2;
    internal double CaptureCenter => captureStart + captureSpan / 2;
    internal double FullSpan => Math.Max(1, UsableStart + usableSpan - DisplayStart);
    internal double TunedCenter => channel?.Frequency ?? CaptureCenter;
    internal void SetChannel(ChannelSettings value) { channel = value; receiveMode = value.Mode; Configure(settings); }
    internal bool IsRf => rf;
    internal void CenterView() { var view = View.CenterOn(TunedCenter); Configure(settings with { Pan = view.Pan }); }
    public event Action<DisplaySettings>? SettingsChanged;
    public event Action<long>? SaveFrequencyRequested;
    public event Action<Guid>? MarkerSelected;
    public event Action<Guid[]>? OverlapsRequested;
    internal Func<FrequencyItem,string>? MarkerDetails;
    private readonly List<(Rect Bounds,Guid[] Ids)> markerLabelHits=[];
    internal Rect[] MarkerLabelBounds=>markerLabelHits.Select(h=>h.Bounds).ToArray();
    // Boxes drawn for single-frequency plan markers; hovering anywhere on one reports that marker.
    private readonly List<(Rect Bounds,double Hz)> planPointHits=[];
    internal Rect[] PlanPointBounds=>planPointHits.Select(h=>h.Bounds).ToArray();
    private (double Start,double Span,double Width,double Top) planHitView;
    private ReferenceToolTip? planTip;
    internal FrequencyItem[] OverlapsAt(Point point){var hit=markerLabelHits.LastOrDefault(h=>h.Bounds.Contains(point));if(hit.Ids!=null){var ids=hit.Ids.ToHashSet();return markers.Where(m=>ids.Contains(m.Id)).ToArray();}return FrequencyAt(point) is {} hz?Overlaps(hz):[];}

    internal FrequencyItem[] Overlaps(double hz)=>markers.Where(m=>Math.Abs(m.FrequencyHz-hz)/Span*Math.Max(1,ActualWidth-72)<=8).OrderBy(m=>m.FrequencyHz).ToArray();
    // Spectrum tooltips never open (the view rewrites them on every move), so short notices go into the drawn readout (UI audit #1).
    private string notice="";private DateTime noticeUntil;
    private void Notice(string text){notice=text;noticeUntil=DateTime.UtcNow.AddSeconds(3);InvalidateVisual();}
    internal void PanView(double pan){if(settings.ViewMode==1){ToolTip="Center locked — select Free view to pan";Notice("Center locked — choose Free view to pan");return;}Configure(settings with{ViewMode=2,Pan=pan});}
    public event Action<long>? TuneRequested;
    public event Action<double>? CaptureSpanChanged;
    private static SolidColorBrush ColorBrush(string color) { var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)); brush.Freeze(); return brush; }
    internal void SetMarkers(IEnumerable<FrequencyItem> values) { markers = values.ToArray();markerLabelHits.Clear(); InvalidateVisual(); }
    public void Configure(DisplaySettings value)
    {
        markerLabelHits.Clear();var next = value.Normalize();
        if(InteractionLocked)next=next with{Zoom=settings.Zoom,Pan=settings.Pan};
        if (next.PeakHold != settings.PeakHold) peak = current == null ? null : (float[])current.Clone();
        if(rf&&channel!=null&&!InteractionLocked&&next.ViewMode!=2){var v=new FrequencyViewport(DisplayStart,FullSpan,next.Zoom,next.Pan);if(next.ViewMode==1||TunedCenter<v.Start+v.Span*.12||TunedCenter>v.Start+v.Span*.88)next=next with{Pan=v.CenterOn(TunedCenter).Pan};}
        settings = next; InvalidateVisual(); SettingsChanged?.Invoke(settings);
    }
    public void ResetPeak() { peak = current == null ? null : (float[])current.Clone(); InvalidateVisual(); }
    public void ResetView() => Configure(settings with { Zoom = 1, Pan = .5 });
    internal void SetRf(double center, int rate = RtlNative.SampleRate, bool allowTuning = true, double usableBandwidth = 0)
    {
        if (!double.IsFinite(center) || rate <= 0 || !double.IsFinite(usableBandwidth) || usableBandwidth < 0 || usableBandwidth > rate) throw new ArgumentOutOfRangeException(nameof(usableBandwidth));
        bool keepHistory = rf;double previousCenter=VisibleCenter;
        FinishMarkerAdjustment(false); rf = true; canTune = allowTuning; captureStart = center - rate / 2.0; captureSpan = rate; usableSpan = usableBandwidth == 0 ? rate : usableBandwidth;
        channel = null; if(keepHistory&&settings.ViewMode!=1)settings=settings with{Pan=View.CenterOn(previousCenter).Pan}; if (!keepHistory) Clear(); else { current = peak = null; lastFrame = 0; InvalidateVisual(); } CaptureSpanChanged?.Invoke(FullSpan);
    }
    internal void SetAudio() { FinishMarkerAdjustment(false); rf = false; basebandName = "Audio"; channel = null; captureStart = 0; captureSpan = usableSpan = AudioEngine.Rate / 2.0; Clear(); CaptureSpanChanged?.Invoke(captureSpan); }
    internal void SetBaseband(int rate, string name = "Audio") { SetAudio(); basebandName = name; captureSpan = usableSpan = rate / 2.0; CaptureSpanChanged?.Invoke(captureSpan); }
    private double? FrequencyAt(Point p)
    {
        if (ActualWidth < 100 || ActualHeight < 140 || p.X < 52 || p.X > ActualWidth - 20) return null;
        double bottom = PlotTop + PlotHeight;
        if (!(InPlan(p) || p.Y >= PlotTop && p.Y <= bottom || p.Y >= WaterTop && p.Y <= ActualHeight - 8)) return null;
        return View.Frequency((p.X - 52) / (ActualWidth - 72));
    }
    public SpectrumView()
    {
        Focusable = true;
        ToolTipService.SetShowDuration(this,30000);
        MouseMove += (_, e) => { var point = e.GetPosition(this); if(resizingSplit){Configure(settings with{SpectrumFraction=(point.Y-47-PlanHeight-MpxReferenceHeight)/Math.Max(1,ActualHeight-PlanHeight-MpxReferenceHeight-62)});e.Handled=true;return;} Cursor=OnDivider(point)?Cursors.SizeNS:Cursors.Arrow; if(adjustingMarker!=null)PreviewMarkerAdjustment(point);else ContinueDrag(point); SetPointer(point); };
        MouseLeftButtonDown += (_, e) => { if(OnDivider(e.GetPosition(this))){resizingSplit=true;CaptureMouse();e.Handled=true;return;} if (FrequencyAt(e.GetPosition(this)) == null) return; if(Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)){if(BeginMarkerAdjustment(e.GetPosition(this))){CaptureMouse();Focus();}e.Handled=true;return;} BeginDrag(e.GetPosition(this)); CaptureMouse(); Focus(); e.Handled = true; };
        LostMouseCapture += (_, _) => {resizingSplit=false;dragOrigin = null;FinishMarkerAdjustment(false);};
        MouseLeave += (_, _) => SetPointer(null);
        MouseWheel += (_, e) =>
        {
            if(adjustingMarker!=null){e.Handled=true;return;}
            var p = e.GetPosition(this); if (FrequencyAt(p) == null && !InPlotColumns(p)) return;
            if(Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)&&InPlan(p)&&ToolTip is ReferenceToolTip {IsOpen:true} detail)
            {detail.Scroll(e.Delta);e.Handled=true;return;}
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) PanView(settings.Pan + (e.Delta > 0 ? -.08 : .08));
            else { var zoom = View.ZoomAt(settings.Zoom * (e.Delta > 0 ? 1.5 : 1 / 1.5), settings.ViewMode==1?View.Fraction(TunedCenter):(p.X - 52) / (ActualWidth - 72)); Configure(settings with { Zoom = zoom.Zoom, Pan = zoom.Pan }); }
            e.Handled = true;
        };
        KeyDown += (_, e) =>
        {
            if(adjustingMarker!=null){if(e.Key==Key.Escape){FinishMarkerAdjustment(false);ReleaseMouseCapture();}e.Handled=true;return;}
            switch (e.Key)
            {
                case Key.Add: case Key.OemPlus: CenterZoom(1.5); break;
                case Key.Subtract: case Key.OemMinus: CenterZoom(1 / 1.5); break;
                case Key.Left: PanView(settings.Pan-.05); break;
                case Key.Right: PanView(settings.Pan+.05); break;
                case Key.Home: ResetView(); break;
                default: return;
            }
            e.Handled = true;
        };
        MouseRightButtonUp += (_, e) =>
        {
            if (!rf || FrequencyAt(e.GetPosition(this)) is not { } hz) return;
            var menu = new ContextMenu();
            var overlapping=OverlapsAt(e.GetPosition(this));if(overlapping.Length>0){var inspect=new MenuItem{Header=$"Saved entries here ({overlapping.Length})…"};inspect.Click+=(_,_)=>OverlapsRequested?.Invoke(overlapping.Select(m=>m.Id).ToArray());menu.Items.Add(inspect);}
            var hide=new MenuItem{Header="Show band-plan strips",IsCheckable=true,IsChecked=!settings.HidePlans};hide.Click+=(_,_)=>Configure(settings with{HidePlans=!hide.IsChecked});menu.Items.Add(hide);
            var expand=new MenuItem{Header="Expand band-plan details",IsCheckable=true,IsChecked=settings.ExpandPlans};expand.Click+=(_,_)=>Configure(settings with{ExpandPlans=expand.IsChecked});menu.Items.Add(expand);
            var stats=new MenuItem{Header=$"{BinCount:N0} bins · {(BinCount>0?captureSpan/BinCount:0):0.##} Hz/bin · {settings.HistorySeconds:0.#} s history",IsEnabled=false};menu.Items.Add(stats);
            var save = new MenuItem { Header = $"Save {hz / 1000000:F6} MHz…" };
            save.Click += (_, _) => SaveFrequencyRequested?.Invoke(SnapFrequency(hz)); menu.Items.Add(save);
            menu.PlacementTarget = this; menu.IsOpen = true; e.Handled = true;
        };
        MouseLeftButtonUp += (_, e) =>
        {
            Focus();
            if(resizingSplit){resizingSplit=false;ReleaseMouseCapture();e.Handled=true;return;}
            if(adjustingMarker!=null){PreviewMarkerAdjustment(e.GetPosition(this));FinishMarkerAdjustment(FrequencyAt(e.GetPosition(this))!=null);ReleaseMouseCapture();e.Handled=true;return;}
            EndDrag(e.GetPosition(this), Keyboard.Modifiers.HasFlag(ModifierKeys.Control)); ReleaseMouseCapture(); e.Handled = true;
        };
        SizeChanged += (_, _) => { FinishMarkerAdjustment(false); pointer = IsMouseOver ? Mouse.GetPosition(this) : null; InvalidateVisual(); };
    }
    private bool InView(double frequency) => frequency >= Start && frequency <= Start + Span;
    internal void BeginDrag(Point point) { dragOrigin = point; dragView = View; dragged = false; }
    internal void ContinueDrag(Point point)
    {
        if (dragOrigin is not { } origin) return;
        if (Math.Abs(point.X - origin.X) >= SystemParameters.MinimumHorizontalDragDistance || Math.Abs(point.Y - origin.Y) >= SystemParameters.MinimumVerticalDragDistance) dragged = true;
        if (!dragged || ActualWidth <= 72) return;
        var next = dragView.Drag((point.X - origin.X) / (ActualWidth - 72));
        PanView(next.Pan);
    }
    internal void EndDrag(Point point, bool selectMarker = false)
    {
        if (dragOrigin == null) return;
        ContinueDrag(point); dragOrigin = null;
        if (!dragged) ClickAt(point, selectMarker);
    }
    // The wheel also zooms over the frequency-label gap between spectrum and waterfall (UI audit #9).
    private bool InPlotColumns(Point p) => ActualWidth >= 100 && ActualHeight >= 140 && p.X >= 52 && p.X <= ActualWidth - 20 && p.Y >= 16 && p.Y <= ActualHeight - 8;
    internal void ClickAt(Point point, bool selectMarker = false)
    {
        if (!rf || FrequencyAt(point) is not { } hz) return;
        // The band-plan strip is information only: clicks there never tune (UI audit #3, user decision).
        if (InPlan(point)) return;
        if (!selectMarker) { if (canTune) TuneRequested?.Invoke(SnapFrequency(hz)); return; }
        var overlaps=OverlapsAt(point);if(overlaps.Length>1){if(IsMouseCaptured)ReleaseMouseCapture();OverlapsRequested?.Invoke(overlaps.Select(m=>m.Id).ToArray());return;}if(overlaps.Length==1){MarkerSelected?.Invoke(overlaps[0].Id);return;}
        var nearest = markers.Where(m => InView(m.FrequencyHz)).MinBy(m => Math.Abs(m.FrequencyHz - hz));
        if (nearest != null && Math.Abs(nearest.FrequencyHz - hz) / Span * (ActualWidth - 72) <= 6) MarkerSelected?.Invoke(nearest.Id);
    }
    // Snap pauses when its step is wider than a quarter of the visible span, so clicks land where you click (UI audit #10).
    internal bool SnapPaused=>settings.SnapMode switch{1 or 2=>settings.SnapStepHz>Span/4,3=>500>Span/4,4=>500>Span/4,_=>false};
    internal long SnapFrequency(double hz){if(SnapPaused)return (long)Math.Clamp(Math.Round(hz),0,long.MaxValue);if(settings.SnapMode==4&&current is {} bins&&TuneSnap.SignalCenter(bins,captureStart,captureSpan,hz) is double center)return TuneSnap.RoundBandAware(center);double tolerance=Span*8/Math.Max(1,ActualWidth-72);var channels=FilePlans?.Visible(hz-tolerance,hz+tolerance,settings).Where(m=>m.Low==m.High&&!m.Uplink&&!m.Grid).Select(m=>m.Low)??UsBandPlan.Channels.Select(c=>c.Frequency);return TuneSnap.Apply(hz,settings.SnapMode,settings.SnapStepHz,channels,tolerance);}
    private void CenterZoom(double factor) { var view = View.ZoomAt(settings.Zoom * factor, .5); Configure(settings with { Zoom = view.Zoom, Pan = view.Pan }); }
    internal void SetPointer(Point? position){SetPointerCore(position);SyncPlanTip(position);}
    private void SetPointerCore(Point? position)
    {
        pointer = position;
        ToolTip = rf && canTune && position is {} tunePoint && FrequencyAt(tunePoint) is {} tuneHz && settings.SnapMode!=0 ? $"Click tunes {SnapFrequency(tuneHz)/1000000.0:F6} MHz (snapped)" : null;
        if(rf&&position is {} markerPoint&&FrequencyAt(markerPoint) is {} markerHz){var entries=OverlapsAt(markerPoint);if(entries.Length>0)ToolTip=string.Join("\n\n",entries.Take(20).Select(m=>MarkerDetails?.Invoke(m)??m.ToString()))+(entries.Length>20?$"\n… {entries.Length-20} more; right-click to inspect":"")+"\nRight-click / Ctrl-click to inspect saved entries";}
        if (rf && PlanHeight > 0 && position is { } p && InPlan(p) && (PlanPointAt(p) ?? FrequencyAt(p)) is { } hz)
        {
            if(FilePlans!=null){double tolerance=Span*8/Math.Max(1,ActualWidth-72);ToolTip=string.Join("\n\n",FilePlans.Visible(hz-tolerance,hz+tolerance,settings).Take(20).Select(m=>$"{m.Label} · {PlanNames.Friendly(m.Plan)}\n{m.Detail}"));InvalidateVisual();return;}
            var lines = (settings.ShowBandPlan ? UsBandPlan.VisibleBands(hz, hz + 1) : []).Select(b => $"{b.Name}: {b.Low/1000000.0:F6}–{b.High/1000000.0:F6} MHz\n{b.Source}").ToList();
            var nearest = (settings.ShowBandPlan && settings.ShowChannelMarkers ? UsBandPlan.Channels : []).Where(c => InView(c.Frequency)).OrderBy(c => Math.Abs(c.Frequency-hz)).FirstOrDefault();
            if (nearest != null && Math.Abs(nearest.Frequency-hz)/Span*(ActualWidth-72) <= 8)
                lines.Add($"{nearest.Name}: {nearest.Frequency/1000000.0:F6} MHz (center)\n{nearest.Source}");
            if(settings.ShowArrlPlan)
                foreach(var entry in ArrlPlan.Visible(hz-Span*8/(ActualWidth-72),hz+Span*8/(ActualWidth-72)).Where(x=>x.IsPoint || (x.Low<=hz && x.High>hz)))
                    lines.Add($"ARRL {entry.Band}: {entry.Label}\n{(entry.IsPoint ? $"{entry.Low/1000000.0:F6} MHz (marker)" : $"{entry.Low/1000000.0:F6}–{entry.High/1000000.0:F6} MHz")}\n{entry.Note}");
            if(settings.ShowArrlPlan) lines.Add(ArrlPlan.Source);
            if(settings.ShowNifogPlan)
            {
                var nifog=NifogPlan.Visible(Start,Start+Span).MinBy(c=>Math.Abs(c.Frequency-hz));
                if(nifog!=null && Math.Abs(nifog.Frequency-hz)/Span*(ActualWidth-72)<=8)lines.Add(nifog.Source);
            }
            if(settings.ShowTvPlan)
                foreach(var tv in TvBandPlan.Visible(hz,hz+1))lines.Add(tv.Details(settings.ShowTvPilots));
            string detail=lines.Count > 0 ? string.Join("\n",lines) : "Reference layers · no listed entry here\nPublished reference, not local activity or transmit authorization.";
            ToolTip=settings.ShowNifogPlan?new ReferenceToolTip(detail):detail;
        }
        InvalidateVisual();
    }
    private double? PlanPointAt(Point p){if(planHitView!=(Start,Span,ActualWidth,PlanTop))return null;int i=planPointHits.FindLastIndex(h=>h.Bounds.Contains(p));return i<0?null:planPointHits[i].Hz;}
    // WPF only looks at an element's tooltip when the mouse enters it. This view rewrites its tooltip
    // on every move, so plan details never opened in the field (Dec 13). Open them directly instead.
    private void SyncPlanTip(Point? position)
    {
        if(ToolTip is string blank&&string.IsNullOrWhiteSpace(blank))ToolTip=null;
        string? text=position is {} p&&InPlan(p)?ToolTip?.ToString():null;
        if(string.IsNullOrWhiteSpace(text)){if(planTip!=null)planTip.IsOpen=false;return;}
        bool changed=planTip==null||planTip.ToString()!=text;
        planTip??=new ReferenceToolTip(text);
        if(changed){planTip.IsOpen=false;planTip.SetText(text);}
        ToolTip=planTip;
        if(IsMouseOver&&PresentationSource.FromVisual(this)!=null&&!planTip.IsOpen)
        {planTip.PlacementTarget=this;planTip.Placement=System.Windows.Controls.Primitives.PlacementMode.Mouse;planTip.IsOpen=true;}
    }
    public void Push(float[] frame) => PushAt(frame, DisplaySettings.Clock);
    internal void PushAt(float[] frame, double timestamp)
    {
        if ((frame.Length != 1024 && !RfSpectrumAnalyzer.Sizes.Contains(frame.Length)) || frame.Any(v => !float.IsFinite(v)) || timestamp < lastFrame) return;
        if (current != null && current.Length != frame.Length) { if (rf) { current = peak = null; lastFrame = 0; } else Clear(); }
        double dt = Math.Max(0, timestamp - lastFrame);
        if (current == null) current = (float[])frame.Clone();
        else
        {
            double alpha = settings.AveragingSeconds <= 0 ? 1 : 1 - Math.Exp(-dt / settings.AveragingSeconds);
            for (int i = 0; i < frame.Length; i++) current[i] += (float)(alpha * (frame[i] - current[i]));
        }
        peak ??= (float[])frame.Clone();
        for (int i = 0; i < frame.Length; i++) peak[i] = Math.Max(peak[i], frame[i]);
        if (settings.AutoSpectrum || settings.AutoWater)
        {
        var sorted = frame.Order().ToArray();
        double low = sorted[sorted.Length / 5] - 8, high = Math.Max(low + 30, sorted[^1] + 6);
        double smoothing = lastFrame == 0 ? 1 : 1 - Math.Exp(-dt / .5);
        autoLow += smoothing * (low - autoLow); autoHigh += smoothing * (high - autoHigh);
        }
        lastFrame = timestamp; history.Add(frame, timestamp, captureStart, captureSpan); Tick();
    }
    public void Tick()
    {
        if (current == null) return;
        double now = DisplaySettings.Clock;
        if (now - lastRender >= 1.0 / settings.RefreshFps) { lastRender = now; InvalidateVisual(); }
    }
    public void Clear() { history.Clear(); current = peak = null; lastFrame = 0; autoLow = -100; autoHigh = 0; InvalidateVisual(); }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double width = ActualWidth, height = ActualHeight;
        if (width < 100 || height < 140) return;
        var background = ColorBrush(settings.Background); var textBrush = ColorBrush(settings.Text);
        dc.DrawRectangle(background, null, new Rect(0, 0, width, height));
        double left = 52, plotWidth = width - 72, top = PlotTop, plotHeight = PlotHeight;
        planPointHits.Clear();planHitView=(Start,Span,ActualWidth,PlanTop);usedLanes=-1;
        if (PlanHeight > 0)
        {
            if(FilePlans!=null)DrawCsvPlans(dc,left,plotWidth,PlanTop);
            else if(!settings.ExpandPlans)DrawCompactPlans(dc,left,plotWidth,PlanTop);
            else {
            double rowTop=PlanTop;
            dc.PushClip(new RectangleGeometry(new Rect(left,PlanTop,plotWidth,PlanHeight)));
            if(HasUs){DrawBandPlan(dc,left,plotWidth,rowTop);rowTop+=44;}
            if(HasArrl){DrawArrlPlan(dc,left,plotWidth,rowTop);rowTop+=62;}
            if(HasNifog){DrawNifogPlan(dc,left,plotWidth,rowTop);rowTop+=44;}
            if(HasTv)DrawTvPlan(dc,left,plotWidth,rowTop);
            dc.Pop();}

        }
        double waterTop = WaterTop, waterHeight = Math.Max(1, height - waterTop - 8);
        double levelTop = settings.AutoSpectrum ? autoHigh : settings.SpectrumTop;
        double levelRange = settings.AutoSpectrum ? Math.Max(20, autoHigh - autoLow) : settings.SpectrumRange;
        var gridPen = new Pen(ColorBrush(settings.Grid), 1);
        for (int tick = 0; tick <= 5; tick++)
        {
            double y = top + tick / 5.0 * plotHeight;
            dc.DrawLine(gridPen, new Point(left, y), new Point(left + plotWidth, y));
            Label(dc, (levelTop - tick / 5.0 * levelRange).ToString("0", CultureInfo.InvariantCulture) + (tick == 0 ? " dB" : ""), 7, y - 7);
        }
        for (int tick = 0; tick <= 6; tick++)
        {
            double x = left + tick / 6.0 * plotWidth, frequency = View.Frequency(tick / 6.0);
            dc.DrawLine(gridPen, new Point(x, top), new Point(x, top + plotHeight));
            string label = rf ? (frequency / 1000000).ToString(Span < 1000 ? "F6" : Span < 10000 ? "F5" : Span < 40000 ? "F4" : "F3", CultureInfo.InvariantCulture) : (frequency / 1000).ToString("0.##", CultureInfo.InvariantCulture) + "k";
            var formatted = Text(label, 10, textBrush);
            dc.DrawText(formatted, new Point(Math.Clamp(x - formatted.Width / 2, 0, width - formatted.Width), top + plotHeight + 6));
        }
        void Trace(float[] data, string color, double thickness)
        {
            var geometry = new StreamGeometry();
            using (var context = geometry.Open())
            {
                int pixels = Math.Max(2, (int)plotWidth);
                for (int x = 0; x <= pixels; x++)
                {
                    float value = BinValue(data, x / (double)pixels, 1.0 / pixels);
                    var point = new Point(left + x * plotWidth / pixels, top + Math.Clamp((levelTop - value - settings.GainDb) / levelRange, 0, 1) * plotHeight);
                    if (x == 0) context.BeginFigure(point, false, false); else context.LineTo(point, true, false);
                }
            }
            Brush brush = ColorBrush(color);
            if (settings.GradientTrace && ReferenceEquals(data, current)) { var gradient = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, top), EndPoint = new Point(0, top + plotHeight) }; for (int k=0;k<=20;k++) gradient.GradientStops.Add(new GradientStop(DisplayPalette.Sample(settings.Palette, 1-k/20.0), k/20.0)); gradient.Freeze(); brush=gradient; }
            geometry.Freeze(); dc.DrawGeometry(null, new Pen(brush, thickness), geometry);
        }
        if (settings.PeakHold && peak != null) Trace(peak, settings.Peak, .8);
        if (current != null) Trace(current, settings.Trace, 1.2);
        if(rf&&activityFloor is {} floor&&activityTrigger is {} trigger)
        {
            void Line(double value,string name,string color)
            {
                double y=top+(levelTop-value-settings.GainDb)/levelRange*plotHeight;
                if(y<top||y>top+plotHeight)return;
                dc.DrawLine(new Pen(ColorBrush(color),1){DashStyle=DashStyles.Dash},new Point(left,y),new Point(left+plotWidth,y));
                var label=Text($"{name} {value:0.0} dB/bin",10,ColorBrush(color));
                // Trigger label sits at the right end so it never overlaps Floor when the levels are close (UI audit #2).
                double labelX=name=="Trigger"?Math.Max(left+4,left+plotWidth-label.Width-10):left+4;
                dc.DrawRectangle(background,null,new Rect(labelX,Math.Max(top,y-14),label.Width+6,14));
                dc.DrawText(label,new Point(labelX+3,Math.Max(top,y-14)));
            }
            Line(floor,"Floor",settings.Marker);Line(trigger,"Trigger",settings.Peak);
        }
        DrawWaterfall(dc, new Rect(left, waterTop, plotWidth, waterHeight));
        for (int tick = 0; tick <= 4; tick++) Label(dc, (settings.HistorySeconds * tick / 4).ToString("0.#", CultureInfo.InvariantCulture) + "s", 6, waterTop + waterHeight * tick / 4 - 6);
        if (current == null) Label(dc, rf ? "Waiting for receiver data…" : "Start a source or load a test tone", left + 12, waterTop + 25);
        DrawMarkers(dc, left, plotWidth, top, plotHeight, waterTop, height - 8);
        if(rf&&!settings.HidePlans&&FilePlans!=null)DrawCsvChannelLines(dc,left,plotWidth,top,plotHeight);
        if(MpxReferenceHeight>0) DrawMpxReferences(dc,left,plotWidth,top,plotHeight,waterTop,waterTop+waterHeight);
        DrawPointer(dc, left, plotWidth, top, plotHeight, waterTop, height - 8);
        dc.DrawRectangle(ColorBrush(settings.Grid),null,new Rect(left,waterTop-10,plotWidth,6));
        // Only a frame that actually drew the compact strip decides its height.
        if(usedLanes>=0){int lanesNow=Math.Max(1,usedLanes);if(lanesNow!=shownLanes){shownLanes=lanesNow;Dispatcher.BeginInvoke(InvalidateVisual);}}

    }
    private void DrawMpxReferences(DrawingContext dc,double left,double width,double top,double plotHeight,double waterTop,double bottom)
    {
        double X(double hz)=>left+(hz-Start)/Span*width;
        var brush=ColorBrush(settings.Text);
        foreach(var band in new[]{(Low:0d,High:15000d,Name:"L+R audio · 0–15 kHz"),(Low:23000d,High:53000d,Name:"L−R stereo · 23–53 kHz")})
        {
            double a=Math.Max(left,X(band.Low)),b=Math.Min(left+width,X(band.High));
            if(b<=a)continue;
            var pen=new Pen(brush,1);
            dc.DrawLine(pen,new Point(a,31),new Point(b,31));
            dc.DrawLine(pen,new Point(a,28),new Point(a,34));dc.DrawLine(pen,new Point(b,28),new Point(b,34));
            var label=Text(band.Name,10,brush);
            if(label.Width+6<b-a)dc.DrawText(label,new Point((a+b-label.Width)/2,15));
        }
        double lastRight=left-4;
        foreach(var marker in new[]{(Hz:19000d,Name:"19k · Stereo pilot"),(Hz:38000d,Name:"38k · L−R center"),(Hz:57000d,Name:"57k · RDS/RBDS")})
        {
            if(!InView(marker.Hz))continue;
            double x=X(marker.Hz);var pen=new Pen(brush,.8){DashStyle=DashStyles.Dash};
            dc.DrawLine(pen,new Point(x,top),new Point(x,top+plotHeight));
            dc.PushOpacity(.45);dc.DrawLine(pen,new Point(x,waterTop),new Point(x,bottom));dc.Pop();
            var label=Text(marker.Name,10,brush);double lx=Math.Clamp(x-label.Width/2,left,Math.Max(left,left+width-label.Width));
            if(lx>=lastRight+4 && label.Width<=width){dc.DrawText(label,new Point(lx,37));lastRight=lx+label.Width;}
        }
    }
    private void DrawCsvPlans(DrawingContext dc,double left,double width,double top)
    {
        double[] end={left,left};int hidden=0;usedLanes=0;dc.PushClip(new RectangleGeometry(new Rect(left,top,width,PlanHeight)));
        foreach(var group in CsvVisible.GroupBy(m=>(m.Low,m.High)).OrderBy(g=>g.Key.Low)){
            var m=group.First();double x=Math.Max(left,left+View.Fraction(m.Low)*width),right=Math.Min(left+width,left+View.Fraction(m.High)*width);int lane=Array.FindIndex(end,e=>e<=x);if(lane<0){hidden++;continue;}
            string title=m.Label+(group.Count()>1?$" (+{group.Count()-1})":"");var label=Text(title,10,ColorBrush(m.Grid?settings.Grid:settings.Text));double w=m.Low==m.High?Math.Min(label.Width+8,left+width-x):Math.Max(1,right-x);if(w<=0)continue;
            var rect=new Rect(x,top+lane*21,w,19);var markerColor=m.Color.Length>0?m.Color:settings.Marker;var fill=ColorBrush(markerColor).Clone();fill.Opacity=.15;dc.DrawRectangle(fill,new Pen(ColorBrush(m.Grid?settings.Grid:markerColor),.7),rect);if(m.Low==m.High)planPointHits.Add((rect,m.Low));dc.PushClip(new RectangleGeometry(rect));DrawPlanLabel(dc,title,rect,10,m.Low==m.High);dc.Pop();end[lane]=x+w+3;usedLanes=Math.Max(usedLanes,lane+1);
        }
        DrawHiddenCount(dc,left,width,top,hidden);dc.Pop();
    }
    private void DrawCsvChannelLines(DrawingContext dc,double left,double width,double top,double height)
    {
        foreach(var group in CsvVisible.Where(m=>m.Low==m.High).GroupBy(m=>m.Low).Take(600)){
            double x=left+View.Fraction(group.Key)*width;bool grid=group.All(m=>m.Grid);var pen=new Pen(ColorBrush(grid?settings.Grid:group.First().Color.Length>0?group.First().Color:settings.Marker),.65);if(grid)pen.DashStyle=DashStyles.Dash;dc.DrawLine(pen,new Point(x,top),new Point(x,top+height));
        }
    }
    private void DrawCompactPlans(DrawingContext dc,double left,double width,double top)
    {
        var items=new List<(double Low,double High,string Label)>();
        if(HasUs){items.AddRange(UsBandPlan.VisibleBands(Start,Start+Span).Select(b=>((double)b.Low,(double)b.High,b.Name)));if(settings.ShowChannelMarkers)items.AddRange(UsBandPlan.VisibleChannels(Start,Start+Span).Select(c=>((double)c.Frequency,(double)c.Frequency,c.Name)));}
        if(HasArrl)items.AddRange(ArrlPlan.Visible(Start,Start+Span).Select(b=>((double)b.Low,(double)b.High,b.Label)));
        if(HasNifog)items.AddRange(NifogPlan.Visible(Start,Start+Span).Select(c=>((double)c.Frequency,(double)c.Frequency,c.Name)));
        if(HasTv)items.AddRange(TvBandPlan.Visible(Start,Start+Span).Select(c=>((double)c.Low,(double)c.High,$"TV RF {c.Number}")));
        double[] occupied={left,left};int hidden=0;
        dc.PushClip(new RectangleGeometry(new Rect(left,top,width,PlanHeight)));
        foreach(var item in items){double x=Math.Max(left,left+View.Fraction(item.Low)*width),right=Math.Min(left+width,left+View.Fraction(item.High)*width);int lane=Array.FindIndex(occupied,end=>end<=x);if(lane<0){hidden++;continue;}
            var label=Text(item.Label,10,ColorBrush(settings.Text));double w=item.High>item.Low?Math.Max(1,right-x):Math.Min(label.Width+8,left+width-x);if(w<=0)continue;
            var rect=new Rect(x,top+lane*21,w,19);var fill=ColorBrush(settings.Marker).Clone();fill.Opacity=.18;dc.DrawRectangle(fill,new Pen(ColorBrush(settings.Marker),.7),rect);bool point=!(item.High>item.Low);if(point)planPointHits.Add((rect,item.Low));dc.PushClip(new RectangleGeometry(rect));DrawPlanLabel(dc,item.Label,rect,10,point);dc.Pop();occupied[lane]=x+w+3;}
        DrawHiddenCount(dc,left,width,top,hidden);dc.Pop();
    }
    // Markers that do not fit the strip are counted instead of vanishing silently (UI audit #5).
    private void DrawHiddenCount(DrawingContext dc,double left,double width,double top,int hidden)
    {
        if(hidden<=0)return;
        var label=Text($"+{hidden} more — zoom in",10,ColorBrush(settings.Text));
        var rect=new Rect(left+width-label.Width-10,top+1,label.Width+8,17);
        dc.DrawRectangle(ColorBrush(settings.Background),new Pen(ColorBrush(settings.Grid),.7),rect);dc.DrawText(label,new Point(rect.Left+4,rect.Top+1));
    }
    private void DrawBandPlan(DrawingContext dc, double left, double width, double top)
    {
        var bounds = new Rect(left,top,width,40);
        dc.PushClip(new RectangleGeometry(bounds));
        dc.DrawRectangle(ColorBrush(settings.Background),new Pen(ColorBrush(settings.Grid),1),bounds);
        bool any = false;
        foreach (var band in UsBandPlan.VisibleBands(Start,Start+Span))
        {
            any = true;
            double x=left+View.Fraction(Math.Max(Start,band.Low))*width;
            double right=left+View.Fraction(Math.Min(Start+Span,band.High))*width;
            var fill=ColorBrush(settings.Marker).Clone(); fill.Opacity=.22;
            var rect=new Rect(x,top,Math.Max(0,right-x),20);
            dc.DrawRectangle(fill,new Pen(ColorBrush(settings.Marker),1),rect);
            dc.PushClip(new RectangleGeometry(rect));
            DrawPlanLabel(dc,band.Name,rect,11); dc.Pop();
        }
        double occupied=left;
        foreach(var entry in settings.ShowChannelMarkers ? UsBandPlan.VisibleChannels(Start,Start+Span) : [])
        {
            any=true;
            double x=left+View.Fraction(entry.Frequency)*width;
            dc.DrawLine(new Pen(ColorBrush(settings.Marker),1),new Point(x,top+21),new Point(x,top+39));
            var label=Text(entry.Name,10,ColorBrush(settings.Text));
            if(x+3>=occupied && x+label.Width+5<=left+width)
            {
                dc.DrawText(label,new Point(x+3,top+22)); occupied=x+label.Width+9;
            }
        }
        if(!any) dc.DrawText(Text("U.S. reference · no listed band/channel here",10,ColorBrush(settings.Text)),new Point(left+4,top+2));
        dc.Pop();
    }
    private void DrawTvPlan(DrawingContext dc,double left,double width,double top)
    {
        var bounds=new Rect(left,top,width,40);
        dc.PushClip(new RectangleGeometry(bounds));
        dc.DrawRectangle(ColorBrush(settings.Background),new Pen(ColorBrush(settings.Grid),1),bounds);
        var entries=TvBandPlan.Visible(Start,Start+Span).ToArray();
        foreach(var entry in entries)
        {
            double x=left+View.Fraction(Math.Max(Start,entry.Low))*width;
            double right=left+View.Fraction(Math.Min(Start+Span,entry.High))*width;
            var rect=new Rect(x,top,Math.Max(0,right-x),19);
            var fill=ColorBrush(settings.Marker).Clone();fill.Opacity=.18;
            dc.DrawRectangle(fill,new Pen(ColorBrush(settings.Marker),1),rect);
            dc.PushClip(new RectangleGeometry(rect));
            DrawPlanLabel(dc,$"TV RF {entry.Number} · {entry.Low/1e6:0.###}–{entry.High/1e6:0.###} MHz",rect,10);
            dc.Pop();
        }
        double occupied=left;
        var ticks=entries.SelectMany(c=>settings.ShowTvPilots
            ? new[]{(Hz:c.Pilot,Label:$"1.0 pilot {c.Pilot/1e6:F6}",Pilot:true),(Hz:(double)c.Center,Label:$"Center {c.Center/1e6:0.###}",Pilot:false)}
            : new[]{(Hz:(double)c.Center,Label:$"Center {c.Center/1e6:0.###}",Pilot:false)}).OrderBy(t=>t.Hz);
        foreach(var tick in ticks.Where(t=>InView(t.Hz)))
        {
            double x=left+View.Fraction(tick.Hz)*width;
            dc.DrawLine(new Pen(ColorBrush(tick.Pilot?settings.Peak:settings.Marker),1),new Point(x,top+20),new Point(x,top+39));
            var label=Text(tick.Label,10,ColorBrush(settings.Text));
            if(x+3>=occupied && x+label.Width+5<=left+width)
            {dc.DrawText(label,new Point(x+3,top+22));occupied=x+label.Width+9;}
        }
        if(entries.Length==0)DrawPlanLabel(dc,"TV RF 2–36 · no channel allocation here",bounds,10);
        dc.Pop();
    }
    private void DrawNifogPlan(DrawingContext dc,double left,double width,double top)
    {
        var bounds=new Rect(left,top,width,40);
        dc.PushClip(new RectangleGeometry(bounds));
        dc.DrawRectangle(ColorBrush(settings.Background),new Pen(ColorBrush(settings.Grid),1),bounds);
        var entries=NifogPlan.Visible(Start,Start+Span).ToArray();
        DrawPlanLabel(dc,entries.Length==0?"CISA NIFOG · no listed channel here":$"CISA NIFOG 2.02 · {entries.Length} RF centers · hover for details · Alt+wheel scrolls details",new Rect(left,top,width,20),10);
        double occupied=left;
        foreach(var entry in entries)
        {
            double x=left+View.Fraction(entry.Frequency)*width;
            dc.DrawLine(new Pen(ColorBrush(settings.Tuned),1),new Point(x,top+21),new Point(x,top+39));
            var label=Text(entry.Name,10,ColorBrush(settings.Text));
            if(x+3>=occupied && x+label.Width+5<=left+width)
            {dc.DrawText(label,new Point(x+3,top+22));occupied=x+label.Width+9;}
        }
        dc.Pop();
    }
    private void DrawArrlPlan(DrawingContext dc,double left,double width,double top)
    {
        dc.PushClip(new RectangleGeometry(new Rect(left,top,width,60)));
        dc.DrawRectangle(ColorBrush(settings.Background),new Pen(ColorBrush(settings.Grid),1),new Rect(left,top,width,60));
        var ends=new double[]{double.NegativeInfinity,double.NegativeInfinity};
        var entries=ArrlPlan.Visible(Start,Start+Span).ToArray();
        foreach(var entry in entries.Where(x=>!x.IsPoint))
        {
            int lane=Array.FindIndex(ends,x=>x<=entry.Low); if(lane<0)continue;
            ends[lane]=entry.High;
            double x=left+View.Fraction(Math.Max(Start,entry.Low))*width;
            double right=left+View.Fraction(Math.Min(Start+Span,entry.High))*width;
            var rect=new Rect(x,top+lane*20,Math.Max(0,right-x),19);
            var brush=ColorBrush(settings.Peak).Clone();brush.Opacity=.2;
            dc.DrawRectangle(brush,new Pen(ColorBrush(settings.Peak),.7),rect);
            dc.PushClip(new RectangleGeometry(rect));
            DrawPlanLabel(dc,entry.Label,rect,10);dc.Pop();
        }
        double occupied=left;
        foreach(var entry in entries.Where(x=>x.IsPoint))
        {
            double x=left+View.Fraction(entry.Low)*width;
            dc.DrawLine(new Pen(ColorBrush(settings.Peak),1),new Point(x,top+40),new Point(x,top+59));
            var label=Text(entry.Label,10,ColorBrush(settings.Text));
            if(x+3>=occupied && x+label.Width+5<=left+width){dc.DrawText(label,new Point(x+3,top+42));occupied=x+label.Width+9;}
        }
        if(entries.Length==0)dc.DrawText(Text("ARRL · no listed recommendation here",10,ColorBrush(settings.Text)),new Point(left+3,top+2));
        dc.Pop();
    }
    private void DrawPlanLabel(DrawingContext dc,string label,Rect bounds,double size,bool fitted=false)
    {
        // Keep narrow segments visible without fragments of unreadable text.
        if(!PlanLabelVisible(bounds.Width,fitted))return;
        var text=Text(label,size,ColorBrush(settings.Text));
        text.MaxTextWidth=Math.Max(1,bounds.Width-(fitted?7:8));
        text.MaxLineCount=1;
        text.Trimming=TextTrimming.CharacterEllipsis;
        dc.DrawText(text,new Point(bounds.Left+4,bounds.Top+2));
    }
    // A single-frequency box is sized to its own name, so the 42 px rule for squeezed ranges
    // hid every short name (IR 13, VTAC 11) and left an empty square (field, Dec 13).
    internal static bool PlanLabelVisible(double width,bool fitted)=>width>=(fitted?14:42);
    private float BinValue(float[] values, double fraction, double pixelFraction)
    {
        double start = (View.Frequency(fraction) - captureStart) / captureSpan * values.Length;
        double end = (View.Frequency(Math.Min(1, fraction + pixelFraction)) - captureStart) / captureSpan * values.Length;
        int first = Math.Clamp((int)Math.Floor(start), 0, values.Length - 1), last = Math.Clamp((int)Math.Ceiling(end) - 1, first, values.Length - 1);
        float value = values[first]; for (int i = first + 1; i <= last; i++) value = Math.Max(value, values[i]);
        return value;
    }
    internal WaterfallHistory.Row[] HistoryRows => history.Snapshot();
    internal float HistorySample(WaterfallHistory.Row row, double fraction, double pixelFraction) => HistoryBinValue(row, fraction, pixelFraction);
    private float HistoryBinValue(WaterfallHistory.Row row, double fraction, double pixelFraction)
    {
        int length=row.Levels.Length;
        double start=(View.Frequency(fraction)-row.CaptureStart)/row.CaptureSpan*length;
        double end=(View.Frequency(Math.Min(1,fraction+pixelFraction))-row.CaptureStart)/row.CaptureSpan*length;
        if (end <= 0 || start >= length) return float.NaN;
        int first=Math.Clamp((int)Math.Floor(start),0,length-1),last=Math.Clamp((int)Math.Ceiling(end)-1,first,length-1);
        byte value=row.Levels[first];for(int i=first+1;i<=last;i++)value=Math.Max(value,row.Levels[i]);return value-160;
    }
    private void DrawWaterfall(DrawingContext dc, Rect bounds)
    {
        var rows = history.Snapshot(); if (rows.Length == 0) return;
        int columns = Math.Clamp((int)Math.Ceiling(bounds.Width * VisualTreeHelper.GetDpi(this).DpiScaleX), 128, 4096), count = Math.Clamp((int)Math.Ceiling(bounds.Height * VisualTreeHelper.GetDpi(this).DpiScaleY), 32, 1600);
        var pixels = new byte[columns * count * 4];
        Color empty = (Color)ColorConverter.ConvertFromString(settings.Background);
        var palette = Enumerable.Range(0, 256).Select(i => DisplayPalette.Sample(settings.Palette, i / 255.0)).ToArray();
        double low = settings.AutoWater ? autoLow : settings.WaterLow;
        double high = settings.AutoWater ? autoHigh : settings.WaterHigh;
        double now = Math.Max(DisplaySettings.Clock, rows[^1].Time);
        var renderedRows=new Dictionary<int,int>();
        for (int y = 0; y < count; y++)
        {
            int row = WaterfallHistory.RowAt(rows, now - y / (double)(count - 1) * settings.HistorySeconds);
            if(renderedRows.TryGetValue(row,out int prior)) { Buffer.BlockCopy(pixels,prior*columns*4,pixels,y*columns*4,columns*4);continue; }
            renderedRows[row]=y;
            for (int x = 0; x < columns; x++)
            {
                Color color = empty;
                if (row >= 0)
                {
                    float value = HistoryBinValue(rows[row], x / (double)columns, 1.0 / columns);
                    if (float.IsFinite(value)) { int index = (int)Math.Clamp((value + settings.GainDb - low) / Math.Max(5, high - low) * 255, 0, 255); color = palette[index]; }
                }
                int p = (y * columns + x) * 4; pixels[p] = color.B; pixels[p + 1] = color.G; pixels[p + 2] = color.R; pixels[p + 3] = 255;
            }
        }
        var bitmap = BitmapSource.Create(columns, count, 96, 96, PixelFormats.Bgra32, null, pixels, columns * 4); bitmap.Freeze(); dc.DrawImage(bitmap, bounds);
    }
    private void DrawMarkers(DrawingContext dc, double left, double width, double top, double plotHeight, double waterTop, double bottom)
    {
        markerLabelHits.Clear();
        if (!rf) return;
        double center = TunedCenter;
        var (low, high) = (channel ?? new ChannelSettings((long)center, receiveMode)).Edges;
        double bandLeft = Math.Max(Start, center + low), bandRight = Math.Min(Start + Span, center + high);
        if (bandRight > bandLeft)
        {
            var fill = ColorBrush(settings.Tuned).Clone(); fill.Opacity = .12;
            double x = left + View.Fraction(bandLeft) * width, bandWidth = (bandRight - bandLeft) / Span * width;
            dc.DrawRectangle(fill, null, new Rect(x, top, bandWidth, Math.Max(0, bottom - top)));
        }
        if (InView(center))
        {
            double x = left + View.Fraction(center) * width;
            dc.DrawLine(new Pen(ColorBrush(settings.Tuned), 1) { DashStyle = DashStyles.Dash }, new Point(x, top), new Point(x, bottom));
        }
        var occupied = new[] { left, left, left };
        if(adjustingMarker is {} moving&&InView(adjustedHz))
        {
            double x=left+View.Fraction(adjustedHz)*width;var brush=ColorBrush(settings.Cursor);
            dc.DrawLine(new Pen(brush,2){DashStyle=DashStyles.Dash},new Point(x,top),new Point(x,bottom));
            var label=Text($"Move {moving.FrequencyHz/1e6:F6} → {adjustedHz/1e6:F6} MHz · release saves · Esc cancels",11,brush);
            dc.DrawText(label,new Point(left+4,top+Math.Max(0,plotHeight-34)));
        }
        double birdieLabelEnd=left;
        foreach(var birdie in birdies.OrderBy(b=>b.Frequency(CaptureCenter)))
        {
            double hz=birdie.Frequency(CaptureCenter),a=Math.Max(Start,hz-birdie.WidthHz/2),b=Math.Min(Start+Span,hz+birdie.WidthHz/2);
            if(b<=a)continue;
            var brush=ColorBrush(settings.Peak);var fill=brush.Clone();fill.Opacity=.08;
            double x=left+View.Fraction(a)*width,right=left+View.Fraction(b)*width;
            dc.DrawRectangle(fill,new Pen(brush,.7){DashStyle=DashStyles.Dot},new Rect(x,top,right-x,Math.Max(0,bottom-top)));
            var label=Text("Birdie: "+(birdie.Name.Length>22?birdie.Name[..22]+"…":birdie.Name),10,brush);
            if(x>=birdieLabelEnd&&x+label.Width<left+width){dc.DrawText(label,new Point(x,top+Math.Max(0,plotHeight-16)));birdieLabelEnd=x+label.Width+10;}
        }
        foreach (var group in markers.Where(m => InView(m.FrequencyHz)).OrderBy(m => m.FrequencyHz).GroupBy(m => m.FrequencyHz))
        {
            var entry = group.First(); double x = left + View.Fraction(entry.FrequencyHz) * width;
            var brush = ColorBrush(settings.UseEntryColors ? entry.Color : settings.Marker);
            dc.DrawLine(new Pen(brush, 1), new Point(x, top), new Point(x, top + plotHeight)); dc.DrawLine(new Pen(brush, .7), new Point(x, waterTop), new Point(x, bottom));
            string labelName=DiscoveryNames.Label(entry)+(!DiscoveryNames.Generated(entry.Name)&&entry.ChannelIds.Length>0?" · "+entry.ChannelIds:"");string name = labelName.Length > 32 ? labelName[..31] + "…" : labelName; if (group.Count() > 1) name += $" (+{group.Count() - 1})";
            var text = Text(name, 11, brush); double labelX = Math.Clamp(x + 3, left, Math.Max(left, left + width - text.Width - 8));
            int lane = Array.FindIndex(occupied, end => end <= labelX);
            if (lane >= 0) { markerLabelHits.Add((new Rect(labelX,top+2+lane*19,text.Width+6,18),group.Select(m=>m.Id).ToArray()));occupied[lane] = labelX + text.Width + 12; dc.DrawRectangle(ColorBrush(settings.Background), null, new Rect(labelX, top + 2 + lane * 19, text.Width + 6, 18)); dc.DrawText(text, new Point(labelX + 3, top + 3 + lane * 19)); }
        }
    }
    private void DrawPointer(DrawingContext dc, double left, double width, double top, double plotHeight, double waterTop, double bottom)
    {
        if (pointer is { } pp && InPlan(pp)) return;
        if (pointer is not { } p || FrequencyAt(p) is not { } hz) return;
        var pen = new Pen(ColorBrush(settings.Cursor), 1) { DashStyle = DashStyles.Dash };
        dc.DrawLine(pen, new Point(p.X, top), new Point(p.X, top + plotHeight)); dc.DrawLine(pen, new Point(p.X, waterTop), new Point(p.X, bottom));
        string content = rf ? $"RF  {hz / 1000000:F6} MHz" : $"{basebandName}  {hz:N0} Hz";
        if (p.Y >= waterTop) content += $" · {(p.Y - waterTop) / (bottom - waterTop) * settings.HistorySeconds:0.0}s ago";
        if (rf) { var near = markers.Where(m => Math.Abs(m.FrequencyHz - hz) / Span * width <= 6).ToArray(); foreach (var item in near.Take(3)) { string summary = $"{item.Name} · {item.Mode} {item.Protocols}"; content += "\n" + (summary.Length > 45 ? summary[..44] + "…" : summary); } if (near.Length > 0) content += "\nRight-click or Ctrl-click: saved entries"; }
        if (rf && canTune && settings.SnapMode != 0 && p.Y < waterTop) { if (SnapPaused) content += "\nSnap paused (wider than view)"; else { long snapped = SnapFrequency(hz); if (Math.Abs(snapped - hz) >= 1) content += $"\nClick tunes {snapped / 1000000.0:F6} MHz"; } }
        if (notice.Length > 0 && DateTime.UtcNow < noticeUntil) content += "\n" + notice;
        var label = Text(content, 12, ColorBrush(settings.Text)); double boxWidth = label.Width + 20, boxHeight = label.Height + 12;
        double x = Math.Clamp(p.X + 12, left, Math.Max(left, left + width - boxWidth)), y = Math.Clamp(p.Y - boxHeight - 10, top, Math.Max(top, bottom - boxHeight));
        dc.DrawRoundedRectangle(ColorBrush(settings.Background), new Pen(ColorBrush(settings.Cursor), 1), new Rect(x, y, boxWidth, boxHeight), 4, 4); dc.DrawText(label, new Point(x + 10, y + 6));
    }
    private FormattedText Text(string text, double size, Brush brush) => new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
    private void Label(DrawingContext dc, string text, double x, double y) => dc.DrawText(Text(text, 10, ColorBrush(settings.Text)), new Point(x, y));
}


