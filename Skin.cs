using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Linq;
using System.Runtime.InteropServices;
class Surface:Form {
 protected static Color C(int rgb){return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
 protected static Color ink=C(0x181b20),secondary=C(0x47505e),muted=C(0x707988),teal=C(0x00887e),line=C(0xdce1e7),paper=Color.White,back=C(0xf5f7fa),pale=C(0xe2f4f2),danger=C(0xc4312b);
 protected float scale=1,W,H;
 protected Graphics g;

 protected int focus=-1;
 protected List<Zone> targets=new List<Zone>();
 protected class Zone{
  public RectangleF rect;public string name;public Action go;
  public Zone(RectangleF r,string s,Action a){rect=r;name=s;go=a;}
 }
 protected string hovered="",pressed="";
 protected PointF mouse;
 protected int Px(float n){return (int)Math.Round(n*scale);}
 protected bool Over(string id){return hovered==id;}
 protected bool Add(string id,float x,float y,float w,float h,Action fn){
  if(fn!=null)targets.Add(new Zone(new RectangleF(x,y,w,h),id,fn));return fn!=null&&Over(id);
 }
 protected void Run(Action action){try{if(action!=null)action();}catch(Exception e){MessageBox.Show(this,e.Message,"快捷键管家",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
 // Two cubic segments per quadrant. P1 and P2 lie on the tangent of the straight side.
 // At the diagonal the adjacent derivatives and second derivatives coincide.
 internal static GraphicsPath Smooth(float x,float y,float w,float h,float radius){
  float r=Math.Min(radius*1.65f,Math.Min(w,h)/2f);
  var path=new GraphicsPath();
  if(r<.1f){path.AddRectangle(new RectangleF(x,y,w,h));return path;}
  float a=.165f*r,b=2*a,d=4*a,X=x+w,Y=y+h;
  path.StartFigure();path.AddLine(x+r,y,X-r,y);
  path.AddBezier(X-r,y,X-d,y,X-b,y,X-a,y+a);path.AddBezier(X-a,y+a,X,y+b,X,y+d,X,y+r);
  path.AddLine(X,y+r,X,Y-r);
  path.AddBezier(X,Y-r,X,Y-d,X,Y-b,X-a,Y-a);path.AddBezier(X-a,Y-a,X-b,Y,X-d,Y,X-r,Y);
  path.AddLine(X-r,Y,x+r,Y);
  path.AddBezier(x+r,Y,x+d,Y,x+b,Y,x+a,Y-a);path.AddBezier(x+a,Y-a,x,Y-b,x,Y-d,x,Y-r);
  path.AddLine(x,Y-r,x,y+r);
  path.AddBezier(x,y+r,x,y+d,x,y+b,x+a,y+a);path.AddBezier(x+a,y+a,x+b,y,x+d,y,x+r,y);
  path.CloseFigure();return path;
 }
 protected void Box(float x,float y,float w,float h,float r,Color fill,Color edge=default(Color),float weight=1){
  using(var p=Smooth(x,y,w,h,r)){
   if(fill.A>0)using(var br=new SolidBrush(fill))g.FillPath(br,p);
   if(edge.A>0)using(var pen=new Pen(edge,weight))g.DrawPath(pen,p);
  }
 }
 protected void Shadow(float x,float y,float w,float h,float r,int n=12,int opacity=2){
  for(int k=n;k>=1;k--){float u=k*.72f;Box(x-u,y-u*.52f+2,w+2*u,h+1.8f*u,r+u,Color.FromArgb(opacity,40,48,58));}
 }
 protected void Stroke(Color c,float size,params float[] vals){
  var p=new PointF[vals.Length/2];for(int i=0;i<p.Length;i++)p[i]=new PointF(vals[2*i],vals[2*i+1]);
  using(var pen=new Pen(c,size){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})g.DrawLines(pen,p);
 }
 protected void Line(float x,float y,float x2){Stroke(line,1,x,y,x2,y);}
 protected void Dot(float x,float y,float r,Color c){using(var b=new SolidBrush(c))g.FillEllipse(b,x-r,y-r,2*r,2*r);}
 protected void Ring(float x,float y,float r,Color c,float width=2){using(var p=new Pen(c,width))g.DrawEllipse(p,x-r,y-r,2*r,2*r);}
 readonly Dictionary<int,Font> fonts=new Dictionary<int,Font>();
 Font Face(float size,bool bold,bool latin){
  int id=(int)(size*100)*4+(bold?1:0)+(latin?2:0);Font f;
  if(!fonts.TryGetValue(id,out f))fonts[id]=f=new Font(latin?"Segoe UI":"Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
  return f;
 }
 protected float Measure(string s,float size,bool bold=false,bool latin=false){return g.MeasureString(s,Face(size,bold,latin),5000,StringFormat.GenericTypographic).Width;}
 protected void Txt(string s,float x,float mid,float width,float size,Color color,bool bold=false,int align=0,bool latin=false){
  if(string.IsNullOrEmpty(s)||width<2)return;
  using(var fmt=(StringFormat)StringFormat.GenericTypographic.Clone()){
   fmt.FormatFlags=StringFormatFlags.NoWrap|StringFormatFlags.LineLimit;
   fmt.Trimming=StringTrimming.EllipsisCharacter;fmt.LineAlignment=StringAlignment.Center;fmt.Alignment=(StringAlignment)align;
   using(var b=new SolidBrush(color))g.DrawString(s,Face(size,bold,latin),b,new RectangleF(x,mid-size*1.05f,width,size*2.1f),fmt);
  }
 }
 protected void IconAt(string type,float cx,float cy,float dim,Color color){
  var state=g.Save();g.TranslateTransform(cx-dim*.5f,cy-dim*.5f);g.ScaleTransform(dim/24,dim/24);
  float n=1.85f;
  switch(type){
   case "search": Ring(10,10,8,color,n);Stroke(color,n,16,16,22,22);break;
   case "pause":Stroke(color,2.5f,7,4,7,20);Stroke(color,2.5f,17,4,17,20);break;
   case "play":Stroke(color,n,6,3,20,12,6,21,6,3);break;
   case "rescan":using(var p=new Pen(color,n)){g.DrawArc(p,2,2,20,20,190,140);g.DrawArc(p,2,2,20,20,10,140);}
    Stroke(color,n,21,2,21,8,15,8);Stroke(color,n,3,22,3,16,9,16);break;
   case "min":Stroke(color,2,4,12,20,12);break;
   case "max":Box(4,4,16,16,2,Color.Empty,color,2);break;
   case "normal":Box(3,7,14,14,2,Color.Empty,color,n);Stroke(color,n,7,4,7,3,21,3,21,17,20,17);break;
   case "x":Stroke(color,2,4,4,20,20);Stroke(color,2,20,4,4,20);break;
   case "down":Stroke(color,n,5,9,12,16,19,9);break;
   case "edit":Stroke(color,n,3,16,16,3,18,2,22,6,21,8,8,21,2,22,3,16);Stroke(color,n,13,6,18,11);break;
   case "ban":Ring(12,12,10,color,n);Stroke(color,n,5,5,19,19);break;
   case "undo":Stroke(color,n,3,3,3,9,9,9);using(var p=new Pen(color,n)){g.DrawArc(p,3,5,17,16,215,280);}break;
   case "del":Stroke(color,n,2,6,22,6);Stroke(color,n,5,6,6,22,18,22,19,6);Stroke(color,n,9,6,9,2,15,2,15,6);Stroke(color,n,10,10,10,18);Stroke(color,n,14,10,14,18);break;
   case "snap":Stroke(color,n,2,7,7,7,9,4,15,4,17,7,22,7,22,21,2,21,2,7);Ring(12,13.5f,4,color,n);break;
   case "export":case "import":case "tray":Stroke(color,n,2,14,2,21,22,21,22,14);Stroke(color,n,12,2,12,16);
    if(type=="export")Stroke(color,n,6,8,12,2,18,8);else Stroke(color,n,6,10,12,16,18,10);break;
   case "list":for(int i=0;i<3;i++){Dot(3,5+7*i,1.4f,color);Stroke(color,n,8,5+7*i,22,5+7*i);}break;
   case "restore":using(var p=new Pen(color,n)){g.DrawArc(p,2,2,20,20,197,330);} Stroke(color,n,2,2,2,8,8,8);Stroke(color,n,12,6,12,12,16,15);break;
   case "help":Ring(12,12,10,color,n);using(var p=new Pen(color,n)){g.DrawArc(p,9,6,6,6,175,240);}Stroke(color,n,14,11,12,13,12,14);Dot(12,17.5f,1.05f,color);break;
   case "filter":for(int i=0;i<3;i++){int y=5+i*7,x=i==1?15:8;Stroke(color,n,2,y,x-3,y);Stroke(color,n,x+3,y,22,y);Ring(x,y,2.6f,color,n);}break;
   case "keyboard":Box(1,5,22,15,2,Color.Empty,color,1.55f);for(int i=0;i<5;i++)for(int j=0;j<2;j++)Dot(5+i*3.5f,9+j*3,.88f,color);Stroke(color,1.45f,8,16,16,16);break;
   case "pt":Box(0,0,24,24,3,paper,line,.65f);Box(2,2,9.5f,9.5f,0,C(0xf35325));Box(12.5f,2,9.5f,9.5f,0,C(0x81bc06));Box(2,12.5f,9.5f,9.5f,0,C(0x05a6f0));Box(12.5f,12.5f,9.5f,9.5f,0,C(0xffba08));break;
   case "st":Box(0,0,24,24,5,C(0x2667ef));Txt("S",0,11.6f,24,17,paper,true,1,true);break;
   case "sn":Box(2,0,9,12,0,C(0x3479ef));Box(12,0,9,12,0,C(0xffbe1c));using(var b=new SolidBrush(C(0xeb3865)))g.FillPolygon(b,new[]{new PointF(2,13),new PointF(11,13),new PointF(2,23)});using(var b=new SolidBrush(C(0x4eb92f)))g.FillPolygon(b,new[]{new PointF(12,13),new PointF(21,13),new PointF(21,23)});break;
   case "ev":Stroke(C(0x66331c),4.8f,3,21,11,13);Stroke(C(0xff8311),3,3,21,11,13);Ring(15,9,7,C(0x553021),4);Ring(15,9,7,C(0xff8a00),2.9f);break;
   case "none":using(var p=Smooth(1,1,22,22,4))using(var pen=new Pen(C(0x8a939c),1.3f){DashStyle=DashStyle.Dash})g.DrawPath(pen,p);break;
   default:Box(1,1,22,22,5,C(0xe9eff5));Txt(type.Substring(0,1),1,12,22,14,secondary,true,1);break;
  }
  g.Restore(state);
 }
 internal void MakeIcon(string filename){
  using(var bmp=new Bitmap(128,128)){using(g=Graphics.FromImage(bmp)){g.SmoothingMode=SmoothingMode.AntiAlias;Box(1,1,126,126,28,teal);IconAt("keyboard",64,64,80,paper);}
   using(var ms=new System.IO.MemoryStream()){bmp.Save(ms,System.Drawing.Imaging.ImageFormat.Png);using(var fs=System.IO.File.Create(filename))using(var bw=new System.IO.BinaryWriter(fs)){
    bw.Write((ushort)0);bw.Write((ushort)1);bw.Write((ushort)1);bw.Write(new byte[]{128,128,0,0});bw.Write((ushort)1);bw.Write((ushort)32);bw.Write((int)ms.Length);bw.Write(22);bw.Write(ms.ToArray());}}}
 }
 protected void ButtonAt(string label,string icon,float x,float y,float w,float h,Action fn,int style=0,float size=20){
  bool hot=Add(label,x,y,w,h,fn);Color fg=fn==null?C(0x838a94):style==1?paper:style==2?danger:style==3?secondary:ink;
  if(style<=2)Box(x,y,w,h,12,fn==null?C(0xf0f1f4):style==1?(hot?C(0x00776d):teal):hot?(style==2?C(0xffefed):back):paper,style==1?Color.Empty:line,1.3f);
  else if(hot)Box(x,y,w,h,10,C(0xe8f1f3));
  float iw=icon==""?0:size+14,tw=Measure(label,size);
  float start=style==3?x+4:x+(w-tw-iw)/2;
  if(iw>0)IconAt(icon,start+(size+2)/2,y+h/2,size+3,fg);
  Txt(label,start+iw,y+h/2,Math.Max(1,w-iw-(start-x)),size,fg);
 }
 protected void Cap(string key,float x,float y,float w,float h,float fs,bool big){
  Shadow(x,y,w,h,big?16:7,big?10:4,big?3:4);
  Box(x,y+(big?6:2),w,h,big?15:7,C(0xe0e1e3),C(0xc9ccd1),1);
  using(var path=Smooth(x,y,w,h,big?15:7))using(var br=new LinearGradientBrush(new PointF(x,y-1),new PointF(x,y+h+1),paper,C(0xf6f6f7))){
   g.FillPath(br,path);using(var pen=new Pen(C(0xd8dce0),1))g.DrawPath(pen,path);}
  Txt(key,x,y+h/2-1,w,fs,C(0x15171a),true,1,true);
 }
 protected void Chord(int key,float x,float cy,float width,bool big){
  string[] parts=Key.Name(key).Split('+');float fs=big?36:18.5f,h=big?73:36,gap=big?55:28;
  float[] widths=parts.Select(t=>Measure(t,fs,true,true)+(big?71:30)).ToArray();
  float factor=Math.Min(1,width/(widths.Sum()+gap*(parts.Length-1)));
  if(factor<.64f){Txt(Key.Name(key),x,cy,width,big?23:16,ink,true,0,true);return;}
  for(int i=0;i<parts.Length;i++){
   float w=widths[i]*factor;
   Cap(parts[i],x,cy-h*factor/2,w,h*factor,fs*factor,big);x+=w;
   if(i<parts.Length-1){Txt("+",x,cy-2,gap*factor,(big?34:22)*factor,ink,false,1,true);x+=gap*factor;}
  }
 }
 protected virtual void PaintScreen(){}
 protected virtual void SizeUI(){W=ClientSize.Width/scale;H=ClientSize.Height/scale;}
 protected virtual void HandleScroll(int amount){}
 protected virtual bool Movable(float x,float y){return y<103&&x<W-588;}
 protected bool canSize;
 protected void RoundBounds(){
  if(ClientSize.Width<1||ClientSize.Height<1)return;
  var old=Region;
  if(WindowState==FormWindowState.Maximized)Region=null;
  else using(var p=Smooth(0,0,ClientSize.Width,ClientSize.Height,26*scale))Region=new Region(p);
  if(old!=null)old.Dispose();
 }
 protected override void OnResize(EventArgs e){
  base.OnResize(e);if(WindowState==FormWindowState.Minimized||!ready)return;
  SizeUI();RoundBounds();Invalidate();
 }
 protected bool ready;
 protected override void OnPaintBackground(PaintEventArgs e){}
 protected override void OnPaint(PaintEventArgs e){
  if(!ready)return;
  g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
  g.Clear(back);g.ScaleTransform(scale,scale);targets.Clear();PaintScreen();
  if(focus>=0&&focus<targets.Count){var r=targets[focus].rect;Box(r.X+2,r.Y+2,r.Width-4,r.Height-4,9,Color.Empty,teal,2);}
  if(WindowState!=FormWindowState.Maximized)Box(1.8f,1.8f,W-3.6f,H-3.6f,25,Color.Empty,C(0xe0e4ec),3.5f);
 }
 protected Zone Hit(float x,float y){return targets.LastOrDefault(t=>t.rect.Contains(x,y));}
 protected override void OnMouseMove(MouseEventArgs e){
  base.OnMouseMove(e);mouse=new PointF(e.X/scale,e.Y/scale);var z=Hit(mouse.X,mouse.Y);string h=z==null?"":z.name;
  Cursor=h==""?Cursors.Default:h=="search"?Cursors.IBeam:Cursors.Hand;
  if(h!=hovered){hovered=h;Invalidate();}
 }
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovered="";Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){
  base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;
  ActiveControl=null;focus=-1;
  var z=Hit(e.X/scale,e.Y/scale);pressed=z==null?"":z.name;Invalidate();
 }
 protected override void OnMouseUp(MouseEventArgs e){
  base.OnMouseUp(e);if(e.Button!=MouseButtons.Left)return;
  string was=pressed;pressed="";var z=Hit(e.X/scale,e.Y/scale);
  if(z!=null&&was==z.name)Run(z.go);if(!IsDisposed)Invalidate();
 }
 protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);HandleScroll(-Math.Sign(e.Delta)*3);}
 protected override bool ProcessCmdKey(ref Message m,Keys keys){
  if((keys==Keys.Tab||keys==(Keys.Shift|Keys.Tab))&&targets.Count>0){
   ActiveControl=null;focus=(focus+(keys==Keys.Tab?1:-1)+targets.Count)%targets.Count;Invalidate();return true;}
  if((keys==Keys.Enter||keys==Keys.Space)&&focus>=0&&focus<targets.Count&&ActiveControl==null){Run(targets[focus].go);if(!IsDisposed)Invalidate();return true;}
  return base.ProcessCmdKey(ref m,keys);
 }
 protected override void WndProc(ref Message msg){
  base.WndProc(ref msg);if(!ready||msg.Msg!=0x84||msg.Result!=(IntPtr)1)return;
  int point=unchecked((int)msg.LParam.ToInt64());Point p=PointToClient(new Point((short)point,(short)(point>>16)));float x=p.X/scale,y=p.Y/scale;
  if(canSize&&WindowState==FormWindowState.Normal){
   int e=x<7?1:x>W-7?2:0,j=y<7?1:y>H-7?2:0;
   if(e+j>0){msg.Result=(IntPtr)(j==1?12+e:j==2?15+e:9+e);return;}
  }
  if(Movable(x,y)&&Hit(x,y)==null)msg.Result=(IntPtr)2;
 }
 protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.Style|=0x20000|0x80000;if(canSize)cp.Style|=0x10000;return cp;}}
 protected override void Dispose(bool disposing){if(disposing)foreach(var f in fonts.Values)f.Dispose();base.Dispose(disposing);}
 internal Surface(){
  DoubleBuffered=true;FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;
  StartPosition=FormStartPosition.CenterScreen;BackColor=back;ForeColor=ink;Font=new Font("Microsoft YaHei UI",10);
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
 }
 protected void MenuAt(IEnumerable<string> items,int active,float x,float y,Action<int> choose){
  var menu=new ContextMenuStrip{ShowImageMargin=false,Font=new Font("Microsoft YaHei UI",10.5f),BackColor=paper,ForeColor=ink};
  int i=0;foreach(string name in items){int index=i++;var it=menu.Items.Add((active==index?"✓   ":"     ")+name.Replace("&","&&"));
   it.Padding=new Padding(8,6,12,6);it.Click+=delegate{Run(()=>choose(index));Invalidate();};}
  menu.Closed+=delegate{if(IsHandleCreated&&!IsDisposed)BeginInvoke((Action)menu.Dispose);};menu.Show(this,new Point(Px(x),Px(y)));
 }
}
