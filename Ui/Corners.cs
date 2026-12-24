using System.Runtime.InteropServices;

namespace wtf.pana.usage;

// Rounded window corners with a soft edge, shared by the popup, installer and uninstaller.
unsafe static class Corners {
 const string U="user32",D="gdi32";
 [StructLayout(LayoutKind.Sequential)] struct Rect { public int l,t,r,b; }
 [DllImport(U,CharSet=CharSet.Unicode)] static extern nint CreateWindowEx(int ex,string cls,string title,uint style,int x,int y,int w,int h,nint parent,nint menu,nint instance,nint arg);
 [DllImport(U)] static extern bool GetWindowRect(nint h,out Rect r);
 [DllImport(U)] static extern bool SetWindowPos(nint h,nint z,int x,int y,int w,int b,int flags);
 [DllImport(U)] static extern bool UpdateLayeredWindow(nint h,nint screen,nint dest,long* size,nint source,long* origin,int key,int* blend,int flags);
 [DllImport(D)] static extern nint CreateCompatibleDC(nint dc);
 [DllImport(D)] static extern nint CreateDIBSection(nint dc,int* info,int usage,out nint bits,nint section,int offset);
 [DllImport(D)] static extern nint SelectObject(nint dc,nint obj);
 [DllImport(D)] static extern bool DeleteObject(nint obj);
 [DllImport(D)] static extern bool DeleteDC(nint dc);
 [DllImport(D)] static extern nint CreateRectRgn(int left,int top,int right,int bottom);
 [DllImport(D)] static extern int CombineRgn(nint dest,nint a,nint b,int op);
 [DllImport(U)] static extern bool ShowWindow(nint window,int command);
 static nint edges;
 public static void Hide(){if(edges!=0)ShowWindow(edges,0);}
 // The region keeps every pixel at least half inside the curve. A faint overlay softens the rest;
 // it is lighter than full coverage so it never looks darker than the acrylic on bright backgrounds.
 public static nint Make(nint owner,int w,int h,double scale,int red,int green,int blue){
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
}
