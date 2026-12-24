using System.Diagnostics;
using System.Text.Json;
using System.Globalization;
using static wtf.pana.usage.Data;
using J=System.Text.Json.JsonElement;

namespace wtf.pana.usage;


static class Providers {
 static string Field(J obj,string name)=>obj.TryGetProperty(name,out var v)?v.ToString():"";
 static long Reset(J obj,string name){
  var value=Field(obj,name);
  if(long.TryParse(value,out var n))return n>100000000000?n/1000:n;
  return DateTimeOffset.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var stamp)?Math.Max(0,stamp.ToUnixTimeSeconds()):0;
 }
 static Limit Window(string label,double left,long reset)=>new(label,(int)Math.Round(Math.Clamp(left,0,100)),reset);
 static Reading Pack(IEnumerable<Limit> data,string state,int? bank=null){
  var rows=data.ToArray();
  if(rows.Length==0)return null;
  return new(rows[0],rows.ElementAtOrDefault(1),state,bank,rows.Skip(2).ToArray());
 }
 static async Task<J> Cli(string name,string arguments){
  var paths=(Environment.GetEnvironmentVariable("PATH")??"").Split(';').Where(Path.IsPathFullyQualified);
  var exe=Environment.GetEnvironmentVariable("METER_"+name.ToUpperInvariant());
  if(string.IsNullOrWhiteSpace(exe))exe=paths.Select(d=>Path.Combine(d,name+".exe")).FirstOrDefault(File.Exists);
  if(exe==null&&name=="opencode")exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"npm\node_modules\@opencode\cli\bin\opencode.exe");
  if(exe==null&&name=="t3")exe=paths.Select(d=>Path.Combine(d,"t3.cmd")).FirstOrDefault(File.Exists);
  if(string.IsNullOrWhiteSpace(exe)||!Path.IsPathFullyQualified(exe)||!File.Exists(exe))throw new FileNotFoundException();
  if(name=="t3"&&exe.EndsWith(".cmd",StringComparison.OrdinalIgnoreCase)){
   if(exe.IndexOfAny(['%', '"', '\r', '\n'])>=0)throw new IOException();
   arguments="/d /v:off /s /c \"\""+exe+"\" usage limits\"";
   exe=Path.Combine(Environment.SystemDirectory,"cmd.exe");
  }
  using var p=Process.Start(new ProcessStartInfo(exe,arguments){
   UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
   StandardOutputEncoding=System.Text.Encoding.UTF8,WorkingDirectory=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
  });
  using var timeout=new CancellationTokenSource(25000);
  try{
   p.StandardInput.Close();
   p.BeginErrorReadLine();
   using var result=await JsonDocument.ParseAsync(p.StandardOutput.BaseStream,cancellationToken:timeout.Token);
   await p.WaitForExitAsync(timeout.Token);
   if(p.ExitCode!=0)throw new IOException();
   return result.RootElement.Clone();
  }finally{if(!p.HasExited)p.Kill(true);}
 }
 internal static Reading FromT3(J report,int i){
  string[] drivers=i switch{
   1=>["claude","claude-code"],2=>["opencode","opencode-go"],3=>["cursor","grok","grok-build"],4=>["muse","muse-code"],5=>["antigravity"],_=>[]
  };
  foreach(var account in report.GetProperty("accounts").EnumerateArray()){
   if(!drivers.Contains(Field(account,"driver"),StringComparer.OrdinalIgnoreCase))continue;
   var limits=account.GetProperty("limits");
   List<Limit> rows=[];
   foreach(var w in limits.GetProperty("windows").EnumerateArray()){
    if(!w.TryGetProperty("remainingPercent",out var pct)||pct.ValueKind!=JsonValueKind.Number)continue;
    var label=Field(w,"label");
    if(label=="Session"&&Field(w,"windowDurationMins")=="300")label="5-hour";
    rows.Add(Window(label,pct.GetDouble(),Reset(w,"resetsAt")));
   }
   int? bank=limits.TryGetProperty("resetCredits",out var credits)&&credits.ValueKind==JsonValueKind.Object?credits.GetProperty("availableCount").GetInt32():null;
   var stamp=Reset(limits,"checkedAt");
   var r=Pack(rows,"T3 cache"+(stamp>0?" "+DateTimeOffset.FromUnixTimeSeconds(stamp).LocalDateTime.ToString("g"):""),bank);
   if(r!=null)return r;
  }
  return null;
 }
 internal static Reading FromT3Cache(){
  var home=Environment.GetEnvironmentVariable("T3CODE_HOME");
  if(string.IsNullOrWhiteSpace(home))home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".t3");
  var path=Path.Combine(home,"caches","claudeAgent.json");
  if(!File.Exists(path))return null;
  using var doc=JsonDocument.Parse(File.ReadAllText(path));
  var limits=doc.RootElement.GetProperty("usageLimits");
  List<Limit> rows=[];
  foreach(var w in limits.GetProperty("windows").EnumerateArray()){
   if(!w.TryGetProperty("usedPercent",out var used)||used.ValueKind!=JsonValueKind.Number)continue;
   var label=Field(w,"label");
   if(label=="Session"&&Field(w,"windowDurationMins")=="300")label="5-hour";
   rows.Add(Window(label,100-used.GetDouble(),Reset(w,"resetsAt")));
  }
  var stamp=Reset(limits,"checkedAt");
  return Pack(rows,"T3 cache"+(stamp>0?" "+DateTimeOffset.FromUnixTimeSeconds(stamp).LocalDateTime.ToString("g"):""));
 }
 internal static Reading OpenCode(J report){
  var data=report.GetProperty("data");
  if(data.ValueKind!=JsonValueKind.Object)return null;
  List<Limit> rows=[];
  if(data.TryGetProperty("go",out var go)&&go.ValueKind==JsonValueKind.Object)
   foreach(var (key,label) in new[]{("rolling","5-hour"),("weekly","Weekly"),("monthly","Monthly")}){
    if(go.TryGetProperty(key,out var w))rows.Add(Window(label,Field(w,"limited")=="True"?0:100-w.GetProperty("percent").GetDouble(),Reset(w,"resetsAt")));
   }
  if(data.TryGetProperty("budgets",out var budgets))foreach(var b in budgets.EnumerateArray()){
   var limit=b.GetProperty("limit").GetDouble();
   if(limit<=0)continue;
   if(Field(b,"per")=="model"&&b.TryGetProperty("models",out var models)&&models.GetArrayLength()>0&&models.EnumerateArray().All(m=>m.TryGetProperty("spent",out _))){
    foreach(var model in models.EnumerateArray())rows.Add(Window(Field(model,"name"),100-100*model.GetProperty("spent").GetDouble()/limit,Reset(b,"resetsAt")));
   }else rows.Add(Window("Budget",100-100*b.GetProperty("spent").GetDouble()/limit,Reset(b,"resetsAt")));
  }
  return Pack(rows,"OpenCode "+DateTime.Now.ToString("HH:mm"));
 }
 internal static Reading Agy(J report){
  if(Field(report,"status")!="SUCCESS")return null;
  List<Limit> rows=[];
  foreach(var g in report.GetProperty("command").GetProperty("data").GetProperty("groups").EnumerateArray()){
   if(!g.TryGetProperty("buckets",out var buckets))continue;
   var group=Field(g,"name").Replace(" models","",StringComparison.OrdinalIgnoreCase);
   foreach(var b in buckets.EnumerateArray()){
    if(!b.TryGetProperty("remaining_fraction",out var f))continue;
    var label=Field(b,"window") switch{"5h"=>"5-hour","weekly"=>"Weekly",_=>Field(b,"name")};
    rows.Add(Window((group+" "+label).Trim(),100*f.GetDouble(),Reset(b,"reset_time")));
   }
  }
  return Pack(rows,"Antigravity "+DateTime.Now.ToString("HH:mm"));
 }
 static async Task<Reading> ReadOne(int i,Lazy<Task<J>> t3){
  if(i==0){await Refresh(0);return Live[0];}
  if(i==1){
   await Refresh(1);
   if(Live[1].Main!=null)return Live[1];
  }
  if(i==2||i==5){
   try{
    var direct=i==2?OpenCode(await Cli("opencode","api GET /api/experimental/usage/limits --standalone")):Agy(await Cli("agy","usage --json"));
    if(direct!=null)return direct;
   }catch{}
  }
  try{
   var result=FromT3(await t3.Value,i);
   if(result!=null)return result;
  }catch{}
  if(i==1){
   try{
    var cached=FromT3Cache();
    if(cached!=null)return cached;
   }catch{}
  }
  return new(State:i switch{1=>"Connect Claude Code or T3",2=>"No OpenCode quota reported",3=>"Connect Grok Build in T3",4=>"Run Muse Code in T3",_=>"Sign in with Antigravity or T3"});
 }
 public static async Task Read(){
  using var output=new StreamWriter(Console.OpenStandardOutput(),new System.Text.UTF8Encoding(false)){AutoFlush=true};
  var t3=new Lazy<Task<J>>(()=>Cli("t3","usage limits"));
  void Emit(int index)=>output.WriteLine(new Snapshot(index.ToString(),0,0,0,0,1,Live,Prediction).Encode());
  var tasks=Active.Select(async i=>(i,result:await ReadOne(i,t3))).ToList();
  var prediction=Forecast==1&&(Mask&1)!=0?Predict():null;
  while(tasks.Count!=0){
   var task=await Task.WhenAny(tasks);
   tasks.Remove(task);
   var (i,r)=await task;
   Live[i]=r;
   Emit(i);
  }
  if(prediction!=null){await prediction;Emit(-1);}
 }
}
