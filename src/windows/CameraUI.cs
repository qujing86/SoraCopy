using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Text.RegularExpressions;

partial class Sora {
    bool CameraOn=>C("ByCamera").IsChecked==true;
    Border CameraDialog=>Find<Border>("CameraDialog");
    TextBox DateBox=>Find<TextBox>("CameraDate");
    TextBox ModelBox=>Find<TextBox>("CameraModel");
    TextBox TailBox=>Find<TextBox>("CameraTail");
    long cachedFree=-1;
    void InitCamera(){
        B("CameraEdit").Click+=(s,e)=>EditCamera();
        C("ByCamera").Click+=(s,e)=>Change();
        B("CameraBack").Click+=(s,e)=>Hide();
        B("CameraApply").Click+=async(s,e)=>await ApplyCamera();
        foreach(var box in new[]{DateBox,ModelBox,TailBox}){
            box.TextChanged+=(s,e)=>ReviewCamera();
            box.PreviewKeyDown+=async(s,e)=>{
                if(e.Key==System.Windows.Input.Key.Enter&&B("CameraApply").IsEnabled){e.Handled=true;await ApplyCamera();}
            };
        }
    }
    void CameraState(){
        var a=plan?.Choice;
        var accent=(SolidColorBrush)w.Resources["Accent"];
        var color=accent.Color;color.A=(byte)(CameraOn?37:12);
        var plate=Find<Border>("CameraPlate");
        plate.Background=new SolidColorBrush(color);
        var status=Text("CameraPath");
        var edit=B("CameraEdit");
        bool show=CameraOn&&a!=null;
        edit.IsEnabled=show&&!scanning&&!running&&!ended&&!finishing;
        edit.Opacity=1;
        status.Foreground=!CameraOn?(Brush)w.Resources["Muted"]:a!=null&&!a.Ready?Brushes.PeachPuff:accent;
        status.FontWeight=CameraOn?FontWeights.SemiBold:FontWeights.Normal;
        status.Text=!CameraOn?"关闭   ·   不增加相机目录":scanning?"正在识别相机…":a==null?"日期 - 机型 - 尾号":!a.Ready?"需要补填相机信息":a.Label;
        status.ToolTip=show?(a.Ready?plan.Out+"\n":"")+a.ReadLabel+"\n"+a.Summary:null;
        edit.ToolTip=status.ToolTip;
        ToolTipService.SetShowOnDisabled(edit,true);
        Text("CameraPen").Visibility=edit.IsEnabled?Visibility.Visible:Visibility.Collapsed;
    }
    void EditCamera(){
        var a=plan?.Choice;if(a==null||running||finishing||ended||scanning)return;
        Find<Border>("Prefs").Visibility=Find<Border>("Review").Visibility=Visibility.Collapsed;
        overlay.Visibility=CameraDialog.Visibility=Visibility.Visible;
        string message=!a.Ready?a.Problem:a.Mixed?"检测到多种机型或多台机身。所有素材将归入占比最高的机型目录，日期取样本中最早的拍摄日。":
            "本次只创建一个相机目录。日期取样本中最早的拍摄日，型号和尾号可手动修改。";
        Text("WhyCamera").Text=message;
        Text("SampleInfo").Text="抽样    "+(a.ReadLabel==""?"无可用记录":a.ReadLabel)+"     ·     "+(a.Evidence==""?"需要手动填写":a.Evidence);
        Text("SampleInfo").ToolTip=Text("SampleInfo").Text;
        Text("SampleCount").Text=a.Summary;
        Text("SampleCount").ToolTip=a.Summary;
        DateBox.Text=a.Date;ModelBox.Text=a.Model;TailBox.Text=a.Tail;
        ReviewCamera();
        TextBox select=a.Date==""?DateBox:a.Model==""?ModelBox:a.Tail==""?TailBox:ModelBox;
        select.Focus();select.SelectAll();
    }
    string ProposedModel(){
        string v=ModelBox.Text.Trim();
        if(!Regex.IsMatch(v,@"^[a-zA-Z0-9Αα_\- Ⅰ-Ⅹⅰ-ⅹ]+$"))return "";
        return CameraInfo.Short(v);
    }
    void ReviewCamera(){
        if(CameraDialog.Visibility!=Visibility.Visible||plan?.Choice==null)return;
        string d=DateBox.Text.Trim(),m=ProposedModel(),s=TailBox.Text.Trim().ToUpperInvariant();
        var error=plan.Choice.Validate(d,m,s);
        var label=Text("CameraPreview");
        label.Foreground=error==null?(Brush)w.Resources["Accent"]:Brushes.PeachPuff;
        string name=d+"-"+m+"-"+s;
        label.Text=error??("目录预览     "+name);
        label.ToolTip=error??Path.Combine(plan.SelectedOut,name);
        B("CameraApply").IsEnabled=error==null&&!finishing;
    }
    async Task ApplyCamera(){
        if(finishing||running||ended||plan?.Choice==null||CameraDialog.Visibility!=Visibility.Visible)return;
        string d=DateBox.Text.Trim(),m=ProposedModel(),s=TailBox.Text.Trim().ToUpperInvariant();
        if(plan.Choice.Validate(d,m,s)!=null){ReviewCamera();return;}
        var original=plan;
        bool success=false;
        try{
            finishing=true;CameraDialog.IsEnabled=false;
            await Task.Run(()=>original.SetDestination(d,m,s,CancellationToken.None));
            success=true;
        }catch(Exception ex){Error(ex);}
        finally{finishing=false;CameraDialog.IsEnabled=true;}
        if(success&&original==plan){Hide();ShowPlan(cachedFree);Buttons();B("Go").Focus();}
    }
}
