using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Surface {
 protected static ContextMenuStrip MenuGlass(){
  var menu=new ContextMenuStrip{ShowImageMargin=false,Font=new Font("Microsoft YaHei UI",10.5f),BackColor=paper,ForeColor=ink};
  StylePopup(menu);return menu;
 }
 protected static void StylePopup(ToolStripDropDown menu){
  menu.Renderer=new PopupRenderer();
  menu.BackColor=paper;menu.ForeColor=ink;
  menu.Opened+=delegate{
   var old=menu.Region;
   using(var path=Smooth(0,0,menu.Width,menu.Height,12))menu.Region=new Region(path);
   if(old!=null)old.Dispose();
   menu.Invalidate();
  };
 }
 class PopupRenderer:ToolStripProfessionalRenderer {
  protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){
   var r=e.ToolStrip.ClientRectangle;
   e.Graphics.FillRectangle(Brushes.White,r);
  }
  protected override void OnRenderImageMargin(ToolStripRenderEventArgs e){}
  protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
   e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
   using(var p=Smooth(1,1,e.ToolStrip.Width-2,e.ToolStrip.Height-2,11))
   using(var pen=new Pen(line,1.3f))e.Graphics.DrawPath(pen,p);
  }
  protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
   if(!e.Item.Selected&&!e.Item.Pressed)return;
   e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
   using(var p=Smooth(3,1,e.Item.Width-6,e.Item.Height-2,9))
   using(var b=new SolidBrush(softBlue))
   using(var pen=new Pen(White(220),1)){e.Graphics.FillPath(b,p);e.Graphics.DrawPath(pen,p);}
  }
  protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
   e.TextColor=e.Item.Enabled?(ink):muted;base.OnRenderItemText(e);
  }
  protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){e.ArrowColor=secondary;base.OnRenderArrow(e);}
 }
}
sealed class Notice:Surface {
 readonly string content;readonly bool confirm;
 internal bool diagnosis,canLocate,canMeasure;
 float scroll,limit;
 internal Notice(string title,string body,bool ask){
  Text=title;content=body;confirm=ask;
  StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
  var screen=Screen.FromPoint(Cursor.Position).WorkingArea;
  float width=body.Length>450?840:670;float height;
  using(var dc=CreateGraphics()){
   scale=Math.Min(Math.Max(.8f,dc.DpiX/130f),Math.Min((screen.Width-32)/width,(screen.Height-48)/330f));
   height=Math.Min((screen.Height-48)/scale,Math.Max(310,dc.MeasureString(body,Face(19,false,false),(int)(width-104)).Height+216));
  }
  ClientSize=new Size(Px(width),Px(height));ready=true;SizeUI();RoundBounds();
 }
 internal static bool ShowText(Form owner,string title,string msg,bool ask=false){
  using(var dlg=new Notice(title,msg,ask)){
   if(owner==null||!owner.Visible){dlg.StartPosition=FormStartPosition.CenterScreen;return dlg.ShowDialog()==DialogResult.OK;}
   return dlg.ShowDialog(owner)==DialogResult.OK;
  }
 }
 protected override bool Movable(float x,float y){return y<72&&x<W-70;}
 protected override void HandleScroll(int n){scroll=Math.Max(0,Math.Min(limit,scroll+n*23));Invalidate();}
 protected override bool ProcessCmdKey(ref Message m,Keys k){
  if(k==Keys.Escape){DialogResult=DialogResult.Cancel;return true;}
  if(k==Keys.Enter&&focus<0){DialogResult=confirm?DialogResult.Cancel:DialogResult.OK;return true;}
  if(k==Keys.PageUp||k==Keys.PageDown||k==Keys.Up||k==Keys.Down){
   HandleScroll(k==Keys.PageUp?-8:k==Keys.PageDown?8:k==Keys.Up?-1:1);return true;
  }
  if(k==(Keys.Control|Keys.C)){Run(()=>Clipboard.SetText(content));return true;}
  return base.ProcessCmdKey(ref m,k);
 }
 protected override void PaintScreen(){
  Brand(20,12,51);Txt(Text,87,38,W-155,23,ink,true);
  Add("x",W-65,11,51,51,Close);IconAt("x",W-40,37,18,ink);
  Box(19,76,W-38,H-165,10,White(214),line);
  float box=H-202;float width=W-104;var font=Face(19,false,false);
  float required=g.MeasureString(content,font,(int)width).Height+5;
  limit=Math.Max(0,required-box);scroll=Math.Min(scroll,limit);
  var s=g.Save();g.SetClip(new RectangleF(43,93,W-84,box));
  using(var b=new SolidBrush(ink))g.DrawString(content,font,b,new RectangleF(45,94-scroll,width,required+30));
  g.Restore(s);
  if(limit>0){
   float h=Math.Max(22,box*box/required);
   Box(W-38,93+(box-h)*scroll/limit,6,h,3,Tint(ink,134));
  }
  ButtonAt("复制内容","list",27,H-69,141,45,()=>Clipboard.SetText(content),4,17);
  if(diagnosis){
   ButtonAt("定位配置","",175,H-69,120,44,canLocate?(Action)(()=>DialogResult=DialogResult.Yes):null,0,17);
   ButtonAt("重新扫描","",305,H-69,120,44,()=>DialogResult=DialogResult.Retry,0,17);
   ButtonAt("实测定位","",435,H-69,120,44,canMeasure?(Action)(()=>DialogResult=DialogResult.Ignore):null,0,17);
   ButtonAt("完成","",W-105,H-69,86,44,()=>DialogResult=DialogResult.OK,1,17);
   return;
  }
  if(confirm)ButtonAt("取消","",W-288,H-70,120,48,()=>DialogResult=DialogResult.Cancel);
  ButtonAt(confirm?"确认":"知道了","",W-151,H-70,126,48,()=>DialogResult=DialogResult.OK,1);
 }
}
