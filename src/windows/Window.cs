using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Globalization;

[assembly:AssemblyTitle("SoraCopy V01.2.1 • 拷卡工作台")]
[assembly:AssemblyProduct("SoraCopy")]
[assembly:AssemblyInformationalVersion("V01.2.1")]
[assembly:AssemblyDescription("Sony / Canon / Nikon 影像归档与校验")]
[assembly:AssemblyVersion("1.2.1.0")]

partial class Sora {
    readonly Window w;
    T Find<T>(string name) where T:class => (T)w.FindName(name);
    TextBlock Text(string name)=>Find<TextBlock>(name);
    CheckBox C(string name)=>Find<CheckBox>(name);
    Button B(string name)=>Find<Button>(name);
    TextBox source,output;
    Slider zoom,opacity;
    Grid overlay;
    Plan plan;
    Transfer run;
    bool running,scanning,finishing,init=true,adjust,ended;
    CancellationTokenSource pending,active;
    readonly Stopwatch time=new Stopwatch();
    long lastBytes;
    double lastTime,rate;
    string lastStage="";
    readonly DispatcherTimer delay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(370)};
    readonly Fuse fuse=new Fuse();
    readonly CopyLight light=new CopyLight();
    Brush idlePlate;
    void Lights(bool on){
        var plate=Find<Border>("BasePlate");
        if(on){
            light.Tick(0);
            plate.Background=light.Back;
        }else plate.Background=idlePlate;
        Find<Border>("IdleTint").Visibility=Find<Border>("IdleShade").Visibility=on?Visibility.Collapsed:Visibility.Visible;
        light.SetActive(on);
    }
    bool animating;
    double visual,frameTime,finishAt=-1;
    void Animate(bool on){
        if(animating==on)return;
        animating=on;
        Lights(on);
        if(on){frameTime=0;visual=0;finishAt=-1;CompositionTarget.Rendering+=Paint;}
        else{CompositionTarget.Rendering-=Paint;fuse.Set(0,0,0);}
    }
    void Paint(object sender,EventArgs args){ShowProgress();}
    readonly string options=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SoraCopy","options.ini");
    readonly string[] colors={"#6BEBCC","#8EB7FF","#BBA3FF","#FF97BA","#FFBC7E","#E5EB91"};
    readonly string[] names={"薄荷","海蓝","鸢尾","蔷薇","杏橙","青柠"};
    int theme;
    readonly List<Border> rings=new List<Border>();
    static string Size(long n){
        string[] u={"B","KB","MB","GB","TB"};int i=0;double s=n;
        while(s>=1000&&i<4){s/=1000;i++;}
        return s.ToString(i==0||s>=100?"0":s>=10?"0.0":"0.00",CultureInfo.InvariantCulture)+" "+u[i];
    }
    static string Duration(double sec){
        if(sec<0||double.IsInfinity(sec)||double.IsNaN(sec)||sec>8640000)return "—";
        var t=TimeSpan.FromSeconds(Math.Ceiling(sec));
        return ((int)t.TotalHours>0?((int)t.TotalHours).ToString("00")+":":"")+t.Minutes.ToString("00")+":"+t.Seconds.ToString("00");
    }
    void Tell(string message,MessageBoxImage icon=MessageBoxImage.Information){
        MessageBox.Show(w,message,"SoraCopy",MessageBoxButton.OK,icon);
    }
    void Error(Exception ex){Tell(ex.GetBaseException().Message,MessageBoxImage.Warning);}
    void Colorize(int selected){
        theme=Math.Max(0,Math.Min(selected,colors.Length-1));
        Color color=(Color)ColorConverter.ConvertFromString(colors[theme]);
        w.Resources["Accent"]=new SolidColorBrush(color);if(!init)CameraState();
        for(int i=0;i<rings.Count;i++)rings[i].BorderBrush=i==theme?Brushes.White:Brushes.Transparent;
        color.A=42;
        var brush=(RadialGradientBrush)((Border)((Grid)Find<Grid>("Stage")).Children[1]).Background.Clone();
        brush.GradientStops[0].Color=color;
        ((Border)Find<Grid>("Stage").Children[1]).Background=brush;
    }
    void PreferenceSetup(){
        for(int j=0;j<colors.Length;j++){
            int idx=j;
            var button=new Button{Width=27,Height=27,Padding=new Thickness(0),BorderThickness=new Thickness(0),ToolTip=names[j],
                Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[j]))};
            button.Click+=(s,e)=>Colorize(idx);
            var ring=new Border{Child=button,Width=37,Height=37,CornerRadius=new CornerRadius(14),BorderThickness=new Thickness(1.7),Margin=new Thickness(0,0,12,0)};
            rings.Add(ring);Find<StackPanel>("Swatches").Children.Add(ring);
        }
        int selected=0,o=15,z=100;
        try{
            if(File.Exists(options)){
                var p=File.ReadAllLines(options);
                if(p.Length>=3){selected=int.Parse(p[0]);o=int.Parse(p[1]);z=int.Parse(p[2]);}
                if(p.Length>=9)C("ByCamera").IsChecked=p[8]=="1";
                if(p.Length>=8){C("Photos").IsChecked=p[6]=="1";C("Video").IsChecked=p[7]=="1";}
                if(p.Length>=6){C("MX").IsChecked=p[3]=="1";C("MP").IsChecked=p[4]=="1";C("Verify").IsChecked=p[5]=="1";}
            }
        }catch{}
        if(C("MX").IsChecked!=true&&C("MP").IsChecked!=true&&C("Photos").IsChecked!=true&&C("Video").IsChecked!=true)C("MX").IsChecked=C("MP").IsChecked=true;
        zoom=Find<Slider>("Zoom");opacity=Find<Slider>("OpacityControl");
        zoom.Minimum=70;zoom.Maximum=Math.Max(70,Math.Min(160,Math.Floor(Math.Min(SystemParameters.WorkArea.Width/960,SystemParameters.WorkArea.Height/684)*100)));
        zoom.Value=Math.Min(z,zoom.Maximum);
        opacity.Value=Math.Min(65,Math.Max(0,o));
        Action transparency=()=>{Find<Border>("BasePlate").Opacity=1-opacity.Value/100;Text("OpacityLabel").Text=opacity.Value.ToString("0")+"%";};
        transparency();Colorize(selected);
        opacity.ValueChanged+=(s,e)=>transparency();
        zoom.ValueChanged+=(s,e)=>{if(!adjust)Scale(zoom.Value);};
        Scale(zoom.Value);
        w.SizeChanged+=(s,e)=>{
            if(adjust)return;
            adjust=true;
            double v=Math.Round(w.ActualWidth/9.6);zoom.Value=v;Text("ZoomLabel").Text=v+"%";adjust=false;
        };
    }
    void Scale(double n){
        adjust=true;
        var area=SystemParameters.WorkArea;
        double sw=9.6*n,sh=6.84*n;
        if(w.IsLoaded){
            w.Left=Math.Max(area.Left,Math.Min(area.Right-sw,w.Left+(w.Width-sw)/2));
            w.Top=Math.Max(area.Top,Math.Min(area.Bottom-sh,w.Top+(w.Height-sh)/2));
        }
        w.Width=sw;w.Height=sh;Text("ZoomLabel").Text=n.ToString("0")+"%";adjust=false;
    }
    void Save(){
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(options));
            File.WriteAllLines(options,new[]{theme.ToString(),opacity.Value.ToString("0"),zoom.Value.ToString("0"),
                C("MX").IsChecked==true?"1":"0",C("MP").IsChecked==true?"1":"0",C("Verify").IsChecked==true?"1":"0",C("Photos").IsChecked==true?"1":"0",C("Video").IsChecked==true?"1":"0",CameraOn?"1":"0"});
        }catch{}
    }

    public Sora(string[] args){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Shell.xaml"))w=(Window)XamlReader.Load(stream);
        source=Find<TextBox>("SourcePath");output=Find<TextBox>("DestPath");overlay=Find<Grid>("Overlay");
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Avatar.png")){
            var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=stream;
            image.EndInit();image.Freeze();Find<System.Windows.Controls.Image>("Portrait").Source=image;
        }
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("SoraCopy.ico")){
            var icons=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            w.Icon=icons.Frames.OrderByDescending(f=>f.PixelWidth).First();
        }
        PreferenceSetup();InitCamera();
        w.SourceInitialized+=(s,e)=>Glass.Set(w);
        Find<Border>("DragStrip").MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)w.DragMove();};
        B("Min").Click+=(s,e)=>w.WindowState=WindowState.Minimized;
        B("Close").Click+=(s,e)=>w.Close();
        w.Closing+=(s,e)=>{
            if(running||finishing){e.Cancel=true;if(running)Cancel();return;}
            pending?.Cancel();delay.Stop();if(!proof)Save();
        };
        w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape&&overlay.Visibility==Visibility.Visible&&!finishing){Hide();e.Handled=true;}};
        B("Settings").Click+=(s,e)=>Preferences();
        B("Dismiss").Click+=(s,e)=>Hide();
        B("DoneReview").Click+=(s,e)=>Hide();
        Find<Border>("Shade").MouseLeftButtonDown+=(s,e)=>{if(!finishing)Hide();};
        B("Undo").Click+=(s,e)=>{
            if(MessageBox.Show(w,"还原之前的 MXF 缩略图设置？已拷贝的文件和预览副本会保留。","SoraCopy",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            try{Thumb.Restore();Preferences();}catch(Exception ex){Error(ex);}
        };
        B("Rebuild").Click+=async(s,e)=>await Rebuild();
        B("Details").Click+=(s,e)=>Review();
        B("OpenLog").Click+=(s,e)=>Open(run.Report,true);
        B("ChooseIn").Click+=(s,e)=>Browse(source);
        B("ChooseOut").Click+=(s,e)=>Browse(output);
        foreach(string id in new[]{"InputBox","OutputBox"}){
            TextBox box=id=="InputBox"?source:output;
            var target=Find<Border>(id);
            target.PreviewDragOver+=(s,e)=>{e.Effects=!running&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
            target.PreviewDrop+=(s,e)=>{
                e.Handled=true;
                var files=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(!running&&files!=null&&files.Length>0)box.Text=File.Exists(files[0])?Path.GetDirectoryName(files[0]):files[0];
            };
            box.TextChanged+=(s,e)=>{Shorten(box);Change();};
            box.GotKeyboardFocus+=(s,e)=>Shorten(box);
            box.LostKeyboardFocus+=(s,e)=>Shorten(box);
            box.IsEnabledChanged+=(s,e)=>Shorten(box);
        }
        C("Photos").Click+=(s,e)=>Change();C("Video").Click+=(s,e)=>Change();
        C("MX").Click+=(s,e)=>Change();C("MP").Click+=(s,e)=>Change();C("Verify").Click+=(s,e)=>Change();
        B("Secondary").Click+=async(s,e)=>{if(ended&&run?.Report!=null)Open(run.Report,true);else await Scan();};
        B("Go").Click+=async(s,e)=>{
            if(running){Cancel();return;}
            if(ended){Open(plan.Out,false);return;}
            if(plan==null){await Scan();return;}
            if(plan.NeedCamera){EditCamera();return;}
            await Start();
        };
        delay.Tick+=async(s,e)=>await Scan();
        Find<Canvas>("Embers").Children.Add(fuse);
        idlePlate=Find<Border>("BasePlate").Background;
        Find<Grid>("Stage").Children.Add(light);
        if(args.Length>0&&Directory.Exists(args[0]))source.Text=args[0];
        if(args.Length>1&&Path.IsPathRooted(args[1]))output.Text=args[1];
        init=false;Change();
    }
    void Browse(TextBox box){
        try{
            string path=Folder.Pick(w,box==source?"选择相机卡或素材目录":"选择归档输出目录",box.Text);
            if(path!=null)box.Text=path;
        }catch(Exception ex){Error(ex);}
    }
    void Shorten(TextBox box){
        string p=box.Text.Trim();
        var text=Text(box==source?"SourceShort":"DestShort");
        bool compact=!box.IsKeyboardFocusWithin&&p.Length>37;
        box.Opacity=compact?0:1;
        text.Text="";
        if(!compact){box.ToolTip=p.Length==0?null:p;return;}
        string volume=p.StartsWith(@"\\")?p.Substring(0,Math.Min(10,p.Length)):p.Substring(0,3);
        string end=p.TrimEnd('\\');
        int count=Math.Min(30,end.Length);
        while(count>6){
            string label=volume+"…\\"+end.Substring(end.Length-count).TrimStart('\\');
            text.Text=label;
            var measure=new FormattedText(label,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                new Typeface(text.FontFamily,text.FontStyle,text.FontWeight,text.FontStretch),text.FontSize,Brushes.White,1.0);
            if(measure.Width<363)break;
            count--;
        }
        box.ToolTip=p;
        ToolTipService.SetShowOnDisabled(box,true);
    }
    void Open(string path,bool select) {
        try{
            if(select?!File.Exists(path):!Directory.Exists(path))throw new IOException("目标路径不存在或设备已断开。");
            Process.Start(new ProcessStartInfo{FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                Arguments=(select?"/select,":"")+"\""+path+"\"",UseShellExecute=false});
        }catch(Exception ex){Error(ex);}
    }
    void Hide(){
        if(finishing)return;
        CameraDialog.Visibility=Visibility.Collapsed;overlay.Visibility=Visibility.Collapsed;Find<ListBox>("Entries").ItemsSource=null;
        if(!proof)Save();
    }
    void Preferences(){
        CameraDialog.Visibility=Visibility.Collapsed;
        bool installed=Thumb.IsInstalled();
        B("Undo").IsEnabled=installed&&!running;B("Rebuild").IsEnabled=!running;
        Text("ThumbStatus").Text=(installed?"MXF 扩展已启用。":"有匹配预览时，拷贝完成后会启用扩展。")+"预览保存在当前账户。选择 video 或旧版 MXF 目录可重新关联。";
        overlay.Visibility=Visibility.Visible;
        Find<Border>("Prefs").Visibility=Visibility.Visible;Find<Border>("Review").Visibility=Visibility.Collapsed;
        B("Dismiss").Focus();
    }
    async Task Rebuild(){
        try{
            var dir=Folder.Pick(w,"选择归档目录、video、video/RAW 或旧版 MXF 文件夹",output.Text);
            if(dir==null)return;
            finishing=true;Find<Border>("Prefs").IsEnabled=false;
            var notes=new List<string>();
            int n=await Task.Run(()=>Thumb.Relink(dir,notes,CancellationToken.None));
            Tell("已关联 "+n+" 条 MXF。"+(notes.Count>0?"\n"+string.Join("\n",notes.Take(4)):""));
        }catch(Exception ex){Error(ex);}
        finally{finishing=false;Find<Border>("Prefs").IsEnabled=true;Preferences();}
    }
    void Review(){
        if(plan==null)return;
        if(plan.NeedCamera){EditCamera();return;}
        CameraDialog.Visibility=Visibility.Collapsed;
        overlay.Visibility=Visibility.Visible;
        Find<Border>("Prefs").Visibility=Visibility.Collapsed;Find<Border>("Review").Visibility=Visibility.Visible;
        Text("ReviewInfo").Text=plan.Breakdown+"   ·   "+Size(plan.Bytes);
        Text("ReviewInfo").ToolTip=plan.CameraLabel;
        var lines=new[]{"识别线索    "+(plan.CameraLabel.Length==0?"按文件格式分类":plan.CameraLabel)}.Concat(plan.Notices.Select(n=>"提示    "+n)).Concat(plan.Items.Select(e=>
            (e.Identical?"复用    ":e.Renamed?"编号    ":"")+(e.Dest==null?e.Rel:e.Dest.Substring(plan.Out.TrimEnd('\\').Length+1))+
            "     "+Size(e.Size)+"      ←      "+e.Src.Substring(plan.Root.TrimEnd('\\').Length+1))).ToList();
        if(plan.Choice!=null)lines=new[]{"归档目录    "+plan.Out,"样本统计    "+plan.Choice.ReadLabel+"    "+plan.Choice.Summary}.Concat(lines).ToList();
        Find<ListBox>("Entries").ItemsSource=lines;
        Text("ReviewNote").Text=ended?"清单显示实际输出名称，完整路径和校验值见拷卡记录。":"将保留原始文件名。若内容不同，重名文件会在拷贝时自动编号。";
        B("OpenLog").IsEnabled=run!=null&&File.Exists(run.Report);
        B("DoneReview").Focus();
    }

    bool Ready=>!string.IsNullOrWhiteSpace(source.Text)&&!string.IsNullOrWhiteSpace(output.Text);
    void Change(){
        if(init||running||finishing)return;
        if(CameraDialog.Visibility==Visibility.Visible)Hide();
        pending?.Cancel();pending=null;scanning=false;delay.Stop();
        ended=false;run=null;plan=null;
        Text("SourceHint").Visibility=source.Text.Length>0?Visibility.Collapsed:Visibility.Visible;
        Text("DestHint").Visibility=output.Text.Length>0?Visibility.Collapsed:Visibility.Visible;
        Text("Disk").Text="";
        Reset();
        if(Ready){Text("Phase").Text="准备扫描";delay.Start();}
        Buttons();
    }
    void Reset(){
        Bar(0);
        Text("Phase").Text="等待选择路径";Text("FileName").Text="";
        Text("Volume").Text="0 B  /  —";Text("Count").Text="0  /  —";Text("ETA").Text="—";Text("Speed").Text="—  MB/s";
        Text("Summary").Text="选择路径后自动扫描，视频仅在 RAW 与非 RAW 混合时分层。";
        Text("Note").Text="同名文件先比对，内容不同自动编号保留。";
        Text("SpeedTitle").Text="当前速度";Text("TimeTitle").Text="预计剩余";
    }
    void Buttons(){
        bool can=!running;
        foreach(string id in new[]{"InputBox","OutputBox","ByCamera","MX","MP","Verify","Photos","Video"})Find<UIElement>(id).IsEnabled=can;
        B("Go").IsEnabled=running?active!=null&&!active.IsCancellationRequested:Ready&&!scanning&&plan!=null;
        B("Secondary").IsEnabled=!running&&!scanning&&Ready;
        B("Secondary").Content=ended&&run?.Report!=null?"校验记录":"重新扫描";
        B("Details").IsEnabled=plan!=null&&!running;
        Text("GoText").Text=running?"取消拷贝":ended?"打开目录":plan?.NeedCamera==true?"补填信息":"开始拷卡";
        CameraState();
        Text("GoIcon").Text=running?"\uE71A":ended?"\uE8B7":"\uE768";
        B("Go").Background=running?new SolidColorBrush(Color.FromRgb(255,166,158)):(Brush)w.Resources["Accent"];
        if(!running)B("Go").SetResourceReference(Control.BackgroundProperty,"Accent");
    }
    async Task Scan(){
        delay.Stop();
        if(!Ready||running)return;
        pending?.Cancel();
        var scan=new CancellationTokenSource();pending=scan;
        string s=source.Text,d=output.Text;bool m=C("MX").IsChecked==true,v=C("MP").IsChecked==true,pic=C("Photos").IsChecked==true,vid=C("Video").IsChecked==true;
        bool by=CameraOn;
        plan=null;run=null;ended=false;scanning=true;Reset();Buttons();
        Text("Phase").Text=by?"正在扫描相机信息":"正在扫描";
        try{
            var found=await Task.Run(()=>Plan.Scan(s,d,m,v,pic,vid,scan.Token,by));
            if(scan!=pending)return;
            long free=await Task.Run(()=>Transfer.Free(found.Out));
            if(scan!=pending)return;
            plan=found;
            if(!Plan.Eq(Plan.Clean(s),found.Root)){init=true;source.Text=found.Root;init=false;}
            ShowPlan(free);
        }catch(OperationCanceledException){}
        catch(Exception ex){
            if(pending!=scan)return;
            Text("Phase").Text="请检查路径或选项"; Text("Summary").Text=ex.GetBaseException().Message;Text("Summary").ToolTip=Text("Summary").Text;
            Text("Note").Text="调整路径或分类后将自动重新扫描。";
        }finally{
            if(pending==scan){pending=null;scanning=false;Buttons();if(plan?.NeedCamera==true&&overlay.Visibility!=Visibility.Visible)EditCamera();}
            scan.Dispose();
        }
    }
    void ShowPlan(long free){
        cachedFree=free;
        Text("Phase").Text=plan.NeedCamera?"请补填相机信息":"准备就绪";
        Text("Volume").Text="0 B  /  "+Size(plan.Bytes);
        Text("Count").Text="0  /  "+plan.Items.Count;
        Text("Disk").Text=free<0?"":"可用 "+Size(free);
        Text("Summary").Text=plan.Summary;Text("Phase").ToolTip=plan.CameraLabel;
        string msg=(plan.Existing>0?plan.Existing+" 个同名项会先比对。":"")+(plan.Notices.Count>0?"查看清单中的提示。":"")+
          (free>=0&&free<plan.Bytes?"可用空间小于素材总量。":C("Verify").IsChecked==true?"将逐文件回读校验。":"未启用回读校验。");
        if(plan.NeedCamera)msg=plan.Choice.Problem;
        else if(plan.Choice!=null){
            var a=plan.Choice;
            string note=a.Manual?"已确认目录。":a.Mixed?"混合样本，按占比归档。":a.Limited?"每类最多抽取 20 个文件。":"";
            msg=note+msg;
        }
        Text("Note").Text=msg;Text("Note").ToolTip=msg;Text("Summary").ToolTip=Text("Summary").Text;
    }
    void Cancel(){
        if(active==null||active.IsCancellationRequested)return;
        if(MessageBox.Show(w,"停止本次拷卡？已完成的文件会保留，再次开始时会比对同名文件。","SoraCopy",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes&&active!=null){
            active.Cancel();Buttons();
        }
    }
    async Task Start(){
        if(running||plan==null||finishing)return;
        if(plan.NeedCamera){EditCamera();return;}
        pending?.Cancel();delay.Stop();
        active=new CancellationTokenSource();running=true;
        rate=0;lastTime=0;lastBytes=0;lastStage="";
        bool verify=C("Verify").IsChecked==true;
        if(!proof)Save();Buttons();
        try{
            run=new Transfer(plan,verify,active.Token);
            time.Restart();Animate(true);
            await Task.Run(()=>run.Run());
            double elapsed=time.Elapsed.TotalSeconds;
            finishAt=elapsed;
            if(visual<99.95)await Task.Delay(190);
            time.Stop();Animate(false);
            ShowProgress();Bar(100);ended=true;
            Text("Phase").Text="拷卡完成";
            Text("FileName").Text=verify?"全部文件已通过 SHA-256 校验":"未开启回读校验";
            Text("TimeTitle").Text="总用时";Text("ETA").Text=Duration(elapsed);
            Text("SpeedTitle").Text="全程平均速度";
            long written=plan.Items.Where(x=>!x.Identical).Sum(x=>x.Size);
            Text("Speed").Text=written==0?"—":Size((long)(written/Math.Max(.001,elapsed)))+"/s";
            Text("Summary").Text="新拷 "+(plan.Items.Count-run.Skipped)+" 个    ·    复用 "+run.Skipped+" 个    ·    自动编号 "+run.Renamed+" 个";
            Text("Note").Text=(plan.MX>0?"已关联预览 "+run.Previews+" / "+plan.MX+"。":"")+(plan.Notices.Count>0?"有提示，请查看清单。":"拷卡记录已保存。");
            Text("Summary").ToolTip=Text("Summary").Text;Text("Note").ToolTip=Text("Note").Text;
        }catch(OperationCanceledException){Stopped("已取消","已完成的文件保留，可再次开始。");}
        catch(Exception ex){Stopped("拷贝中断",ex.GetBaseException().Message);if(proof)throw;Error(ex);}
        finally{
            time.Stop();Animate(false);running=false;
            active.Dispose();active=null;
            Buttons();
            if(overlay.Visibility==Visibility.Visible)Preferences();
        }
    }

    void Stopped(string state,string note){
        Animate(false);time.Stop();ended=false;
        Text("Phase").Text=state;Text("Note").Text=note;Text("Note").ToolTip=note;
        Text("Summary").Text="请重新扫描后继续，内容相同的文件将复用。";
        Text("Speed").Text="—";Text("ETA").Text="—";
        if(run!=null){plan.Existing=Math.Max(1,plan.Existing);plan.Notices.Add(state+"    "+note);}
    }
    void Bar(double n){
        n=Math.Max(0,Math.Min(n,100));
        Find<Grid>("Spectrum").Width=846*n/100;
        Text("Percent").Text=n>=100?"100":(Math.Floor(n*10)/10).ToString(n==0?"0":"0.0",CultureInfo.InvariantCulture);
    }
    void ShowProgress(){
        if(run==null)return;
        Meter m=run.UI;
        double t=time.Elapsed.TotalSeconds;
        if(animating&&w.WindowState!=WindowState.Minimized)light.Tick(t);
        var border=Find<Border>("Glow");
        var brush=(LinearGradientBrush)border.Background;
        if(brush.IsFrozen){brush=brush.Clone();border.Background=brush;}
        ((TranslateTransform)brush.RelativeTransform).X=(t*.63)%1;
        border.Opacity=.47+.36*Math.Sin(t*5);

        long copied=Interlocked.Read(ref m.Copied),checkedBytes=Interlocked.Read(ref m.Checked),traffic=Interlocked.Read(ref m.Traffic);
        long total=plan.Bytes*(run.Verify?2L:1L);
        double target=finishAt>=0?99.99:Math.Min(99.9,(copied+checkedBytes)*100.0/Math.Max(1,total));
        double dt=Math.Min(.065,Math.Max(.001,t-frameTime));frameTime=t;
        visual=animating?Math.Max(visual,visual+(target-visual)*(1-Math.Exp(-dt/(finishAt<0?.096:.035)))):target;
        Bar(visual);
        fuse.Set(visual*8.46,t,animating?(finishAt<0?1:Math.Max(0,1-(t-finishAt)/.18)):0);
        if(t-lastTime<.20&&animating)return;
        string stage=m.Stage;
        double inst=(traffic-lastBytes)/Math.Max(.01,t-lastTime);
        rate=lastStage!=stage||rate==0?inst:rate*.6+inst*.4;
        lastBytes=traffic;lastTime=t;lastStage=stage;
        Text("SpeedTitle").Text=stage.Contains("校验")?"回读速度":stage.Contains("比对")?"比对速度":"当前速度";
        Text("Speed").Text=rate>0?Size((long)rate)+"/s":"—  MB/s";
        Text("ETA").Text=copied+checkedBytes==0?"—":Duration((total-copied-checkedBytes)*t/(copied+checkedBytes));
        Text("Phase").Text=active!=null&&active.IsCancellationRequested?"正在取消":stage;
        Text("Volume").Text=Size(copied)+"  /  "+Size(plan.Bytes);
        Text("Count").Text=m.Done+"  /  "+plan.Items.Count;
        Text("FileName").Text=m.Current;Text("FileName").ToolTip=m.Current;
    }
    bool proof=false;
#if PROOF
    async Task Exercise(string[] args){
        proof=true;w.ShowInTaskbar=false;w.ShowActivated=false;w.Opacity=0;
        w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-30000;w.Top=-30000;
        w.Show();w.UpdateLayout();
        delay.Stop();
        foreach(var id in new[]{"MX","MP","Verify","Photos","Video"})C(id).IsChecked=true;
        C("ByCamera").IsChecked=false;await Scan();
        if(plan==null||plan.Choice!=null||!Plan.Eq(plan.Out,Plan.Clean(output.Text)))throw new Exception("Legacy scan");
        Picture("off");
        C("ByCamera").IsChecked=true;
        await Scan();
        if(plan==null)throw new Exception(Text("Summary").Text);
        if(plan.NeedCamera){
            if(CameraDialog.Visibility!=Visibility.Visible)throw new Exception("No prompt");
            Picture("manual");DateBox.Text="260230";ModelBox.Text="ILCE-7RM5";TailBox.Text="007";
            if(B("CameraApply").IsEnabled)throw new Exception("Bad date accepted");
            DateBox.Text="261217";if(!B("CameraApply").IsEnabled)throw new Exception("Date control");
            await ApplyCamera();
            if(plan.Choice.Label!="261217-A7R5-007"||plan.NeedCamera)throw new Exception("Apply");
        }else{EditCamera();Picture("auto");Hide();}
        Picture("ready");
        if(!Plan.Eq(plan.Out,Path.Combine(plan.SelectedOut,plan.Choice.Label)))throw new Exception("Plan");
        if(plan==null||!B("Go").IsEnabled)throw new Exception(Text("Summary").Text);
        Review();Picture("real-list");Hide();
        Console.WriteLine(Text("Summary").Text);
        Scale(80);Colorize(1);opacity.Value=29;
        if(!Text("ZoomLabel").Text.Contains("80")||Text("OpacityLabel").Text!="29%")throw new Exception("Sliders");
        Scale(100);Colorize(0);opacity.Value=15;
        bool captured=false;
        var watcher=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(95)};
        watcher.Tick+=(s,e)=>{
            double width=Find<Grid>("Spectrum").Width;
            if(!captured&&width>220&&width<795){Picture("running");captured=true;}
        };
        watcher.Start();await Start();watcher.Stop();
        if(!ended||Text("Percent").Text!="100"||!B("Go").IsEnabled||light.Visibility==Visibility.Visible||Find<Border>("BasePlate").Background!=idlePlate)throw new Exception("Copy UI");
        Picture("completed");
        Console.WriteLine(Text("Phase").Text+" "+Text("Summary").Text+" "+Text("Note").Text+" Animation "+captured);
        Console.WriteLine("Log "+run.Report);
    }
    void Picture(string name,double zoomFactor=1){
        var view=Find<Grid>("Stage");
        view.Measure(new Size(960,684));view.Arrange(new Rect(0,0,960,684));view.UpdateLayout();
        var vis=new DrawingVisual();
        using(var dc=vis.RenderOpen()){
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(19,27,43)),null,new Rect(0,0,960,684));
            dc.DrawRectangle(new VisualBrush(view){Stretch=Stretch.Fill},null,new Rect(0,0,960,684));
        }
        var img=new RenderTargetBitmap((int)(960*zoomFactor),(int)(684*zoomFactor),96*zoomFactor,96*zoomFactor,PixelFormats.Pbgra32);
        img.Render(vis);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));
        using(var f=File.Create(name+".png"))enc.Save(f);
    }
    void Proof(){
        proof=true;
        w.ShowInTaskbar=false;w.ShowActivated=false;w.Opacity=0;
        w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-30000;w.Top=-30000;
        w.Show();w.UpdateLayout();
        foreach(string id in new[]{"MX","MP","Photos","Video","Verify"})C(id).IsChecked=true;
        delay.Stop();C("ByCamera").IsChecked=false;Buttons();Picture("idle");
        source.Text=@"E:\";output.Text=@"D:\Footage";
        delay.Stop();C("ByCamera").IsChecked=true;
        var choice=new CameraChoice{Date="261217",Model="FX5",Tail="700",Summary="FX5 × 16",Evidence="配套 XML"};choice.Reads["XML"]=16;
        plan=new Plan{Root=source.Text,SelectedOut=output.Text,Out=Path.Combine(output.Text,choice.Label),Choice=choice,MX=16,Bytes=16043944181};
        ShowPlan(428540000000);Buttons();Text("Count").Text="0  /  49";Picture("camera",1.5);EditCamera();Picture("editor",1.5);Hide();
        ShowPlan(428540000000);running=true;active=new CancellationTokenSource();Buttons();
        run=new Transfer(plan,true,active.Token);
        run.UI.Stage="正在拷贝";run.UI.Current="A001C012.mxf";run.UI.Done=12;
        run.UI.Copied=10560000000;run.UI.Checked=10400000000;run.UI.Traffic=7430000;
        time.Start();ShowProgress();time.Stop();
        Text("Speed").Text="485 MB/s";Text("ETA").Text="00:28";
        Text("Count").Text="12  /  49";Text("Summary").Text="0 照片   ·   16 RAW 视频   ·   0 非 RAW   ·   video 平铺";
        fuse.Set(Find<Grid>("Spectrum").Width,2.32,1);
        Lights(true);
        var shine=Find<Border>("Glow");
        var move=(TranslateTransform)((LinearGradientBrush)shine.Background).RelativeTransform;
        bool demo=Environment.GetEnvironmentVariable("SORA_FRAMES")=="1";
        for(int i=0;i<=(demo?225:3);i++){
            double sec=demo?i*.04:i*3;
            light.Tick(sec);
            move.X=sec*5/9%1;shine.Opacity=.47+.36*Math.Sin(sec*2*Math.PI*7/9);
            double pct=demo?8+sec*9:65.3;
            Bar(pct);
            fuse.Set(pct*8.46,sec,1);
            if(demo){
                Text("Volume").Text=(16*pct/100).ToString("0.0")+" GB  /  16.0 GB";
                Text("Count").Text=(int)(49*pct/100)+"  /  49";
                Text("FileName").Text="A001C"+(1+(int)(16*pct/100)).ToString("000")+".mxf";
                Text("Speed").Text="1.44 GB/s";
                Text("ETA").Text=Duration((100-pct)/9);
                Picture("frame"+i.ToString("000"));
            }else Picture("preview"+i);
        }
        Lights(false);fuse.Set(0,0,0);running=false;Preferences();Picture("settings");
        Hide();running=false;ended=true;Buttons();Review();Picture("review");
    }
#endif
    [STAThread] public static int Main(string[] args){
        try{
            AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling",false);
            AppContext.SetSwitch("Switch.System.IO.BlockLongPaths",false);
            var app=new Application();
            var sora=new Sora(args);
#if PROOF
            if(args.Length==2){
                int code=0;
                app.Dispatcher.InvokeAsync(async ()=>{
                    try{await sora.Exercise(args);}
                    catch(Exception ex){Console.WriteLine(ex);code=1;}
                    finally{app.Shutdown();}
                });
                app.Run();return code;
            }
            sora.Proof();return 0;
#else
            return app.Run(sora.w);
#endif
        }catch(Exception ex){
#if PROOF
            Console.WriteLine(ex.ToString());
#else
            MessageBox.Show(ex.GetBaseException().Message,"SoraCopy",MessageBoxButton.OK,MessageBoxImage.Error);
#endif
            return 1;
        }
    }
}
