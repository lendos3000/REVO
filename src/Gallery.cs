using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Revo;
internal partial class Overlay
{
    static List<string> FindFiles(string folder)
    {
        if(!Directory.Exists(folder))return new();
        var opt=new EnumerationOptions{IgnoreInaccessible=true,RecurseSubdirectories=true,MaxRecursionDepth=1,
            AttributesToSkip=FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint};
        return new DirectoryInfo(folder).EnumerateFiles("*",opt)
            .Where(f=>(f.Extension.Equals(".mp4",StringComparison.OrdinalIgnoreCase)||f.Extension.Equals(".png",StringComparison.OrdinalIgnoreCase))
                &&L.IsMedia(f.Name))
            .OrderByDescending(f=>f.LastWriteTimeUtc).Select(f=>f.FullName).ToList();
    }
    async void RefreshGallery()
    {
        if(preview&&hwnd==IntPtr.Zero)return;
        int job=++version;
        try{
            var folder=options.Storage;var items=await Task.Run(()=>FindFiles(folder));
            if(job!=version)return;
            files.Clear();files.AddRange(items);ShowThumbs();
        }catch(Exception e){Options.Log(e.Message);}
    }
    void GalleryScroll(object s,MouseWheelEventArgs e)
    {
        e.Handled=true;
        GoPage(e.Delta>0?-1:1);
    }
    void NextClick(object s,RoutedEventArgs e)=>GoPage(1);
    void PreviousClick(object s,RoutedEventArgs e)=>GoPage(-1);
    void GoPage(int by){var n=Math.Clamp(page+by,0,Math.Max(0,files.Count-4));if(n==page)return;page=n;ShowThumbs();}
    async void ShowThumbs()
    {
        int job=++version;
        page=Math.Clamp(page,0,Math.Max(0,files.Count-4));
        Gallery.Children.Clear();
        Prev.IsEnabled=page>0;Next.IsEnabled=page+4<files.Count;
        Empty.Visibility=files.Count==0?Visibility.Visible:Visibility.Collapsed;
        foreach(var file in files.Skip(page).Take(4).ToList()){
            if(job!=version)return;
            var frame=new Grid{ClipToBounds=true,Height=49};
            var button=new Button{Margin=new Thickness(2),Style=(Style)FindResource("Icon"),Height=55,Width=double.NaN,
                HorizontalContentAlignment=HorizontalAlignment.Stretch,Background=new SolidColorBrush(Color.FromRgb(15,19,17)),
                BorderBrush=new SolidColorBrush(Color.FromRgb(77,88,79)),ToolTip=Path.GetFileName(Path.GetDirectoryName(file))+"\n"+Path.GetFileName(file),Content=frame};
            button.Click+=(_,_)=>{try{Options.Open(file);Dismiss();}catch(Exception e){Error(e);}};
            Gallery.Children.Add(button);
            string label=file.EndsWith(".png",StringComparison.OrdinalIgnoreCase)?"PNG":"▶";
            try{
                if(!thumbs.TryGetValue(file,out var item)){
                    var (bytes,time)=await Video.Thumbnail(file);
                    if(job!=version)return;
                    using var data=new MemoryStream(bytes);
                    var img=new BitmapImage();
                    img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;img.StreamSource=data;img.EndInit();img.Freeze();
                    if(thumbs.Count>80)thumbs.Clear();
                    thumbs[file]=item=(img,time);
                }
                var poster=new Border{Margin=new Thickness(1),CornerRadius=new CornerRadius(8),Background=new ImageBrush(item.img){Stretch=Stretch.UniformToFill}};
                frame.Children.Add(poster);
                if(item.time!="")label=item.time;
            }catch{}
            frame.Children.Add(new Border{Background=new SolidColorBrush(Color.FromArgb(193,0,0,0)),HorizontalAlignment=HorizontalAlignment.Right,
                VerticalAlignment=VerticalAlignment.Bottom,Padding=new Thickness(4,1,4,1),CornerRadius=new CornerRadius(4),Margin=new Thickness(3),
                Child=new TextBlock{Text=label,FontSize=10.5,Foreground=Brushes.White}});
        }
    }

#if SELFTEST
    internal async Task Render(string folder)
    {
        Directory.CreateDirectory(folder);
        options.Storage=@"Videos\REVO";
        var sideBySide=new RenderTargetBitmap(802,827,96,96,PixelFormats.Pbgra32);
        void Draw(string name){
            CanvasRoot.Measure(new Size(388,795));CanvasRoot.Arrange(new Rect(0,0,388,795));CanvasRoot.UpdateLayout();
            if(name is "panel" or "recording"){
                var previewPane=new DrawingVisual();
                using(var dc=previewPane.RenderOpen()){
                    if(name=="panel")dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(10,14,12)),null,new Rect(0,0,802,827));
                    dc.DrawRectangle(new VisualBrush(CanvasRoot),null,new Rect(name=="panel"?22:414,16,388,795));
                }
                sideBySide.Render(previewPane);
            }
            var img=new RenderTargetBitmap(388,795,96,96,PixelFormats.Pbgra32);
            img.Render(CanvasRoot);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(img));
            using var stream=File.Create(Path.Combine(folder,name+".png"));encoder.Save(stream);
        }
        binds[1]="Alt + Shift + Z";binds[2]="Alt + Shift + F9";binds[3]="Ctrl + Alt + F10";binds[4]="Alt + Shift + F1";
        for(int i=1;i<=4;i++)keys[i]=(0,0);
        UpdateKeys();RefreshControls();
        BufferClock.Text="05:00 / 05:00";
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Draw("panel");ShowPage(PrefsPanel);Draw("settings");ShowPage(AboutPanel);Draw("info");ShowPage(MainPanel);
        for(int i=1;i<=2;i++){
            Languages.SelectedIndex=i;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Draw(L.Codes[i]+"-panel");ShowPage(PrefsPanel);Draw(L.Codes[i]+"-settings");
            ShowPage(AboutPanel);Draw(L.Codes[i]+"-info");ShowPage(MainPanel);
            if(L.Codes[i]=="ru")CheckPalette(folder,Draw);
        }
        Languages.SelectedIndex=0;
        BufferClock.Text="05:00 / 05:00";
        Progress(.63);RecordClock.Visibility=Visibility.Visible;RecordTitle.Visibility=Visibility.Collapsed;
        Elapsed.Text="00:02:13";RecSymbol.Data=Geometry.Parse("M3 3H21V21H3Z");RecSymbol.Fill=red;RecSymbol.Stroke=red;
        options.MicOn=true;UpdateMic();
        if(Screens.Items.Count>1){updating=true;Screens.SelectedIndex=1;updating=false;}
        Draw("recording");
        // Exercise the real bindings without starting a recorder, touching
        // the user's settings, or exporting any device names.
        if(Outputs.Items.Count>1){
            Outputs.SelectedIndex=1;
            var chosen=(Playback)Outputs.SelectedItem;
            if(chosen.Id==""||chosen.Id!=options.OutputId)throw new IOException("Output selection");
            Languages.SelectedIndex=2;
            if(Outputs.SelectedItem is not Playback same||same.Id!=chosen.Id)throw new IOException("Lost output on language change");
        }
        options.OutputId="synthetic-missing-output";options.OutputName="Test";LoadOutputs();
        if(Outputs.SelectedItem is not Playback{Available:false}||options.OutputId!="synthetic-missing-output")
            throw new IOException("Missing output was not retained");
        Outputs.SelectedIndex=0;
        if(options.OutputId!="")throw new IOException("Could not switch back to all outputs");
        OutputClick(this,new RoutedEventArgs());
        if(SystemAudio.IsChecked!=false||options.SystemSound||OutputSlash.Visibility!=Visibility.Visible)
            throw new IOException("Output mute not synced");
        SystemAudio.IsChecked=true;SoundClick(this,new RoutedEventArgs());
        if(!options.SystemSound||OutputSlash.Visibility!=Visibility.Collapsed)throw new IOException("Settings mute not synced");
        File.WriteAllText(Path.Combine(folder,"bindings.txt"),$"PASS: {Outputs.Items.Count-1} playback endpoints, selection, missing output, mute and language switch");
        var pair=new PngBitmapEncoder();pair.Frames.Add(BitmapFrame.Create(sideBySide));
        using var output=File.Create(Path.Combine(folder,"REVO.png"));pair.Save(output);
    }
#endif
}
