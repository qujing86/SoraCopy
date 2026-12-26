using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Collections.Generic;
class Check {
    static void Need(bool ok,string msg){if(!ok)throw new Exception(msg);}
    static string Sha(string s){using(var h=SHA256.Create())using(var f=File.OpenRead(s))return BitConverter.ToString(h.ComputeHash(f)).Replace("-","");}
    static void Main(string[] args){
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        string action=args[0],src=args[1],dest=args[2];
        var cts=new CancellationTokenSource();
        var ct=cts.Token;
        bool by=action.StartsWith("cam-");if(by)action=action.Substring(4);
        var plan=Plan.Scan(src,dest,action!="pictures"&&action!="m4only",action!="pictures"&&action!="mxfonly",action!="nophoto"&&!action.EndsWith("only"),action!="pictures"&&!action.EndsWith("only"),ct,by);
        if(by){
            var c=plan.Choice;
            Console.WriteLine("Sample "+c.ReadLabel+"    "+c.Summary+"    "+c.Evidence+"    "+c.Problem+"    "+c.Label);
            if(args.Length==6)plan.SetDestination(args[3],CameraInfo.Short(args[4]),args[5],ct);
            Console.WriteLine("Output "+plan.Out);
        }
        Console.WriteLine(plan.Breakdown+" : "+plan.CameraLabel);
        Console.WriteLine($"{plan.MX} MXF, {plan.Movies} movies, {plan.Items.Count} files, {plan.Bytes} B, {plan.Existing} conflicts");
        if(action=="scan")return;
        if(action=="relink"){var notes=new List<string>();Console.WriteLine("Linked: "+Thumb.Relink(dest,notes,ct));Console.WriteLine(string.Join("\n",notes));return;}
        var tr=new Transfer(plan,action!="fast",ct);
        var clock=Stopwatch.StartNew();
        var t=Task.Run(()=>tr.Run(action=="link"));
        if(action=="cancel"){
            while(!t.IsCompleted&&Interlocked.Read(ref tr.UI.Copied)<1048576)Thread.Sleep(1);
            cts.Cancel();
            try{t.GetAwaiter().GetResult();throw new Exception("Not cancelled");}catch(OperationCanceledException){}
            Need(!Directory.EnumerateFiles(dest,"*.partial",SearchOption.AllDirectories).Any(),"partial residue");
            Console.WriteLine("Cancelled, clean");return;
        }
        t.GetAwaiter().GetResult();
        Console.WriteLine($"{clock.Elapsed.TotalSeconds:F2}s; new {plan.Items.Count-tr.Skipped}, reused {tr.Skipped}, numbered {tr.Renamed}, previews {tr.Previews}.");
        foreach(string n in plan.Notices.Take(8))Console.WriteLine(n);
        Need(tr.UI.Copied==plan.Bytes&&tr.UI.Checked==(tr.Verify?plan.Bytes:0),"meter");
        foreach(var i in plan.Items) {
            Need(new FileInfo(i.Dest).Length==i.Size,"Length");
            if(action!="link"&&action!="real")Need(Sha(i.Dest)==Sha(i.Src),"independent SHA");
        }
        Need(!Directory.EnumerateFiles(dest,"*.partial",SearchOption.AllDirectories).Any(),"temp remains");
        Console.WriteLine("OK");
    }
}
