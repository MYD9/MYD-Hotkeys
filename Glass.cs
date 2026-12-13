using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Surface {
 [StructLayout(LayoutKind.Sequential)] struct Margins {public int l,r,t,b;}
 [StructLayout(LayoutKind.Sequential)] struct Dib {public int size,w,h;public short planes,bits;public int compression,bytes,x,y,used,important;}
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int len);
 [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd,ref Margins glass);
 [DllImport("gdi32.dll")] static extern int SetDIBitsToDevice(IntPtr dc,int x,int y,uint w,uint h,int sx,int sy,uint first,uint n,IntPtr data,ref Dib info,uint colors);

 [StructLayout(LayoutKind.Sequential)] struct Accent {internal int state,flags,argb,id;}
 [StructLayout(LayoutKind.Sequential)] struct CompositionData {internal int attribute;internal IntPtr data;internal int size;}
 [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr hwnd,ref CompositionData value);
 bool Blur(){
  try{
   int kind=1;DwmSetWindowAttribute(Handle,38,ref kind,4);
   var a=new Accent{state=4,flags=2,argb=0x66f6f6f6};
   var wc=new CompositionData{attribute=19,size=Marshal.SizeOf(typeof(Accent))};
   wc.data=Marshal.AllocHGlobal(wc.size);
   try{Marshal.StructureToPtr(a,wc.data,false);return SetWindowCompositionAttribute(Handle,ref wc)!=0;}
   finally{Marshal.FreeHGlobal(wc.data);}
  }catch(EntryPointNotFoundException){return false;}
 }
 internal bool acrylic;
 protected override void OnShown(EventArgs e){
  if(acrylic){
   if(!Blur()){int material=3;DwmSetWindowAttribute(Handle,38,ref material,4);}
   Invalidate();
  }
  base.OnShown(e);
 }
 bool printing;
 Bitmap surface;
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);UseMaterial();}
 void UseMaterial(){
  acrylic=false;
  if(!IsHandleCreated||SystemInformation.HighContrast||SystemInformation.TerminalServerSession)return;
  try{
   object enabled=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","EnableTransparency",1);
   if(enabled is int&&(int)enabled==0)return;
   int material=3;
   if(DwmSetWindowAttribute(Handle,38,ref material,4)!=0)return;
   var m=new Margins{l=-1,r=-1,t=-1,b=-1};
   acrylic=DwmExtendFrameIntoClientArea(Handle,ref m)==0;
  }catch(EntryPointNotFoundException){}catch(DllNotFoundException){}catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}
 }
 void Background(bool native){
  // Let only the Windows backdrop show through. Text and icons stay opaque.
  g.Clear(native?Color.FromArgb(198,238,242,249):C(0xeef2f8));
  g.SmoothingMode=SmoothingMode.AntiAlias;
  g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
  g.ScaleTransform(scale,scale);
 }
 void Frame(Graphics output){
  int w=ClientSize.Width,h=ClientSize.Height;if(w<1||h<1)return;
  bool native=acrylic&&!printing;
  if(surface==null||surface.Width!=w||surface.Height!=h){
   if(surface!=null)surface.Dispose();surface=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
  }
  using(g=Graphics.FromImage(surface)){
   Background(native);targets.Clear();PaintScreen();
   if(focus>=0&&focus<targets.Count){var r=targets[focus].rect;Box(r.X+2,r.Y+2,r.Width-4,r.Height-4,9,Color.Empty,ink,2);}
   if(WindowState!=FormWindowState.Maximized)Box(.8f,.8f,W-1.6f,H-1.6f,13,Color.Empty,Tint(ink,43),1.35f);
  }
  if(native){
   var d=new Dib{size=40,w=w,h=-h,planes=1,bits=32,bytes=w*h*4};
   var b=surface.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
   try{
    IntPtr dc=output.GetHdc();
    try{if(SetDIBitsToDevice(dc,0,0,(uint)w,(uint)h,0,0,0,(uint)h,b.Scan0,ref d,0)>0)return;}
    finally{output.ReleaseHdc(dc);}
   }finally{surface.UnlockBits(b);}
  }
  output.Clear(back);output.DrawImageUnscaled(surface,0,0);
 }
 protected static Color White(int a){return Color.FromArgb(a,255,255,255);}
 protected static Color Tint(Color c,int a){return Color.FromArgb(a,c);}
 protected void Switch(float x,float y,float w,float h,bool on,bool enabled=true){
  Color fill=!enabled?C(0xe3e3e3):on?accent:back;
  using(var p=new System.Drawing.Drawing2D.GraphicsPath()){
   p.AddArc(x,y+1,h-2,h-2,90,180);p.AddArc(x+w-h+2,y+1,h-2,h-2,-90,180);p.CloseFigure();
   using(var b=new SolidBrush(fill))g.FillPath(b,p);
   if(!on&&enabled)using(var pen=new Pen(secondary,1.5f))g.DrawPath(pen,p);
  }
  Dot(x+(on?w-h/2:h/2),y+h/2,h/2-6,on?paper:enabled?secondary:muted);
 }
 protected void Brand(float x,float y,float size){
  var save=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(size/100,size/100);
  Color black=Color.Black;
  if(size<24){
   // A separate small-size grid keeps the outline clear in the taskbar.
   Box(6,15,88,70,13,Color.Empty,black,8.5f);
   for(int col=0;col<4;col++)for(int row=0;row<2;row++)
    Box(17+19*col,28+16*row,10,9,2,black);
   Box(29,63,42,8,3,black);
  }else{
   Box(6.25f,17.2f,87.5f,65.6f,11,Color.Empty,black,6.25f);
   for(int col=0;col<5;col++)for(int row=0;row<2;row++)
    Box(18.75f+13.75f*col,30.5f+14.5f*row,7.5f,7.5f,1.8f,black);
   Box(29,62,42,6.8f,3.4f,black);
  }
  g.Restore(save);
 }
 internal void MakeIcon(string file){
  int[] sizes={16,20,24,32,40,48,64,96,128,256};var data=new System.Collections.Generic.List<byte[]>();
  foreach(int d in sizes)using(var image=new Bitmap(d,d)){
   using(g=Graphics.FromImage(image)){g.SmoothingMode=SmoothingMode.AntiAlias;Brand(0,0,d);}
   using(var m=new MemoryStream()){image.Save(m,ImageFormat.Png);data.Add(m.ToArray());}
  }
  using(var f=File.Create(file))using(var b=new BinaryWriter(f)){
   b.Write((ushort)0);b.Write((ushort)1);b.Write((ushort)data.Count);int offset=6+16*data.Count;
   for(int i=0;i<data.Count;i++){
    b.Write(new byte[]{(byte)sizes[i],(byte)sizes[i],0,0});b.Write((ushort)1);b.Write((ushort)32);b.Write(data[i].Length);b.Write(offset);offset+=data[i].Length;
   }
   foreach(var item in data)b.Write(item);
  }
 }
}
