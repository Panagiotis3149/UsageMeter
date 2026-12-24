using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using wtf.pana.usage;
using static wtf.pana.usage.Data;

[assembly:System.Runtime.Versioning.SupportedOSPlatform("windows")]
static class Program {
 [DllImport("user32")] static extern nint SetTimer(nint window,nuint id,uint ms,nint callback);
 [DllImport("user32")] static extern unsafe int GetMessageW(byte* message,nint window,uint min,uint max);
 [DllImport("user32")] static extern unsafe nint DispatchMessageW(byte* message);
 [DllImport("user32")] static extern bool AllowSetForegroundWindow(int pid);
 [DllImport("user32")] static extern bool PostThreadMessageW(uint thread,uint message,nuint w,nint l);
 [DllImport("kernel32")] static extern uint GetCurrentThreadId();
 static readonly ConcurrentQueue<Action> pending=new();
 static uint thread;
 static Process panel;
 static bool near,busy,refreshAgain;
 static int previousY=int.MaxValue;
 static long lastPoll,lastColor;
 static int palette;
 static void Post(Action action){
  pending.Enqueue(action);
  PostThreadMessageW(thread,0x8001,0,0);
 }
 static unsafe void Main(string[] args){
  using var single=new Mutex(true,@"Local\UsageMeter",out bool first);
  if(!first)return;
  if(args.Contains("--demo"))SetPreview(8);
  thread=GetCurrentThreadId();
  ReadColor();
  Strip.Init();
  var timer=SetTimer(0,0,60,0);
  Poll();
  byte* msg=stackalloc byte[48];
  while(GetMessageW(msg,0,0,0)>0){
   var code=*(uint*)(msg+8);
   if(code==0x8001){
    while(pending.TryDequeue(out var action))action();
   }else if(code==0x113&&*(nuint*)(msg+16)==(nuint)timer){
    Strip.Tick(Environment.TickCount64-lastColor>5000&&ReadColor());
    if(Environment.TickCount64-lastPoll>120000)Poll();
   }else DispatchMessageW(msg);
  }
  Strip.Close();
 }
 static bool ReadColor(){
  lastColor=Environment.TickCount64;
  using var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent");
  var bytes=key?.GetValue("AccentPalette") as byte[];
  int rgb=bytes is {Length:>=4}?bytes[0]<<16|bytes[1]<<8|bytes[2]:0x99ccff;
  if(rgb==palette&&Strip.Accent!=0)return false;
  palette=rgb;
  Strip.Accent=0xff000000u|(uint)rgb;
  return true;
 }
 static void Poll(){
  if(Preview!=0)return;
  if(busy){refreshAgain=true;return;}
  lastPoll=Environment.TickCount64;
  busy=true;
  Task.Run(async ()=>{
   try{
    using var reader=Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"Meter.Panel.exe"),"--read"){
     UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true
    });
    using var timeout=new CancellationTokenSource(45000);
    try{
     while(await reader.StandardOutput.ReadLineAsync(timeout.Token) is string line){
      var report=Snapshot.Decode(line);
      Post(()=>{
       int index=int.Parse(report.Action);
       if(index>=0)Live[index]=report.Live[index];
       if(report.Prediction!=null)Prediction=report.Prediction;
       Strip.Tick(true);
       Send("update",false);
      });
     }
     await reader.WaitForExitAsync(timeout.Token);
     if(reader.ExitCode!=0)throw new IOException();
    }finally{if(!reader.HasExited)reader.Kill(true);}
   }catch{
    Post(()=>{
     foreach(int i in Active)Live[i]=new(State:"Refresh failed");
     Strip.Tick(true);
     Send("update",false);
    });
   }finally{
    Post(()=>{busy=false;if(refreshAgain){refreshAgain=false;Poll();}});
   }
  });
 }
 public static void Proximity(int x,int y,int width,int height,bool hidden){
  bool within=x>=-64&&x<width+64&&y>=-160&&y<height;
  if(within&&!near&&(y>=-12||(!hidden&&y>=-48)||y>previousY+3)){
   Send("warm");
   near=true;
  }
  if(!within)near=false;
  previousY=y;
 }
 public static void Tip(int i)=>Send(i.ToString());
 public static void HideTip()=>Send("leave",false);
 public static void Toggle(bool edit){
  Send(edit?"settings":"open");
  if(!edit&&!busy&&Environment.TickCount64-lastPoll>15000)Poll();
 }
 static void StartPanel(){
  var p=Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"Meter.Panel.exe"),"--panel"){
   UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
  });
  panel=p;
  Task.Run(async ()=>{
   try{
    while(await p.StandardOutput.ReadLineAsync() is string line)Post(()=>Apply(line));
    await p.WaitForExitAsync();
   }catch(IOException){}
   finally{Post(()=>{if(panel==p)panel=null;p.Dispose();});}
  });
 }
 static void Apply(string line){
  var parts=line.Split(' ');
  if(parts[0]=="quit"){Strip.Close();Environment.Exit(0);}
  if(parts.Length!=2||!int.TryParse(parts[1],out var mode))return;
  ReadSettings();
  if(mode!=Preview)SetPreview(mode);
  Strip.Tick(true);
  if(parts[0]=="refresh")Poll();
 }
 static void Send(string action,bool launch=true){
  for(int attempt=0;attempt<2;attempt++){
   try{
    if(panel==null||panel.HasExited){
     if(!launch)return;
     StartPanel();
    }
    if(action is "open" or "settings")AllowSetForegroundWindow(panel.Id);
    var b=Strip.Bounds;
    var state=new Snapshot(action,Preview,b.r,b.t,b.b-b.t,Strip.Scale,Live,Prediction);
    panel.StandardInput.WriteLine(state.Encode());
    return;
   }catch(IOException){panel=null;}
   catch(Exception e){
    Directory.CreateDirectory(Folder);
    File.AppendAllText(Path.Combine(Folder,"meter.log"),e.Message+Environment.NewLine);
    return;
   }
  }
 }
}

