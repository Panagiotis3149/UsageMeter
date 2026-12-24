using System.Diagnostics;
using System.Text.Json;

using Microsoft.Win32;
using J=System.Text.Json.JsonElement;

namespace wtf.pana.usage;


record Limit(string Label,int Left,long Reset){
 public string Time=>Reset>0?DateTimeOffset.FromUnixTimeSeconds(Reset).LocalDateTime.ToString("ddd d, MMM HH:mm"):"Reset time unavailable";
 public string Remaining{get{
  if(Reset<=0)return "";
  long minutes=(Reset-DateTimeOffset.UtcNow.ToUnixTimeSeconds()+59)/60;
  if(minutes<=0)return "now";
  if(minutes<60)return minutes+"m";
  long days=minutes/1440,hours=minutes%1440/60;
  return days==0?hours+"h":hours==0?days+"d":$"{days}d {hours}h";
 }}
}
record Reading(Limit Short=null,Limit Week=null,string State=null,int? Bank=null,Limit[] Extra=null){
 public IEnumerable<Limit> Windows()=>new[]{Short,Week}.Concat(Extra??[]).Where(l=>l!=null);
 public Limit Main=>Short?.Left==0 && Week!=null?Week:Short??Week;
 public string Value=>(Main==null?"—":Main.Left+"%");
}
static class Data {
 public static string[] Names=["Codex","Claude","OpenCode","Grok Build","Muse Code","Antigravity"];
 public static int Preview;
 public static Reading[] Sample;
 public static void SetPreview(int value){Sample=Samples.Make(value);Preview=value;}
 public static Reading[] Rows=>Preview==0?Live:Sample;
 public static Reading[] Live=Names.Select(_=>new Reading(State:"Checking…")).ToArray();
 public static RegistryKey Key=Registry.CurrentUser.CreateSubKey(@"Software\UsageMeter");
 public static int Get(string k,int d=0)=>(int)Key.GetValue(k,d);
 public static int Mask=Get("Providers",1)&63, Style=Get("Taskbar"), Weekly=Get("TaskbarWeekly"), Detail=Get("Details"), Resets=Get("ResetTimes",Get("Large")==1?2:0), Forecast=Get("Forecast");
 public static int StackRows=Math.Clamp(Get("StackRows",2),1,3);
 public static int WidthLimit=Get("WidthLimit");
 public static void ReadSettings(){
  StackRows=Math.Clamp(Get("StackRows",2),1,3);
  WidthLimit=Get("WidthLimit");
  Mask=Get("Providers",1)&63;
  Style=Get("Taskbar");
  Weekly=Get("TaskbarWeekly");
  Forecast=Get("Forecast");
 }
 public static string Prediction;
 public static string Folder=Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA")??Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UsageMeter");
 public static string Icon(int i)=>Path.Combine(AppContext.BaseDirectory,"Assets",Names[i]+".png");
 public static IEnumerable<int> Active=>Enumerable.Range(0,Names.Length).Where(i=>((Preview switch{0=>Mask,8=>3,10=>63,_=>1})&(1<<i))!=0);

 static Limit Parse(J j,string key,string title,bool cli=false){
  if(!j.TryGetProperty(key,out var w)||w.ValueKind!=JsonValueKind.Object)return null;
  if(!cli && w.TryGetProperty("windowDurationMins",out var duration)&&duration.TryGetInt32(out int mins))
    title=mins==10080?"Weekly":mins%60==0?$"{mins/60}-hour":$"{mins} min";
  return new(title,Math.Clamp(100-(int)Math.Round(w.GetProperty(cli?"used_percentage":"usedPercent").GetDouble()),0,100),w.TryGetProperty(cli?"resets_at":"resetsAt",out var t)&&t.ValueKind==JsonValueKind.Number?t.GetInt64():0);
 }
 static async Task<Reading> Codex(){
  string npm=Path.Combine(Environment.GetEnvironmentVariable("APPDATA")??Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"npm\node_modules\@openai\codex");
  string exe=Environment.GetEnvironmentVariable("METER_CODEX")??(Directory.Exists(npm)?Directory.EnumerateFiles(npm,"codex.exe",SearchOption.AllDirectories).FirstOrDefault():null)??"codex.exe";
  using var p=Process.Start(new ProcessStartInfo(exe,"app-server"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Environment.GetEnvironmentVariable("USERPROFILE")??Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)});
  using var timeout=new CancellationTokenSource(18000);
  try{
   p.BeginErrorReadLine();
   p.StandardInput.WriteLine("""{"id":1,"method":"initialize","params":{"clientInfo":{"name":"meter","version":"1"}}}""");
   while(await p.StandardOutput.ReadLineAsync(timeout.Token) is string line){
    using var doc=JsonDocument.Parse(line);
    var root=doc.RootElement;
    if(!root.TryGetProperty("id",out var id)||id.ValueKind!=JsonValueKind.Number)continue;
    if(root.TryGetProperty("error",out _))break;
    if(id.GetInt32()==1){
     p.StandardInput.WriteLine("""{"method":"initialized"}""");
     p.StandardInput.WriteLine("""{"id":2,"method":"account/rateLimits/read","params":null}""");
    }else if(id.GetInt32()==2){
     var r=root.GetProperty("result").GetProperty("rateLimits");
     var a=Parse(r,"primary","Current");var b=Parse(r,"secondary","Weekly");
     if(a==null&&b==null)break;
     int? bank=root.GetProperty("result").TryGetProperty("rateLimitResetCredits",out var summary)&&summary.ValueKind==JsonValueKind.Object&&summary.GetProperty("availableCount").TryGetInt32(out int count)?count:null;
     return new(a,b,Bank:bank,State:"Updated "+DateTime.Now.ToString("HH:mm"));
    }
   }
   return new(State:"Sign in with ChatGPT in Codex");
  }finally{if(!p.HasExited)p.Kill();}
 }
 public static async Task Refresh(int i){
  try{
   if(i==0)Live[i]=await Codex();
   if(i==1){
    string path=Path.Combine(Folder,"claude.json");
    using var doc=JsonDocument.Parse(await File.ReadAllTextAsync(path));
    var r=doc.RootElement;
    Live[i]=new(Parse(r,"five_hour","5-hour",true),Parse(r,"seven_day","Weekly",true),State:"Claude Code "+File.GetLastWriteTime(path).ToString("g"));
   }
  }catch{Live[i]=new(State:i==0?"Check Codex CLI sign-in":"Connect Claude Code status line");}
 }
 public static async Task Predict(){
  try{
   using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(10)};
   using var doc=JsonDocument.Parse(await http.GetStringAsync("https://codex-reset.com/api/forecast"));
   var p=doc.RootElement.GetProperty("probabilities");
   Prediction=$"Odds: 24h: {p.GetProperty("rounded_24h")}%, 48h: {p.GetProperty("rounded_48h")}%";
  }catch{Prediction="Forecast unavailable";}
 }
}




