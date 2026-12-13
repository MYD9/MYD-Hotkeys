using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Linq;
using System.Runtime.InteropServices;
partial class Surface:Form {
 protected static Color C(int rgb){return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
 protected static readonly Color accent=C(0x0067c0),softBlue=C(0xe4effb),ink=C(0x1b1b1b),secondary=C(0x555555),muted=C(0x707070),
  line=Color.FromArgb(27,0,0,0),paper=Color.White,back=C(0xf4f4f4),pale=C(0xededed),danger=C(0xb32d32);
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
 protected void Run(Action action){try{if(action!=null)action();}catch(Exception e){Notice.ShowText(this,"快捷键管家",e.Message);}}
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
 protected void Stroke(Color c,float size,params float[] vals){
  var p=new PointF[vals.Length/2];for(int i=0;i<p.Length;i++)p[i]=new PointF(vals[2*i],vals[2*i+1]);
  using(var pen=new Pen(c,size){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})g.DrawLines(pen,p);
 }
 protected void Line(float x,float y,float x2){Stroke(line,1,x,y,x2,y);}
 protected void Dot(float x,float y,float r,Color c){using(var b=new SolidBrush(c))g.FillEllipse(b,x-r,y-r,2*r,2*r);}
 protected void Ring(float x,float y,float r,Color c,float width=2){using(var p=new Pen(c,width))g.DrawEllipse(p,x-r,y-r,2*r,2*r);}
 readonly Dictionary<int,Font> fonts=new Dictionary<int,Font>();
 protected Font Face(float size,bool bold,bool latin){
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
  float n=1.65f;
  switch(type){
   case "radar":Ring(12,12,8,color,n);Dot(12,12,2.7f,color);Stroke(color,n,12,1,12,6);Stroke(color,n,12,18,12,23);Stroke(color,n,1,12,6,12);Stroke(color,n,18,12,23,12);break;
   case "menu":for(int j=0;j<3;j++)Stroke(color,n,3,6+j*6,21,6+j*6);break;
   case "star":Stroke(color,n,12,2,15,9,22,9,17,14,18,21,12,17,6,21,7,14,2,9,9,9,12,2);break;
   case "overlap":Box(2,3,14,14,2,Color.Empty,color,n);Box(8,8,14,14,2,White(130),color,n);break;
   case "apps":for(int a=0;a<4;a++)Box(3+11*(a%2),3+11*(a/2),7,7,1.2f,Color.Empty,color,n);break;
   case "banned":Ring(12,12,9.5f,color,n);Stroke(color,n,5,5,19,19);break;
   case "shield":Stroke(color,n,12,2,21,5,20,14,17,19,12,22,7,19,4,14,3,5,12,2);Stroke(color,n,8,12,11,15,16,9);break;
   case "check":Ring(12,12,9.5f,color,n);Stroke(color,n,7,12,11,16,17,9);break;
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
   case "pt":
    for(int k=0;k<4;k++)Box(3+10*(k%2),3+10*(k/2),8,8,1.1f,k==0?C(0x2776c8):k==1?C(0x76b3ee):k==2?C(0x7663b8):C(0xef994c));
    break;
   case "st":Box(2,2,20,20,5,C(0x286bb4));Txt("S",2,11.6f,20,15,paper,true,1,true);break;
   case "sn":Stroke(ink,n,3,7,3,3,8,3);Stroke(ink,n,16,3,21,3,21,8);Stroke(ink,n,21,16,21,21,16,21);Stroke(ink,n,8,21,3,21,3,16);Box(7,7,10,10,1.5f,ink);break;
   case "ev":Stroke(ink,2.2f,3,21,9,15);Ring(14,10,7,C(0xd86424),2.3f);break;
   case "none":Stroke(muted,1.5f,6,12,18,12);break;
   case "browser":Ring(12,12,9,accent,1.7f);Stroke(accent,1.4f,3,12,21,12);using(var pen=new Pen(accent,1.5f))g.DrawEllipse(pen,8,3,8,18);break;
   case "terminal":Box(2,4,20,16,3,ink);Stroke(paper,1.5f,6,8,10,12,6,16);Stroke(paper,1.5f,12,16,17,16);break;
   case "image":Box(2,3,20,18,3,softBlue,accent,1.7f);Stroke(accent,1.6f,3,18,9,12,13,16,17,11,21,15);Dot(8,8,2,secondary);break;
   default:Box(2,2,20,20,5,pale);Txt(type.Substring(0,1),2,12,20,14,secondary,true,1);break;
  }
  g.Restore(state);
 }
 protected void ButtonAt(string label,string icon,float x,float y,float w,float h,Action fn,int style=0,float size=20){
  bool hot=Add(label,x,y,w,h,fn);Color fg=fn==null?C(0x949494):style==1?paper:style==2?danger:style==3?accent:ink;
  if(style<=2)Box(x,y,w,h,6,fn==null?Tint(ink,8):style==1?(hot?C(0x1876c6):accent):hot?pale:White(166),style==1?Color.Empty:line,1.2f);
  else if(hot)Box(x,y,w,h,9,Tint(ink,15));
  float iw=icon==""?0:size+14,tw=Measure(label,size);
  float start=style==3?x+4:x+(w-tw-iw)/2;
  if(iw>0)IconAt(icon,start+(size+2)/2,y+h/2,size+3,fg);
  Txt(label,start+iw,y+h/2,Math.Max(1,w-iw-(start-x)),size,fg);
 }
 protected void Cap(string key,float x,float y,float w,float h,float fs,bool big){
  Box(x,y,w,h,big?8:5,big?White(229):White(195),Tint(ink,big?40:31),1.2f);
  Txt(key,x,y+h/2-1,w,fs,big?ink:secondary,big,1,true);
 }
 protected void Chord(int key,float x,float cy,float width,bool big){
  if(!big){
   string text=Key.Name(key).Replace("+","  +  ");
   if(Measure(text,19,false,true)>width)text=Key.Name(key).Replace("+"," + ");
   Txt(text,x,cy,width,Measure(text,19,false,true)>width?16:19,ink,false,0,true);return;
  }
  string[] parts=Key.Name(key).Split('+');float fs=25,h=43,gap=32;
  float[] widths=parts.Select(t=>Measure(t,fs,true,true)+55).ToArray();
  float factor=Math.Min(1,width/(widths.Sum()+gap*(parts.Length-1)));
  if(factor<.64f){Txt(Key.Name(key),x,cy,width,big?23:16,ink,true,0,true);return;}
  for(int i=0;i<parts.Length;i++){
   float w=widths[i]*factor;
   Cap(parts[i],x,cy-h*factor/2,w,h*factor,fs*factor,big);x+=w;
   if(i<parts.Length-1){Txt("+",x,cy-2,gap*factor,26*factor,muted,false,1,true);x+=gap*factor;}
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
  else using(var p=Smooth(0,0,ClientSize.Width,ClientSize.Height,14*scale))Region=new Region(p);
  if(old!=null)old.Dispose();
 }
 protected override void OnResize(EventArgs e){
  base.OnResize(e);if(WindowState==FormWindowState.Minimized||!ready)return;
  SizeUI();RoundBounds();Invalidate();
 }
 protected bool ready;
 protected override void OnPaintBackground(PaintEventArgs e){}
 protected override void OnPaint(PaintEventArgs e){
  if(ready)Frame(e.Graphics);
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
  if(msg.Msg==0x317||msg.Msg==0x318){bool old=printing;printing=true;try{base.WndProc(ref msg);}finally{printing=old;}return;}
  if(msg.Msg==0x31e||msg.Msg==0x31a){UseMaterial();Invalidate();}
  base.WndProc(ref msg);if(!ready||msg.Msg!=0x84||msg.Result!=(IntPtr)1)return;
  int point=unchecked((int)msg.LParam.ToInt64());Point p=PointToClient(new Point((short)point,(short)(point>>16)));float x=p.X/scale,y=p.Y/scale;
  if(canSize&&WindowState==FormWindowState.Normal){
   int e=x<7?1:x>W-7?2:0,j=y<7?1:y>H-7?2:0;
   if(e+j>0){msg.Result=(IntPtr)(j==1?12+e:j==2?15+e:9+e);return;}
  }
  if(Movable(x,y)&&Hit(x,y)==null)msg.Result=(IntPtr)2;
 }
 protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.Style|=0x20000|0x80000;if(canSize)cp.Style|=0x10000;return cp;}}
 protected override void Dispose(bool disposing){if(disposing){if(surface!=null)surface.Dispose();foreach(var f in fonts.Values)f.Dispose();}base.Dispose(disposing);}
 internal Surface(){
  DoubleBuffered=false;FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;
  StartPosition=FormStartPosition.CenterScreen;BackColor=back;ForeColor=ink;Font=new Font("Microsoft YaHei UI",10);
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
 }
 protected void MenuAt(IEnumerable<string> items,int active,float x,float y,Action<int> choose){
  var menu=MenuGlass();
  int i=0;foreach(string name in items){int index=i++;var it=menu.Items.Add((active==index?"✓   ":"     ")+name.Replace("&","&&"));
   it.Padding=new Padding(8,6,12,6);it.Click+=delegate{Run(()=>choose(index));Invalidate();};}
  menu.Closed+=delegate{if(IsHandleCreated&&!IsDisposed)BeginInvoke((Action)menu.Dispose);};menu.Show(this,new Point(Px(x),Px(y)));
 }
}
