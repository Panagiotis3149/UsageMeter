using Microsoft.UI.Composition.SystemBackdrops;
using WinRT;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Windowing;
using Microsoft.UI.Dispatching;
using System.Runtime.InteropServices;
using Windows.Graphics;
using static wtf.pana.usage.Data;
using static Microsoft.UI.Colors;
using Window=Microsoft.UI.Xaml.Window;

namespace wtf.pana.usage;
public sealed partial class MeterApp:Application {
 Window uninstall;
 public MeterApp(){
  UnhandledException+=(_,e)=>Program.Log(e.Exception.ToString());
  
  InitializeComponent();
 }
 protected override void OnLaunched(LaunchActivatedEventArgs args){
  SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
  
  try{if(Environment.GetCommandLineArgs().Contains("--uninstall")){uninstall=new UninstallWindow();uninstall.Activate();}else Program.Start();}catch(Exception e){Program.Log(e.ToString());throw;}
 }
}
static class Program {
 public static void Log(string text){try{Directory.CreateDirectory(Folder);File.AppendAllText(Path.Combine(Folder,"meter.log"),text+Environment.NewLine);}catch{}}
 [DllImport("user32")] static extern bool SetForegroundWindow(nint hwnd);
 [DllImport("user32")] static extern nint GetForegroundWindow();
 [DllImport("user32")] static extern int SetWindowRgn(nint hwnd,nint region,bool redraw);
 static DesktopAcrylicController acrylic;
 static SystemBackdropConfiguration config;
 [DllImport("user32")] static extern int GetWindowLongW(nint h,int index);
 [DllImport("user32")] static extern int SetWindowLongW(nint h,int index,int value);
 [DllImport("user32")] static extern int GetSystemMetrics(int index);

 static Window window;
 static System.Threading.Timer timer;
 static bool prewarming;
 static bool showing,tip,settings;
 static long lastClose,activity;
 static StackPanel body;
 static Windows.UI.ViewManagement.UISettings colors;
 static Windows.UI.Color accent,fill,tint;
 static SolidColorBrush meterBrush=>new(fill);
 const int Gap=8;
 static void UpdateAccent(){
  accent=colors.GetColorValue(Windows.UI.ViewManagement.UIColorType.Accent);
  fill=colors.GetColorValue(Windows.UI.ViewManagement.UIColorType.AccentLight3);
  Strip.Accent=0xff000000u|((uint)fill.R<<16)|((uint)fill.G<<8)|fill.B;
  tint=Windows.UI.Color.FromArgb(255,(byte)(13+accent.R*.32),(byte)(15+accent.G*.32),(byte)(19+accent.B*.32));
  if(acrylic!=null){
   acrylic.TintColor=tint;
   acrylic.TintOpacity=.36f;
   acrylic.LuminosityOpacity=.32f;
   acrylic.FallbackColor=tint;
  }
 }
 static SolidColorBrush muted=>new(Windows.UI.Color.FromArgb(255,227,231,239));
 [STAThread] static void Main(){
  if(Environment.GetCommandLineArgs().Contains("--read")){
   Providers.Read().GetAwaiter().GetResult();
   return;
  }
  var args=Environment.GetCommandLineArgs();
  if(!args.Contains("--panel")&&!args.Contains("--uninstall"))return;
  WinRT.ComWrappersSupport.InitializeComWrappers();
  
  Application.Start(_=>{try{new wtf.pana.usage.MeterApp();}catch(Exception e){Log(e.ToString());throw;}});
 }
 public static void Start(){
  colors=new();
  UpdateAccent();
  var queue=DispatcherQueue.GetForCurrentThread();
  colors.ColorValuesChanged+=(_,_)=>queue.TryEnqueue(()=>{
   UpdateAccent();
   if(showing&&!settings)Render();
  });
  activity=Environment.TickCount64;
  watch=queue.CreateTimer();
  watch.Interval=TimeSpan.FromMilliseconds(200);
  watch.Tick+=(_,_)=>Watch();
  watch.Start();
  timer=new System.Threading.Timer(_=>queue.TryEnqueue(()=>{
   if(!showing&&!tip&&Environment.TickCount64-activity>(prewarming?2000:10000))Environment.Exit(0);
  }),null,500,500);
  Task.Run(()=>{
   using var reader=new StreamReader(Console.OpenStandardInput(),System.Text.Encoding.UTF8);
   while(reader.ReadLine() is string line){
    var state=Snapshot.Decode(line);
    queue.TryEnqueue(()=>Receive(state));
   }
   Environment.Exit(0);
  });
 }
 static readonly StreamWriter output=new(Console.OpenStandardOutput(),new System.Text.UTF8Encoding(false)){AutoFlush=true};
 static void Send(string action="change")=>output.WriteLine(action+" "+Preview);
 static void Poll()=>Send("refresh");
 static void Receive(Snapshot state){
  var command=state.Action;
  Strip.Bounds=new Strip.Rect{r=state.X,t=state.Y,b=state.Y+state.Height};
  Strip.Scale=state.Scale;
  Live=state.Live;
  Prediction=state.Prediction;
  if(command!="update")activity=Environment.TickCount64;
  if(command=="warm"&&window==null)prewarming=true;
  if(command=="open"||command=="settings"||int.TryParse(command,out _))prewarming=false;
  if(command=="update"){
   if((showing||tip)&&!settings)Render();
   return;
  }
  if(command=="leave"){left=true;return;}
  if(Preview!=state.Preview)SetPreview(state.Preview);
  if(command=="warm"){
   if(window==null){Ensure();Render();}
  }else if(command=="open"||command=="settings")Toggle(command=="settings");
  else if(int.TryParse(command,out var i))Tip(i);
 }
 static void Ensure(){
  if(window!=null)return;
  window=new Window{Title="Usage Meter"};
  
  var app=window.AppWindow;
  app.IsShownInSwitchers=false;
  var presenter=OverlappedPresenter.Create();
  app.SetPresenter(presenter);
  presenter.IsResizable=false;
  presenter.IsMaximizable=false;
  presenter.IsMinimizable=false;
  presenter.SetBorderAndTitleBar(false,false);
  presenter.IsAlwaysOnTop=true;
  var hw=WinRT.Interop.WindowNative.GetWindowHandle(window);
  SetWindowLongW(hw,-16,GetWindowLongW(hw,-16)&~0x00c40000);
  SetWindowLongW(hw,-20,GetWindowLongW(hw,-20)&~0x20301);
  try{
   if(DesktopAcrylicController.IsSupported()){
    config=new SystemBackdropConfiguration{IsInputActive=true,Theme=SystemBackdropTheme.Dark};
    acrylic=new DesktopAcrylicController();
    acrylic.SetSystemBackdropConfiguration(config);
    UpdateAccent();
    if(!acrylic.AddSystemBackdropTarget(window.As<Microsoft.UI.Composition.ICompositionSupportsSystemBackdrop>()))throw new InvalidOperationException("Acrylic unavailable");
   }
  }catch(Exception e){Log(e.ToString());window.SystemBackdrop=new DesktopAcrylicBackdrop();}
  window.Activated+=(_,e)=>{
   if(showing&&e.WindowActivationState==WindowActivationState.Deactivated)Hide();
  };
  window.Closed+=(_,e)=>{e.Handled=true;Hide();};
 }
 static void Hide(){
  if(showing)lastClose=Environment.TickCount64;
  activity=Environment.TickCount64;
  showing=tip=false;
  Corners.Hide();
  window?.AppWindow.Hide();
 }
 public static void HideTip(){if(tip)Hide();}
 public static void Toggle(bool edit){
  try{Open(edit);}catch(Exception e){Log(e.ToString());Hide();}
 }
 static void Open(bool edit){
  if(showing){Hide();return;}
  if(Environment.TickCount64-lastClose<200)return;
  Ensure();
  settings=edit||Mask==0;
  showing=true;tip=false;
  Render();
  window.Activate();
  SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(window));

 }
 static TextBlock Text(string text,double size=13,bool quiet=false)=>new(){Text=text,FontSize=size,Foreground=quiet?muted:new SolidColorBrush(White),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
 static StackPanel Row(double gap=8)=>new(){Orientation=Orientation.Horizontal,Spacing=gap,VerticalAlignment=VerticalAlignment.Center};
 static Grid Pair(FrameworkElement a,FrameworkElement b){
  Grid g=new();
  b.HorizontalAlignment=HorizontalAlignment.Right;a.HorizontalAlignment=HorizontalAlignment.Left;
  g.Children.Add(a);g.Children.Add(b);return g;
 }
 static Image Logo(int i)=>new(){Width=21,Height=21,Source=new BitmapImage(new Uri(Icon(i)))};
 static Button Button(string name,Action action,bool plain=false){
  Button b=new(){Content=name,Padding=new Thickness(12,0,12,0),Height=32,VerticalContentAlignment=VerticalAlignment.Center,CornerRadius=new CornerRadius(6),FontSize=13};
  if(plain){b.Background=new SolidColorBrush(Transparent);b.BorderThickness=new Thickness(0);}
  b.Click+=(_,_)=>action();return b;
 }
 static Button Glyph(string glyph,string label,Action action){
  var b=Button("",action,true);b.Content=new FontIcon{Glyph=glyph,FontSize=14};b.Width=32;b.Height=32;b.Padding=new Thickness(0);
  ToolTipService.SetToolTip(b,label);Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(b,label);return b;
 }
 static void Show(int width,bool focus){
  var root=new Border{Child=body,RequestedTheme=ElementTheme.Dark,Padding=new Thickness(0,12,0,12),Background=new SolidColorBrush(Windows.UI.Color.FromArgb(146,tint.R,tint.G,tint.B))};
  root.KeyDown+=(_,e)=>{if(e.Key==Windows.System.VirtualKey.Escape)Hide();};
  var panel=body;
  panel.VerticalAlignment=VerticalAlignment.Top;panel.Margin=new Thickness(12,0,12,0);
  var scroll=new ScrollViewer{HorizontalScrollMode=ScrollMode.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  root.Child=null;
  scroll.Content=panel;
  root.Child=scroll;
  void Fit(){
   if(window.Content!=root||(!showing&&!tip))return;
   panel.Measure(new Windows.Foundation.Size(width-6,double.PositiveInfinity));
   var b=Strip.Bounds;
   double scale=root.XamlRoot?.RasterizationScale??Strip.Scale;
   int bottom=Math.Min(b.t,GetSystemMetrics(1)-(b.b-b.t))-9;
   int w=(int)Math.Ceiling(width*scale);
   int h=Math.Min(bottom-10,(int)Math.Ceiling((panel.DesiredSize.Height+24)*scale)+8);
   if(w<=0||h<=0)return;
   int edge=b.r+2;
   window.AppWindow.MoveAndResize(new RectInt32(Math.Max(0,edge-w),bottom-h,w,h));
   
   var owner=WinRT.Interop.WindowNative.GetWindowHandle(window);
   SetWindowRgn(owner,Corners.Make(owner,w,h,scale,tint.R,tint.G,tint.B),true);
  }
  root.Loaded+=(_,_)=>root.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low,()=>Fit());
  panel.SizeChanged+=(_,e)=>{if(Math.Abs(e.NewSize.Height-e.PreviousSize.Height)>.5)root.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low,()=>Fit());};
  window.Content=root;
  Fit();
  if(!focus)window.AppWindow.Show(false);
  if(new Windows.UI.ViewManagement.UISettings().AnimationsEnabled){
   var v=ElementCompositionPreview.GetElementVisual(body);
   var a=v.Compositor.CreateScalarKeyFrameAnimation();
   a.InsertKeyFrame(0,.68f);a.InsertKeyFrame(1,1);a.Duration=TimeSpan.FromMilliseconds(125);
   v.StartAnimation("Opacity",a);
  }
 }
 public static void Tip(int i){
  try{Hover(i);}catch(Exception e){Log(e.ToString());Hide();}
 }
 static void Hover(int i){
  if(showing)return;
  Ensure();tip=true;away=0;left=false;
  settings=Mask==0;
  Render();
 }
 [DllImport("user32")] static extern bool GetWindowRect(nint window,out Strip.Rect rect);
 [DllImport("user32")] static extern bool GetCursorPos(out long point);
 static bool left;
 static int away;
 static DispatcherQueueTimer watch;
 static void Watch(){
  if(!tip||!left){away=0;return;}
  GetCursorPos(out long point);
  GetWindowRect(WinRT.Interop.WindowNative.GetWindowHandle(window),out var r);
  int x=(int)point,y=(int)(point>>32);
  bool over=x>=r.l-16&&x<r.r+16&&y>=r.t-16&&y<r.b+16;
  away=over?0:away+1;
  if(away>=3)Hide();
 }
 static void Pin(){
  if(!tip)return;
  tip=false;showing=true;
  window.Activate();
  SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(window));
 }
 static StackPanel Dots(int count){
  StackPanel lines=new(){Spacing=3,HorizontalAlignment=HorizontalAlignment.Center};
  for(int n=0;n<count;n+=5){
   var line=Row(4);
   line.HorizontalAlignment=HorizontalAlignment.Center;
   for(int k=n;k<Math.Min(count,n+5);k++)
    line.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse{Width=8,Height=8,Fill=new SolidColorBrush(Windows.UI.Color.FromArgb(255,255,211,79))});
   lines.Children.Add(line);
  }
  Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(lines,count==1?"1 banked reset":$"{count} banked resets");
  return lines;
 }
 static void Render(){
  body=new(){Spacing=Gap};
  bool footer=Preview!=0||(Forecast==1&&(Mask&1)!=0);
  bool wordy=Active.Any(i=>Rows[i].Main==null||Rows[i].Windows().Any(l=>l.Label.Length>8));
  int width=settings?376:Detail==1?(footer||wordy||!Active.Any()?272:210):Resets==2?326:306;
  var actions=Row(Gap);actions.Height=32;
  if(settings){
   actions.Children.Add(Button("Quit",()=>{Send("quit");Environment.Exit(0);},true));
   actions.Children.Add(Button("Done",()=>{settings=false;Render();Poll();}));
  }else{
   actions.Children.Add(Glyph("\uE72C","Refresh",Poll));
   actions.Children.Add(Glyph("\uE713","Settings",()=>{Pin();settings=true;Render();}));
  }
  var heading=Text(settings?"Settings":"Remaining",17);
  heading.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
  if(settings||!Active.Any())body.Children.Add(Pair(heading,actions));
  if(settings){
   body.Children.Add(Text("Integrations",13,true));
   for(int j=0;j<Names.Length;j+=2){
    var line=Row();
    for(int k=j;k<j+2;k++){
     int i=k;
     var row=Row();row.Children.Add(Logo(i));row.Children.Add(Text(Names[i]));
     var check=new CheckBox{Content=row,IsChecked=(Mask&(1<<i))!=0,Width=158,Height=36};
     check.Click+=(_,_)=>{Mask^=1<<i;Key.SetValue("Providers",Mask);Send();};
     line.Children.Add(check);
    }
    body.Children.Add(line);
   }
   void Choice(string label,string key,int index,string[] values,Action<int> change){
    ComboBox box=new(){Width=148,Height=32,CornerRadius=new CornerRadius(7)};
    foreach(var item in values)box.Items.Add(item);
    box.SelectedIndex=index;
    box.SelectionChanged+=(_,_)=>{if(box.SelectedIndex<0)return;change(box.SelectedIndex);if(key!="Preview")Key.SetValue(key,box.SelectedIndex);Send();};
    body.Children.Add(Pair(Text(label,14),box));
   }
   Choice("Sample data","Preview",Preview,Samples.Labels,SetPreview);
   Choice("Taskbar style","Taskbar",Data.Style,["Bar","Percent","Dots"],v=>Data.Style=v);
   Choice("Taskbar weekly","TaskbarWeekly",Data.Weekly,["Dot","Full"],v=>Data.Weekly=v);
   var choices=Row(4);
   var buttons=new Microsoft.UI.Xaml.Controls.Primitives.ToggleButton[3];
   for(int index=0;index<buttons.Length;index++){
    int count=index+1;
    var button=new Microsoft.UI.Xaml.Controls.Primitives.ToggleButton{
     Content=count.ToString(),IsChecked=StackRows==count,Width=46,Height=32,Padding=new Thickness(0),CornerRadius=new CornerRadius(6)
    };
    Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button,$"{count} taskbar rows");
    button.Click+=(_,_)=>{
     StackRows=count;
     for(int j=0;j<buttons.Length;j++)buttons[j].IsChecked=j+1==count;
     Key.SetValue("StackRows",count);
     Send();
    };
    buttons[index]=button;
    choices.Children.Add(button);
   }
   body.Children.Add(Pair(Text("Bars per column",14),choices));
   var limitBox=new NumberBox{
    Width=150,Minimum=48,Maximum=2048,SmallChange=1,LargeChange=10,
    SpinButtonPlacementMode=NumberBoxSpinButtonPlacementMode.Compact,
    PlaceholderText="Auto",Value=WidthLimit>0?WidthLimit:double.NaN
   };
   Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(limitBox,"Maximum width in pixels");
   ToolTipService.SetToolTip(limitBox,"48 to 2048 pixels. Clear the field to fit the free space.");
   limitBox.ValueChanged+=(_,e)=>{
    int pixels=double.IsNaN(e.NewValue)?0:Math.Clamp((int)Math.Round(e.NewValue),48,2048);
    if(pixels>0&&pixels!=e.NewValue)limitBox.Value=pixels;
    if(WidthLimit==pixels)return;
    WidthLimit=pixels;
    Key.SetValue("WidthLimit",pixels);
    Send();
   };
   body.Children.Add(Pair(Text("Max width (px)",14),limitBox));
   Choice("Popup style","Details",Detail,["Both","Percent","Bar"],v=>Detail=v);
   Choice("Reset times","ResetTimes",Resets,["None","Compact","Expanded"],v=>Resets=v);
   Choice("Extra reset forecast","Forecast",Forecast,["Off","On"],v=>Forecast=v);
   body.Children.Add(Button("Connection instructions",()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"Connections.txt")){UseShellExecute=true}),true));
  }else{
   if(Mask==0&&Preview==0)body.Children.Add(Text("Choose an integration in Settings."));
   foreach(int i in Active){
    var r=Rows[i];
    var group=new Grid();
    group.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(24+Gap)});
    group.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});

    var logo=Logo(i);
    logo.Width=logo.Height=24;
    logo.HorizontalAlignment=HorizontalAlignment.Left;
    logo.VerticalAlignment=VerticalAlignment.Center;
    logo.Margin=new Thickness(-2,0,0,0);
    Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(logo,Names[i]);
    ToolTipService.SetToolTip(logo,Names[i]+"\n"+r.State);
    group.Children.Add(logo);

    var lines=new StackPanel{Spacing=4,VerticalAlignment=VerticalAlignment.Center,Width=width-62};
    Grid.SetColumn(lines,1);
    if(r.Main==null)lines.Children.Add(Text(r.State,13,true));
    foreach(var l in r.Windows()){
     if(l==null)continue;
     var value=Row(Gap);
     if(Detail!=1){
      double length=(Resets==2?172:152)+(Detail==2?32+Gap:0);
      var track=new Grid{Width=length,Height=11,CornerRadius=new CornerRadius(5.5),Background=new SolidColorBrush(Windows.UI.Color.FromArgb(40,255,255,255)),VerticalAlignment=VerticalAlignment.Center};
      track.Children.Add(new Border{CornerRadius=new CornerRadius(5.5),Width=l.Left<=0?0:11+(length-11)*l.Left/100,HorizontalAlignment=HorizontalAlignment.Left,Background=l.Left<20?new SolidColorBrush(Salmon):meterBrush});
      value.Children.Add(track);
     }
     var number=Text(l.Left+"%",12);number.Width=32;number.TextAlignment=TextAlignment.Right;
     if(Detail!=2)value.Children.Add(number);
     var label=Text(l.Label,12);label.MaxWidth=Detail==1?width-102:48;
     var limit=Pair(label,value);
     limit.MinHeight=Resets==1?16:20;
     ToolTipService.SetToolTip(limit,l.Label+" remaining. "+(l.Reset>0?"Resets: "+l.Time:l.Time)+".");
     lines.Children.Add(limit);
     if(Resets==1&&l.Remaining!=""){
      var left=Text(l.Remaining,10.5,true);left.Margin=new Thickness(0,-6,0,1);
      lines.Children.Add(left);
     }
     if(Resets==2){
      var full=Text(l.Reset>0?"Resets: "+l.Time:l.Time,11,true);full.Margin=new Thickness(0,-6,0,1);
      lines.Children.Add(full);
     }
    }
    if(r.Bank is >0){
     var dots=Dots(r.Bank.Value);
     dots.HorizontalAlignment=HorizontalAlignment.Left;
     dots.Margin=new Thickness(0,0,0,4);
     lines.Children.Add(dots);
     
    }
    if(Resets!=0)group.Margin=new Thickness(0,0,0,2);
    group.Children.Add(lines);
    body.Children.Add(group);

   }
   if(Active.Any()){
    if(Preview!=0){
     actions.Children.Clear();
     actions.Children.Add(Glyph("\uE76C","Next sample",()=>{SetPreview(Preview%(Samples.Labels.Length-1)+1);Send();Render();}));
     actions.Children.Add(Glyph("\uE713","Settings",()=>{Pin();settings=true;Render();}));
     body.Children.Add(Pair(Text("Preview "+Samples.Labels[Preview],12,true),actions));
    }else if(Forecast==1&&(Mask&1)!=0){
     var forecast=Text(Prediction??"Checking forecast…",12,true);
     forecast.Margin=new Thickness(24+Gap,0,0,0);
     forecast.MaxWidth=width-125;
     actions.Margin=new Thickness(0,0,-9,0);
     ToolTipService.SetToolTip(forecast,"Extra reset odds from codex-reset.com");
     var odds=Pair(forecast,actions);
     if(Resets!=0)odds.Margin=new Thickness(0,-6,0,0);
     body.Children.Add(odds);
    }else{
     actions.HorizontalAlignment=HorizontalAlignment.Right;
     actions.Margin=new Thickness(0,0,-9,0);
     body.Children.Add(actions);
    }
   }
  }
  Show(width,!tip);
 }
}



