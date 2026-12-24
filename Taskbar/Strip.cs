using System.Runtime.InteropServices;
using static wtf.pana.usage.Data;

namespace wtf.pana.usage;

unsafe static class Strip {
 const string U="user32",G="gdiplus",D="gdi32";
 [StructLayout(LayoutKind.Sequential)] public struct Rect { public int l,t,r,b; }
 [DllImport(U,CharSet=CharSet.Unicode)] static extern nint FindWindowEx(nint p,nint after,string cls,string title);
 [DllImport(U,CharSet=CharSet.Unicode)] static extern nint CreateWindowEx(int ex,string cls,string title,uint style,int x,int y,int w,int h,nint parent,nint menu,nint instance,nint arg);
 [DllImport(U)] static extern bool GetWindowRect(nint h,out Rect r);
 [DllImport(U)] static extern uint GetDpiForWindow(nint h);
 [DllImport(U)] static extern bool IsWindow(nint h);
 [DllImport(U)] static extern bool DestroyWindow(nint h);
 [DllImport(U)] static extern nint SetWindowLongPtrW(nint h,int index,nint ptr);
 [DllImport(U)] static extern nint DefWindowProcW(nint h,uint m,nint w,nint l);
 [DllImport(U)] static extern bool SetWindowPos(nint h,nint z,int x,int y,int w,int b,int flags);
 [DllImport(U)] static extern bool GetCursorPos(out long point);
 [DllImport(U)] static extern bool UpdateLayeredWindow(nint hwnd,nint dest,nint pos,long* size,nint src,long* origin,int key,int* blend,int flags);
 [DllImport(D)] static extern nint CreateCompatibleDC(nint dc);
 [DllImport(D)] static extern nint CreateDIBSection(nint dc,int* info,int usage,out nint pixels,nint section,int offset);
 [DllImport(D)] static extern nint SelectObject(nint dc,nint obj);
 [DllImport(D)] static extern bool DeleteObject(nint obj);
 [DllImport(D)] static extern bool DeleteDC(nint dc);
 [DllImport(G)] static extern int GdiplusStartup(out nint token,int* input,nint output);
 [DllImport(G,CharSet=CharSet.Unicode)] static extern int GdipLoadImageFromFile(string path,out nint img);
 [DllImport(G)] static extern int GdipCreateBitmapFromScan0(int w,int h,int stride,int format,nint pixels,out nint img);
 [DllImport(G)] static extern int GdipGetImageGraphicsContext(nint img,out nint g);
 [DllImport(G)] static extern int GdipDeleteGraphics(nint g);
 [DllImport(G)] static extern int GdipDisposeImage(nint img);
 [DllImport(G)] static extern int GdipSetSmoothingMode(nint g,int mode);
 [DllImport(G)] static extern int GdipSetInterpolationMode(nint g,int mode);
 [DllImport(G)] static extern int GdipGraphicsClear(nint g,uint color);
 [DllImport(G)] static extern int GdipDrawImageRectI(nint g,nint image,int x,int y,int w,int h);
 [DllImport(G)] static extern int GdipCreateSolidFill(uint color,out nint brush);
 [DllImport(G)] static extern int GdipDeleteBrush(nint brush);
 [DllImport(G)] static extern int GdipFillRectangleI(nint g,nint brush,int x,int y,int w,int h);
 [DllImport(G)] static extern int GdipFillEllipseI(nint g,nint brush,int x,int y,int w,int h);
 [DllImport(G,CharSet=CharSet.Unicode)] static extern int GdipCreateFontFamilyFromName(string name,nint collection,out nint family);
 [DllImport(G)] static extern int GdipCreateFont(nint family,float size,int style,int unit,out nint font);
 [DllImport(G)] static extern int GdipDeleteFont(nint font);
 [DllImport(G,CharSet=CharSet.Unicode)] static extern int GdipDrawString(nint g,string text,int len,nint font,float* box,nint fmt,nint brush);
 static nint bar,hwnd,family;
 static nint[] icons=new nint[Names.Length];
 public static Rect Bounds;
 public static double Scale=1;
 [DllImport(U)] static extern int GetSystemMetrics(int index);
 static int P(double n)=>(int)Math.Round(n*Scale);
 public static uint Accent;
 static int[] ids;
 static readonly int[] offsets=new int[Names.Length+1];
 static int RowsPerColumn=>Math.Min(ids.Length,StackRows);
 static int RowHeight,BarWidth,visible;
 static bool compact,dotsOnly,both;
 static int Gap=>compact?4:8;
 static int PillHeight=>Math.Min(RowHeight-2,P(RowsPerColumn==3?5:RowsPerColumn==2?6:8));
 static int DotSize=>compact?6:8;
 static int IconSize=>RowsPerColumn==3?11:RowsPerColumn==2?14:compact?16:20;
 static bool HasWeek(int i)=>Rows[i].Week!=null&&Rows[i].Short!=null;
 // One row can hug its text; stacked rows share a fixed step so their columns line up.
 static int TextWidth(int left)=>RowsPerColumn==3?30:RowsPerColumn==2?36:left>99?44:left>9?36:28;
 static bool Paired(int i)=>both&&Style!=2&&HasWeek(i);
 static int MainWidth(int i)=>dotsOnly?0:Rows[i].Main==null&&compact?10:Style==2?DotSize:Style==1?(Paired(i)?TextWidth(Rows[i].Short.Left)+TextWidth(Rows[i].Week.Left):TextWidth(Rows[i].Main?.Left??10)):BarWidth;
 static int Width(int i){
  if(i<0)return 88;
  if(dotsOnly)return 2*Gap+IconSize;
  return 3*Gap+IconSize+MainWidth(i)+(HasWeek(i)&&!Paired(i)?Gap+DotSize:0)+(Rows[i].Bank??0)*(DotSize+4);
 }
 static int Measure(){
  int count=0;
  for(int n=0;n<visible;n+=RowsPerColumn){
   int width=Width(ids[n]);
   for(int j=n+1;j<Math.Min(visible,n+RowsPerColumn);j++)width=Math.Max(width,Width(ids[j]));
   offsets[count+1]=offsets[count]+P(width);
   count++;
  }
  return offsets[count];
 }
 static int Layout(nint parent,Rect taskbar,Rect tray){
  int room=P(196);
  var rebar=FindWindowEx(parent,0,"ReBarWindow32",null);
  var buttons=rebar==0?0:FindWindowEx(rebar,0,"MSTaskSwWClass",null);
  var list=buttons==0?0:FindWindowEx(buttons,0,"MSTaskListWClass",null);
  if(list!=0&&GetWindowRect(list,out var rect)&&rect.l-taskbar.l>(taskbar.r-taskbar.l)/6){
   int right=taskbar.r-(rect.l-taskbar.l);
   room=Math.Max(P(24),tray.l-right-P(16));
  }
  if(WidthLimit>0)room=Math.Min(room,Math.Clamp(WidthLimit,48,2048));
  visible=ids.Length;
  compact=ids.Length>2||RowsPerColumn==3;
  dotsOnly=false;
  both=Weekly==1;
  BarWidth=compact?36:64;
  int width=Measure();
  if(ids[0]<0)return offsets[1]=Math.Min(room,width);
  if(width<=room)return width;
  compact=true;
  BarWidth=36;
  while((width=Measure())>room&&Style==0&&BarWidth>16)BarWidth-=2;
  if(width<=room)return width;
  if(both&&Style==1){both=false;if((width=Measure())<=room)return width;}
  dotsOnly=true;
  while((width=Measure())>room&&visible>RowsPerColumn)visible=((visible-1)/RowsPerColumn)*RowsPerColumn;
  if(width>room)return offsets[1]=room;
  return width;
 }
 static int hover=-1,ticks;
 public static void Init(){
  int* opts=stackalloc int[6]{1,0,0,0,0,0};
  GdiplusStartup(out _,opts,0);
  
  for(int i=0;i<Names.Length;i++)GdipLoadImageFromFile(Icon(i),out icons[i]);
  Tick(true);
 }
 public static void Tick(bool dirty=false){
  var parent=FindWindowEx(0,0,"Shell_TrayWnd",null);
  if(parent==0)return;
  var tray=FindWindowEx(parent,0,"TrayNotifyWnd",null);
  if(!GetWindowRect(parent,out var b)||!GetWindowRect(tray,out var t))return;
  Scale=GetDpiForWindow(parent)/96d;
  if(dirty||ids==null)ids=Active.DefaultIfEmpty(-1).ToArray();
  int w=Layout(parent,b,t),h=b.b-b.t;
  RowHeight=h/RowsPerColumn;
  if(h<12||h>150||w<1)return;
  if(parent!=bar||!IsWindow(hwnd)){
   bar=parent;
   hwnd=CreateWindowEx(0x80000,"STATIC","Usage Meter",0x40000100,0,0,w,h,bar,0,0,0);
   SetWindowLongPtrW(hwnd,-4,(nint)(delegate* unmanaged<nint,uint,nint,nint,nint>)&Proc);
   dirty=true;
  }
  int x=t.l-w-P(5);
  GetWindowRect(hwnd,out var old);
  if(old.l!=x||old.t!=b.t||old.b!=b.b||old.r!=x+w||dirty){
   SetWindowPos(hwnd,0,x-b.l,0,w,h,0x50);
   dirty=true;
  }
  GetWindowRect(hwnd,out Bounds);
  GetCursorPos(out long point);
  int dx=(int)point-x,dy=(int)(point>>32)-b.t;
#if HOST
  Program.Proximity(dx,dy,w,h,b.t>=GetSystemMetrics(1)-4);
#endif
  int hit=-1;
  if(dx>=0&&dx<w&&dy>=0&&dy<h){
   int column=0;
   while(dx>=offsets[column+1])column++;
   int slot=column*RowsPerColumn+dy*RowsPerColumn/h;
   if(slot<visible)hit=ids[slot];
  }
  if(hit!=hover){hover=hit;ticks=0;dirty=true;Program.HideTip();}
  if(hit>=0&&++ticks==7)Program.Tip(hit);
  if(dirty)Paint(w,h);
 }
 [UnmanagedCallersOnly]
 static nint Proc(nint h,uint m,nint w,nint l){
  if(m==0x202||m==0x205){Program.Toggle(m==0x205);return 0;}
  if(m==0x84)return 1;
  return DefWindowProcW(h,m,w,l);
 }
 public static void Close(){if(IsWindow(hwnd))DestroyWindow(hwnd);}
 [DllImport(D)] static extern nint CreateRectRgn(int left,int top,int right,int bottom);
 [DllImport(D)] static extern int CombineRgn(nint dest,nint a,nint b,int op);
 [DllImport(G)] static extern int GdipSetTextRenderingHint(nint graphics,int hint);
 [DllImport(U)] static extern bool ShowWindow(nint window,int command);
 static nint edges;
 public static void HideEdges(){if(edges!=0)ShowWindow(edges,0);}
 // The region keeps every pixel at least half inside the curve. A faint overlay softens the rest;
 // it is lighter than full coverage so it never looks darker than the acrylic on bright backgrounds.
 public static nint Corners(nint owner,int w,int h,double scale,int red,int green,int blue){
  int radius=Math.Min((int)Math.Round(18*scale),Math.Min(w,h)/2-3);
  if(radius<1)return CreateRectRgn(0,0,w,h);
  if(edges==0)edges=CreateWindowEx(0x80800a8,"STATIC","",0x80000000,0,0,w,h,owner,0,0,0);
  int* bi=stackalloc int[10]{40,w,-h,0x200001,0,0,0,0,0,0};
  var dc=CreateCompatibleDC(0);
  var dib=CreateDIBSection(dc,bi,0,out var bits,0,0);
  var old=SelectObject(dc,dib);
  var region=CreateRectRgn(3,3+radius,w-3,h-3-radius);
  var pixels=(uint*)bits;
  new Span<uint>(pixels,w*h).Clear();
  const int samples=8;
  Span<double> distance=stackalloc double[radius*samples];
  for(int i=0;i<distance.Length;i++)distance[i]=Math.Pow(1-(i+.5)/distance.Length,3.2);
  for(int y=0;y<radius;y++){
   int inset=radius;
   for(int x=0;x<radius;x++){
    int coverage=0;
    for(int sy=0;sy<samples;sy++)
     for(int sx=0;sx<samples;sx++)
      if(distance[y*samples+sy]+distance[x*samples+sx]<=1)coverage++;
    if(coverage>=32){inset=x;break;}
    if(coverage==0)continue;
    int a=coverage*255*3/(64*4);
    uint color=(uint)((a<<24)|(a*red/255<<16)|(a*green/255<<8)|a*blue/255);
    int left=3+x,right=w-4-x,top=(3+y)*w,bottom=(h-4-y)*w;
    pixels[top+left]=pixels[top+right]=pixels[bottom+left]=pixels[bottom+right]=color;
   }
   void AddRow(int row){
    var line=CreateRectRgn(3+inset,row,w-3-inset,row+1);
    CombineRgn(region,region,line,2);
    DeleteObject(line);
   }
   AddRow(y+3);AddRow(h-y-4);
  }
  long size=((long)h<<32)|(uint)w,origin=0;int blend=0x1ff0000;
  UpdateLayeredWindow(edges,0,0,&size,dc,&origin,0,&blend,2);
  GetWindowRect(owner,out var bounds);
  SetWindowPos(edges,0,bounds.l,bounds.t,w,h,0x50);
  SelectObject(dc,old);DeleteObject(dib);DeleteDC(dc);
  return region;
 }
 static void Paint(int w,int h){
  int* bi=stackalloc int[10]{40,w,-h,0x200001,0,0,0,0,0,0};
  var dc=CreateCompatibleDC(0);
  var dib=CreateDIBSection(dc,bi,0,out var bits,0,0);
  var old=SelectObject(dc,dib);
  GdipCreateBitmapFromScan0(w,h,w*4,0xe200b,bits,out var image);
  GdipGetImageGraphicsContext(image,out var g);
  GdipGraphicsClear(g,0x01000000);
  GdipSetSmoothingMode(g,4);
  GdipSetTextRenderingHint(g,4);
  GdipSetInterpolationMode(g,7);
  int cy=h/2;
  void Box(int x,int y,int width,int height,uint color,bool dot=false){
   GdipCreateSolidFill(color,out var brush);
   if(dot)GdipFillEllipseI(g,brush,x,y,width,height);
   else GdipFillRectangleI(g,brush,x,y,width,height);
   GdipDeleteBrush(brush);
  }
  void Pill(int x,int width,uint color){
   int height=PillHeight;
   width=Math.Max(width,height);
   Box(x,cy-height/2,height,height,color,true);
   Box(x+width-height,cy-height/2,height,height,color,true);
   if(width>height)Box(x+height/2,cy-height/2,width-height,height,color);
  }
  void Label(string s,int x,int width,int size){
   if(family==0)GdipCreateFontFamilyFromName("Segoe UI",0,out family);
   GdipCreateFont(family,P(size),0,2,out var font);
   GdipCreateSolidFill(0xfffafafa,out var brush);
   float* box=stackalloc float[4]{x,cy-P(size*.69),width,h};
   GdipDrawString(g,s,-1,font,box,0,brush);
   GdipDeleteFont(font);GdipDeleteBrush(brush);
  }
  uint Color(int n)=>n==0?0xffff696c:n<20?0xffffaa79:Accent;
  int Filled(int left,int height)=>height+(int)Math.Round((P(BarWidth)-height)*left/100d);
  void Thin(int x,int y,int width,int height,uint color){
   width=Math.Max(width,height);
   Box(x,y-height/2,height,height,color,true);
   Box(x+width-height,y-height/2,height,height,color,true);
   if(width>height)Box(x+height/2,y-height/2,width-height,height,color);
  }
  void Meter(int x,int y,int height,int left){
   Thin(x,y,P(BarWidth),height,left==0?0xff8a4245:0xff535660);
   if(left<=0)return;
   Thin(x,y,Filled(left,height),height,Color(left));
  }
  if(hover>=0)Box(0,0,w,h,0x18ffffff);
  for(int slot=0;slot<visible;slot++){
   int i=ids[slot];
   int start=offsets[slot/RowsPerColumn];
   cy=(2*(slot%RowsPerColumn)+1)*h/(2*RowsPerColumn);
   int end=offsets[slot/RowsPerColumn+1];
   if(i<0){Label(w<P(80)?"+":"+  Usage",start,w,14);break;}
   var row=Rows[i];
   int side=Math.Min(P(IconSize),RowHeight-3);
   GdipDrawImageRectI(g,icons[i],start+P(Gap),cy-side/2,side,side);
   if(dotsOnly)continue;
   int x=start+P(2*Gap+IconSize);
   if(Paired(i)){
    if(Style==1){
     int points=RowsPerColumn==3?10:RowsPerColumn==2?12:14;
     Label(row.Short.Left+"%",x,P(60),points);
     Label(row.Week.Left+"%",x+P(TextWidth(row.Short.Left)),P(60),points);
    }else{
     int middle=cy,height=Math.Max(2,Math.Min(P(RowsPerColumn==1?7:RowsPerColumn==2?5:4),(RowHeight-3)/2));
     int apart=height+Math.Max(1,P(RowsPerColumn==1?4:RowsPerColumn==2?2:1));
     Meter(x,middle-apart/2,height,row.Short.Left);
     Meter(x,middle-apart/2+apart,height,row.Week.Left);
     cy=middle;
    }
   }
   else if(row.Main==null&&Style==0){
    if(compact)Box(x,cy-P(1),P(10),P(2),0xff858994);
    else for(int k=0;k<8;k++)Box(x+P(k*8),cy-P(1),P(5),P(2),0xff858994);
   }
   else if(row.Main==null||Style==1)Label(row.Value,x,P(60),RowsPerColumn==3?10:RowsPerColumn==2?12:14);
   else if(Style==2)Box(x,cy-P(DotSize)/2,P(DotSize),P(DotSize),Color(row.Short?.Left??row.Main.Left),true);
   else{
    Pill(x,P(BarWidth),0xff535660);
    if(row.Main.Left>0)Pill(x,Filled(row.Main.Left,PillHeight),Color(row.Main.Left));
   }
   x+=P(MainWidth(i)+Gap);
   if(HasWeek(i)&&!Paired(i)){
    Box(x,cy-P(DotSize)/2,P(DotSize),P(DotSize),Color(Style!=2&&row.Short.Left==0?0:row.Week.Left),true);
    x+=P(DotSize+4);
   }
   for(int k=0;k<(row.Bank??0);k++,x+=P(DotSize+4))Box(x,cy-P(DotSize)/2,P(DotSize),P(DotSize),0xffffd452,true);

  }
  GdipDeleteGraphics(g);GdipDisposeImage(image);
  long size=((long)h<<32)|(uint)w,origin=0;int blend=0x1ff0000;
  UpdateLayeredWindow(hwnd,0,0,&size,dc,&origin,0,&blend,2);
  SelectObject(dc,old);DeleteObject(dib);DeleteDC(dc);
 }
}


