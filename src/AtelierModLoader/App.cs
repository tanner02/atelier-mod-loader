using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.InteropServices;
namespace AtelierModLoader {
public class MainForm : Form {
 readonly ModList list = new ModList();
 readonly Label status = new Label(), count = new Label();
 readonly LinkLabel gamePath = new LinkLabel(), theme = new LinkLabel();
 readonly AtelierButton enable = new AtelierButton(), disable = new AtelierButton(), install = new AtelierButton(), uninstall = new AtelierButton();
 readonly ToolTip tips = new ToolTip();
 readonly Config settings;
 bool busy, dark;
 string notice = "";
 DateTime noticeUntil;
 public MainForm() {
  settings = File.Exists(ConfigPath) ? Storage.Read<Config>(ConfigPath) : new Config(); dark = settings.darkMode;
  SuspendLayout();
  Text = "Atelier Mod Loader"; ShowIcon = false; StartPosition = FormStartPosition.CenterScreen;
  ClientSize = new Size(860,586); MinimumSize = new Size(720,520); Font = new Font("Segoe UI",10); DoubleBuffered = true;
  var layout = new TableLayoutPanel { Dock=DockStyle.Fill, Padding=new Padding(30,22,30,20), ColumnCount=1, RowCount=7 };
  foreach (float height in new[]{88f,60f,42f}) layout.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
  layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  foreach (float height in new[]{64f,27f,25f}) layout.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
  var header = new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1};
  header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,72)); header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,90));
  header.Controls.Add(new AlchemyMark {Dock=DockStyle.Fill, Margin=new Padding(0,0,14,18)},0,0);
  var heading = new TableLayoutPanel {Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,Margin=Padding.Empty};
  heading.RowStyles.Add(new RowStyle(SizeType.Absolute,43)); heading.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  heading.Controls.Add(new Label {Text="Atelier",Font=new Font("Georgia",27),AutoSize=true,Margin=Padding.Empty},0,0);
  heading.Controls.Add(new Label {Text="MOD LIBRARY  /  RESLERIANA",Font=new Font("Segoe UI",9),AutoSize=true,Tag="muted",Margin=new Padding(1,4,0,0)},0,1);
  header.Controls.Add(heading,1,0);
  theme.AutoSize=true; theme.Anchor=AnchorStyles.Top|AnchorStyles.Right; theme.Margin=new Padding(0,8,0,0);
  theme.LinkClicked+=(s,e)=>{dark=!dark;settings.darkMode=dark;SaveSettings();ApplyTheme();}; header.Controls.Add(theme,2,0); layout.Controls.Add(header,0,0);
  var location = new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(0,0,0,8)};
  location.RowStyles.Add(new RowStyle(SizeType.Absolute,22)); location.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  location.Controls.Add(new Label {Text="GAME FOLDER",AutoSize=true,Font=new Font("Segoe UI",8),Tag="muted",Margin=Padding.Empty},0,0);
  gamePath.Dock=DockStyle.Fill; gamePath.AutoEllipsis=true; gamePath.UseMnemonic=false; gamePath.Margin=Padding.Empty;
  gamePath.LinkClicked+=(s,e)=>ChooseGame(); location.Controls.Add(gamePath,0,1); layout.Controls.Add(location,0,1);
  var libraryHeading = new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
  libraryHeading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); libraryHeading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160));
  count.Dock=DockStyle.Fill; count.TextAlign=ContentAlignment.MiddleLeft; count.Font=new Font("Segoe UI Semibold",10); count.Margin=Padding.Empty;
  libraryHeading.Controls.Add(count,0,0);
  var add = new LinkLabel {Text="Drop ZIPs here · Add ZIP",AutoSize=true,Anchor=AnchorStyles.Right,Margin=Padding.Empty};
  add.LinkClicked+=(s,e)=>PickZip(); libraryHeading.Controls.Add(add,1,0); layout.Controls.Add(libraryHeading,0,2);
  list.Dock=DockStyle.Fill; list.Margin=Padding.Empty; list.SelectedIndexChanged+=(s,e)=>UpdateStatus();
  list.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Space){SetEnabled(Selected!=null&&!Selected.enabled);e.Handled=true;}};
  list.DoubleClick+=(s,e)=>{if(list.Items.Count==0)PickZip();};
  var menu = new ContextMenuStrip(); menu.Items.Add("Remove from library",null,(s,e)=>RemoveSelected()); list.ContextMenuStrip=menu;
  layout.Controls.Add(list,0,3);
  var actions = new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=5,RowCount=1,Margin=new Padding(0,18,0,0)};
  actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,94)); actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,94)); actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,151)); actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,151));
  enable.Text="Enable";disable.Text="Disable";install.Text="Install loader";uninstall.Text="Uninstall loader";install.Primary=true;
  enable.Click+=(s,e)=>SetEnabled(true);disable.Click+=(s,e)=>SetEnabled(false);install.Click+=(s,e)=>ChangeStartup(true);uninstall.Click+=(s,e)=>ChangeStartup(false);
  actions.Controls.Add(enable,0,0);actions.Controls.Add(disable,1,0);actions.Controls.Add(install,3,0);actions.Controls.Add(uninstall,4,0);
  foreach(Control button in actions.Controls){button.Dock=DockStyle.Fill;button.Margin=new Padding(0,0,8,0);}uninstall.Margin=Padding.Empty;
  layout.Controls.Add(actions,0,4);
  status.Dock=DockStyle.Fill;status.AutoEllipsis=true;status.TextAlign=ContentAlignment.MiddleLeft;status.Margin=Padding.Empty;layout.Controls.Add(status,0,5);
  var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,Margin=Padding.Empty};
  footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,75));
  footer.Controls.Add(new Label{Text="Unpacked once. Ready for your next adventure.",AutoSize=true,Font=new Font("Segoe UI",8.5f),Tag="muted",Margin=Padding.Empty},0,0);
  var log=new LinkLabel{Text="View log",AutoSize=true,Anchor=AnchorStyles.Top|AnchorStyles.Right,Font=new Font("Segoe UI",8.5f),Margin=Padding.Empty};
  log.LinkClicked+=(s,e)=>{string path=Path.Combine(Storage.Root,"session.log");if(File.Exists(path))Process.Start(new ProcessStartInfo(path){UseShellExecute=true});};footer.Controls.Add(log,1,0);layout.Controls.Add(footer,0,6);
  Controls.Add(layout); EnableDrop(this); ApplyTheme();
  var timer=new System.Windows.Forms.Timer{Interval=1000};timer.Tick+=(s,e)=>UpdateStatus();timer.Start();
  FormClosed+=(s,e)=>{timer.Dispose();tips.Dispose();};Shown+=(s,e)=>{RefreshMods(null);Recover();File.WriteAllText(Path.Combine(Storage.Root,"Interface","Display.txt"),"DPI="+DeviceDpi+" Client="+ClientSize+" Auto="+AutoScaleDimensions+" Current="+CurrentAutoScaleDimensions+" Font="+Font.Size);};
  DpiChanged+=(s,e)=>list.RefreshDpi(e.DeviceDpiNew);
  AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;ResumeLayout(true);
 }
 static string ConfigPath {get{return Path.Combine(Storage.Root,"settings.json");}}
 Mod Selected {get{return list.SelectedItem as Mod;}}
 void SaveSettings(){Storage.Save(ConfigPath,settings);}
 void Notify(string message){notice=message;noticeUntil=DateTime.UtcNow.AddSeconds(12);UpdateStatus();}
 void Error(Exception error){MessageBox.Show(this,error.Message,"Atelier Mod Loader",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
 void ApplyTheme(){
  Palette.Set(dark);theme.Text=dark?"Light mode":"Dark mode";
  Action<Control> paint=null;paint=control=>{
   control.BackColor=Palette.Background;control.ForeColor=(string)control.Tag=="muted"?Palette.Muted:Palette.Ink;
   var link=control as LinkLabel;if(link!=null){link.LinkBehavior=LinkBehavior.HoverUnderline;link.LinkColor=Palette.Gold;link.ActiveLinkColor=Palette.Ink;link.VisitedLinkColor=Palette.Gold;}
   foreach(Control child in control.Controls)paint(child);control.Invalidate();
  };paint(this);list.BackColor=Palette.Surface;
  if(IsHandleCreated){int value=dark?1:0;DwmSetWindowAttribute(Handle,20,ref value,4);}
 }
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);int value=dark?1:0;DwmSetWindowAttribute(Handle,20,ref value,4);}
 void EnableDrop(Control control){control.AllowDrop=true;control.DragEnter+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};control.DragDrop+=(s,e)=>ImportFiles((string[])e.Data.GetData(DataFormats.FileDrop));foreach(Control child in control.Controls)EnableDrop(child);}
 void RefreshMods(string selected){
  list.BeginUpdate();list.Items.Clear();
  try{foreach(var mod in Storage.Mods())list.Items.Add(mod);if(list.Items.Count>0){list.SelectedIndex=0;if(selected!=null)for(int i=0;i<list.Items.Count;i++)if(((Mod)list.Items[i]).id==selected)list.SelectedIndex=i;}}
  catch(Exception e){Error(e);}finally{list.EndUpdate();UpdateStatus();}
 }
 void ChooseGame(){if(busy)return;using(var dialog=new FolderBrowserDialog{Description="Select the folder containing AtelierReslerianaRW.exe",SelectedPath=settings.gamePath})if(dialog.ShowDialog()==DialogResult.OK)try{Sessions.ValidateGame(dialog.SelectedPath);settings.gamePath=dialog.SelectedPath;SaveSettings();Recover();UpdateStatus();}catch(Exception e){Error(e);}}
 void PickZip(){if(busy)return;using(var dialog=new OpenFileDialog{Filter="Mod packages (*.zip)|*.zip",Multiselect=true})if(dialog.ShowDialog()==DialogResult.OK)ImportFiles(dialog.FileNames);}
 async void ImportFiles(string[] paths){
  if(busy)return;busy=true;UpdateStatus();string selected=null;
  try{foreach(string path in paths){status.Text="Unpacking "+Path.GetFileName(path)+"…";Mod mod=await Task.Run(()=>Storage.Import(path));selected=mod.id;}Startup.Sync(settings.gamePath);Notify("Mod imported. Its extracted files are ready to use.");}
  catch(Exception e){Error(e);}finally{busy=false;RefreshMods(selected);}
 }
 void SetEnabled(bool value){
  if(busy||Selected==null)return;var mod=Selected;bool before=mod.enabled;
  try{mod.enabled=value;Storage.Save(Path.Combine(Storage.ModFolder(mod),"installed.json"),mod);Startup.Sync(settings.gamePath);Notify(mod.name+(value?" enabled.":" disabled.")+" Applies on the next launch.");}
  catch(Exception e){mod.enabled=before;try{Storage.Save(Path.Combine(Storage.ModFolder(mod),"installed.json"),mod);}catch{}Error(e);}
  int index=list.SelectedIndex;if(index>=0){list.Items[index]=mod;list.SelectedIndex=index;}list.Invalidate();UpdateStatus();
 }
 void RemoveSelected(){
  if(busy||Selected==null)return;var mod=Selected;
  if(MessageBox.Show(this,"Remove "+mod.name+" from the library?","Remove mod",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
  try{Directory.Delete(Storage.ModFolder(mod),true);Startup.Sync(settings.gamePath);RefreshMods(null);}catch(Exception e){Error(e);}
 }
 void Recover(){if(String.IsNullOrEmpty(settings.gamePath)||Sessions.GameRunning())return;try{using(var lease=Sessions.Acquire(settings.gamePath))Sessions.Restore(settings.gamePath,s=>{});}catch(Exception e){Error(e);}}
 async void ChangeStartup(bool value){
  if(busy)return;if(String.IsNullOrEmpty(settings.gamePath)){ChooseGame();if(String.IsNullOrEmpty(settings.gamePath))return;}
  busy=true;UpdateStatus();status.Text=value?"Installing loader…":"Uninstalling loader…";
  try{await Task.Run(()=>{if(value)Startup.Install(settings.gamePath);else Startup.Uninstall(settings.gamePath);});Notify(value?"Loader installed. Launch your game normally.":"Loader uninstalled. Your mod library is kept.");}
  catch(Exception e){Error(e);}finally{busy=false;UpdateStatus();}
 }
 void UpdateStatus(){
  bool running=Sessions.GameRunning(),installed=Startup.Installed(settings.gamePath);Mod mod=Selected;
  enable.Enabled=!busy&&mod!=null&&!mod.enabled;disable.Enabled=!busy&&mod!=null&&mod.enabled;
  install.Enabled=!busy&&!running;uninstall.Enabled=!busy&&!running&&installed;list.Enabled=!busy;gamePath.Enabled=!busy;theme.Enabled=!busy;
  gamePath.Text=String.IsNullOrEmpty(settings.gamePath)?"Choose your Resleriana game folder…":settings.gamePath;tips.SetToolTip(gamePath,gamePath.Text);
  int enabled=list.Items.Cast<Mod>().Count(m=>m.enabled);count.Text="Your mods"+(list.Items.Count==0?"":"  ·  "+enabled+" enabled");
  if(busy)return;if(DateTime.UtcNow<noticeUntil)status.Text=notice;else status.Text=installed?(running?"Loader active. Changes apply on your next launch.":"Loader installed. Launch your game normally."):"Install the loader once, then launch your game as usual.";
 }
}
public static class Program {
 [STAThread]public static int Main(string[] args){
  if(args.Length==0)return UiHost.Run();Directory.CreateDirectory(Storage.Root);
  if(args.Length==3&&args[0]=="--startup")return Startup.Run(Int32.Parse(args[1]),args[2]);
  if(args.Length>0&&args[0]=="--self-test")return SelfTest.Run(args);
  if(args.Length>1&&args[0]=="--session")return Sessions.Run(args[1],args.Skip(2).ToArray());
  try{using(var lease=new MutexLease("Local\\AtelierModLoader-GUI")){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Storage.UnpackRuntime();Application.Run(new MainForm());}return 0;}
  catch(Exception e){MessageBox.Show(e.Message,"Atelier Mod Loader");return 1;}
 }
}
public sealed class MutexLease:IDisposable {
 readonly Mutex mutex;
 public MutexLease(string name,int timeout=0){mutex=new Mutex(false,name);bool owned;try{owned=mutex.WaitOne(timeout);}catch(AbandonedMutexException){owned=true;}if(!owned){mutex.Dispose();throw new IOException("Another loader session or window is using this game.");}}
 public void Dispose(){mutex.ReleaseMutex();mutex.Dispose();}
}
}
