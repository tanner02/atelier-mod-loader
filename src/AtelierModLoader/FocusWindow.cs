using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Graphics;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using Windows.UI;
using Windows.UI.Text;

namespace AtelierModLoader {
public sealed partial class FocusWindow : Window {
 readonly bool fixture;
 readonly Config config;
 readonly Grid root=new Grid();
 readonly Image atmosphere=new Image{Stretch=Stretch.Fill,IsHitTestVisible=false};
 readonly StackPanel cards=new StackPanel{Spacing=14};
 readonly StackPanel page=new StackPanel{Spacing=22,MaxWidth=760,Width=760,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(40,22,40,22)};
 readonly ComboBox profiles=new ComboBox{MinWidth=180,MaxWidth=360,HorizontalAlignment=HorizontalAlignment.Left};
 readonly ContentControl cardHost=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};
 readonly TextBlock enabledCount=new TextBlock(),loaderTitle=new TextBlock(),loaderHelp=new TextBlock(),saveHint=new TextBlock();
 readonly InfoBar notification=new InfoBar{IsClosable=true,IsOpen=false};
 readonly Button importButton=new Button(),loaderButton=new Button(),settingsButton=new Button(),profileButton=new Button(),reviewButton=new Button();
 readonly Border stateDot=new Border{Width=6,Height=6,CornerRadius=new CornerRadius(3),VerticalAlignment=VerticalAlignment.Center};
 readonly Dictionary<string,TextBlock> cardHints=new Dictionary<string,TextBlock>();
 readonly HashSet<string> expanded=new HashSet<string>();
 readonly DispatcherQueueTimer timer;
 List<Mod> mods=new List<Mod>();
 bool busy,modal,refreshingProfiles,closed,workerCurrent,checkingWorker;
 DateTime noticeUntil;
 SolidColorBrush Ink=>Brush(config.darkMode?"F3F0E9":"292C31");
 SolidColorBrush Muted=>Brush(config.darkMode?"9FA7B1":"626B77");
 SolidColorBrush Gold=>Brush(config.darkMode?"E2C89B":"806135");
 SolidColorBrush Green=>Brush(config.darkMode?"92C6B5":"39765F");
 SolidColorBrush Surface=>new SolidColorBrush(config.darkMode?Color.FromArgb(3,255,255,255):Color.FromArgb(140,255,255,255));
 SolidColorBrush Line=>new SolidColorBrush(Color.FromArgb(config.darkMode?(byte)18:(byte)25,config.darkMode?(byte)255:(byte)0,config.darkMode?(byte)255:(byte)0,config.darkMode?(byte)255:(byte)0));
 string ConfigPath=>Path.Combine(Storage.Root,"settings.json");
 IntPtr Hwnd=>WinRT.Interop.WindowNative.GetWindowHandle(this);
 sealed class ProfileItem {public string Id,Name;public override string ToString()=>Name;}

 public FocusWindow(bool fixture) {
  this.fixture=fixture;config=File.Exists(ConfigPath)?Storage.Read<Config>(ConfigPath):new Config();
  Title=fixture?"Atelier Mod Loader — Focus preview":"Atelier Mod Loader";
  ExtendsContentIntoTitleBar=true;
  BuildShell();Content=root;ApplyTheme();
  var appWindow=AppWindow;
  uint dpi=GetDpiForWindow(Hwnd);double scale=(dpi==0?96:dpi)/96d;
  var work=DisplayArea.Primary.WorkArea;
  int width=Math.Min((int)(960*scale),work.Width-40),height=Math.Min((int)(920*scale),work.Height-50);
  appWindow.Resize(new SizeInt32(width,height));appWindow.Move(new PointInt32(work.X+(work.Width-width)/2,work.Y+(work.Height-height)/2));
  if(appWindow.Presenter is OverlappedPresenter presenter){presenter.PreferredMinimumWidth=(int)(650*scale);presenter.PreferredMinimumHeight=(int)(600*scale);}
  root.Loaded+=async(s,e)=>{
   ReloadLibrary();ReloadProfiles();
   if(fixture){await Task.Delay(300);await RunFixtureChecks();}
   if(!fixture){Recover();await RefreshWorker();
    if(Storage.Mods().Any(m=>m.enabled&&m.characterMenu&&CombatOptions.Enabled(m)&&!CharacterAssets.Available(m)))Notify("Import the current Character Menu ZIP to install its character assets.");
   }
  };
  timer=DispatcherQueue.CreateTimer();timer.Interval=TimeSpan.FromSeconds(1);timer.Tick+=async(s,e)=>{if(closed)return;UpdateStatus();if(!fixture&&!busy&&!modal){
   if(!workerCurrent)await RefreshWorker();
  }};timer.Start();
  Closed+=(s,e)=>{closed=true;timer.Stop();};
  AppWindow.Closing+=(s,e)=>{if(busy){e.Cancel=true;Notify("Please wait for the current operation to finish.");}};
 }
 [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr hwnd);
 static SolidColorBrush Brush(string hex)=>new SolidColorBrush(Color.FromArgb(255,Convert.ToByte(hex.Substring(0,2),16),Convert.ToByte(hex.Substring(2,2),16),Convert.ToByte(hex.Substring(4,2),16)));
 TextBlock Text(string text,double size=13,bool muted=false,bool semibold=false)=>new TextBlock{Text=text,FontSize=size,Foreground=muted?Muted:Ink,Tag=muted?"muted":"ink",FontWeight=semibold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap};
 static FontIcon Icon(string glyph,double size=16)=>new FontIcon{Glyph=glyph,FontFamily=new FontFamily("Segoe Fluent Icons"),FontSize=size,IsHitTestVisible=false};
 static StackPanel Stack(params UIElement[] children){var p=new StackPanel{Spacing=8};foreach(var c in children)p.Children.Add(c);return p;}
 static Grid Columns(FrameworkElement left,FrameworkElement right,double gap=12){var g=new Grid{ColumnSpacing=gap};g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});g.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});g.Children.Add(left);Grid.SetColumn(right,1);g.Children.Add(right);return g;}
 Button ActionButton(string text,Func<Task> action,bool accent=false){var b=new Button{Content=text,HorizontalAlignment=HorizontalAlignment.Left};if(accent)b.Style=(Style)Application.Current.Resources["AccentButtonStyle"];b.Click+=async(s,e)=>{try{await action();}catch(Exception error){await ShowError(error);}};return b;}
 Button LinkButton(string text,Func<Task> action){var b=ActionButton(text,action);b.Style=(Style)Application.Current.Resources["SubtleButtonStyle"];b.Foreground=Muted;b.FontSize=12;return b;}
 void Bind(Button button,string name,Func<Task> action,bool accent=false){button.Content=name;if(accent)button.Style=(Style)Application.Current.Resources["AccentButtonStyle"];button.Click+=async(s,e)=>{try{await action();}catch(Exception error){await ShowError(error);}};}
 Border Divider()=>new Border{Height=1,Background=Line,Tag="line",Margin=new Thickness(0,8,0,8)};

 void BuildShell(){
  root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(42)});
  root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
  root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  Grid.SetRowSpan(atmosphere,3);root.Children.Add(atmosphere);
  var title=new Grid{Padding=new Thickness(20,0,150,0)};var titleText=Text("Atelier Mod Loader",12);titleText.VerticalAlignment=VerticalAlignment.Center;title.Children.Add(titleText);root.Children.Add(title);SetTitleBar(title);
  var content=page;
  root.SizeChanged+=(s,e)=>page.Width=Math.Max(0,Math.Min(760,e.NewSize.Width-80));
  var gameLine=new StackPanel{Orientation=Orientation.Horizontal,Spacing=10,VerticalAlignment=VerticalAlignment.Center};var gameIcon=Icon("\uE7FC");gameIcon.Foreground=Gold;gameLine.Children.Add(gameIcon);gameLine.Children.Add(Text("Atelier Resleriana RW",12,true));
  settingsButton.Content=Icon("\uE713");settingsButton.Style=(Style)Application.Current.Resources["SubtleButtonStyle"];AutomationProperties.SetName(settingsButton,"Loader settings");settingsButton.Click+=async(s,e)=>await ShowSettings();content.Children.Add(Columns(gameLine,settingsButton));
  var heading=Stack(Text("A PERSONAL TOUCH",11,true),Text("Your adventure.\nYour Atelier.",34,false,true));heading.Spacing=8;
  Bind(importButton,"＋  Install mod",PickMods,true);importButton.VerticalAlignment=VerticalAlignment.Center;
  content.Children.Add(Columns(heading,importButton,20));
  var profileRow=new Grid{ColumnSpacing=8};profileRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});profileRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});profileRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  profiles.BorderThickness=new Thickness(0);profiles.Background=new SolidColorBrush(Colors.Transparent);profiles.FontSize=13;profiles.SelectionChanged+=async(s,e)=>{if(!refreshingProfiles)await SwitchProfile();};AutomationProperties.SetName(profiles,"Active mod profile");profileRow.Children.Add(profiles);
  profileButton.Content=Icon("\uE712",15);profileButton.Style=(Style)Application.Current.Resources["SubtleButtonStyle"];AutomationProperties.SetName(profileButton,"Manage profiles");profileButton.Click+=async(s,e)=>await ManageProfiles();Grid.SetColumn(profileButton,1);profileRow.Children.Add(profileButton);
  enabledCount.FontSize=12;enabledCount.Foreground=Muted;enabledCount.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(enabledCount,2);profileRow.Children.Add(enabledCount);content.Children.Add(profileRow);
  cardHost.Content=cards;content.Children.Add(cardHost);
  var drop=ActionButton("Drop a mod ZIP here, or browse files",PickMods);drop.HorizontalAlignment=HorizontalAlignment.Stretch;drop.HorizontalContentAlignment=HorizontalAlignment.Center;drop.Padding=new Thickness(20,20,20,20);drop.Background=new SolidColorBrush(Colors.Transparent);drop.BorderBrush=Line;AutomationProperties.SetName(drop,"Install mod ZIP");content.Children.Add(drop);
  reviewButton.Style=(Style)Application.Current.Resources["SubtleButtonStyle"];reviewButton.HorizontalAlignment=HorizontalAlignment.Left;reviewButton.FontSize=12;reviewButton.Foreground=Muted;reviewButton.Click+=async(s,e)=>await ReviewLibrary();content.Children.Add(reviewButton);
  var scroll=new ScrollViewer{Content=content,HorizontalContentAlignment=HorizontalAlignment.Center,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetRow(scroll,1);root.Children.Add(scroll);
  var foot=new StackPanel{MaxWidth=760,Margin=new Thickness(40,0,40,18),Spacing=14};foot.Children.Add(Divider());
  loaderTitle.FontSize=12;loaderTitle.Foreground=Ink;loaderHelp.FontSize=11;loaderHelp.Foreground=Muted;loaderHelp.TextWrapping=TextWrapping.Wrap;
  var state=new Grid{ColumnSpacing=12,VerticalAlignment=VerticalAlignment.Center};state.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});state.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});state.Children.Add(stateDot);var words=Stack(loaderTitle,loaderHelp);words.Spacing=4;Grid.SetColumn(words,1);state.Children.Add(words);
  loaderButton.VerticalAlignment=VerticalAlignment.Center;Bind(loaderButton,"Install loader",ToggleLoader);var footerRow=Columns(state,loaderButton,22);foot.Children.Add(footerRow);
  var version=Assembly.GetExecutingAssembly().GetName().Version;var bottom=Columns(Text("v"+version.ToString(3)+" · Experimental",11,true),Text("Original files preserved",11,true));foot.Children.Add(bottom);foot.Children.Add(notification);
  Grid.SetRow(foot,2);root.Children.Add(foot);
  root.AllowDrop=true;root.DragOver+=(s,e)=>{if(!busy&&e.DataView.Contains(StandardDataFormats.StorageItems)){e.AcceptedOperation=DataPackageOperation.Copy;e.DragUIOverride.Caption="Install mod ZIP";}};
  root.Drop+=async(s,e)=>{if(busy)return;try{var files=await e.DataView.GetStorageItemsAsync();await ImportMods(files.OfType<StorageFile>().Select(f=>f.Path).ToArray());}catch(Exception error){await ShowError(error);}};
 }
 void ApplyTheme(){
  root.RequestedTheme=config.darkMode?ElementTheme.Dark:ElementTheme.Light;
  ApplyAtmosphere();
  root.Background=Brush(config.darkMode?"1C2025":"F3F2EF");root.Resources["AccentFillColorDefaultBrush"]=Brush("E2C89B");root.Resources["AccentFillColorSecondaryBrush"]=Brush("D2B98C");root.Resources["AccentFillColorTertiaryBrush"]=Brush("B8A27C");root.Resources["TextOnAccentFillColorPrimaryBrush"]=Brush("30281D");root.Resources["AccentTextFillColorPrimaryBrush"]=Gold;
  stateDot.Background=Green;AppWindow.TitleBar.ButtonBackgroundColor=Colors.Transparent;AppWindow.TitleBar.ButtonInactiveBackgroundColor=Colors.Transparent;AppWindow.TitleBar.ButtonForegroundColor=(config.darkMode?Colors.White:Colors.Black);
  root.Resources["ToggleSwitchFillOn"]=Gold;root.Resources["CheckBoxCheckBackgroundFillChecked"]=Gold;
  void Paint(DependencyObject parent){for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){var child=VisualTreeHelper.GetChild(parent,i);if(child is TextBlock text){if(text.Tag as string=="muted")text.Foreground=Muted;else if(text.Tag as string=="ink")text.Foreground=Ink;}if(child is Border border&&border.Tag as string=="line")border.Background=Line;Paint(child);}}
  Paint(root);enabledCount.Foreground=reviewButton.Foreground=Muted;loaderTitle.Foreground=Ink;loaderHelp.Foreground=Muted;
 }
 void ApplyAtmosphere(){
  // Match the Focus concept's elliptical gold glow at 5% -5%, fading at 48%.
  // Only this decorative layer is rasterized; native text and controls stay sharp.
  const int size=512;
  var bitmap=new WriteableBitmap(size,size);var pixels=new byte[size*size*4];
  for(int y=0;y<size;y++)for(int x=0;x<size;x++){
   double dx=(x/(double)(size-1)-.05)/(.48*Math.Sqrt(2)*.95);
   double dy=(y/(double)(size-1)+.05)/(.48*Math.Sqrt(2)*1.05);
   double opacity=Math.Max(0,1-Math.Sqrt(dx*dx+dy*dy))*(config.darkMode?25:18);
   int i=(y*size+x)*4;
   pixels[i]=(byte)(0x52*opacity/255);pixels[i+1]=(byte)(0x80*opacity/255);pixels[i+2]=(byte)(0x8d*opacity/255);pixels[i+3]=(byte)opacity;
  }
  using(var stream=bitmap.PixelBuffer.AsStream())stream.Write(pixels,0,pixels.Length);
  bitmap.Invalidate();atmosphere.Source=bitmap;
 }
 async Task CaptureFixture(string name="focus-preview.png"){
  try{var bitmap=new RenderTargetBitmap();await bitmap.RenderAsync(root);var pos=page.TransformToVisual(root).TransformPoint(new Point());Storage.Log("Focus fixture: visible="+AppWindow.IsVisible+", size="+root.ActualWidth+"x"+root.ActualHeight+", pixels="+bitmap.PixelWidth+"x"+bitmap.PixelHeight+", content="+page.ActualWidth+", left="+pos.X);
   var pixels=await bitmap.GetPixelsAsync();byte[] bytes=new byte[pixels.Length];using(var reader=DataReader.FromBuffer(pixels))reader.ReadBytes(bytes);
   var folder=await StorageFolder.GetFolderFromPathAsync(Storage.Root);var file=await folder.CreateFileAsync(name,CreationCollisionOption.ReplaceExisting);
   using var stream=await file.OpenAsync(FileAccessMode.ReadWrite);var encoder=await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId,stream);encoder.SetPixelData(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Premultiplied,(uint)bitmap.PixelWidth,(uint)bitmap.PixelHeight,96,96,bytes);await encoder.FlushAsync();
  }catch(Exception error){Storage.Log("Fixture capture: "+error);}
 }
 void ReloadLibrary(){mods=Storage.Mods();RenderCards();UpdateStatus();}
 void RenderCards(){
  cards.Children.Clear();cardHints.Clear();
  if(mods.Count==0){cards.Children.Add(Text("Your library is ready for its first mod.",14,true));return;}
  foreach(var mod in mods)cards.Children.Add(BuildModCard(mod));
 }
 Border BuildModCard(Mod mod){
  var panel=new StackPanel{Spacing=0};var heading=new Grid{Padding=new Thickness(20),ColumnSpacing=14};heading.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});heading.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});heading.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});heading.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  var art=new Border{Width=46,Height=50,CornerRadius=new CornerRadius(6),Background=Brush(config.darkMode?"49443A":"E8DDC6"),Child=Icon(mod.characterMenu?"\uE716":"\uE7B8",21)};((FontIcon)art.Child).Foreground=Gold;heading.Children.Add(art);
  var name=Text(mod.name,15,false,true);var detail=Text(mod.characterMenu?"Explore and battle as your favourite characters.":"v"+mod.version+" · Asset mod",12,true);var copy=Stack(name,detail);copy.Spacing=5;copy.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(copy,1);heading.Children.Add(copy);
  var overflow=new Button{Content=Icon("\uE712",16),Style=(Style)Application.Current.Resources["SubtleButtonStyle"],VerticalAlignment=VerticalAlignment.Center};AutomationProperties.SetName(overflow,"Actions for "+mod.name);var flyout=new MenuFlyout();
  void Menu(string label,Func<Task> action){var item=new MenuFlyoutItem{Text=label};item.Click+=async(s,e)=>{try{await action();}catch(Exception error){await ShowError(error);}};flyout.Items.Add(item);}
  Menu("Higher priority",()=>ChangePriority(mod,-1));Menu("Lower priority",()=>ChangePriority(mod,1));Menu("Conflicts and compatibility",ReviewLibrary);flyout.Items.Add(new MenuFlyoutSeparator());Menu("Uninstall mod",()=>RemoveMod(mod));overflow.Flyout=flyout;Grid.SetColumn(overflow,2);heading.Children.Add(overflow);
  var toggle=new ToggleSwitch{IsOn=mod.enabled,OnContent="",OffContent="",MinWidth=46,VerticalAlignment=VerticalAlignment.Center};AutomationProperties.SetName(toggle,"Enable "+mod.name);toggle.Toggled+=async(s,e)=>await SetEnabled(mod,toggle);Grid.SetColumn(toggle,3);heading.Children.Add(toggle);panel.Children.Add(heading);
  var options=new StackPanel{Spacing=15,Padding=new Thickness(20,8,20,18)};
  foreach(var definition in mod.options??new List<SettingDefinition>())options.Children.Add(BuildPackageOption(mod,definition));
  if(mod.characterMenu)options.Children.Add(BuildCharacterOptions(mod));
  if(!mod.characterMenu&&(mod.options?.Count??0)==0)options.Children.Add(Text("This mod has no configurable options.",12,true));
  var hint=Text("Changes apply on the next launch.",11,true);cardHints[mod.id]=hint;var remove=LinkButton("Uninstall mod",()=>RemoveMod(mod));options.Children.Add(Columns(hint,remove));
  var expander=SmoothExpander.Attach(new Expander{Header="Mod settings",Content=options,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch,IsExpanded=expanded.Contains(mod.id),Background=new SolidColorBrush(Colors.Transparent),BorderThickness=new Thickness(0)});
  if(expander.IsExpanded)expanded.Add(mod.id);expander.Expanding+=(s,e)=>expanded.Add(mod.id);expander.Collapsed+=(s,e)=>expanded.Remove(mod.id);panel.Children.Add(expander);
  return new Border{Child=panel,CornerRadius=new CornerRadius(8),BorderBrush=Line,BorderThickness=new Thickness(1),Background=Surface};
 }
 FrameworkElement BuildPackageOption(Mod mod,SettingDefinition d){
  var values=ModManagement.ValidateSettings(mod,mod.settings);string value=values[d.key];
  if(d.type=="bool"){
   var box=new CheckBox{Content=d.label,IsChecked=value=="true",FontSize=13};AutomationProperties.SetName(box,d.label);
   box.Checked+=async(s,e)=>await CommitSettings(mod,()=>mod.settings[d.key]="true");box.Unchecked+=async(s,e)=>await CommitSettings(mod,()=>mod.settings[d.key]="false");return box;
  }
  if(d.type=="choice"){
   var combo=new ComboBox{Header=d.label,HorizontalAlignment=HorizontalAlignment.Stretch};foreach(string choice in d.choices)combo.Items.Add(choice);combo.SelectedItem=value;AutomationProperties.SetName(combo,d.label);combo.SelectionChanged+=async(s,e)=>{if(combo.SelectedItem is string selected)await CommitSettings(mod,()=>mod.settings[d.key]=selected);};return combo;
  }
  if(d.type=="number"){
   var number=new NumberBox{Header=d.label,Value=Double.Parse(value,CultureInfo.InvariantCulture),Minimum=d.min??Double.MinValue,Maximum=d.max??Double.MaxValue,SpinButtonPlacementMode=NumberBoxSpinButtonPlacementMode.Compact};AutomationProperties.SetName(number,d.label);number.ValueChanged+=async(s,e)=>{if(Double.IsFinite(e.NewValue))await CommitSettings(mod,()=>mod.settings[d.key]=e.NewValue.ToString("R",CultureInfo.InvariantCulture));};return number;
  }
  var text=new TextBox{Header=d.label,Text=value,MaxLength=4096};AutomationProperties.SetName(text,d.label);text.LostFocus+=async(s,e)=>{if(text.Text!=value&&await CommitSettings(mod,()=>mod.settings[d.key]=text.Text))value=text.Text;};return text;
 }
 FrameworkElement BuildCharacterOptions(Mod mod){
  var panel=new StackPanel{Spacing=14};var character=new ComboBox{Header="Character",HorizontalAlignment=HorizontalAlignment.Stretch};foreach(var item in CharacterOptions.Roster)character.Items.Add(item.name);character.SelectedIndex=0;AutomationProperties.SetName(character,"Character equipment settings");
  var row=new Grid{ColumnSpacing=16};row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition());row.Children.Add(character);
  var fields=new StackPanel{Spacing=14};
  void Load(){int index=character.SelectedIndex;if(index<0)return;fields.Children.Clear();var preference=CharacterOptions.Get(mod,index);
   var equipment=new ComboBox{Header="Dungeon equipment",HorizontalAlignment=HorizontalAlignment.Stretch};equipment.Items.Add("Character equipment");equipment.Items.Add("Standard rod");equipment.Items.Add("No weapon");equipment.SelectedIndex=preference.equipment=="rod"?1:preference.equipment=="none"?2:0;AutomationProperties.SetName(equipment,"Dungeon equipment");equipment.SelectionChanged+=async(s,e)=>await CommitSettings(mod,()=>{var current=CharacterOptions.Get(mod,index);current.equipment=equipment.SelectedIndex==1?"rod":equipment.SelectedIndex==2?"none":"default";CharacterOptions.Set(mod,index,current);});
   if(row.Children.Count>1)row.Children.RemoveAt(1);Grid.SetColumn(equipment,1);row.Children.Add(equipment);
   if(OutfitOptions.Supports(index)){var outfit=new ComboBox{Header="Outfit",HorizontalAlignment=HorizontalAlignment.Stretch};foreach(var choice in OutfitOptions.Choices(index))outfit.Items.Add(choice);outfit.SelectedItem=outfit.Items.Cast<OutfitChoice>().FirstOrDefault(c=>c.key==OutfitOptions.Get(mod,index));AutomationProperties.SetName(outfit,"Outfit");outfit.SelectionChanged+=async(s,e)=>{if(outfit.SelectedItem is OutfitChoice choice)await CommitSettings(mod,()=>OutfitOptions.Set(mod,index,choice.key));};fields.Children.Add(outfit);fields.Children.Add(Text("Unavailable costumes fall back to the original outfit.",11,true));}
   var grip=new StackPanel{Spacing=12,Padding=new Thickness(0,8,0,4)};var grid=new Grid{ColumnSpacing=14,RowSpacing=12};grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition());
   string[] keys={"x","y","z","pitch","yaw","roll"};float[] vals={preference.x,preference.y,preference.z,preference.pitch,preference.yaw,preference.roll};
   for(int i=0;i<6;i++){int field=i;bool pos=i<3;var number=new NumberBox{Header=pos?"Position "+keys[i].ToUpperInvariant():"Rotation "+keys[i],Value=vals[i],Minimum=pos?-1:-180,Maximum=pos?1:180,SmallChange=pos?.005:1,SpinButtonPlacementMode=NumberBoxSpinButtonPlacementMode.Compact};AutomationProperties.SetName(number,"Grip "+keys[i]);if(i%2==0)grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});Grid.SetRow(number,i/2);Grid.SetColumn(number,i%2);grid.Children.Add(number);number.ValueChanged+=async(s,e)=>{if(!Double.IsFinite(e.NewValue))return;await CommitSettings(mod,()=>{var current=CharacterOptions.Get(mod,index);float v=(float)e.NewValue;switch(field){case 0:current.x=v;break;case 1:current.y=v;break;case 2:current.z=v;break;case 3:current.pitch=v;break;case 4:current.yaw=v;break;case 5:current.roll=v;break;}CharacterOptions.Set(mod,index,current);});};}
   grip.Children.Add(grid);grip.Children.Add(Text("Offsets are added to the tested grip. Positions use game units; rotations use degrees.",11,true));grip.Children.Add(LinkButton("Reset placement",async()=>{if(await CommitSettings(mod,()=>{var current=CharacterOptions.Get(mod,index);current.x=current.y=current.z=current.pitch=current.yaw=current.roll=0;CharacterOptions.Set(mod,index,current);}))Load();}));fields.Children.Add(new Expander{Header="Grip adjustments",Content=grip,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch,Background=new SolidColorBrush(Colors.Transparent),BorderThickness=new Thickness(0)});
  }
  character.SelectionChanged+=(s,e)=>Load();Load();panel.Children.Add(row);panel.Children.Add(fields);return panel;
 }
 async Task<bool> CommitSettings(Mod mod,Action edit){
  if(busy)return false;var before=new Dictionary<string,string>(mod.settings);
  try{edit();ModManagement.SaveSettings(mod,mod.settings);Startup.Sync(config.gamePath);ReloadProfiles();if(cardHints.TryGetValue(mod.id,out var hint)){hint.Text="✓  Saved · Applies next launch";hint.Foreground=Green;}UpdateStatus();return true;}
  catch(Exception error){mod.settings=before;try{ModManagement.SaveMod(mod);}catch(Exception rollback){Storage.Log("Settings rollback: "+rollback.Message);}await ShowError(error);RenderCards();return false;}
 }
 async Task SetEnabled(Mod mod,ToggleSwitch toggle){
  if(busy)return;bool before=mod.enabled;
  try{mod.enabled=toggle.IsOn;ModManagement.SaveMod(mod);ModManagement.MarkCustom();Startup.Sync(config.gamePath);ReloadProfiles();UpdateStatus();}
  catch(Exception error){mod.enabled=before;try{ModManagement.SaveMod(mod);}catch{}await ShowError(error);RenderCards();}
 }
 void ReloadProfiles(){
  refreshingProfiles=true;try{var store=ModManagement.LoadProfiles();profiles.Items.Clear();profiles.Items.Add(new ProfileItem{Id="",Name="Custom setup"});profiles.Items.Add(new ProfileItem{Id="vanilla",Name="Vanilla"});foreach(var p in store.profiles)profiles.Items.Add(new ProfileItem{Id=p.id,Name=p.name});profiles.SelectedItem=profiles.Items.Cast<ProfileItem>().FirstOrDefault(p=>p.Id==store.activeId)??profiles.Items[0];}finally{refreshingProfiles=false;}
 }
 async Task SwitchProfile(){
  if(busy||profiles.SelectedItem is not ProfileItem selected)return;
  try{if(selected.Id==""){ModManagement.MarkCustom();return;}var result=ModManagement.ApplyProfile(selected.Id);if(result.missingMods.Count>0)throw new IOException("Re-import the missing mods before applying this profile.\n\n"+String.Join("\n",result.missingMods));Startup.Sync(config.gamePath);ReloadLibrary();Notify(selected.Name+" applied for the next launch.");}catch(Exception error){await ShowError(error);}finally{ReloadProfiles();}
 }
 async Task ManageProfiles(){
  if(busy)return;var name=new TextBox{Header="Profile name",Text=profiles.SelectedItem is ProfileItem p&&p.Id!=""&&p.Id!="vanilla"?p.Name:"My adventure",MaxLength=80};var existing=new ComboBox{Header="Saved profiles",HorizontalAlignment=HorizontalAlignment.Stretch};foreach(var item in ModManagement.LoadProfiles().profiles)existing.Items.Add(item.name);existing.SelectionChanged+=(s,e)=>{if(existing.SelectedItem is string n)name.Text=n;};
  var panel=Stack(Text("Save enabled mods, priority and settings together.",13,true),name,existing);
  var result=await Dialog("Profiles",panel,"Save current","Delete profile");
  try{if(result==ContentDialogResult.Primary)ModManagement.SaveProfile(name.Text,mods);else if(result==ContentDialogResult.Secondary){var item=ModManagement.LoadProfiles().profiles.FirstOrDefault(x=>x.name==name.Text)??throw new IOException("Select a saved profile first.");ModManagement.DeleteProfile(item.id);}ReloadProfiles();}catch(Exception error){await ShowError(error);}
 }
 async Task PickMods(){
  if(busy)return;var picker=new FileOpenPicker{SuggestedStartLocation=PickerLocationId.Downloads};picker.FileTypeFilter.Add(".zip");WinRT.Interop.InitializeWithWindow.Initialize(picker,Hwnd);var chosen=await picker.PickMultipleFilesAsync();if(chosen.Count>0)await ImportMods(chosen.Select(f=>f.Path).ToArray());
 }
 async Task ImportMods(string[] files){
  if(busy||files.Length==0)return;await Work("Installing mod…",()=>{foreach(string path in files){if(!path.EndsWith(".zip",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose a mod ZIP file.");Storage.Import(path);}ModManagement.MarkCustom();Startup.Sync(config.gamePath);},"Mod installed. Its extracted files are ready to use.");ReloadLibrary();ReloadProfiles();
 }
 async Task<bool> ChooseGame(){
  var picker=new FolderPicker{SuggestedStartLocation=PickerLocationId.ComputerFolder};picker.FileTypeFilter.Add("*");WinRT.Interop.InitializeWithWindow.Initialize(picker,Hwnd);var folder=await picker.PickSingleFolderAsync();if(folder==null)return false;Sessions.ValidateGame(folder.Path);config.gamePath=folder.Path;Storage.Save(ConfigPath,config);workerCurrent=false;Recover();UpdateStatus();return true;
 }
 async Task ToggleLoader(){
  if(busy)return;if(String.IsNullOrEmpty(config.gamePath)&&!await ChooseGame())return;bool installed=Startup.Installed(config.gamePath);
  await Work(installed?"Uninstalling loader…":"Installing loader…",()=>{if(installed)Startup.Uninstall(config.gamePath);else Startup.Install(config.gamePath);},installed?"Loader uninstalled. Your mod library is kept.":"Loader installed. Launch your game normally.");workerCurrent=!installed;
 }
 async Task RemoveMod(Mod mod){
  if(busy)return;if(Sessions.GameRunning()){Notify("Close the game before uninstalling a mod.");return;}
  if(await Dialog("Uninstall mod?",Text("Remove "+mod.name+" from this library? Saved profiles keep their reference to the mod."),"Uninstall")!=ContentDialogResult.Primary)return;
  await Work("Uninstalling mod…",()=>{Directory.Delete(Storage.ModFolder(mod),true);ModManagement.MarkCustom();Startup.Sync(config.gamePath);},"Mod uninstalled.");ReloadLibrary();ReloadProfiles();
 }
 Task ChangePriority(Mod mod,int direction){if(busy)return Task.CompletedTask;ModManagement.MovePriority(mods,mod.id,direction);Startup.Sync(config.gamePath);ReloadLibrary();ReloadProfiles();Notify("Priority updated. Review overlapping files before the next launch.");return Task.CompletedTask;}
 async Task ReviewLibrary(){
  if(busy)return;try{var conflicts=ModManagement.FindConflicts(mods);var lines=new List<string>{"PRIORITY — highest first"};lines.AddRange(ModManagement.Ordered(mods).Select(m=>m.name+(m.enabled?"":" (disabled)")));lines.Add("\nFILE CONFLICTS");if(conflicts.Count==0)lines.Add("No overlapping files.");foreach(var conflict in conflicts){lines.Add(conflict.path);lines.Add(conflict.identical?"Identical content; shared safely.":"Uses: "+conflict.winner.name);lines.Add("Providers: "+String.Join(", ",conflict.providers.Select(m=>m.name)));}
   if(!String.IsNullOrEmpty(config.gamePath)){var issues=await Task.Run(()=>ModManagement.CheckCompatibility(config.gamePath,mods));lines.Add("\nGAME COMPATIBILITY");lines.AddRange(issues.Select(x=>(x.error?"BLOCKED: ":"Note: ")+x.message));try{Sessions.ValidateRuntime(config.gamePath,mods.Where(m=>m.enabled).ToList());lines.Add("Character Menu: exact game-build checks passed.");}catch(Exception error){lines.Add("BLOCKED: "+error.Message);}}
   var report=new TextBox{Text=String.Join(Environment.NewLine,lines),IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MaxHeight=400,MinWidth=420};ScrollViewer.SetVerticalScrollBarVisibility(report,ScrollBarVisibility.Auto);
   if(await Dialog("Library review",report,conflicts.Any(c=>!c.identical)?"Use this priority":"")==ContentDialogResult.Primary){ModManagement.AcceptConflicts(mods);Startup.Sync(config.gamePath);Notify("File priority confirmed for the current mods.");}
  }catch(Exception error){await ShowError(error);}
 }
 async Task ShowSettings(){
  if(busy)return;var panel=new StackPanel{Spacing=15};var folder=Text(String.IsNullOrEmpty(config.gamePath)?"No game folder selected":config.gamePath,12,true);panel.Children.Add(Text("Game folder",13,false,true));panel.Children.Add(folder);panel.Children.Add(ActionButton("Change game folder…",async()=>{try{if(await ChooseGame())folder.Text=config.gamePath;}catch(Exception error){Notify(error.Message,true);}}));
  var theme=new ComboBox{Header="Appearance",HorizontalAlignment=HorizontalAlignment.Stretch};theme.Items.Add("Dark");theme.Items.Add("Light");theme.SelectedIndex=config.darkMode?0:1;theme.SelectionChanged+=(s,e)=>{config.darkMode=theme.SelectedIndex==0;Storage.Save(ConfigPath,config);ApplyTheme();};panel.Children.Add(theme);
  panel.Children.Add(Text("Download updates manually from GitHub or Nexus Mods.",12,true));
  panel.Children.Add(ActionButton("Open loader log",async()=>{string file=Path.Combine(Storage.Root,"session.log");ShowNativeText("Loader log",File.Exists(file)?File.ReadAllText(file):"No log entries yet.");await Task.CompletedTask;}));
  panel.Children.Add(LinkButton("Licenses and notices",async()=>{var notices=new List<string>();foreach(string resource in new[]{"licenses/ThirdPartyNotices.txt","licenses/WindowsAppSDK-LICENSE.txt","licenses/WindowsAppSDK-NOTICE.txt"}){using var input=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource);using var reader=new StreamReader(input);notices.Add(reader.ReadToEnd());}ShowNativeText("Licenses and notices",String.Join("\n\n",notices));await Task.CompletedTask;}));
  await Dialog("Loader settings",panel);ApplyTheme();ReloadLibrary();UpdateStatus();
 }
 void ShowNativeText(string title,string text){var window=new Microsoft.UI.Xaml.Window{Title=title};var box=new TextBox{Text=text,IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(20),RequestedTheme=config.darkMode?ElementTheme.Dark:ElementTheme.Light};ScrollViewer.SetVerticalScrollBarVisibility(box,ScrollBarVisibility.Auto);window.Content=box;window.AppWindow.Resize(new SizeInt32(800,600));window.Activate();}
 async Task<ContentDialogResult> Dialog(string title,object content,string primary="",string secondary=""){
  if(modal)return ContentDialogResult.None;modal=true;try{return await new ContentDialog{Title=title,Content=content,CloseButtonText="Close",PrimaryButtonText=primary,SecondaryButtonText=secondary,DefaultButton=ContentDialogButton.Close,XamlRoot=root.XamlRoot,RequestedTheme=root.RequestedTheme}.ShowAsync();}finally{modal=false;}
 }
 async Task ShowError(Exception error){Storage.Log(error.ToString());if(!closed)await Dialog("Atelier Mod Loader",Text(error.Message));}
 void Notify(string message,bool error=false){if(closed)return;notification.Message=message;notification.Severity=error?InfoBarSeverity.Warning:InfoBarSeverity.Success;notification.IsOpen=true;noticeUntil=DateTime.UtcNow.AddSeconds(12);}
 async Task Work(string progress,Action action,string success){
  if(busy)return;busy=true;UpdateStatus();loaderHelp.Text=progress;
  try{await Task.Run(action);Notify(success);}catch(Exception error){await ShowError(error);}finally{busy=false;if(!closed)UpdateStatus();}
 }
 void Recover(){if(String.IsNullOrEmpty(config.gamePath)||Sessions.GameRunning())return;try{using var lease=Sessions.Acquire(config.gamePath);Sessions.Restore(config.gamePath,_=>{});}catch(Exception error){Notify(error.Message,true);}}
 async Task RefreshWorker(){
  if(busy||checkingWorker||workerCurrent||modal||fixture||Sessions.GameRunning())return;checkingWorker=true;
  try{if(Startup.Installed(config.gamePath))await Work("Updating installed loader…",()=>{string worker=Path.Combine(Startup.Folder(config.gamePath),"AtelierModLoader.exe");if(!File.Exists(worker)||Storage.Hash(worker)!=Storage.Hash(AppPaths.Executable))Startup.Install(config.gamePath);},"Installed loader updated.");workerCurrent=true;}finally{checkingWorker=false;}
 }
 void UpdateStatus(){
  if(closed)return;bool running=Sessions.GameRunning(),installed=Startup.Installed(config.gamePath);
  importButton.IsEnabled=cardHost.IsEnabled=profiles.IsEnabled=profileButton.IsEnabled=settingsButton.IsEnabled=reviewButton.IsEnabled=!busy;
  loaderButton.IsEnabled=!busy&&!running;loaderButton.Content=installed?"Uninstall loader":"Install loader";loaderButton.Style=(Style)Application.Current.Resources[installed?"DefaultButtonStyle":"AccentButtonStyle"];
  loaderTitle.Text=installed?"Loader installed":"Loader not installed";loaderTitle.Foreground=Ink;loaderHelp.Foreground=Muted;stateDot.Background=installed?Green:Muted;
  if(!busy)loaderHelp.Text=running?"Game running. Changes apply on your next launch.":installed?"Launch the game as usual. Your mods are ready.":"Install once, then launch the game normally.";
  enabledCount.Text=mods.Count(m=>m.enabled)+" mod"+(mods.Count(m=>m.enabled)==1?"":"s")+" enabled";
  try{int conflicts=ModManagement.FindConflicts(mods).Count(c=>!c.identical);reviewButton.Content=conflicts>0?conflicts+" file conflict"+(conflicts==1?"":"s")+" · Review library":"Review library";}catch{reviewButton.Content="Review library";}
  if(notification.IsOpen&&DateTime.UtcNow>noticeUntil)notification.IsOpen=false;
 }
}
}
