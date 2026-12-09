using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AtelierModLoader {
public partial class MainForm {
 readonly ComboBox profiles=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,Dock=DockStyle.Fill,AccessibleName="Mod profile"};
 readonly LinkLabel profileMenu=new LinkLabel {Text="Manage…",AutoSize=true,Anchor=AnchorStyles.Left};
 readonly LinkLabel libraryReview=new LinkLabel {Text="Review library",AutoSize=true,Anchor=AnchorStyles.Right};
 readonly LinkLabel settingsLink=new LinkLabel {Text="Settings…",AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(8,10,0,0)};
 bool refreshingProfiles;
 class ProfileChoice {public string Id,Name;public override string ToString()=>Name;}
 Control CreateProfileBar(){
  var panel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Margin=new Padding(0,0,0,8)};
  panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,64));panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,85));panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,170));
  panel.Controls.Add(new Label{Text="PROFILE",Font=new Font("Segoe UI",8),Tag="muted",AutoSize=true,Anchor=AnchorStyles.Left},0,0);
  panel.Controls.Add(profiles,1,0);panel.Controls.Add(profileMenu,2,0);panel.Controls.Add(libraryReview,3,0);
  profiles.SelectionChangeCommitted+=(s,e)=>SwitchProfile();profileMenu.LinkClicked+=(s,e)=>ManageProfiles();libraryReview.LinkClicked+=(s,e)=>ReviewLibrary();settingsLink.LinkClicked+=(s,e)=>ConfigureSelected();return panel;
 }
 void RefreshProfiles(){
  refreshingProfiles=true;
  try{var store=ModManagement.LoadProfiles();profiles.Items.Clear();profiles.Items.Add(new ProfileChoice{Id="",Name="Custom"});profiles.Items.Add(new ProfileChoice{Id="vanilla",Name="Vanilla"});foreach(var profile in store.profiles)profiles.Items.Add(new ProfileChoice{Id=profile.id,Name=profile.name});profiles.SelectedIndex=0;for(int i=1;i<profiles.Items.Count;i++)if(((ProfileChoice)profiles.Items[i]).Id==store.activeId)profiles.SelectedIndex=i;}
  catch(Exception e){Error(e);}finally{refreshingProfiles=false;}
 }
 void SwitchProfile(){
  if(busy||refreshingProfiles||!(profiles.SelectedItem is ProfileChoice choice))return;
  try{if(choice.Id==""){ModManagement.MarkCustom();return;}var result=ModManagement.ApplyProfile(choice.Id);if(result.missingMods.Count>0)throw new IOException("This profile needs mods that are no longer in the library. Re-import them first.\n\n"+String.Join("\n",result.missingMods));Startup.Sync(settings.gamePath);RefreshMods(null);Notify(choice.Name+" applied. Changes take effect on the next launch.");}
  catch(Exception e){Error(e);}finally{RefreshProfiles();}
 }
 void ManageProfiles(){
  if(busy)return;
  using var window=DialogStyle.Window("Profiles",new Size(490,320));
  var body=DialogStyle.Body(window);
  body.Controls.Add(DialogStyle.Paragraph("Save enabled mods, priority, and settings together. Switching profiles applies to your next game launch."));
  var names=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDown,AccessibleName="Profile name",Margin=new Padding(0,12,0,12)};
  foreach(var p in ModManagement.LoadProfiles().profiles.Where(p=>p.id!="vanilla"))names.Items.Add(new ProfileChoice{Id=p.id,Name=p.name});
  body.Controls.Add(names);names.Text=profiles.Text=="Custom"||profiles.Text=="Vanilla"?"My adventure":profiles.Text;
  var save=DialogStyle.Button("Save current",()=>{try{ModManagement.SaveProfile(names.Text,Storage.Mods());RefreshProfiles();window.DialogResult=DialogResult.OK;}catch(Exception e){Error(e);}},true);
  var remove=DialogStyle.Button("Delete profile",()=>{try{var p=ModManagement.LoadProfiles().profiles.FirstOrDefault(x=>x.name==names.Text&&x.id!="vanilla");if(p==null)throw new IOException("Select a saved profile first.");ModManagement.DeleteProfile(p.id);RefreshProfiles();window.DialogResult=DialogResult.OK;}catch(Exception e){Error(e);}});
  DialogStyle.Actions(window,save,remove,DialogStyle.Button("Close",()=>window.Close()));DialogStyle.Paint(window);busy=true;UpdateStatus();try{window.ShowDialog(this);}finally{busy=false;UpdateStatus();}
 }
 void ChangePriority(int direction){
  if(busy||Selected==null)return;string id=Selected.id;
  try{ModManagement.MovePriority(Storage.Mods(),id,-direction);Startup.Sync(settings.gamePath);RefreshMods(id);RefreshProfiles();Notify("Priority updated. Review overlapping files before the next launch.");}catch(Exception e){Error(e);}
 }
 void UpdateLibrarySummary(){
  try{var mods=list.Items.Cast<Mod>().ToList();var conflicts=ModManagement.FindConflicts(mods).Count(c=>!c.identical);libraryReview.Text=conflicts==0?"Review library":conflicts+" file conflict"+(conflicts==1?"":"s");tips.SetToolTip(libraryReview,"View overlapping files, priority, and game compatibility.");}catch{libraryReview.Text="Review library";}
 }
 void ReviewLibrary(){if(busy)return;try{ReviewLibraryCore();}catch(Exception error){Error(error);}}
 void ReviewLibraryCore(){
  if(busy)return;
  var mods=Storage.Mods();var conflicts=ModManagement.FindConflicts(mods);
  using var window=DialogStyle.Window("Library review",new Size(790,540));
  var body=DialogStyle.Body(window);
  var intro=DialogStyle.Paragraph("Higher priority wins. Right-click a mod to move it higher or lower. Identical replacements share a file. Confirming applies only to the exact conflicts shown here; changing mods or their order requires a fresh review.");body.Controls.Add(intro);
  var report=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,Font=new Font("Segoe UI",10),AccessibleName="Conflicts and compatibility report"};
  var lines=new List<string>();
  lines.Add("PRIORITY — highest first");foreach(var m in ModManagement.Ordered(mods))lines.Add("  "+m.name+(m.enabled?"":" (disabled)"));
  lines.Add("");lines.Add("FILE CONFLICTS");if(conflicts.Count==0)lines.Add("  No overlapping files.");
  foreach(var c in conflicts){lines.Add(c.path);lines.Add(c.identical?"  Identical content; shared safely.":"  Uses: "+c.winner.name);lines.Add("  Providers: "+String.Join(", ",c.providers.Select(m=>m.name)));lines.Add("");}
  report.Text=String.Join(Environment.NewLine,lines)+Environment.NewLine+Environment.NewLine+"Checking game compatibility…";
  body.Controls.Add(report);body.RowStyles.Add(new RowStyle(SizeType.AutoSize));body.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  var confirm=DialogStyle.Button("Use this priority",()=>{try{ModManagement.AcceptConflicts(mods);Startup.Sync(settings.gamePath);Notify("File priority confirmed for the current mods.");window.DialogResult=DialogResult.OK;}catch(Exception e){Error(e);}},true);
  confirm.Enabled=conflicts.Any(c=>!c.identical);DialogStyle.Actions(window,confirm,DialogStyle.Button("Close",()=>window.Close()));
  DialogStyle.Paint(window);
  window.Shown+=async(s,e)=>{try{var issues=await Task.Run(()=>CompatibilityReport(settings.gamePath,mods));if(!window.IsDisposed)report.Text=String.Join(Environment.NewLine,lines)+Environment.NewLine+Environment.NewLine+"GAME COMPATIBILITY"+Environment.NewLine+issues;}catch(Exception error){if(!window.IsDisposed)report.AppendText(Environment.NewLine+error.Message);}};
  busy=true;UpdateStatus();try{window.ShowDialog(this);}finally{busy=false;UpdateStatus();}
 }
 static string CompatibilityReport(string game,List<Mod> mods){
  if(String.IsNullOrEmpty(game))return "Choose your game folder to check compatibility.";
  var issues=ModManagement.CheckCompatibility(game,mods);var lines=issues.Select(i=>(i.error?"BLOCKED: ":"Note: ")+i.message).ToList();
  if(mods.Any(m=>m.enabled&&m.characterMenu))try{Sessions.ValidateRuntime(game,mods.Where(m=>m.enabled).ToList());lines.Add("Character Menu: exact game-build checks passed.");}catch(Exception e){lines.Add("BLOCKED: "+e.Message);}
  if(lines.Count==0)lines.Add("Declared compatibility checks passed.");return String.Join(Environment.NewLine,lines);
 }
 void ConfigureSelected(){
  if(busy||Selected==null)return;
  var mod=Selected;
  try{
   using var window=new ModSettingsDialog(mod);busy=true;UpdateStatus();
   if(window.ShowDialog(this)==DialogResult.OK){Startup.Sync(settings.gamePath);RefreshMods(mod.id);RefreshProfiles();Notify("Settings saved. They apply on the next launch.");}
  }catch(Exception e){Error(e);}finally{busy=false;UpdateStatus();}
 }
}
public static class DialogStyle {
 [System.Runtime.InteropServices.DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
 public static Form Window(string title,Size size){return new Form{Text=title,ClientSize=size,MinimumSize=size,StartPosition=FormStartPosition.CenterParent,ShowIcon=false,Font=new Font("Segoe UI",10),AutoScaleDimensions=new SizeF(96,96),AutoScaleMode=AutoScaleMode.Dpi,Padding=new Padding(24)};}
 public static TableLayoutPanel Body(Form window){var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=0,AutoScroll=true,Padding=new Padding(0,0,0,14)};body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));window.Controls.Add(body);return body;}
 public static Label Paragraph(string text){return new Label{Text=text,AutoSize=true,MaximumSize=new Size(720,0),Dock=DockStyle.Top,Margin=new Padding(0,0,0,18),Tag="muted"};}
 public static AtelierButton Button(string text,Action action,bool primary=false){var button=new AtelierButton{Text=text,Primary=primary,AutoSize=true,MinimumSize=new Size(108,36),Padding=new Padding(12,5,12,5),Margin=new Padding(8,0,0,0)};button.Click+=(s,e)=>action();return button;}
 public static void Actions(Form window,params Control[] buttons){var actions=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true,FlowDirection=FlowDirection.LeftToRight,Padding=new Padding(0,12,0,0),WrapContents=true};foreach(var b in buttons)actions.Controls.Add(b);window.Controls.Add(actions);actions.BringToFront();}
 public static void Paint(Control control){control.BackColor=control is TextBoxBase||control is ComboBox||control is NumericUpDown?Palette.Surface:Palette.Background;control.ForeColor=(string)control.Tag=="muted"?Palette.Muted:Palette.Ink;if(control is LinkLabel link){link.LinkColor=Palette.Gold;link.ActiveLinkColor=Palette.Ink;}if(control is Form form){form.HandleCreated+=(s,e)=>{int dark=Palette.Background.GetBrightness()<.5?1:0;DwmSetWindowAttribute(form.Handle,20,ref dark,4);};}foreach(Control child in control.Controls)Paint(child);}
}
public sealed partial class ModSettingsDialog:Form {
 readonly Mod mod;
 readonly Dictionary<string,Func<string>> read=new Dictionary<string,Func<string>>();
 readonly List<Action> reset=new List<Action>();
 public ModSettingsDialog(Mod selected){
  mod=Storage.Json.Deserialize<Mod>(Storage.Json.Serialize(selected));
  Text=mod.name+" — Settings";ClientSize=new Size(700,mod.characterMenu?680:580);MinimumSize=new Size(620,520);StartPosition=FormStartPosition.CenterParent;ShowIcon=false;Font=new Font("Segoe UI",10);Padding=new Padding(24);AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
  var body=DialogStyle.Body(this);body.Controls.Add(DialogStyle.Paragraph("Changes apply on your next game launch and can be saved with a profile."));
  var options=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,AutoSize=true,AutoScroll=true};options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,55));options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));
  if(mod.options?.Count>0){foreach(var definition in mod.options)AddOption(options,definition);body.Controls.Add(options);}
  if(mod.characterMenu)body.Controls.Add(CreateCharacterSettings());
  else if(mod.options==null||mod.options.Count==0)body.Controls.Add(DialogStyle.Paragraph("This mod has no configurable options. File priority and compatibility are available from Review library."));
  DialogStyle.Actions(this,DialogStyle.Button("Save",Save,true),DialogStyle.Button(mod.characterMenu?"Reset character":"Reset defaults",()=>{foreach(var action in reset)action();ResetCharacterSettings();}),DialogStyle.Button("Cancel",()=>Close()));DialogStyle.Paint(this);
 }
 void AddOption(TableLayoutPanel panel,SettingDefinition d){
  string value=mod.settings!=null&&mod.settings.TryGetValue(d.key,out string found)?found:d.defaultValue;
  int row=panel.RowCount++;panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.Controls.Add(new Label{Text=d.label,AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(0,8,12,8)},0,row);
  Control control;
  if(d.type=="bool"){var box=new CheckBox{Checked=value.Equals("true",StringComparison.OrdinalIgnoreCase),AutoSize=true,Text="Enabled"};read[d.key]=()=>box.Checked?"true":"false";reset.Add(()=>box.Checked=d.defaultValue.Equals("true",StringComparison.OrdinalIgnoreCase));control=box;}
  else if(d.type=="choice"){var box=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat};box.Items.AddRange(d.choices??Array.Empty<string>());box.SelectedItem=value;read[d.key]=()=>box.SelectedItem as string??d.defaultValue;reset.Add(()=>box.SelectedItem=d.defaultValue);control=box;}
  else if(d.type=="number"){var number=new TextBox{Text=value,MaxLength=128,PlaceholderText=(d.min?.ToString(CultureInfo.InvariantCulture)??"−∞")+" to "+(d.max?.ToString(CultureInfo.InvariantCulture)??"∞")};read[d.key]=()=>number.Text;reset.Add(()=>number.Text=d.defaultValue);control=number;}
  else {var text=new TextBox{Text=value,MaxLength=4096};read[d.key]=()=>text.Text;reset.Add(()=>text.Text=d.defaultValue);control=text;}
  control.Dock=DockStyle.Top;control.Margin=new Padding(0,6,0,6);control.AccessibleName=d.label;panel.Controls.Add(control,1,row);
 }
 void Save(){try{if(mod.characterMenu)SaveCharacterSettings();else ModManagement.SaveSettings(mod,read.ToDictionary(p=>p.Key,p=>p.Value()));DialogResult=DialogResult.OK;}catch(Exception error){MessageBox.Show(this,error.Message,"Mod settings",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
}
}
