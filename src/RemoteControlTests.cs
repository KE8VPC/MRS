namespace MRS;

internal static class RemoteControlTests
{
 internal static void Run(Action<bool,string> check)
 {
  var q=RemoteControlServer.Query("?receiver=B&folder=DMR%2FCapacity+Plus%2FCC%207%20group&merge=yes&empty");
  check(q["receiver"]=="B"&&q["folder"]=="DMR/Capacity Plus/CC 7 group"&&q["MERGE"]=="yes"&&q["empty"]=="","Remote query strings decode escapes and plus signs, case-insensitively");
  string token=new string('a',48);
  check(RemoteControlServer.TokenMatches(token,token)&&!RemoteControlServer.TokenMatches(null,token)&&!RemoteControlServer.TokenMatches(token[..47],token)&&!RemoteControlServer.TokenMatches(new string('b',48),token),"Remote control requires the exact token header");
  Task.Run(async()=>{
   var server=new RemoteControlServer();string secret=new string('c',48);string? seen=null;
   int port=server.StartForTest(secret,(m,p,query)=>{seen=$"{m} {p} {query.GetValueOrDefault("mhz")}";return Task.FromResult((200,(object)new{ok=true}));});
   using var http=new System.Net.Http.HttpClient{Timeout=TimeSpan.FromSeconds(10)};
   var denied=await http.PostAsync($"http://127.0.0.1:{port}/tune?mhz=451.6",null);
   check((int)denied.StatusCode==401&&seen==null,"A request without the token is refused before any command runs");
   var request=new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post,$"http://127.0.0.1:{port}/Tune/?mhz=451.6");request.Headers.Add("X-MRS-Token",secret);
   var ok=await http.SendAsync(request);string text=await ok.Content.ReadAsStringAsync();
   check(ok.IsSuccessStatusCode&&text.Contains("\"ok\": true")&&seen=="POST /tune 451.6","An authorized request reaches the command handler with method, normalized path and query");
   server.StopForTest();bool closed=false;try{await http.GetAsync($"http://127.0.0.1:{port}/status");}catch{closed=true;}check(closed,"Turning remote control off closes the port");
  }).GetAwaiter().GetResult();
  check(!new RemoteControlServer.Settings().Enabled&&new RemoteControlServer.Settings().Port==8765,"Remote control is off by default on port 8765");
 }
}
