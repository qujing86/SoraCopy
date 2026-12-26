using System;
using System.Windows;
using System.Windows.Media;
sealed class Fuse : FrameworkElement {
    public double Seconds,Head,Heat;
    readonly RadialGradientBrush halo=new RadialGradientBrush();
    readonly SolidColorBrush[] ember=new SolidColorBrush[40];
    readonly Pen[] wisps=new Pen[40];
    public Fuse(){
        halo.GradientStops.Add(new GradientStop(Color.FromArgb(245,255,251,210),0));
        halo.GradientStops.Add(new GradientStop(Color.FromArgb(149,255,187,81),.23));
        halo.GradientStops.Add(new GradientStop(Color.FromArgb(54,255,102,64),.60));
        halo.GradientStops.Add(new GradientStop(Colors.Transparent,1));halo.Freeze();
        for(int j=0;j<40;j++){
            double x=j/39d;
            ember[j]=new SolidColorBrush(Color.FromArgb((byte)(248*x),(byte)255,(byte)(108+x*143),(byte)(38+x*x*178)));
            ember[j].Freeze();wisps[j]=new Pen(ember[j],.58+1.02*x){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            wisps[j].Freeze();
        }
        IsHitTestVisible=false;
    }
    public void Set(double x,double t,double heat){Head=x;Seconds=t;Heat=heat;InvalidateVisual();}
    protected override void OnRender(DrawingContext g){
        if(Heat<=0||Head<1)return;
        g.PushOpacity(Heat);
        var pt=new Point(Head,30);
        double r=17+2*Math.Sin(Seconds*23)+1.3*Math.Sin(Seconds*37);
        g.DrawEllipse(halo,null,pt,r*1.4,r);
        g.DrawEllipse(Brushes.FloralWhite,null,pt,4.2,4.2);
        for(int i=1;i<=36;i++){
            double age=(Seconds*(1.65+.23*(i%9))+i*.61803398875)%1;
            double dx=Math.Cos(i*2.42)*(16+i%6*4)-11;
            double dy=Math.Sin(i*2.42)*(9+i%8*2.5)-4;
            double x=Head+dx*age,y=30+dy*age+8*age*age;
            double line=.08+.09*(1-age);
            int n=(int)(39*Math.Pow(1-age,.85));
            g.DrawLine(wisps[n],new Point(x,y),new Point(x+dx*line,y+(dy+16*age)*line));
            if(i%4==1)g.DrawEllipse(ember[n],null,new Point(x,y),1.1,1.1);
        }
        g.Pop();
    }
}
