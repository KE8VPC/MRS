namespace MRS;

// Dec 12, 2026 (user request): watch every candidate frequency inside the capture while discovery sits on control, so a
// traffic carrier that keys up right after a grant can be matched to its LCN automatically ("verify by automation").
// Power only: no demodulation, no identities. Thread-safe: Feed runs on the research worker, Snapshot on the UI thread.
internal sealed record CarrierState(long Hz,bool InSpan,bool Keyed,DateTimeOffset Since,double AboveFloorDb);
internal sealed class CarrierMeter
{
 private sealed class Ch{public long Hz;public double Floor=double.NaN,Level;public bool InSpan,Keyed;public DateTimeOffset Since;}
 private Ch[] channels=[];private readonly object gate=new();
 internal const double KeyDb=10,UnkeyDb=6;
 internal void SetCandidates(IEnumerable<long> hz){var list=hz.Where(h=>h>0).Distinct().Order().Select(h=>new Ch{Hz=h}).ToArray();lock(gate)channels=list;}
 internal void Feed(byte[] data,bool signed8,long center,int rate,DateTimeOffset now)
 {
  Ch[] list;lock(gate)list=channels;int n=data.Length/2;if(n<64||rate<=0)return;int block=Math.Max(16,rate/6250);
  foreach(var c in list)
  {
   double offset=c.Hz-center;bool inSpan=Math.Abs(offset)<=rate/2.0-10000;if(!inSpan){lock(c){c.InSpan=false;c.Keyed=false;c.Floor=double.NaN;}continue;}
   double w=-2*Math.PI*offset/rate,cr=Math.Cos(w),ci=Math.Sin(w),pr=1,pi=0,ar=0,ai=0,power=0;int k=0,blocks=0;
   for(int i=0;i<n;i++)
   {
    int bx=data[2*i],by=data[2*i+1];if(signed8){bx^=128;by^=128;}double x=bx-127.5,y=by-127.5;
    ar+=x*pr-y*pi;ai+=x*pi+y*pr;double np=pr*cr-pi*ci;pi=pr*ci+pi*cr;pr=np;
    if(++k==block){power+=(ar*ar+ai*ai)/((double)block*block);blocks++;ar=ai=0;k=0;double m=Math.Sqrt(pr*pr+pi*pi);pr/=m;pi/=m;}
   }
   if(blocks==0)continue;double db=10*Math.Log10(power/blocks+1e-9);
   lock(c)
   {
    c.InSpan=true;c.Level=db;if(double.IsNaN(c.Floor)){c.Floor=db;continue;}
    double above=db-c.Floor;
    if(!c.Keyed&&above>=KeyDb){c.Keyed=true;c.Since=now;}else if(c.Keyed&&above<UnkeyDb)c.Keyed=false;
    // Floor follows quiet levels quickly down and slowly up; it does not climb while a carrier is up.
    if(db<c.Floor)c.Floor+=0.3*(db-c.Floor);else if(!c.Keyed)c.Floor+=0.002*(db-c.Floor);
   }
  }
 }
 internal CarrierState[] Snapshot(){Ch[] list;lock(gate)list=channels;return list.Select(c=>{lock(c)return new CarrierState(c.Hz,c.InSpan,c.Keyed,c.Since,double.IsNaN(c.Floor)?0:c.Level-c.Floor);}).ToArray();}
}
