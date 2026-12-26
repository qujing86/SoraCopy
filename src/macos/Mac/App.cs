using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Media.Imaging;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using H= Avalonia.Layout.HorizontalAlignment;
using V= Avalonia.Layout.VerticalAlignment;

sealed class Desktop:Application {
    [STAThread] public static void Main(string[] args){
        AppBuilder.Configure<Desktop>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }
    public override void Initialize(){
        Styles.Add(new FluentTheme());
        RequestedThemeVariant=ThemeVariant.Dark;
        Styles.Add(new Style(x=>x.OfType<Button>()){
            Setters={new Setter(Button.CornerRadiusProperty,new CornerRadius(10)),new Setter(Button.HorizontalContentAlignmentProperty,H.Center),new Setter(Button.VerticalContentAlignmentProperty,V.Center)}
        });
    }
    public override void OnFrameworkInitializationCompleted(){
        if(ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)d.MainWindow=new Desk(d.Args);
        base.OnFrameworkInitializationCompleted();
    }
}
class SparkBar:Control {
    public double Value,Seconds,Heat;
    static SolidColorBrush Hex(string value)=>new SolidColorBrush(Color.Parse(value));
    readonly LinearGradientBrush rainbow=new LinearGradientBrush{StartPoint=new RelativePoint(0,0,RelativeUnit.Relative),EndPoint=new RelativePoint(1,0,RelativeUnit.Relative)};
    readonly RadialGradientBrush aura=new RadialGradientBrush();
    readonly Pen[] sparks=new Pen[40];
    readonly IBrush track=Hex("#304C5B76");
    public SparkBar(){
        string[] colors={"#FF819D","#FFBB77","#FEE57C","#83EDB5","#60DBE9","#7F9BFF","#BC90FF","#FE8ED8"};
        for(int i=0;i<colors.Length;i++)rainbow.GradientStops.Add(new GradientStop(Color.Parse(colors[i]),i/7d));
        aura.GradientStops.Add(new GradientStop(Color.Parse("#FFFFF2BB"),0));
        aura.GradientStops.Add(new GradientStop(Color.Parse("#88FFAC4D"),.37));
        aura.GradientStops.Add(new GradientStop(Color.Parse("#00FD5225"),1));
        for(int i=0;i<40;i++)sparks[i]=new Pen(new SolidColorBrush(Color.FromArgb((byte)(6*i),255,(byte)(117+i*3),(byte)(40+i*4))),.7+i*.03);
    }
    public override void Render(DrawingContext g){
        double width=Bounds.Width,y=Bounds.Height/2,x=Value/100*width;
        g.DrawRectangle(track,null,new Rect(0,y-6,width,12),6,6);
        using(g.PushOpacity(.13))g.DrawRectangle(rainbow,null,new Rect(0,y-6,width,12),6,6);
        if(x<=0)return;
        g.DrawRectangle(rainbow,null,new Rect(0,y-6,x,12),6,6);
        if(Heat<=0)return;
        using(g.PushOpacity(Heat)){
            using(g.PushClip(new Rect(0,y-6,x,12))){
                var sheen=new LinearGradientBrush{StartPoint=new RelativePoint(0,0,RelativeUnit.Relative),EndPoint=new RelativePoint(1,0,RelativeUnit.Relative)};
                sheen.GradientStops.Add(new GradientStop(Colors.Transparent,0));
                sheen.GradientStops.Add(new GradientStop(Color.Parse("#88FFFFFF"),.5));
                sheen.GradientStops.Add(new GradientStop(Colors.Transparent,1));
                g.DrawRectangle(sheen,null,new Rect((Seconds*.55%1)*(x+160)-160,y-6,160,12));
            }
            double r=17+2*Math.Sin(Seconds*23)+Math.Sin(Seconds*37);
            g.DrawEllipse(aura,null,new Point(x,y),r*1.4,r);
            g.DrawEllipse(Brushes.FloralWhite,null,new Point(x,y),4,4);
            for(int i=1;i<=36;i++){
                double a=(Seconds*(1.65+.23*(i%9))+i*.61803398875)%1;
                double dx=Math.Cos(2.42*i)*(16+i%6*4)-11,dy=Math.Sin(2.42*i)*(9+i%8*2.5)-4;
                double px=x+dx*a,py=y+dy*a+8*a*a;
                var pen=sparks[(int)(39*Math.Pow(1-a,.85))];
                g.DrawLine(pen,new Point(px,py),new Point(px+dx*.14,py+(dy+16*a)*.14));
            }
        }
    }
}
partial class Desk:Window {
    static SolidColorBrush Paint(string v)=>new SolidColorBrush(Color.Parse(v));
    readonly SolidColorBrush accent=Paint("#6BEBCC"),muted=Paint("#B1BDCE"),paper=Paint("#F5F8FF");
    readonly string[] palette={"#6BEBCC","#8EB7FF","#BBA3FF","#FF97BA","#FFBC7E","#E5EB91"};
#if SORA_PROOF
    readonly string settingsPath=Path.GetFullPath("proof-options.ini");
#else
    readonly string settingsPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"SoraCopy","options.ini");
#endif
    readonly TextBox input=new TextBox(),output=new TextBox();
    readonly ToggleSwitch[] sw=new ToggleSwitch[5];
    readonly Border plate=new Border();
    readonly Canvas root=new Canvas{Width=960,Height=684};
    readonly SparkBar meter=new SparkBar();
    readonly CopyLight light=new CopyLight();
    IBrush idlePlate;
    int frameCycle;
    void EndLights(){
        ++frameCycle;
        light.SetActive(false);
        if(idlePlate!=null){plate.Background=idlePlate;idlePlate=null;}
        meter.Heat=0;meter.InvalidateVisual();
    }
    readonly TextBlock[] stats=new TextBlock[4],titles=new TextBlock[4];
    TextBlock phase,filename,progress,summary,note,free;
    Button go,refresh,details,config;
    Border sourceCard,destCard;
    Plan plan;
    Transfer job;
    CancellationTokenSource scan,active;
    bool busy,completed,waiting,ready,blocked;
    double lastTime,rate,frameTime,visual,endAt=-1;
    long lastBytes;
    readonly Stopwatch clock=new Stopwatch();
    int theme=0,opacity=15,scale=100;
    bool finder=true;
    string[] args;
    public Desk(string[] paths){
        args=paths;
        Title="SoraCopy   Mac.V01.2.2";
        Width=960;Height=684;MinWidth=640;MinHeight=456;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
#if SORA_PROOF
        WindowStartupLocation=WindowStartupLocation.Manual;ShowInTaskbar=false;ShowActivated=false;Position=new PixelPoint(-6000,-6000);
#endif
        TransparencyLevelHint=new[]{WindowTransparencyLevel.AcrylicBlur,WindowTransparencyLevel.Blur,WindowTransparencyLevel.Transparent};
        Background=Brushes.Transparent;CanResize=true;
        if(OperatingSystem.IsWindows())FontFamily=new FontFamily("Microsoft YaHei UI");
        else FontFamily=new FontFamily("PingFang SC, Helvetica Neue");
        plate.Child=root;plate.CornerRadius=new CornerRadius(16);
        Content=new Viewbox{Child=plate,Stretch=Stretch.Uniform};
        ConfigureCopyColors();
        Draw();
        Put(root,light,0,0,960,684);
        Restore();ready=true;Changed();
        Closing+=(s,e)=>{
            if(cameraPanel.IsVisible){e.Cancel=true;DismissCamera();return;}
            if(busy||blocked){e.Cancel=true;if(busy)_=Stop();}else{scan?.Cancel();Save();}
        };
        Opened+=(s,e)=>{
            if(args?.Length>=2&&Directory.Exists(args[0])&&Path.IsPathRooted(args[1])){input.Text=args[0];output.Text=args[1];}
#if SORA_PROOF
            _=TestUI();
#endif
        };
        SizeChanged+=(s,e)=>{
            if(!ready||WindowState!=WindowState.Normal)return;
            if(Math.Abs(e.NewSize.Width*684/960-e.NewSize.Height)>1.5){
                if(Math.Abs(e.WidthChanged?e.NewSize.Width-e.PreviousSize.Width:0) > Math.Abs(e.NewSize.Height-e.PreviousSize.Height)) Height=e.NewSize.Width*684/960;
                else Width=e.NewSize.Height*960/684;
            }
        };
    }
    T Put<T>(Canvas parent,T item,double x,double y,double width=0,double height=0) where T:Control{
        Canvas.SetLeft(item,x);Canvas.SetTop(item,y);if(width>0)item.Width=width;if(height>0)item.Height=height;
        parent.Children.Add(item);return item;
    }
    TextBlock Txt(Canvas p,string value,double x,double y,double size=14,IBrush color=null,bool bold=false,double width=0){
        return Put(p,new TextBlock{Text=value,Foreground=color??paper,FontWeight=bold?FontWeight.SemiBold:FontWeight.Normal,FontSize=size,TextTrimming=TextTrimming.CharacterEllipsis},x,y,width);
    }
    Button Btn(Canvas p,string name,double x,double y,double width,double height,Action act,bool primary=false){
        var b=Put(p,new Button{Content=name,FontSize=14,Padding=new Thickness(3),Background=primary?accent:Paint("#16FFFFFF"),
            BorderBrush=Paint("#23FFFFFF"),BorderThickness=new Thickness(1),Foreground=primary?Paint("#0D1720"):paper,
            Cursor=new Cursor(StandardCursorType.Hand),FontWeight=primary?FontWeight.SemiBold:FontWeight.Normal},x,y,width,height);
        b.Click+=(s,e)=>act();return b;
    }
    Border Card(Canvas host,Canvas p,double x,double y,double width,double height){
        return Put(host,new Border{CornerRadius=new CornerRadius(19),BorderBrush=Paint("#28FFFFFF"),BorderThickness=new Thickness(1),Background=Paint("#1099B2DD"),Child=p},x,y,width,height);
    }

    void Draw(){
        Txt(root,"拷卡工作台",34,23,24,paper,true);
        var version=Put(root,new Border{CornerRadius=new CornerRadius(9),Background=Paint("#1815CFAA")},167,29,101,27);
        version.Child=new TextBlock{Text="Mac.V01.2.2",Foreground=accent,FontSize=14,FontWeight=FontWeight.SemiBold,HorizontalAlignment=H.Center,VerticalAlignment=V.Center};
        using(var stream=typeof(Desk).Assembly.GetManifestResourceStream("SoraCopy.Avatar.png"))
            Put(root,new Image{Source=new Bitmap(stream),Stretch=Stretch.Uniform},585,13,58,58);
        var name=Put(root,new StackPanel{Orientation=Orientation.Horizontal,Spacing=0},655,24);
        foreach(string text in new[]{"Sora","Copy"})name.Children.Add(new TextBlock{Text=text,Foreground=text=="Sora"?paper:accent,FontWeight=FontWeight.Bold,FontSize=24});
        Put(root,new Border{Background=Paint("#33FFFFFF")},797,26,1,33);
        config=Btn(root,"偏好设置",818,23,110,40,()=>_=Preferences());
        var a=new Canvas();var b=new Canvas();var c=new Canvas();
        sourceCard=Card(root,a,32,88,555,291);
        destCard=Card(root,b,603,88,325,291);
        Card(root,c,32,395,896,185);
        Txt(a,"拷贝路径",23,13,18,null,true);Txt(a,"可直接拖入文件夹",408,17,13,muted);
        Txt(a,"输入文件夹",24,47,14,accent,true);Txt(a,"输出文件夹",24,127,14,accent,true);
        free=Txt(a,"",332,127,13,muted,false,194);free.TextAlignment=TextAlignment.Right;
        PathBox(a,input,71,"选择卡根目录或素材目录");PathBox(a,output,151,"选择或输入归档位置");
        DrawCameraSwitch(a);
        Txt(b,"归档选项",23,19,18,null,true);
        string[] labels={"索尼 X-OCN / MXF","索尼 M4ROOT","照片 RAW + JPG","其他相机视频","回读校验"};
        string[] dest={"video","video","Picture","video","SHA-256"};
        for(int i=0;i<5;i++){
            double y=62+46*i;
            Txt(b,labels[i],23,y,14,paper,true,155);
            var sub=Txt(b,dest[i],171,y+2,12,muted,false,68);sub.TextAlignment=TextAlignment.Right;
            sw[i]=Put(b,new ToggleSwitch{MinWidth=0,OnContent="",OffContent="",IsChecked=true,Padding=new Thickness(0),Cursor=new Cursor(StandardCursorType.Hand)},249,y-7,60,36);
            sw[i].IsCheckedChanged+=(s,e)=>Changed();
            if(i<4)Put(b,new Border{Background=Paint("#18FFFFFF")},24,y+33,276,1);
        }
        Put(c,new Border{Background=accent,CornerRadius=new CornerRadius(5)},25,30,9,9);
        phase=Txt(c,"等待选择路径",45,20,17,paper,true,190);
        filename=Txt(c,"",211,24,13,muted,false,503);
        progress=Txt(c,"0%",711,6,34,accent,true,158);progress.TextAlignment=TextAlignment.Right;
        Put(c,meter,24,37,846,60);
        string[] keys={"已拷贝 / 总大小","已完成 / 文件数","当前速度","预计剩余"};int[] left={25,269,465,680};
        for(int i=0;i<4;i++){
            titles[i]=Txt(c,keys[i],left[i],98,13,muted);
            stats[i]=Txt(c,"—",left[i],124,19,paper,true,i==0?242:192);
        }
        summary=Txt(root,"",36,601,14,paper,false,501);note=Txt(root,"",36,629,13,muted,false,501);
        details=Btn(root,"查看清单",552,602,108,46,()=>_=Review());
        refresh=Btn(root,"重新扫描",671,602,99,46,()=>{if(completed)Open(job.Report,true);else Changed();});
        go=Btn(root,"开始拷卡",781,602,147,46,()=>{if(busy)_=Stop();else if(completed)Open(plan.Out,false);else _=Run();},true);
        DrawCameraEditor();
    }
    // Keep the controls genuinely disabled during transfer. Only their presentation
    // changes, so keyboard, drag/drop and pointer input remain locked.
    void ConfigureCopyColors(){
        var knob=Paint("#102032");
        var track=Paint("#DD182335");
        var outline=Paint("#8496AD");
        var offKnob=Paint("#CBD6E5");
        foreach(string state in new[]{"","PointerOver","Pressed","Disabled"}){
            Resources["ToggleSwitchFillOn"+state]=accent;
            Resources["ToggleSwitchStrokeOn"+state]=accent;
            Resources["ToggleSwitchKnobFillOn"+state]=knob;
            Resources["ToggleSwitchFillOff"+state]=track;
            Resources["ToggleSwitchStrokeOff"+state]=outline;
            Resources["ToggleSwitchKnobFillOff"+state]=offKnob;
        }
    }
    void PathBox(Canvas panel,TextBox box,int y,string hint){
        Put(panel,box,23,y,402,46);box.Watermark=hint;box.CornerRadius=new CornerRadius(10);
        box.FontSize=14;box.VerticalContentAlignment=V.Center;box.Padding=new Thickness(12,0);
        box.Foreground=paper;
        box.Background=Paint("#BA09101D");box.BorderBrush=Paint("#42FFFFFF");
        box.Resources["TextControlForegroundDisabled"]=paper;
        box.Resources["TextControlBackgroundDisabled"]=box.Background;
        box.Resources["TextControlBorderBrushDisabled"]=box.BorderBrush;
        box.Resources["TextControlForegroundPointerOver"]=paper;
        box.Resources["TextControlBackgroundPointerOver"]=Paint("#DE101B2B");
        box.TextChanged+=(s,e)=>{ToolTip.SetTip(box,box.Text);if(!box.IsFocused)box.CaretIndex=box.Text?.Length??0;Changed();};
        box.LostFocus+=(s,e)=>{box.CaretIndex=box.Text?.Length??0;};
        Btn(panel,"选择…",435,y,95,46,async()=>{
            try{string path=await Pick(box==input?"选择输入文件夹":"选择归档位置");if(path!=null)box.Text=path;}
            catch(Exception ex){await Alert(ex.Message);}
        });
        DragDrop.SetAllowDrop(box,true);
        DragDrop.AddDragOverHandler(box,(s,e)=>{e.DragEffects=DragDropEffects.Copy;e.Handled=true;});
        box.AddHandler(DragDrop.DropEvent,(object s,DragEventArgs e)=>{
            var p=e.DataTransfer.TryGetFiles()?.FirstOrDefault()?.TryGetLocalPath();
            if(!busy&&p!=null)box.Text=File.Exists(p)?Path.GetDirectoryName(p):p;e.Handled=true;
        },RoutingStrategies.Tunnel,true);
    }
    async Task<string> Pick(string title){
        var result=await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions{Title=title,AllowMultiple=false});
        return result.FirstOrDefault()?.TryGetLocalPath();
    }
    void ColorsNow(){
        accent.Color=Color.Parse(palette[theme]);
        plate.Background=new SolidColorBrush(Color.FromArgb((byte)(255*(100-opacity)/100),18,25,37));
        if(!busy)go.Background=accent;
        Resources["SystemControlHighlightAccentBrush"]=accent;
        RefreshCamera();
    }
    void Save(){
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(settingsPath));
            File.WriteAllLines(settingsPath,new[]{theme.ToString(),opacity.ToString(),scale.ToString(),finder?"1":"0"}.Concat(sw.Select(s=>s.IsChecked==true?"1":"0")).Append(CameraOn?"1":"0"));
        }catch{}
    }
    void Restore(){
        try{
            if(File.Exists(settingsPath)){
                string[] p=File.ReadAllLines(settingsPath);
                if(p.Length>=9){
                    theme=Math.Clamp(int.Parse(p[0]),0,5);opacity=Math.Clamp(int.Parse(p[1]),0,65);
                    scale=Math.Clamp(int.Parse(p[2]),70,145);finder=p[3]=="1";
                    for(int i=0;i<5;i++)sw[i].IsChecked=p[i+4]=="1";
                    byCamera.IsChecked=p.Length>=10&&p[9]=="1";
                }
            }
        }catch{}
        ColorsNow();Width=9.6*scale;Height=6.84*scale;
    }
    Window Dialog(string caption,int width,int height,Canvas c){
        return new Window{Title=caption,Width=width,Height=height,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            CanResize=false,ShowInTaskbar=false,Background=Paint("#192232"),Foreground=paper,FontFamily=FontFamily,Content=c};
    }
    async Task<bool> Alert(string text,bool confirm=false){
        var c=new Canvas();var d=Dialog("SoraCopy",480,228,c);
        var info=Txt(c,text,25,25,15,paper,false,430);info.TextWrapping=TextWrapping.Wrap;info.MaxHeight=125;
        Btn(c,confirm?"确认停止":"确定",330,164,124,40,()=>d.Close(true),true);
        if(confirm)Btn(c,"继续拷贝",197,164,124,40,()=>d.Close(false));
        return await d.ShowDialog<bool>(this);
    }
    async Task Preferences(){
        var c=new Canvas();var d=Dialog("偏好设置  ·  Mac.V01.2.2",502,397,c);
        Txt(c,"主题色",28,36,15);
        for(int i=0;i<6;i++){
            int id=i;
            var dot=Btn(c,"",157+i*53,27,34,34,()=>{theme=id;ColorsNow();});
            dot.Background=Paint(palette[i]);dot.CornerRadius=new CornerRadius(17);
        }
        for(int i=0;i<2;i++){
            bool op=i==0;int y=97+i*62;
            Txt(c,op?"背景透明度":"界面缩放",28,y,15);
            var val=Txt(c,(op?opacity:scale)+"%",406,y,14);
            var slider=Put(c,new Slider{Minimum=op?0:70,Maximum=op?65:145,Value=op?opacity:scale,IsSnapToTickEnabled=true,TickFrequency=op?1:5},151,y-6,240,35);
            slider.ValueChanged+=(s,e)=>{
                val.Text=(int)slider.Value+"%";
                if(op){opacity=(int)slider.Value;ColorsNow();}
                else{scale=(int)slider.Value;Width=scale*9.6;Height=scale*6.84;}
            };
        }
        var option=Put(c,new ToggleSwitch{IsChecked=finder,OnContent="用相机 JPG 设置 Finder 图标",OffContent="仅保留相机预览图"},28,207,442,41);
        option.IsCheckedChanged+=(s,e)=>finder=option.IsChecked==true;
        var tip=Txt(c,"Finder 图标取决于磁盘格式和系统显示设置。预览保存在原片旁的 Thmbnl 文件夹。",28,251,13,muted,false,439);tip.TextWrapping=TextWrapping.Wrap;
        var relink=Btn(c,"重新关联 MXF 预览",28,322,211,44,async()=>{
            d.Close();blocked=true;Buttons();
            try{
                string dir=await Pick("选择归档目录、video、video/RAW 或旧版 MXF 文件夹");
                if(dir!=null){
                    Thumb.SetIcons=finder;var notes=new List<string>();
                    int n=await Task.Run(()=>Thumb.Relink(dir,notes,CancellationToken.None));
                    await Alert("已处理 "+n+" 条预览。"+string.Join("\n",notes.Take(2)));
                }
            }catch(Exception ex){await Alert(ex.Message);}finally{blocked=false;Buttons();}
        });
        relink.IsEnabled=!busy;
        Btn(c,"完成",337,322,132,44,()=>d.Close(),true);
        await d.ShowDialog(this);Save();
    }

    static string Size(long n){
        string[] units={"B","KB","MB","GB","TB"};double v=n;int i=0;
        while(v>=1000&&i<4){i++;v/=1000;}
        return v.ToString(i==0||v>=100?"0":v>=10?"0.0":"0.00",CultureInfo.InvariantCulture)+" "+units[i];
    }
    static string Clock(double s){
        if(!double.IsFinite(s)||s<0||s>8640000)return "—";
        var t=TimeSpan.FromSeconds(Math.Ceiling(s));
        return (t.TotalHours>=1?((int)t.TotalHours).ToString("00")+":":"")+t.Minutes.ToString("00")+":"+t.Seconds.ToString("00");
    }
    void Buttons(){
        sourceCard.IsEnabled=destCard.IsEnabled=!busy&&!blocked;
        details.IsEnabled=plan!=null&&!busy&&!blocked;
        go.IsEnabled=(busy?active!=null&&!active.IsCancellationRequested:!waiting&&plan!=null)&&!blocked;
        go.Content=busy?"取消拷贝":completed?"打开目录":plan?.NeedCamera==true?"补填信息":"开始拷卡";
        go.Background=busy?Paint("#FFA791"):accent;
        refresh.IsEnabled=!busy&&!blocked&&!waiting&&!string.IsNullOrWhiteSpace(input.Text)&&!string.IsNullOrWhiteSpace(output.Text);
        refresh.Content=completed?"校验记录":"重新扫描";config.IsEnabled=!blocked&&!busy;
        RefreshCamera();
    }
    async void Changed(){
        if(!ready||busy||cameraPanel.IsVisible)return;
        scan?.Cancel();scan=null;plan=null;job=null;completed=waiting=false;
        meter.Heat=meter.Value=0;meter.InvalidateVisual();progress.Text="0%";
        filename.Text="";free.Text="";phase.Text="等待选择路径";
        stats[0].Text="0 B  /  —";stats[1].Text="0  /  —";stats[2].Text="—  MB/s";stats[3].Text="—";
        titles[2].Text="当前速度";titles[3].Text="预计剩余";
        summary.Text="选择路径后自动扫描，视频仅在 RAW 与非 RAW 混合时分层。";note.Text="同名文件先比对，内容不同自动编号保留。";
        string s=input.Text,d=output.Text;
        Buttons();
        if(string.IsNullOrWhiteSpace(s)||string.IsNullOrWhiteSpace(d))return;
        var c=new CancellationTokenSource();scan=c;waiting=true;Buttons();
        bool[] enabled=sw.Select(x=>x.IsChecked==true).ToArray();
        bool archive=CameraOn;
        try{
            await Task.Delay(330,c.Token);
            phase.Text="正在扫描";
            var p=await Task.Run(()=>Plan.Scan(s,d,enabled[0],enabled[1],enabled[2],enabled[3],c.Token,archive));
            c.Token.ThrowIfCancellationRequested();
            long left=await Task.Run(()=>Transfer.Free(p.Out));
            if(scan!=c)return;
            plan=p;
            if(!Plan.Eq(Plan.Clean(s),p.Root)){ready=false;input.Text=p.Root;ready=true;}
            available=left;ShowPlan();
        }catch(OperationCanceledException){}
        catch(Exception ex){if(scan==c){phase.Text="请检查路径或选项";summary.Text=ex.Message;ToolTip.SetTip(summary,ex.Message);}}
        finally{
            if(scan==c){waiting=false;scan=null;Buttons();if(plan?.NeedCamera==true&&!blocked)EditCamera();}
            c.Dispose();
        }
    }
    void Open(string path,bool select){
        try {
            var p=new ProcessStartInfo("/usr/bin/open"){UseShellExecute=false};
            if(select)p.ArgumentList.Add("-R");p.ArgumentList.Add(path);Process.Start(p);
        }catch(Exception e){_=Alert(e.Message);}
    }
    async Task Review(){
        if(plan==null)return;var p=plan;
        if(p.NeedCamera){EditCamera();return;}
        var c=new Canvas();var d=Dialog("文件清单",830,530,c);
        Txt(c,p.Breakdown+"   ·   "+Size(p.Bytes),22,18,14,paper,true,785);
        Txt(c,p.CameraLabel.Length==0?"按文件格式识别":p.CameraLabel,22,54,13,accent,false,785);
        var lines=p.Notices.Select(x=>"提示   "+x).Concat(p.Items.Select(e=>
           (e.Identical?"复用   ":e.Renamed?"编号   ":"")+(e.Dest==null?e.Rel:Path.GetRelativePath(p.Out,e.Dest))+
           "    "+Size(e.Size)+"    ←    "+Path.GetRelativePath(p.Root,e.Src))).ToList();
        if(p.Choice!=null)lines.InsertRange(0,new[]{"归档目录    "+p.Out,"抽样    "+p.Choice.ReadLabel+"    "+p.Choice.Summary});
        var list=Put(c,new ListBox{ItemsSource=lines,FontSize=13,Background=Paint("#34111620")},21,86,788,367);
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Auto);
        Txt(c,"重名且内容不同的文件会自动编号，任务结束后可查看实际去向。",22,478,13,muted);
        Btn(c,"关闭",692,467,115,40,()=>d.Close(),true);await d.ShowDialog(this);
    }
    async Task Stop(){
        var c=active;
        if(c==null||c.IsCancellationRequested)return;
        if(await Alert("停止本次拷卡？已完成的文件会保留，再次拷贝时会先核对同名文件。",true)&&active==c){
            c.Cancel();Buttons();
        }
    }
    void Frame(int cycle, Action<TimeSpan> next){
        if(!busy||job==null||cycle!=frameCycle)return;
        double t=clock.Elapsed.TotalSeconds,dt=Math.Clamp(t-frameTime,.001,.065);frameTime=t;
        if(WindowState!=WindowState.Minimized)light.Tick(t,(byte)(255*(100-opacity)/100));
        var m=job.UI;
        long copied=Interlocked.Read(ref m.Copied),verified=Interlocked.Read(ref m.Checked),traffic=Interlocked.Read(ref m.Traffic);
        double total=plan.Bytes*(job.Verify?2d:1d);
        double target=endAt>=0?99.99:Math.Min(99.9,(copied+verified)*100/Math.Max(1,total));
        visual=Math.Max(visual,visual+(target-visual)*(1-Math.Exp(-dt/(endAt<0?.096:.035))));
        meter.Value=visual;meter.Seconds=t;meter.Heat=endAt<0?1:Math.Max(0,1-(t-endAt)/.18);meter.InvalidateVisual();
        progress.Text=(Math.Floor(visual*10)/10).ToString("0.0")+"%";
        if(t-lastTime>=.2){
            double instant=(traffic-lastBytes)/(t-lastTime);
            rate=rate==0?instant:rate*.55+instant*.45;
            lastBytes=traffic;lastTime=t;
            phase.Text=active.IsCancellationRequested?"正在取消":m.Stage;filename.Text=m.Current;
            stats[0].Text=Size(copied)+"  /  "+Size(plan.Bytes);stats[1].Text=m.Done+"  /  "+plan.Items.Count;
            titles[2].Text=m.Stage.Contains("校验")?"回读速度":m.Stage.Contains("同名")?"比对速度":"当前速度";
            stats[2].Text=rate>0?Size((long)rate)+"/s":"—";
            stats[3].Text=copied+verified==0?"—":Clock((total-copied-verified)*t/(copied+verified));
        }
        RequestAnimationFrame(next);
    }
    async Task Run(){
        if(plan==null||busy||blocked)return;
        if(plan.NeedCamera){EditCamera();return;}
        active=new CancellationTokenSource();busy=true;
        rate=visual=lastTime=frameTime=0;endAt=-1;lastBytes=0;
        Buttons();Thumb.SetIcons=finder;
        try{
            job=new Transfer(plan,sw[4].IsChecked==true,active.Token);
            clock.Restart();
            int cycle=++frameCycle;
            idlePlate=plate.Background;
            light.SetActive(true);
            light.Tick(0,(byte)(255*(100-opacity)/100));
            plate.Background=light.Back;
            Action<TimeSpan> next=null;
            next=_=>Frame(cycle,next);
            RequestAnimationFrame(next);phase.Text="开始拷卡";
            await Task.Run(()=>job.Run());endAt=clock.Elapsed.TotalSeconds;
            await Task.Delay(190);clock.Stop();
            completed=true;meter.Value=100;progress.Text="100%";
            phase.Text="拷卡完成";filename.Text=job.Verify?"全部文件已通过 SHA-256 校验":"未开启回读校验";
            stats[0].Text=Size(plan.Bytes)+"  /  "+Size(plan.Bytes);stats[1].Text=plan.Items.Count+"  /  "+plan.Items.Count;
            titles[2].Text="全程平均速度";titles[3].Text="总用时";
            long bytes=plan.Items.Where(e=>!e.Identical).Sum(e=>e.Size);
            stats[2].Text=bytes>0?Size((long)(bytes/Math.Max(.001,endAt)))+"/s":"—";stats[3].Text=Clock(endAt);
            summary.Text="新拷 "+(plan.Items.Count-job.Skipped)+" 个   ·   复用 "+job.Skipped+" 个   ·   自动编号 "+job.Renamed+" 个";
            note.Text=(plan.MX>0?"预览配对 "+job.Previews+" / "+plan.MX+"。":"")+(plan.Notices.Count>0?"有提示，请查看清单。":"拷卡记录已保存。");
        }catch(Exception ex){
            EndLights();
            phase.Text=ex is OperationCanceledException?"已取消":"拷贝中断";
            note.Text="已完成的文件保留。请重新扫描后继续。";plan.Existing=Math.Max(plan.Existing,1);
            if(!(ex is OperationCanceledException))await Alert(ex.Message);
        }finally{clock.Stop();EndLights();active.Dispose();active=null;busy=false;Buttons();}
    }
#if SORA_PROOF
    async Task TestUI(){
        int result=0;
        try{
            if(args?.Length!=3)throw new Exception("Use test input, dedicated output and a scenario name.");
            string mode=args[2];
            void Need(bool cond,string error){if(!cond)throw new Exception(error);}
            if(mode=="colors"){
                ready=false;
                input.Text="/Volumes/EOS_DIGITAL/DCIM/100EOSR6/";
                output.Text="/Volumes/Studio/项目素材/第一天/";
                free.Text="可用 630 GB";
                opacity=40;
                summary.Text="1429 照片   ·   0 RAW 视频   ·   0 非 RAW";
                note.Text="将逐文件回读校验。";
                for(int i=0;i<6;i++){
                    theme=i;
                    ColorsNow();
                    byCamera.IsChecked=i%2==1;
                    sw[0].IsChecked=i!=2;
                    sw[2].IsChecked=i!=3;
                    sw[4].IsChecked=i!=5;
                    busy=true;
                    active=new CancellationTokenSource();
                    Buttons();
                    Need(!input.IsEffectivelyEnabled&&!output.IsEffectivelyEnabled&&!byCamera.IsEffectivelyEnabled&&
                        sw.All(s=>!s.IsEffectivelyEnabled)&&go.IsEnabled,"locked controls");
                    idlePlate=plate.Background;
                    light.SetActive(true);light.Tick(.18+i*1.5,153);plate.Background=light.Back;
                    meter.Heat=1;meter.Seconds=.18;meter.Value=7.7;meter.InvalidateVisual();
                    phase.Text="正在拷贝";filename.Text="IMG_0785.JPG";progress.Text="7.7%";
                    stats[0].Text="637 MB  /  8.32 GB";stats[1].Text="106  /  1429";stats[2].Text="154 MB/s";stats[3].Text="01:39";
                    await Task.Delay(260);
                    Snap("theme-"+i);
                    EndLights();busy=false;active.Dispose();active=null;Buttons();
                    Need(input.IsEffectivelyEnabled&&output.IsEffectivelyEnabled&&byCamera.IsEffectivelyEnabled&&
                        sw.All(s=>s.IsEffectivelyEnabled)&&CameraOn==(i%2==1)&&sw[4].IsChecked==(i!=5),"restore state");
                }
                File.WriteAllText("mac-report.txt","All six theme states and control locks OK");
                return;
            }
            async Task WaitScan(){
                await Task.Delay(500);
                for(int i=0;i<500&&waiting;i++)await Task.Delay(50);
                Need(plan!=null&&!waiting,"scan "+summary.Text);
                await Task.Delay(100);
            }
            await WaitScan();
            Need(!CameraOn&&plan.Choice==null&&Plan.Eq(plan.Out,Plan.Clean(output.Text)),"old settings");
            Snap("mac-off");
            byCamera.IsChecked=true;
            await WaitScan();
            Save();
            Need(File.ReadAllLines(settingsPath).Last()=="1","persistence");
            if(mode=="manual"){
                Need(cameraPanel.IsVisible&&plan.NeedCamera&&!apply.IsEnabled,"auto prompt");
                Snap("mac-missing");
                DismissCamera();await Run();
                Need(cameraPanel.IsVisible&&!Directory.Exists(plan.SelectedOut),"block missing");
                dayBox.Text="260231";modelBox.Text="ILCE-7RM5";tailBox.Text="007";ReviewCamera();
                Need(!apply.IsEnabled,"invalid date accepted");
                dayBox.Text="261217";ReviewCamera();
                Need(apply.IsEnabled,"valid date rejected");
                await Task.Delay(160);Snap("mac-manual");await ApplyCamera();
                Need(!cameraPanel.IsVisible&&plan.Choice.Label=="261217-A7R5-007","manual completion");
            }else{
                Need(plan.Choice?.Label=="261217-FX5-700","automatic choice");
                if(mode=="preview"){
                    Need(plan.MX==16,"FX5 scan");
                    ready=false;input.Text="/Volumes/FX5/CARD_01";output.Text="/Volumes/Studio/Footage";
                    plan.Out=Path.Combine(output.Text,plan.Choice.Label);
                    free.Text="可用 429 GB";Buttons();
                    await Task.Delay(300);Snap("mac-main");EditCamera();await Task.Delay(300);Snap("mac-editor");
                    DismissCamera();
                    File.WriteAllText("mac-report.txt","Preview and read-only scan OK, "+plan.Choice.Label+" "+plan.Choice.Summary);
                    return;
                }
                Need(mode=="sample"&&plan.Items.Count==4,"unexpected data");
            }
            Need(Plan.Eq(plan.Out,Path.Combine(Plan.Clean(output.Text),plan.Choice.Label)),"destination");
            var task=Run();
            await Task.Delay(520);Snap("mac-running");await task;
            await Task.Delay(250);Snap("mac-end");
            Need(!light.IsVisible&&plate.Background!=light.Back,"lighting cleanup");
            Need(completed&&job.Verify&&job.UI.Done==plan.Items.Count&&job.UI.Checked==plan.Bytes,"copy and verify");
            if(mode=="sample")Need(job.Previews==1,"preview");
            File.WriteAllText("mac-report.txt",plan.Choice.Label+" "+summary.Text+" "+note.Text+" "+phase.Text);
        }catch(Exception e){result=1;File.WriteAllText("mac-report.txt",e.ToString());}
        finally{ready=false;Environment.Exit(result);}
    }
    void Snap(string name){
        using(var b=new RenderTargetBitmap(new PixelSize(1440,1026),new Vector(144,144))){b.Render(plate);b.Save(name+".png");}
    }
#endif
}
