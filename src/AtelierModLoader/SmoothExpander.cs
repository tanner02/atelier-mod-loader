using System;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Foundation;
using Windows.UI.ViewManagement;

namespace AtelierModLoader {
// Keep native Expander keyboard/accessibility behavior, but animate its layout
// height instead of translating the content and snapping the card shut afterward.
internal sealed class SmoothExpander {
 static readonly ConditionalWeakTable<Expander,SmoothExpander> behaviors=new ConditionalWeakTable<Expander,SmoothExpander>();
 readonly Expander control;
 Border viewport,body;
 Storyboard animation;
 bool initialized;
 public static Expander Attach(Expander control){behaviors.GetValue(control,c=>new SmoothExpander(c));return control;}
 SmoothExpander(Expander control){
  this.control=control;
  control.Template=(ControlTemplate)XamlReader.Load(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' xmlns:controls='using:Microsoft.UI.Xaml.Controls' TargetType='controls:Expander'>
   <StackPanel>
    <ToggleButton x:Name='ExpanderHeader' HorizontalAlignment='Stretch' HorizontalContentAlignment='Stretch' Padding='16,12' BorderThickness='0' CornerRadius='4' MinHeight='48' IsChecked='{Binding IsExpanded, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
     <ToggleButton.Template>
      <ControlTemplate TargetType='ToggleButton'>
       <Grid x:Name='HeaderRoot' Background='{ThemeResource CardBackgroundFillColorDefaultBrush}' Padding='{TemplateBinding Padding}' CornerRadius='{TemplateBinding CornerRadius}' ColumnSpacing='12'>
        <VisualStateManager.VisualStateGroups>
         <VisualStateGroup x:Name='CommonStates'>
          <VisualState x:Name='Normal' />
          <VisualState x:Name='PointerOver'><VisualState.Setters><Setter Target='HeaderRoot.Background' Value='{ThemeResource ControlFillColorSecondaryBrush}' /></VisualState.Setters></VisualState>
          <VisualState x:Name='Pressed'><VisualState.Setters><Setter Target='HeaderRoot.Background' Value='{ThemeResource ControlFillColorTertiaryBrush}' /></VisualState.Setters></VisualState>
          <VisualState x:Name='Disabled'><VisualState.Setters><Setter Target='HeaderRoot.Opacity' Value='0.4' /></VisualState.Setters></VisualState>
         </VisualStateGroup>
         <VisualStateGroup x:Name='CheckStates'>
          <VisualStateGroup.Transitions><VisualTransition GeneratedDuration='0:0:0.15' /></VisualStateGroup.Transitions>
          <VisualState x:Name='Unchecked' />
          <VisualState x:Name='Checked'><VisualState.Setters><Setter Target='ChevronRotation.Angle' Value='180' /></VisualState.Setters></VisualState>
          <VisualState x:Name='Indeterminate' />
         </VisualStateGroup>
        </VisualStateManager.VisualStateGroups>
        <Grid.ColumnDefinitions><ColumnDefinition Width='*' /><ColumnDefinition Width='Auto' /></Grid.ColumnDefinitions>
        <ContentPresenter Content='{TemplateBinding Content}' Foreground='{ThemeResource TextFillColorPrimaryBrush}' VerticalAlignment='Center' />
        <FontIcon Grid.Column='1' Glyph='&#xE70D;' FontFamily='{ThemeResource SymbolThemeFontFamily}' FontSize='12' Foreground='{ThemeResource TextFillColorPrimaryBrush}' VerticalAlignment='Center' RenderTransformOrigin='0.5,0.5'>
         <FontIcon.RenderTransform><RotateTransform x:Name='ChevronRotation' /></FontIcon.RenderTransform>
        </FontIcon>
       </Grid>
      </ControlTemplate>
     </ToggleButton.Template>
    </ToggleButton>
    <Border x:Name='ExpanderContentClip' VerticalAlignment='Top'>
     <Border x:Name='ExpanderContent' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}' VerticalAlignment='Top'>
      <ContentPresenter Content='{TemplateBinding Content}' ContentTemplate='{TemplateBinding ContentTemplate}' HorizontalContentAlignment='{TemplateBinding HorizontalContentAlignment}' />
      <Border.RenderTransform><CompositeTransform /></Border.RenderTransform>
     </Border>
    </Border>
   </StackPanel>
  </ControlTemplate>");
  control.Expanding+=(s,e)=>control.DispatcherQueue.TryEnqueue(()=>Animate());
  control.Collapsed+=(s,e)=>control.DispatcherQueue.TryEnqueue(()=>Animate());
  control.Unloaded+=(s,e)=>{Stop();initialized=false;};
  control.Loaded+=(s,e)=>{Initialize();initialized=true;Settle();};
 }
 static FrameworkElement Find(DependencyObject parent,string name){
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
   var child=VisualTreeHelper.GetChild(parent,i);
   if(child is FrameworkElement element&&element.Name==name)return element;
   var nested=Find(child,name);if(nested!=null)return nested;
  }
  return null;
 }
 void Initialize(){
  Stop();control.ApplyTemplate();
  viewport=Find(control,"ExpanderContentClip") as Border;
  body=Find(control,"ExpanderContent") as Border;
  if(viewport==null||body==null)return;
  var header=Find(control,"ExpanderHeader") as ToggleButton;
  if(header!=null){
   header.Content=control.Header;
  }
  body.Visibility=Visibility.Visible;
  viewport.SizeChanged+=(s,e)=>viewport.Clip=new RectangleGeometry{Rect=new Rect(0,0,e.NewSize.Width,Math.Max(0,e.NewSize.Height))};
  Settle();
 }
 void Stop(){var previous=animation;animation=null;previous?.Stop();}
 void Settle(){
  if(viewport==null||body==null)return;
  body.Visibility=Visibility.Visible;
  body.Height=Double.NaN;viewport.Height=control.IsExpanded?Double.NaN:0;
  viewport.Visibility=control.IsExpanded?Visibility.Visible:Visibility.Collapsed;
  viewport.IsHitTestVisible=control.IsExpanded;
 }
 void Animate(){
  if(viewport==null||body==null)return;
  if(!initialized||!new UISettings().AnimationsEnabled){Stop();Settle();return;}
  double from=viewport.Visibility==Visibility.Visible?viewport.ActualHeight:0;
  Stop();viewport.Height=from;viewport.Visibility=Visibility.Visible;viewport.IsHitTestVisible=control.IsExpanded;
  body.Height=Double.NaN;
  // Measure at the real width without constraining the content to the shrinking
  // viewport. Controls retain their geometry and are clipped, never squashed.
  body.Measure(new Size(Math.Max(0,control.ActualWidth),Double.PositiveInfinity));
  double full=body.DesiredSize.Height;
  body.Height=full;
  double to=control.IsExpanded?full:0;
  if(Math.Abs(from-to)<.5){Settle();return;}
  var storyboard=new Storyboard();
  var height=new DoubleAnimation{From=from,To=to,Duration=TimeSpan.FromMilliseconds(240),EnableDependentAnimation=true,EasingFunction=new CubicEase{EasingMode=EasingMode.EaseInOut}};
  Storyboard.SetTarget(height,viewport);Storyboard.SetTargetProperty(height,"Height");storyboard.Children.Add(height);
  storyboard.Completed+=(s,e)=>{if(animation!=storyboard)return;Stop();Settle();};
  animation=storyboard;storyboard.Begin();
 }
}
}
