namespace MRS;

internal static class DecoderSetupTargetTests
{
    internal static void Run(Action<bool,string> check)
    {
        var adsb=DecoderSetup.Profiles.Single(p=>p.Key=="adsb");var uat=DecoderSetup.Profiles.Single(p=>p.Key=="uat");var dmr=DecoderSetup.Profiles.Single(p=>p.Key=="dmr");
        check(DecoderSetup.ChooseTarget(adsb,null,774306250)==1090000000,"Decoder setup ignores another workspace's frequency for ADS-B and starts from 1090 MHz");
        check(DecoderSetup.ChooseTarget(uat,null,774306250)==978000000,"Decoder setup ignores a distant receiver frequency for UAT and starts from 978 MHz");
        check(DecoderSetup.ChooseTarget(adsb,null,1090100000)==1090100000,"Decoder setup keeps a nearby deliberate ADS-B target from the receiver box");
        check(DecoderSetup.ChooseTarget(adsb,915000000,1090000000)==915000000&&DecoderSetup.ChooseTarget(uat,915000000,null)==915000000,"Decoder setup honours an explicitly requested custom target");
        check(DecoderSetup.ChooseTarget(adsb,null,null)==1090000000,"Decoder setup falls back to the profile default without a receiver frequency");
        check(DecoderSetup.ChooseTarget(dmr,null,451925000)==451925000&&DecoderSetup.ChooseTarget(dmr,null,null)==0,"Profiles without a default still follow the receiver box");
    }
}
