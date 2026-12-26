using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Automation;
using H=Avalonia.Layout.HorizontalAlignment;
using V=Avalonia.Layout.VerticalAlignment;

partial class Desk {
    readonly ToggleSwitch byCamera=new ToggleSwitch{IsChecked=false,OnContent="",OffContent="",Padding=new Thickness(0),MinWidth=0};
    readonly Border cameraPanel=new Border{IsVisible=false,Background=Paint("#B0060B12"),CornerRadius=new CornerRadius(16)};
    readonly Border cameraPlate=new Border{CornerRadius=new CornerRadius(13),BorderThickness=new Thickness(1)};
    readonly TextBox dayBox=new TextBox(), modelBox=new TextBox(), tailBox=new TextBox();
    TextBlock archivePath,reason,sampled,counts,preview;
    Button edit,apply,back;
    long available=-1;
    bool CameraOn=>byCamera.IsChecked==true;
    bool applying;

    void ShowPlan(){
        var p=plan;
        phase.Text=p.NeedCamera?"请补填相机信息":"准备就绪";
        summary.Text=p.Summary;ToolTip.SetTip(summary,p.CameraLabel);
        string msg=p.NeedCamera?p.Choice.Problem:
            (p.Choice?.Mixed==true&&!p.Choice.Manual?"混合机型或机身，已按占比选择。":"")+
            (p.Choice?.Limited==true?"日期按抽样确定。":"")+
            (p.Existing>0?p.Existing+" 个同名项将先比对。":"")+
            (p.Notices.Count>0?"请查看清单提示。":"")+
            (available>=0&&available<p.Bytes?"空间小于素材总量。":sw[4].IsChecked==true?"将逐文件回读校验。":"未启用回读校验。");
        note.Text=msg;ToolTip.SetTip(note,msg);
        stats[0].Text="0 B  /  "+Size(p.Bytes);stats[1].Text="0  /  "+p.Items.Count;
        free.Text=available<0?"":"可用 "+Size(available);
    }
    void DrawCameraSwitch(Canvas p){
        var c=new Canvas();cameraPlate.Child=c;cameraPlate.BorderBrush=accent;
        Put(p,cameraPlate,23,211,507,60);
        Put(c,new Avalonia.Controls.Shapes.Path{
            Stroke=accent,StrokeThickness=1.6,
            Data=StreamGeometry.Parse("M1,6 L5,6 L7,3 L15,3 L17,6 L21,6 L21,20 L1,20 Z M15,13 A4,4 0 1 1 7,13 A4,4 0 1 1 15,13 Z")
        },13,17,24,24);
        var caption=Txt(c,"按相机编号归档",45,17,16,paper,true);
        caption.PointerPressed+=(s,e)=>{if(!busy&&!blocked)byCamera.IsChecked=!CameraOn;};
        caption.Cursor=byCamera.Cursor=new Cursor(StandardCursorType.Hand);
        AutomationProperties.SetName(byCamera,"按相机编号归档");
        Put(c,byCamera,184,11,58,36);
        byCamera.IsCheckedChanged+=(s,e)=>Changed();
        Put(c,new Border{Background=Paint("#2DFFFFFF")},241,14,1,30);
        archivePath=Txt(c,"",258,18,14,accent,true,189);
        edit=Btn(c,"编辑",449,12,46,34,EditCamera);
        edit.Foreground=accent;edit.FontSize=13;edit.CornerRadius=new CornerRadius(8);
        archivePath.PointerPressed+=(s,e)=>{if(edit.IsEnabled)EditCamera();};
        ToolTip.SetTip(byCamera,"在输出路径下增加一层「YYMMDD-机型简称-机身尾号」。");
    }
    void RefreshCamera(){
        var a=plan?.Choice;var col=accent.Color;
        cameraPlate.Background=new SolidColorBrush(Color.FromArgb((byte)(CameraOn?35:11),col.R,col.G,col.B));
        archivePath.Text=!CameraOn?"关闭  ·  不增加相机目录":waiting?"正在识别相机…":
            a==null?"日期 - 机型 - 尾号":a.Ready?a.Label:"需要补填相机信息";
        archivePath.Foreground=!CameraOn?muted:a!=null&&!a.Ready?Brushes.PeachPuff:accent;
        archivePath.FontWeight=CameraOn?FontWeight.SemiBold:FontWeight.Normal;
        edit.IsVisible=CameraOn&&a!=null&&!completed&&!busy;
        edit.IsEnabled=edit.IsVisible&&!blocked&&!waiting;
        archivePath.Width=edit.IsVisible?187:237;
        archivePath.Cursor=edit.IsEnabled?new Cursor(StandardCursorType.Hand):null;
        ToolTip.SetTip(archivePath,a==null?null:(a.Ready?plan.Out+"\n":"")+a.ReadLabel+"\n"+a.Summary);
    }
    void DrawCameraEditor(){
        var panel=new Canvas();
        cameraPanel.Child=new Border{Width=682,Height=466,HorizontalAlignment=H.Center,VerticalAlignment=V.Center,
            Background=Paint("#192231"),BorderBrush=Paint("#42FFFFFF"),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(20),Child=panel};
        Put(root,cameraPanel,0,0,960,684);
        Txt(panel,"按相机编号归档",32,25,22,paper,true);
        back=Btn(panel,"返回",582,24,67,33,DismissCamera);
        reason=Txt(panel,"",33,72,14,accent,false,610);reason.TextWrapping=TextWrapping.Wrap;
        sampled=Txt(panel,"",33,118,13,muted,false,610);
        counts=Txt(panel,"",33,143,14,paper,true,612);
        void Field(TextBox t,string caption,string hint,int x,int width,int len){
            Txt(panel,caption,x,193,14,paper,true);
            AutomationProperties.SetName(t,caption);
            Put(panel,t,x,221,width,49);t.Watermark=hint;t.MaxLength=len;
            t.Background=Paint("#4A09101D");t.CornerRadius=new CornerRadius(10);
            t.Padding=new Thickness(13,0);t.VerticalContentAlignment=V.Center;t.FontSize=16;
            t.TextChanged+=(s,e)=>ReviewCamera();
        }
        Field(dayBox,"拍摄日期   YYMMDD","261217",33,171,6);
        Field(modelBox,"相机型号或简称","FX5",221,240,100);
        Field(tailBox,"机身序列号后三位","007",478,169,3);
        Txt(panel,"按相机记录的当地拍摄日归档，跨天素材放在同一目录。",33,284,13,muted);
        Put(panel,new Border{Background=Paint("#500C1322"),CornerRadius=new CornerRadius(12)},33,320,614,54);
        preview=Txt(panel,"",47,336,15,accent,true,587);
        Txt(panel,"仅应用于本次扫描，不修改原始素材。",33,409,13,muted);
        apply=Btn(panel,"确认目录",499,395,148,45,()=>_=ApplyCamera(),true);
        cameraPanel.KeyDown+=async(s,e)=>{
            if(e.Key==Key.Escape){e.Handled=true;DismissCamera();}
            else if(e.Key==Key.Enter&&apply.IsEnabled&&e.Source is TextBox){e.Handled=true;await ApplyCamera();}
        };
    }
    void EditCamera(){
        var a=plan?.Choice;
        if(a==null||busy||waiting||blocked||completed)return;
        blocked=true;Buttons();
        reason.Text=!a.Ready?a.Problem:a.Mixed?"检测到多种机型或多台机身。所有素材归入同一目录，请核对机型和尾号。":
            "本次只创建一个相机目录。日期取样本中最早的拍摄日，型号和尾号可手动修改。";
        sampled.Text="抽样    "+(a.ReadLabel==""?"无可用记录":a.ReadLabel)+"    ·    "+(a.Evidence==""?"请手动补填":a.Evidence);
        counts.Text=a.Summary;
        ToolTip.SetTip(counts,a.Summary);ToolTip.SetTip(sampled,sampled.Text);
        dayBox.Text=a.Date;modelBox.Text=a.Model;tailBox.Text=a.Tail;
        cameraPanel.IsVisible=true;ReviewCamera();
        var focus=a.Date==""?dayBox:a.Model==""?modelBox:a.Tail==""?tailBox:modelBox;
        focus.Focus();focus.SelectAll();
    }
    void DismissCamera(){
        if(applying||!cameraPanel.IsVisible)return;
        cameraPanel.IsVisible=false;blocked=false;Buttons();go.Focus();
    }
    (string day,string model,string tail) Fields(){
        string m=(modelBox.Text??"").Trim();
        return ((dayBox.Text??"").Trim(),
            Regex.IsMatch(m,@"^[a-zA-Z0-9Αα_\- Ⅰ-Ⅹⅰ-ⅹ]+$")?CameraInfo.Short(m):"",
            (tailBox.Text??"").Trim().ToUpperInvariant());
    }
    void ReviewCamera(){
        if(!cameraPanel.IsVisible||plan?.Choice==null||applying)return;
        var (d,m,s)=Fields();string error=plan.Choice.Validate(d,m,s);
        var label=d+"-"+m+"-"+s;
        preview.Text=error??"目录预览     "+label;
        preview.Foreground=error==null?accent:Brushes.PeachPuff;
        ToolTip.SetTip(preview,error??Path.Combine(plan.SelectedOut,label));
        apply.IsEnabled=error==null;
    }
    async Task ApplyCamera(){
        if(plan?.Choice==null||applying||!cameraPanel.IsVisible)return;
        var (d,m,s)=Fields();
        if(plan.Choice.Validate(d,m,s)!=null){ReviewCamera();return;}
        bool ok=false;
        try{
            applying=true;cameraPanel.IsEnabled=false;
            var p=plan;
            await Task.Run(()=>p.SetDestination(d,m,s,CancellationToken.None));
            ShowPlan();ok=true;
        }catch(Exception ex){await Alert(ex.Message);}
        finally{applying=false;cameraPanel.IsEnabled=true;}
        if(ok)DismissCamera();
    }
}
