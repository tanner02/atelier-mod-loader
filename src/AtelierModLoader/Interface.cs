using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
namespace AtelierModLoader {
public static class Palette {
 public static Color Background,Surface,Ink,Muted,Gold,Border,Selection,Sage;
 public static void Set(bool dark){
  Background=ColorTranslator.FromHtml(dark?"#1d2422":"#f3efe4");Surface=ColorTranslator.FromHtml(dark?"#242e2a":"#fffcf4");Ink=ColorTranslator.FromHtml(dark?"#eee9dc":"#303e36");Muted=ColorTranslator.FromHtml(dark?"#a3afa5":"#727e72");Gold=ColorTranslator.FromHtml(dark?"#d0b986":"#876c37");Border=ColorTranslator.FromHtml(dark?"#465449":"#d5cbb4");Selection=ColorTranslator.FromHtml(dark?"#303e35":"#e9eadb");Sage=ColorTranslator.FromHtml(dark?"#b1c9ad":"#456f51");
 }
}
public class AtelierButton:Button {
 public bool Primary;
 bool hovering;
 public AtelierButton(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);Cursor=Cursors.Hand;}
 protected override void OnMouseEnter(EventArgs e){hovering=true;Invalidate();base.OnMouseEnter(e);}
 protected override void OnMouseLeave(EventArgs e){hovering=false;Invalidate();base.OnMouseLeave(e);}
 protected override void OnPaint(PaintEventArgs e){
  Color fill=Primary&&Enabled?Palette.Gold:hovering&&Enabled?Palette.Selection:Palette.Surface;
  Color ink=!Enabled?Palette.Muted:Primary?Palette.Background:Palette.Ink;
  e.Graphics.Clear(fill);using(var pen=new Pen(Enabled?Palette.Gold:Palette.Border))e.Graphics.DrawRectangle(pen,0,0,Width-1,Height-1);
  TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
  if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-4,-4),ink,fill);
 }
}
public class AlchemyMark:Control {
 public AlchemyMark(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
 protected override void OnPaint(PaintEventArgs e){
  e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;float size=Math.Min(Width,Height)-5,x=Width/2f,y=Height/2f,r=size/2f;
  using(var pen=new Pen(Palette.Gold,Math.Max(1,DeviceDpi/96f))){e.Graphics.DrawEllipse(pen,x-r,y-r,size,size);e.Graphics.DrawEllipse(pen,x-r*.72f,y-r*.72f,size*.72f,size*.72f);e.Graphics.DrawPolygon(pen,new[]{new PointF(x,y-r*.87f),new PointF(x+r*.68f,y+r*.48f),new PointF(x-r*.68f,y+r*.48f)});e.Graphics.DrawLine(pen,x-r*.45f,y+r*.17f,x+r*.45f,y+r*.17f);}
  using(var brush=new SolidBrush(Palette.Gold))e.Graphics.FillEllipse(brush,x-2,y-2,4,4);
 }
}
public class ModList:ListBox {
 public ModList(){DrawMode=DrawMode.OwnerDrawFixed;BorderStyle=BorderStyle.None;IntegralHeight=false;ItemHeight=82;SetStyle(ControlStyles.OptimizedDoubleBuffer,true);}
 public void RefreshDpi(int dpi){ItemHeight=(int)Math.Round(82*dpi/96f);Invalidate();}
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);RefreshDpi(DeviceDpi);}
 protected override void OnDrawItem(DrawItemEventArgs e){
  if(e.Index<0)return;Mod mod=(Mod)Items[e.Index];float scale=DeviceDpi/96f;bool selected=(e.State&DrawItemState.Selected)!=0;
  using(var brush=new SolidBrush(selected?Palette.Selection:Palette.Surface))e.Graphics.FillRectangle(brush,e.Bounds);
  int pad=(int)(18*scale),right=(int)(106*scale);
  if(selected)using(var brush=new SolidBrush(Palette.Gold))e.Graphics.FillRectangle(brush,e.Bounds.Left,e.Bounds.Top,(int)(3*scale),e.Bounds.Height);
  using(var title=new Font("Segoe UI Semibold",10.5f))TextRenderer.DrawText(e.Graphics,mod.name,title,new Rectangle(e.Bounds.Left+pad,e.Bounds.Top+(int)(15*scale),e.Bounds.Width-pad-right,(int)(27*scale)),Palette.Ink,TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);
  using(var detail=new Font("Segoe UI",8.5f)){
   string description="v"+mod.version+"   ·   "+mod.files.Count+" files"+(mod.characterMenu?"   ·   Character selector":"   ·   Asset mod");
   TextRenderer.DrawText(e.Graphics,description,detail,new Rectangle(e.Bounds.Left+pad,e.Bounds.Top+(int)(44*scale),e.Bounds.Width-pad-right,(int)(22*scale)),Palette.Muted,TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);
   TextRenderer.DrawText(e.Graphics,mod.enabled?"●  Enabled":"○  Disabled",detail,new Rectangle(e.Bounds.Right-right,e.Bounds.Top,right-(int)(12*scale),e.Bounds.Height),mod.enabled?Palette.Sage:Palette.Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.Right|TextFormatFlags.NoPadding);
  }
  using(var pen=new Pen(Palette.Border))e.Graphics.DrawLine(pen,e.Bounds.Left+pad,e.Bounds.Bottom-1,e.Bounds.Right-pad,e.Bounds.Bottom-1);
  if((e.State&DrawItemState.Focus)!=0)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(e.Bounds,-4,-4),Palette.Gold,Palette.Surface);
 }
 protected override void WndProc(ref Message m){base.WndProc(ref m);if(m.Msg==0xF&&Items.Count==0){using(var graphics=Graphics.FromHwnd(Handle))TextRenderer.DrawText(graphics,"Your next adventure starts here.\n\nDrop a mod ZIP into this window.",Font,ClientRectangle,Palette.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);}}
}
public static class UiHost {
 // Read Framework DPI configuration in a fresh domain, before Forms caches it.
 // This keeps the distributable as a single EXE without a configuration sidecar.
 public static int Run(){
  string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AtelierModLoader","Interface");Directory.CreateDirectory(folder);
  string config=Path.Combine(folder,"Dpi.config");
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("interface/config"))using(var reader=new StreamReader(stream)){string content=reader.ReadToEnd();if(!File.Exists(config)||File.ReadAllText(config)!=content)File.WriteAllText(config,content);}
  var setup=new AppDomainSetup{ApplicationBase=Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),ConfigurationFile=config};
  AppDomain domain=AppDomain.CreateDomain("Atelier.Interface",null,setup);
  try{return domain.ExecuteAssembly(Assembly.GetExecutingAssembly().Location,new[]{"--gui"});}finally{AppDomain.Unload(domain);}
 }
}
}
