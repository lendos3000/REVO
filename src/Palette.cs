using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Revo;
internal partial class Overlay
{
    // Keep the stored key independent of the display language and swatch order.
    static readonly (string Key,uint Rgb)[] colors=[
        ("Green",0x58FF5E),("Lime",0xB9F742),("Mint",0x38F6A4),("Teal",0x24DBCE),("Cyan",0x40DCFF),("Sky",0x47B1FF),
        ("Blue",0x5586FF),("Indigo",0x8271FF),("Violet",0xA553FF),("Lilac",0xD799FF),("Fuchsia",0xF458EC),("Pink",0xFF61AC),
        ("Coral",0xFF7268),("Peach",0xFFA687),("Orange",0xFF9029),("Gold",0xFFC536),("Yellow",0xFFEF66),("Silver",0xDCE5F5)
    ];

    void LoadPalette()
    {
        foreach(var (key,rgb) in colors){
            var tone=Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
            var button=new RadioButton{Tag=key,Background=new SolidColorBrush(tone),Style=(Style)FindResource("Swatch")};
            button.SetResourceReference(ToolTipProperty,"Text."+key);
            button.SetResourceReference(AutomationProperties.NameProperty,"Text."+key);
            button.Click+=SelectColor;
            Swatches.Children.Add(button);
        }
        var selected=Swatches.Children.OfType<RadioButton>().FirstOrDefault(b=>(string)b.Tag==options.Theme);
        ApplyColor(selected??(RadioButton)Swatches.Children[0]);
    }

    void ApplyColor(RadioButton button)
    {
        button.IsChecked=true;
        options.Theme=(string)button.Tag;
        ThemeName.SetResourceReference(TextBlock.TextProperty,"Text."+options.Theme);
        var tone=((SolidColorBrush)button.Background).Color;
        // Blend the swatch with neutral gray at each depth. Keep the glass opacity fixed.
        Color Tint(int gray,double weight,byte alpha=255){
            byte Mix(byte channel)=>(byte)Math.Round(gray+(channel-gray)*weight);
            return Color.FromArgb(alpha,Mix(tone.R),Mix(tone.G),Mix(tone.B));
        }
        Resources["Neon"]=neon=new SolidColorBrush(Tint(255,.57));
        Resources["GlassTop"]=Tint(24,.05,242);
        Resources["GlassMiddle"]=Tint(17,.022,240);
        Resources["GlassBottom"]=Tint(21,.075,240);
        Resources["GlassEdge"]=new SolidColorBrush(Tint(95,.16,80));
        Resources["Light"]=Tint(76,.53,41);
        Resources["Fade"]=Tint(76,.53,0);
        Resources["MenuFace"]=new SolidColorBrush(Tint(25,.06));
        Resources["MenuEdge"]=new SolidColorBrush(Tint(71,.17));
        Resources["MeterTrack"]=new SolidColorBrush(Tint(62,.12));
        Resources["Hover"]=new SolidColorBrush(Tint(115,.78,38));
        Resources["Pressed"]=new SolidColorBrush(Tint(150,.74,79));
        Resources["ButtonGlow"]=new DropShadowEffect{Color=Tint(255,.82),BlurRadius=21,ShadowDepth=0,Opacity=.76};
        Resources["SwitchGlow"]=new DropShadowEffect{Color=neon.Color,BlurRadius=12,ShadowDepth=0,Opacity=.45};
        // Retain REVO's original emerald signal for the default green preset.
        bool green=options.Theme=="Green";
        status.Resources["Signal"]=new LinearGradientBrush{
            StartPoint=new Point(0,0),EndPoint=new Point(.23,1),
            GradientStops=new GradientStopCollection{
                new(green?Color.FromRgb(68,255,151):neon.Color,0),
                new(green?Color.FromRgb(19,244,132):Tint(255,.85),.45),
                new(green?Color.FromRgb(19,185,128):Tint(0,.82),1)
            }
        };
        status.Resources["CardGlow"]=green?Color.FromRgb(4,218,140):tone;
        status.Resources["SignalGlow"]=green?Color.FromRgb(8,255,132):tone;
    }

    void SelectColor(object sender,RoutedEventArgs e)
    {
        ApplyColor((RadioButton)sender);
        ClosePalette();
        UpdateMic();UpdateOutput();RefreshControls();
        if(ToastText.Foreground!=red)ToastText.Foreground=neon;
        Write();
    }
    void PaletteClick(object sender,RoutedEventArgs e)
    {
        Palette.Visibility=Visibility.Visible;
        Swatches.Children.OfType<RadioButton>().First(b=>b.IsChecked==true).Focus();
    }
    void ClosePalette()
    {
        Palette.Visibility=Visibility.Collapsed;
        PaletteButton.Focus();
    }
    void PaletteOutside(object sender,MouseButtonEventArgs e){ClosePalette();e.Handled=true;}
}
