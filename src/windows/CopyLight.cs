using System;
#if SORA_MAC
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using VisualBase=Avalonia.Controls.Control;
#else
using System.Windows;
using System.Windows.Media;
using VisualBase=System.Windows.FrameworkElement;
#endif

// Shared artwork in the same 960 x 684 coordinate system as the progress bar.
sealed class CopyLight : VisualBase {
    const double W=960,H=684,Inset=2.2,Corner=17;
    const double X=W/2-Inset,Y=H/2-Inset,R=Corner-Inset;
    const double Perimeter=4*(X+Y);
    const double Period=Perimeter/2;
    readonly LinearGradientBrush[] ribbons=new LinearGradientBrush[4];
    readonly StreamGeometry[] paths=new StreamGeometry[4];
    readonly Pen[,] strokes=new Pen[4,10];
    readonly double[] widths={40,32,26,21,17,13,10,7.6,5.6,3.6};
    readonly double[] alphas={.009,.012,.016,.021,.028,.041,.058,.085,.155,1};
    readonly double[] angles={0,58,115,180,251};
    readonly double[] intensities={38,29,20,27,37};
    readonly double[] offsets={0,.26,.51,.74,1};
    readonly double[] starts={0,2*X,2*(X+Y),4*X+2*Y};
    public readonly LinearGradientBrush Back=new LinearGradientBrush();
    double last=-1;
    public CopyLight(){
        Width=W;Height=H;IsHitTestVisible=false;
#if SORA_MAC
        Back.StartPoint=new RelativePoint(0,.08,RelativeUnit.Relative);
        Back.EndPoint=new RelativePoint(1,.92,RelativeUnit.Relative);
#else
        SnapsToDevicePixels=false;
        Back.StartPoint=new Point(0,.08);Back.EndPoint=new Point(1,.92);
#endif
        for(int i=0;i<angles.Length;i++)Back.GradientStops.Add(new GradientStop(Colors.Black,offsets[i]));
        for(int side=0;side<4;side++){
            paths[side]=Edge(side);
            var b=ribbons[side]=new LinearGradientBrush();
#if !SORA_MAC
            b.MappingMode=BrushMappingMode.Absolute;
#endif
            b.SpreadMethod=GradientSpreadMethod.Repeat;
            // Two repeating spectra, each with a narrow moving highlight and a softer tail.
            Stop(b,0,255,238,250); Stop(b,.016,255,105,146); Stop(b,.11,255,86,112);
            Stop(b,.205,255,166,68); Stop(b,.27,255,231,100); Stop(b,.37,82,254,153);
            Stop(b,.46,55,251,223); Stop(b,.50,186,255,255); Stop(b,.522,65,214,255);
            Stop(b,.64,78,134,255); Stop(b,.745,156,98,255); Stop(b,.865,246,87,250);
            Stop(b,.952,255,114,183); Stop(b,.99,255,174,209); Stop(b,1,255,238,250);
            for(int layer=0;layer<widths.Length;layer++)strokes[side,layer]=new Pen(b,widths[layer]);
        }
        SetActive(false);
    }
    static void Stop(LinearGradientBrush b,double offset,byte r,byte g,byte blue){
        b.GradientStops.Add(new GradientStop(Color.FromRgb(r,g,blue),offset));
    }
    // Project a local edge coordinate clockwise. Each pair meets at a corner bisector.
    static Point Map(int side,double u,double v){
        switch(side){
            case 0:return new Point(Inset+u,Inset+v);
            case 1:return new Point(W-Inset-v,Inset+u);
            case 2:return new Point(W-Inset-u,H-Inset-v);
            default:return new Point(Inset+v,H-Inset-u);
        }
    }
    static StreamGeometry Edge(int side){
        var path=new StreamGeometry();
        double length=side%2==0?2*X:2*Y;
        // Very slight overlap prevents a one-pixel crack at fractional UI zoom.
        double q=Math.PI/4-.033,a=R*(1-Math.Cos(q)),b=R*(1-Math.Sin(q));
        using(var c=path.Open()){
            var size=new Size(R,R);
#if SORA_MAC
            c.BeginFigure(Map(side,a,b),false);
            c.ArcTo(Map(side,R,0),size,0,false,SweepDirection.Clockwise);
            c.LineTo(Map(side,length-R,0));
            c.ArcTo(Map(side,length-a,b),size,0,false,SweepDirection.Clockwise);
            c.EndFigure(false);
#else
            c.BeginFigure(Map(side,a,b),false,false);
            c.ArcTo(Map(side,R,0),size,0,false,SweepDirection.Clockwise,true,true);
            c.LineTo(Map(side,length-R,0),true,true);
            c.ArcTo(Map(side,length-a,b),size,0,false,SweepDirection.Clockwise,true,true);
#endif
        }
#if !SORA_MAC
        path.Freeze();
#endif
        return path;
    }
    // HSI: the sum of the three hue components stays at 3I. Add a dark navy floor.
    static Color Shade(double degrees,double intensity,byte alpha){
        double h=degrees%360;
        int sector=(int)(h/120);
        double theta=(h-120*sector)*Math.PI/180;
        const double sat=.8;
        double low=intensity*(1-sat);
        double first=intensity*(1+sat*Math.Cos(theta)/Math.Cos(Math.PI/3-theta));
        double next=3*intensity-low-first;
        double r=sector==0?first:sector==1?low:next;
        double g=sector==0?next:sector==1?first:low;
        double b=sector==0?low:sector==1?next:first;
        return Color.FromArgb(alpha,(byte)Math.Round(7+r),(byte)Math.Round(10+g),(byte)Math.Round(20+b));
    }
    public void SetActive(bool on){
        last=-1;
#if SORA_MAC
        IsVisible=on;
#else
        Visibility=on?Visibility.Visible:Visibility.Collapsed;
#endif
    }
    public void Tick(double seconds,byte alpha=255){
        if(last>=0&&seconds>=last&&seconds-last<.009)return;
        last=seconds;
        double hue=166+(seconds%9)*40;
        for(int i=0;i<angles.Length;i++)Back.GradientStops[i].Color=Shade(hue+angles[i],intensities[i],alpha);
        double shift=Perimeter*((seconds%4.5)/4.5+.06);
        for(int i=0;i<4;i++){
            double u=(shift-starts[i])%Period;
            Point a=Map(i,u,0),b=Map(i,u+Period,0);
#if SORA_MAC
            ribbons[i].StartPoint=new RelativePoint(a,RelativeUnit.Absolute);
            ribbons[i].EndPoint=new RelativePoint(b,RelativeUnit.Absolute);
#else
            ribbons[i].StartPoint=a;ribbons[i].EndPoint=b;
#endif
        }
#if SORA_MAC
        InvalidateVisual();
#endif
    }
#if SORA_MAC
    public override void Render(DrawingContext g){
        using(g.PushClip(new RoundedRect(new Rect(0,0,W,H),Corner))){
            for(int layer=0;layer<widths.Length;layer++)
                using(g.PushOpacity(alphas[layer]))DrawLayer(g,layer);
        }
    }
#else
    readonly RectangleGeometry bounds=new RectangleGeometry(new Rect(0,0,W,H),Corner,Corner);
    protected override void OnRender(DrawingContext g){
        g.PushClip(bounds);
        for(int layer=0;layer<widths.Length;layer++){
            g.PushOpacity(alphas[layer]);DrawLayer(g,layer);g.Pop();
        }
        g.Pop();
    }
#endif
    void DrawLayer(DrawingContext g,int layer){
        for(int i=0;i<4;i++)g.DrawGeometry(null,strokes[i,layer],paths[i]);
    }
}
