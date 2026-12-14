namespace MRS;

internal static class AdditionalReceiveTests
{
    internal static void Run(Action<bool,string> check)
    {
        SstvTests.Run(check);
        RttyTests.Run(check);
        var justBeforeMidnight = new DateTimeOffset(2026,11,16,23,59,10,TimeSpan.Zero);
        check(WeatherFaxStation.NextTune(justBeforeMidnight,TimeSpan.Zero)==justBeforeMidnight.AddSeconds(20)
            && WeatherFaxStation.NextTune(justBeforeMidnight.AddSeconds(30),TimeSpan.Zero)==justBeforeMidnight.AddDays(1).AddSeconds(20),
            "WEFAX schedules one future tune across the UTC midnight lead window");
        var honolulu=WeatherFaxStation.All.Single(s=>s.Call=="KVM70");
        check(honolulu.AvailableAt(16133100,TimeSpan.FromHours(1))&&!honolulu.AvailableAt(16133100,TimeSpan.FromHours(10)),
            "WEFAX channel windows handle overnight broadcasts");
        var alarm=new WeatherAlarmTone();
        double[] attention=Enumerable.Range(0,48000).Select(i=>Math.Sin(i*2*Math.PI*1050/48000)).ToArray();
        double[] adjacent=Enumerable.Range(0,48000).Select(i=>Math.Sin(i*2*Math.PI*1080/48000)).ToArray();
        check(!alarm.Feed(adjacent)&&!alarm.Feed(attention)&&alarm.Feed(attention)&&!alarm.Feed(attention),
            "NOAA tone detector rejects adjacent tones and reports a sustained tone once");

        const ulong payload = 0x1439d730340c;
        const uint parity = 0x38b7;
        var rail = new RailDecoder();
        var frames = new List<RailFrame>();
        rail.Frame += frames.Add;
        var sample = ModulateRail(payload,parity);
        for(int n=0;n<sample.Length;n+=311)
            rail.Feed(sample.AsSpan(n,Math.Min(311,sample.Length-n)));
        check(frames.Count==1&&frames[0].Field(7,17)==24680&&frames[0].Field(24,7)==87,
            "Rail FFSK validates an EOT frame across uneven audio blocks");
        frames.Clear();
        rail.Feed(ModulateRail(payload,parity^1));
        check(frames.Count==1&&frames[0].Corrected==1&&frames[0].Data==payload&&frames[0].Check==parity&&rail.CorrectedFrames==1,"Rail decoder corrects a changed check bit and marks it corrected");
        // EOT BCH(63,45) correction fixtures: real frames from the Dec 14 captures (raw Data/Check as shown in MRS).
        bool railTunes=true;foreach(long railHz in new long[]{452937500,457937500})try{new ChannelSettings(railHz,"NFM",MainWindow.RailFilterHz).Validate();}catch(System.IO.IOException){railTunes=false;}
        check(railTunes,"Tune HOT/EOT uses a filter width the NFM channel accepts");
        check(FrequencyDigits.TryParseMHz("461.15",out long typedHz)&&typedHz==461150000&&!FrequencyDigits.TryParseMHz("461.1500001",out _)&&!FrequencyDigits.TryParseMHz("abc",out _)&&AppVersion.Trim("0.57.0+abc")=="0.57.0","Typed frequencies parse to whole Hz; header version drops the commit suffix");
        check(RailFrame.SyndromeCount==41727,"EOT BCH syndromes for all 1-3 bit errors are distinct");
        static bool Fixes(ulong data,uint chk,ulong trueData,uint trueCheck,int bits)=>RailFrame.TryCorrect(data,chk) is {} r&&r.Data==trueData&&r.Check==trueCheck&&r.Corrected==bits;
        check(Fixes(0x1780597D628D,0x335A7,0x1780597D628F,0x335A7,1)&&Fixes(0x1780597D628F,0x335A6,0x1780597D628F,0x335A7,1),"EOT unit 64197 repeat with one bit error is recovered");
        check(Fixes(0x1780590652AF,0x3A2BE,0x17805906428F,0x3A2BE,2),"EOT unit 3205 phase that read unit 3237 is corrected back to 3205 (2 bits)");
        check(Fixes(0x07805609110F,0x3ABDB,0x17805609110F,0x2ABDB,2)&&Fixes(0x07805609110F,0x32BDB,0x17805609110F,0x2ABDB,3),"EOT unit 4642 repeat that failed on every phase is recovered");
        check(RailFrame.TryCorrect(0x17CC586A920F,0x3770B) is {Unit:54564,Corrected:3,Pressure:88,Motion:1}&&RailFrame.TryCorrect(0x1710586A920F,0x3770B) is {Unit:54564,Corrected:2},"Train C tail report (EOT 54564, every phase failed) is recovered");
        check(RailFrame.TryCorrect(0x1780597D6280,0x335A7)==null&&RailFrame.TryCorrect(0x074F60216FFF,0x2E4D9)==null,"Frames with four or more errors stay rejected");
        check(RailFrame.TryCorrect(0x0B4707B573B5,0x3EA32) is {Corrected:3}&&!RailDecoder.Accept(3,1,false)&&RailDecoder.Accept(3,1,true)&&RailDecoder.Accept(2,2,false)&&RailDecoder.Accept(1,1,false),
            "A noise frame that lands within 3 bits of a codeword is accepted only from two clock phases or for a recently heard unit");
        var eot64197=RailFrame.TryCorrect(0x1780597D628F,0x335A7)!;
        check(eot64197.Summary().Contains("Unit 64197 · 89 psig · motion 1 · marker light 1")&&eot64197.Summary().Contains("batt charge raw 0")&&eot64197.Summary().Contains("main batt cond 3")&&!eot64197.Summary().Contains("corrected"),"EOT summary shows the full field set with battery charge as a raw value");
        check(RailFrame.TryCorrect(0x1780597D628D,0x335A7)!.Summary().EndsWith("corrected (1 bit)"),"Corrected EOT frames say how many bits were repaired");
        var hopeless=new RailDecoder();var hopelessFrames=new List<RailFrame>();hopeless.Frame+=hopelessFrames.Add;hopeless.Feed(ModulateRail(0x1780597D6280,0x335A7));
        check(hopelessFrames.Count==0&&hopeless.FailedChecks>0,"An uncorrectable EOT burst is counted, not reported");
        check(!new RailFrame(payload,parity).Summary().Contains("HOT"),"EOT summary carries no HOT wording");
        // HOT fixtures: majority-voted messages from the owner's Dec 14 captures (RESEARCH-HOT-2026-12-13.md),
        // bits in received order. Units 64197, 3205 and 4642 matched the EOT frames heard on 457.9375 in the same clips.
        var hotFixtures=new (string Bits,int Unit,string Command)[]{
            ("1100010100011010111110101010101001010111100001101100110100000001",64197,"101010101"),
            ("1100010100001001100000101010101100110110010010111010000011101011",3205,"101010101"),
            ("1100001000100010010000101010101011101010101000011100100011110001",4642,"101010101"),
            ("1100000100100101010110101010100111101101010001001110100011010101",54564,"101010100")};
        foreach(var f in hotFixtures)
        {
            var hotRail=new RailDecoder();var hots=new List<HotFrame>();int eotHits=0;hotRail.Hot+=hots.Add;hotRail.Frame+=_=>eotHits++;
            var hotAudio=ModulateHot(f.Bits,f.Bits,f.Bits);
            for(int n=0;n<hotAudio.Length;n+=293)hotRail.Feed(hotAudio.AsSpan(n,Math.Min(293,hotAudio.Length-n)));
            check(hots.Count==1&&hots[0].Unit==f.Unit&&hots[0].Header=="11000"&&hots[0].Command==f.Command&&hots[0].Raw==f.Bits&&hots[0].Agreement==64&&eotHits==0,
                $"HOT framing decodes addressed EOT unit {f.Unit} once from 24-bit sync and three 64-bit copies");
        }
        string Flip(string bits,params int[] at){var c=bits.ToCharArray();foreach(int i in at)c[i]=c[i]=='1'?'0':'1';return new(c);}
        string clean=hotFixtures[0].Bits;
        var noisy=new RailDecoder();var noisyHots=new List<HotFrame>();noisy.Hot+=noisyHots.Add;
        noisy.Feed(ModulateHot(Flip(clean,7,40),clean,Flip(clean,50,60,61)));
        check(noisyHots.Count==1&&noisyHots[0].Unit==64197&&noisyHots[0].Raw==clean&&noisyHots[0].Agreement==62,
            "HOT majority vote repairs scattered bit errors across the three copies");
        var bad=new RailDecoder();var badHots=new List<HotFrame>();bad.Hot+=badHots.Add;
        bad.Feed(ModulateHot(Flip(clean,1,2,3,4,5),Flip(clean,10,11,12,13,14),Flip(clean,20,21,22,23,24)));
        check(badHots.Count==0,"HOT copies that disagree on more than 4 bits are rejected (check bits unsolved)");
        check(HotFrame.Vote(0,0,~0UL).Agreement==64&&HotFrame.Vote(1,2,4).Agreement==62,"HOT agreement is the best pairwise match");
        RailUnits.Clear();var t0=new DateTimeOffset(2026,12,14,8,48,0,TimeSpan.Zero);
        check(RailUnits.ObserveHot(54287,t0).Contains("no EOT 54287 reply heard yet"),"A HOT whose EOT has not answered is labelled as such");
        check(RailUnits.ObserveEot(54287,t0.AddSeconds(2)).Contains("HOT/EOT exchange"),"An EOT answering its HOT within 10 s is marked as an exchange");
        check(RailUnits.ObserveEot(3205,t0.AddSeconds(3))=="","An EOT with no recent HOT is not marked as an exchange");
        check(RailUnits.ObserveHot(54287,t0.AddMinutes(1)).Contains("EOT 54287 last heard 08:48:02Z"),"Later HOTs show when their EOT was last heard");
        RailUnits.Clear();
        RailUnits.ObserveHot(54547,t0);RailUnits.ObserveHot(3205,t0.AddSeconds(5));RailUnits.ObserveEot(3205,t0.AddSeconds(7),89,1,0);RailUnits.ObserveEot(3205,t0.AddMinutes(3),86,0,2);
        var moves=RailUnits.Movements();var train=moves.Single(m=>m.Unit==3205);
        check(moves.Length==2&&train.EotFrames==2&&train.Corrected==1&&train.HotFrames==1&&train.Psig=="86-89"&&train.Moving=="no"&&train.Note=="HOT and EOT"&&train.Duration=="2.9 min"
            &&moves.Single(m=>m.Unit==54547).Note.StartsWith("HOT addressing this EOT"),"Movements log keeps one row per EOT unit with pressure range, frames and paired HOT");
        RailUnits.ObserveEot(3205,t0.AddMinutes(20),90,1,0);
        check(RailUnits.Movements().Count(m=>m.Unit==3205)==2,"A unit heard again after 10 minutes starts a new pass");
        check(RailUnits.Known(54547,t0.AddMinutes(29))&&!RailUnits.Known(54547,t0.AddMinutes(31))&&!RailUnits.Known(11111,t0),"Recently heard units (EOT or HOT, 30 min) are known for correction acceptance");
        RailUnits.Clear();

        var cw = new ConversationCw(700,20,20);
        var decoded = new System.Text.StringBuilder();
        cw.Character += c=>decoded.Append(c);
        int index=0;
        void Key(bool on,int dots)
        {
            for(int n=0;n<2880*dots;n++,index++)cw.Feed(on ? .2*Math.Sin(index*2*Math.PI*700/48000):0);
        }
        foreach(string word in new[]{"CQ","TEST","K1ABC"})
        {
            foreach(char letter in word)
            {
                foreach(char element in MorseDecoder.Alphabet[letter]){Key(true,element=='.'?1:3);Key(false,1);}
                Key(false,2);
            }
            Key(false,4);
        }
        check(decoded.ToString().Trim()=="CQ TEST K1ABC","Amateur CW produces a continuous transcript with word spaces");

        var fax = new WeatherFax(576,120,0,0);
        var lines = new List<byte[]>();
        fax.Line += lines.Add;
        double phase=0;
        for(int n=0;n<48000;n++)
        {
            int hz=((n/8000)%3) switch { 0=>1500,1=>1900,_=>2300 };
            phase+=2*Math.PI*hz/48000;
            fax.Feed(.4*Math.Sin(phase));
        }
        check(lines.Count==2&&lines.All(r=>r.Length==1809)&&lines[0][250]<10
            &&lines[0][850] is >110 and <145&&lines[0][1520]>245,
            "WEFAX draws black, midpoint and white at the selected IOC and line timing");

        var spectrum=Enumerable.Repeat(-90f,4096).ToArray();
        spectrum[2048]=-20;
        Array.Fill(spectrum,-46f,2600,100);
        var band=CellularActivity.Bands[0];
        var activity=CellularActivity.Measure(spectrum,620000000,9600000,9000000,band,8);
        check(activity is {LowHz:617000000, HighHz:624500000, Floor:-90}
            &&activity.Activity.Length==1&&activity.Activity[0].Peak==-46,
            "Cellular survey clips measured coverage to capture and band and rejects capture-center DC");
        check(CellularActivity.Measure(spectrum,145000000,9600000,9000000,band,8)==null,
            "Cellular survey reports no coverage outside the selected band");
    }

    private static double[] ModulateHot(string first,string second,string third)
    {
        var text=string.Concat(Enumerable.Repeat("01",120))+"100011110001000100101001"+first+second+third+string.Concat(Enumerable.Repeat("01",40));
        var output=new List<double>(text.Length*40);double phase=.3;
        foreach(char b in text)
        {
            double increment=2*Math.PI*(b=='1'?1200:1800)/48000;
            for(int n=0;n<40;n++){output.Add(Math.Sin(phase));phase+=increment;}
        }
        return output.ToArray();
    }
    private static double[] ModulateRail(ulong data,uint check)
    {
        var bits=new List<int>();
        bits.AddRange("101010101010101010101011100010010".Select(c=>c-'0'));
        for(int n=0;n<45;n++)bits.Add((int)(data>>n&1));
        for(int n=17;n>=0;n--)bits.Add((int)(check>>n&1));
        var output=new List<double>(bits.Count*40);
        double phase=.6;
        foreach(int b in bits)
        {
            double increment=2*Math.PI*(b==1?1200:1800)/48000;
            for(int n=0;n<40;n++){output.Add(Math.Sin(phase));phase+=increment;}
        }
        output.AddRange(new double[80]);
        return output.ToArray();
    }
}
