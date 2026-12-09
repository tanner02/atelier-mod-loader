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
public partial class MainForm : Form {
 readonly ModList list = new ModList();
 readonly Label status = new Label(), count = new Label();
 readonly LinkLabel gamePath = new LinkLabel(), theme = new LinkLabel();
 readonly AtelierButton enable = new AtelierButton(), disable = new AtelierButton(), install = new AtelierButton(), uninstall = new AtelierButton();
 readonly ToolTip tips = new ToolTip();
 readonly Config settings;
 bool busy, dark;
 string notice = "";
 DateTime noticeUntil;
 bool checkingWorker,workerCurrent;
#if ATELIER_UPDATER
 bool checkingUpdates,applyingUpdate;
 UpdatePackage pendingUpdate;
 readonly LinkLabel updateLink=new LinkLabel();
 DateTime nextUpdateCheck=DateTime.UtcNow.AddHours(6);
#endif
 public MainForm() {
  settings = File.Exists(ConfigPath) ? Storage.Read<Config>(ConfigPath) : new Config(); dark = settings.darkMode;
  SuspendLayout();
  Text = "Atelier Mod Loader"; ShowIcon = false; StartPosition = FormStartPosition.CenterScreen;
  ClientSize = new Size(900,658); MinimumSize = new Size(780,600); Font = new Font("Segoe UI",10); DoubleBuffered = true;
  var layout = new TableLayoutPanel { Dock=DockStyle.Fill, Padding=new Padding(30,22,30,20), ColumnCount=1, RowCount=8 };
  foreach (float height in new[]{88f,60f,44f,42f}) layout.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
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
  layout.Controls.Add(CreateProfileBar(),0,2);
  var libraryHeading = new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
  libraryHeading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); libraryHeading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160));
  count.Dock=DockStyle.Fill; count.TextAlign=ContentAlignment.MiddleLeft; count.Font=new Font("Segoe UI Semibold",10); count.Margin=Padding.Empty;
  libraryHeading.Controls.Add(count,0,0);
  var add = new LinkLabel {Text="Drop ZIPs here · Add ZIP",AutoSize=true,Anchor=AnchorStyles.Right,Margin=Padding.Empty};
  add.LinkClicked+=(s,e)=>PickZip(); libraryHeading.Controls.Add(add,1,0); layout.Controls.Add(libraryHeading,0,3);
  list.Dock=DockStyle.Fill; list.Margin=Padding.Empty; list.SelectedIndexChanged+=(s,e)=>UpdateStatus();
  list.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Space){SetEnabled(Selected!=null&&!Selected.enabled);e.Handled=true;}};
  list.DoubleClick+=(s,e)=>{if(list.Items.Count==0)PickZip();else ConfigureSelected();};
  list.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Right)list.SelectedIndex=list.IndexFromPoint(e.Location);};
  var menu = new ContextMenuStrip();
  menu.Items.Add("Mod settings…",null,(s,e)=>ConfigureSelected());
  menu.Items.Add("Higher priority",null,(s,e)=>ChangePriority(1));
  menu.Items.Add("Lower priority",null,(s,e)=>ChangePriority(-1));
  menu.Items.Add("Conflicts and compatibility…",null,(s,e)=>ReviewLibrary());
  menu.Items.Add(new ToolStripSeparator());menu.Items.Add("Remove from library",null,(s,e)=>RemoveSelected()); list.ContextMenuStrip=menu;
  menu.Opening+=(s,e)=>{e.Cancel=Selected==null;menu.Items[0].Enabled=menu.Items[1].Enabled=menu.Items[2].Enabled=Selected!=null&&!busy;};
  layout.Controls.Add(list,0,4);
  var actions = new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=5,RowCount=1,Margin=new Padding(0,18,0,0)};
  actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,94)); actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,94)); actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,151)); actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,151));
  enable.Text="Enable";disable.Text="Disable";install.Text="Install loader";uninstall.Text="Uninstall loader";install.Primary=true;
  enable.Click+=(s,e)=>SetEnabled(true);disable.Click+=(s,e)=>SetEnabled(false);install.Click+=(s,e)=>ChangeStartup(true);uninstall.Click+=(s,e)=>ChangeStartup(false);
  actions.Controls.Add(enable,0,0);actions.Controls.Add(disable,1,0);actions.Controls.Add(settingsLink,2,0);actions.Controls.Add(install,3,0);actions.Controls.Add(uninstall,4,0);
  foreach(Control button in actions.Controls){button.Dock=DockStyle.Fill;button.Margin=new Padding(0,0,8,0);}uninstall.Margin=Padding.Empty;
  layout.Controls.Add(actions,0,5);
  status.Dock=DockStyle.Fill;status.AutoEllipsis=true;status.TextAlign=ContentAlignment.MiddleLeft;status.Margin=Padding.Empty;layout.Controls.Add(status,0,6);
  var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,Margin=Padding.Empty};
  footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,115));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,75));
  footer.Controls.Add(new Label{Text="Unpacked once. Ready for your next adventure.",AutoSize=true,Font=new Font("Segoe UI",8.5f),Tag="muted",Margin=Padding.Empty},0,0);
  var log=new LinkLabel{Text="View log",AutoSize=true,Anchor=AnchorStyles.Top|AnchorStyles.Right,Font=new Font("Segoe UI",8.5f),Margin=Padding.Empty};
#if ATELIER_UPDATER
  updateLink.Text="Check updates";updateLink.AutoSize=true;updateLink.Anchor=AnchorStyles.Top|AnchorStyles.Right;updateLink.Font=new Font("Segoe UI",8.5f);updateLink.Margin=Padding.Empty;updateLink.LinkClicked+=(s,e)=>CheckUpdates(true);footer.Controls.Add(updateLink,1,0);
#endif
  log.LinkClicked+=(s,e)=>{string path=Path.Combine(Storage.Root,"session.log");ShowText("Loader log",File.Exists(path)?File.ReadAllText(path):"No log entries yet.");};
  var information=new ContextMenuStrip();information.Items.Add("Bundled runtime licenses",null,(s,e)=>{using var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("licenses/ThirdPartyNotices.txt");using var reader=new StreamReader(stream);ShowText("Bundled .NET licenses",reader.ReadToEnd());});log.ContextMenuStrip=information;
  footer.Controls.Add(log,2,0);layout.Controls.Add(footer,0,7);
  Controls.Add(layout); EnableDrop(this); ApplyTheme();
  var timer=new System.Windows.Forms.Timer{Interval=1000};timer.Tick+=(s,e)=>UpdateStatus();timer.Start();
  FormClosed+=(s,e)=>{timer.Dispose();tips.Dispose();};Shown+=(s,e)=>{
#if ATELIER_UPDATER
   if(Program.UpdateConfirmation!=null)Updates.Confirm(Program.UpdateConfirmation);
#endif
   RefreshMods(null);RefreshProfiles();Recover();
#if ATELIER_UPDATER
   CheckUpdates(false);
#endif
  };
  DpiChanged+=(s,e)=>list.RefreshDpi(e.DeviceDpiNew);
  AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;ResumeLayout(true);
 }
 static string ConfigPath {get{return Path.Combine(Storage.Root,"settings.json");}}
 Mod Selected {get{return list.SelectedItem as Mod;}}
 void SaveSettings(){Storage.Save(ConfigPath,settings);}
 void Notify(string message){notice=message;noticeUntil=DateTime.UtcNow.AddSeconds(12);UpdateStatus();}
 void Error(Exception error){MessageBox.Show(this,error.Message,"Atelier Mod Loader",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
 void ShowText(string title,string text){using var window=new Form{Text=title,ClientSize=new Size(780,480),StartPosition=FormStartPosition.CenterParent,BackColor=Palette.Background,ForeColor=Palette.Ink,ShowIcon=false,Font=new Font("Segoe UI",10)};window.Controls.Add(new TextBox{Text=text,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,Dock=DockStyle.Fill,BackColor=Palette.Surface,ForeColor=Palette.Ink,BorderStyle=BorderStyle.None,Font=new Font("Consolas",9)});window.ShowDialog(this);}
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
  catch(Exception e){Error(e);}finally{list.EndUpdate();UpdateLibrarySummary();UpdateStatus();}
 }
 void ChooseGame(){if(busy)return;using(var dialog=new FolderBrowserDialog{Description="Select the folder containing AtelierReslerianaRW.exe",SelectedPath=settings.gamePath})if(dialog.ShowDialog()==DialogResult.OK)try{Sessions.ValidateGame(dialog.SelectedPath);settings.gamePath=dialog.SelectedPath;SaveSettings();Recover();UpdateStatus();}catch(Exception e){Error(e);}}
 void PickZip(){if(busy)return;using(var dialog=new OpenFileDialog{Filter="Mod packages (*.zip)|*.zip",Multiselect=true})if(dialog.ShowDialog()==DialogResult.OK)ImportFiles(dialog.FileNames);}
 async void ImportFiles(string[] paths){
  if(busy)return;busy=true;UpdateStatus();string selected=null;
  try{foreach(string path in paths){status.Text="Unpacking "+Path.GetFileName(path)+"…";Mod mod=await Task.Run(()=>Storage.Import(path));selected=mod.id;}ModManagement.MarkCustom();RefreshProfiles();Startup.Sync(settings.gamePath);Notify("Mod imported. Its extracted files are ready to use.");}
  catch(Exception e){Error(e);}finally{busy=false;RefreshMods(selected);}
 }
 void SetEnabled(bool value){
  if(busy||Selected==null)return;var mod=Selected;bool before=mod.enabled;
  try{mod.enabled=value;Storage.Save(Path.Combine(Storage.ModFolder(mod),"installed.json"),mod);ModManagement.MarkCustom();RefreshProfiles();Startup.Sync(settings.gamePath);Notify(mod.name+(value?" enabled.":" disabled.")+" Applies on the next launch.");}
  catch(Exception e){mod.enabled=before;try{Storage.Save(Path.Combine(Storage.ModFolder(mod),"installed.json"),mod);}catch{}Error(e);}
  int index=list.SelectedIndex;if(index>=0){list.Items[index]=mod;list.SelectedIndex=index;}list.Invalidate();UpdateLibrarySummary();UpdateStatus();
 }
 void RemoveSelected(){
  if(busy||Selected==null)return;var mod=Selected;
  if(Sessions.GameRunning()){Notify("Close the game before removing files from the mod library.");return;}
  if(MessageBox.Show(this,"Remove "+mod.name+" from the library?","Remove mod",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
  try{Directory.Delete(Storage.ModFolder(mod),true);ModManagement.MarkCustom();RefreshProfiles();Startup.Sync(settings.gamePath);RefreshMods(null);}catch(Exception e){Error(e);}
 }
 void Recover(){if(String.IsNullOrEmpty(settings.gamePath)||Sessions.GameRunning())return;try{using(var lease=Sessions.Acquire(settings.gamePath))Sessions.Restore(settings.gamePath,s=>{});}catch(Exception e){Error(e);}}
#if ATELIER_UPDATER
 async void CheckUpdates(bool manual){
  if(checkingUpdates||applyingUpdate)return;checkingUpdates=true;nextUpdateCheck=DateTime.UtcNow.AddHours(6);updateLink.Enabled=false;
  if(manual)Notify("Checking for loader updates…");
  try{var package=await Updates.Check(manual);if(IsDisposed)return;if(package!=null){pendingUpdate=package;Notify("Update downloaded. Installation will wait until the game is closed.");}else if(manual)Notify("The loader is up to date.");}
  catch(Exception e){Updates.Log("Update check: "+e.Message);if(manual&&!IsDisposed)Notify("Could not check for updates. Please try again later.");}
  finally{checkingUpdates=false;if(!IsDisposed){updateLink.Enabled=true;UpdateStatus();}}
 }
 async void ApplyUpdate(){
  if(applyingUpdate||pendingUpdate==null||busy||checkingWorker||Sessions.GameRunning())return;
  applyingUpdate=true;busy=true;UpdateStatus();status.Text="Installing loader update…";
  try{await Updates.BeginInstall(pendingUpdate,settings.gamePath);Close();}
  catch(Exception e){Updates.Log("Update installation: "+e.Message);pendingUpdate=null;Notify("Update deferred. Your current loader is unchanged.");}
  finally{busy=false;applyingUpdate=false;if(!IsDisposed)UpdateStatus();}
 }
#endif
 async void RefreshWorker(){
  if(checkingWorker||workerCurrent||busy||Sessions.GameRunning())return;checkingWorker=true;busy=true;UpdateStatus();
  try{string game=settings.gamePath;await Task.Run(()=>{if(Startup.Installed(game)){string worker=Path.Combine(Startup.Folder(game),"AtelierModLoader.exe");if(!File.Exists(worker)||Storage.Hash(worker)!=Storage.Hash(AppPaths.Executable))Startup.Install(game);}});workerCurrent=true;}
  catch(Exception e){Storage.Log("Installed loader refresh: "+e.Message);workerCurrent=true;}
  finally{checkingWorker=false;busy=false;if(!IsDisposed)UpdateStatus();}
 }
 async void ChangeStartup(bool value){
  if(busy)return;if(String.IsNullOrEmpty(settings.gamePath)){ChooseGame();if(String.IsNullOrEmpty(settings.gamePath))return;}
  busy=true;UpdateStatus();status.Text=value?"Installing loader…":"Uninstalling loader…";
  try{await Task.Run(()=>{if(value)Startup.Install(settings.gamePath);else Startup.Uninstall(settings.gamePath);});Notify(value?"Loader installed. Launch your game normally.":"Loader uninstalled. Your mod library is kept.");}
  catch(Exception e){Error(e);}finally{busy=false;UpdateStatus();}
 }
 void UpdateStatus(){
  bool running=Sessions.GameRunning(),installed=Startup.Installed(settings.gamePath);Mod mod=Selected;
  enable.Enabled=!busy&&mod!=null&&!mod.enabled;disable.Enabled=!busy&&mod!=null&&mod.enabled;
  settingsLink.Enabled=!busy&&mod!=null;profiles.Enabled=!busy;profileMenu.Enabled=!busy;libraryReview.Enabled=!busy;
  install.Enabled=!busy&&!running;uninstall.Enabled=!busy&&!running&&installed;list.Enabled=!busy;gamePath.Enabled=!busy;theme.Enabled=!busy;
  string pathText=String.IsNullOrEmpty(settings.gamePath)?"Choose your Resleriana game folder…":settings.gamePath;if(gamePath.Text!=pathText){gamePath.Text=pathText;tips.SetToolTip(gamePath,pathText);}
  int enabled=list.Items.Cast<Mod>().Count(m=>m.enabled);count.Text="Your mods"+(list.Items.Count==0?"":"  ·  "+enabled+" enabled");
  if(busy)return;if(DateTime.UtcNow<noticeUntil)status.Text=notice;else status.Text=installed?(running?"Loader active. Changes apply on your next launch.":"Loader installed. Launch your game normally."):"Install the loader once, then launch your game as usual.";
  if(!workerCurrent&&!running&&!checkingWorker){RefreshWorker();return;}
#if ATELIER_UPDATER
  if(pendingUpdate!=null&&!running&&!checkingWorker&&!applyingUpdate)ApplyUpdate();
  else if(DateTime.UtcNow>=nextUpdateCheck&&!checkingUpdates&&!applyingUpdate)CheckUpdates(false);
#endif
 }
}
public static class Program {
#if ATELIER_UPDATER
 public static string UpdateConfirmation;
#endif
 [STAThread]public static int Main(string[] args){
#if ATELIER_UPDATER
  if(Environment.GetEnvironmentVariable("ATELIER_LOADER_UPDATE_FIXTURE")=="1"&&Environment.GetEnvironmentVariable("ATELIER_LOADER_TEST_ROOT") is string testRoot)Storage.Root=Path.GetFullPath(testRoot);
#endif
  Directory.CreateDirectory(Storage.Root);
  if(args.Length==1&&args[0]=="--ui-test-fixture")SelfTest.PrepareUiFixture();
  if(args.Length==2&&(args[0]=="--install-loader"||args[0]=="--uninstall-loader")){
   try{Storage.UnpackRuntime();if(args[0]=="--install-loader")Startup.Install(args[1]);else Startup.Uninstall(args[1]);return 0;}catch(Exception error){Storage.Log(error.Message);return 1;}
  }
#if ATELIER_UPDATER
  if(args.Length==6&&args[0]=="--apply-update")return Updates.Apply(args);
  if(args.Length==2&&args[0]=="--update-confirm"){
   if(Environment.GetEnvironmentVariable("ATELIER_LOADER_UPDATE_FIXTURE")=="1"){Updates.Confirm(args[1]);return 0;}
   UpdateConfirmation=args[1];
  }
#else
  if(args.Length>0&&(args[0]=="--apply-update"||args[0]=="--update-confirm"))return 2;
#endif
  if(args.Length==3&&args[0]=="--startup")return Startup.Run(Int32.Parse(args[1]),args[2]);
  if(args.Length>0&&args[0]=="--self-test")return SelfTest.Run(args);
  if(args.Length>1&&args[0]=="--session")return Sessions.Run(args[1],args.Skip(2).ToArray());
  try{using(var lease=new MutexLease("Local\\AtelierModLoader-GUI")){Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Storage.UnpackRuntime();Application.Run(new MainForm());}return 0;}
  catch(Exception e){MessageBox.Show(e.Message,"Atelier Mod Loader");return 1;}
 }
}
public sealed class MutexLease:IDisposable {
 readonly Mutex mutex;
 public MutexLease(string name,int timeout=0){mutex=new Mutex(false,name);bool owned;try{owned=mutex.WaitOne(timeout);}catch(AbandonedMutexException){owned=true;}if(!owned){mutex.Dispose();throw new IOException("Another loader session or window is using this game.");}}
 public void Dispose(){mutex.ReleaseMutex();mutex.Dispose();}
}
}
