using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Text.RegularExpressions;

sealed class CameraChoice {
    public string Date="",Model="",Tail="",Summary="",Evidence="",Problem="";
    public readonly Dictionary<string,int> Reads=new Dictionary<string,int>(Plan.CI);
    public bool Mixed,Limited,Manual;
    public string Label=>Date+"-"+Model+"-"+Tail;
    public bool Ready=>IsDate(Date)&&ValidModel(Model)&&ValidTail(Tail);
    public static bool IsDate(string value){
        DateTime day;
        return Regex.IsMatch(value??"",@"^[0-9]{6}$")&&DateTime.TryParseExact("20"+value,"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out day);
    }
    public static bool ValidModel(string v)=>Regex.IsMatch(v??"",@"^[0-9A-Z]{1,30}$");
    public static bool ValidTail(string v)=>Regex.IsMatch(v??"",@"^[0-9A-Z]{3}$");
    public string Validate(string day,string model,string tail){
        if(!IsDate(day))return "请填写有效的拍摄日期，格式为 YYMMDD，例如 261217。";
        if(!ValidModel(model))return "请填写相机型号，只使用英文字母、数字或常用机型写法。";
        if(!ValidTail(tail))return "请填写机身序列号的最后三位，保留开头的 0。";
        return null;
    }
    public string ReadLabel=>string.Join("  /  ",Reads.Where(x=>x.Value!=0).Select(x=>x.Key+" "+x.Value));
    public void Count(string s){int n;Reads.TryGetValue(s,out n);if(n>=20)throw new InvalidOperationException("抽样超过上限。");Reads[s]=n+1;}
    public IEnumerable<string> Sample(IEnumerable<string> f,string type,CancellationToken token){
        var ordered=f.Select(x=>{token.ThrowIfCancellationRequested();return new FileInfo(x);}).OrderBy(x=>x.LastWriteTimeUtc).ThenBy(x=>x.FullName,Plan.CI).Take(21).ToList();
        if(ordered.Count>20)Limited=true;
        foreach(var file in ordered.Take(20)){
            token.ThrowIfCancellationRequested();Count(type);yield return file.FullName;
        }
    }
    static string Base(string file)=>Path.Combine(Path.GetDirectoryName(file),Path.GetFileNameWithoutExtension(file));
    public static CameraChoice Identify(List<string> all,List<Entry> entries,CancellationToken ct){
        var a=new CameraChoice();
        var votes=new List<CameraInfo>();
        var videos=new Dictionary<string,List<string>>(Plan.CI);
        var xml=new List<string>();var jpg=new List<string>();var raws=new List<string>();
        var selected=new HashSet<string>(entries.Where(e=>e.Type==Kind.Jpeg).Select(e=>e.Src),Plan.CI);
        foreach(string f in all){
            ct.ThrowIfCancellationRequested();
            string ext=Path.GetExtension(f),dir=Path.GetDirectoryName(f);
            if(Cards.IsMovieExt(ext)||Cards.IsRawMovie(ext)){
                List<string> l;
                if(!videos.TryGetValue(Base(f),out l))videos.Add(Base(f),l=new List<string>());
                l.Add(f);
            }else if(Cards.IsJpeg(ext)){
                if(selected.Contains(f)||(!Regex.IsMatch(dir,@"(?i)(?:^|[\\/])(?:thmbnl|thm|thumbs|thumbnails?|preview|sub|private|proxy|m4root|contents|clips\d{3}|canonmsc)(?:[\\/]|$)")&&Regex.IsMatch(dir,@"(?i)(?:^|[\\/])DCIM(?:[\\/]|$)")))jpg.Add(f);
            }else if(Cards.IsRawStill(ext))raws.Add(f);
            else if(Plan.Eq(ext,".xml")&&!Plan.Eq(Path.GetFileName(f),"MEDIAPRO.xml"))xml.Add(f);
        }
        var xmlFor=new Dictionary<string,string>(Plan.CI);
        var candidate=new Dictionary<string,string>(Plan.CI);
        var xmlDirectory=new Dictionary<string,List<string>>(Plan.CI);
        foreach(string v in videos.Keys){
            var parent=Path.GetDirectoryName(v);
            List<string> list;if(!xmlDirectory.TryGetValue(parent,out list))xmlDirectory.Add(parent,list=new List<string>());
            list.Add(v);
        }
        foreach(string f in xml.OrderBy(s=>s,Plan.CI)){
            string key=Base(f);
            string simple=Regex.Replace(key,@"(?i)(?:M|T)\d\d$","");
            var keys=new[]{key,simple}.ToList();
            var dir=Path.GetDirectoryName(f);
            if(Plan.Eq(Path.GetFileName(dir),"XML")){
                string parent=Path.GetDirectoryName(dir);
                if(parent!=null){keys.Add(Path.Combine(parent,Path.GetFileName(key)));keys.Add(Path.Combine(parent,Path.GetFileName(simple)));}
            }
            var match=keys.FirstOrDefault(v=>videos.ContainsKey(v));
            if(match==null){
                if(xmlDirectory.ContainsKey(dir)&&!Regex.IsMatch(Path.GetFileName(f),@"(?i)^(?:index|status|profile|playlist|mediapro|discmeta)\."))candidate[f]=null;
                continue;
            }
            if(!xmlFor.ContainsKey(match)||f.EndsWith("M01.xml",StringComparison.OrdinalIgnoreCase))xmlFor[match]=f;
        }
        foreach(var kv in xmlFor)candidate[kv.Value]=kv.Key;
        var seen=new HashSet<string>(Plan.CI);
        var fallback=new Dictionary<string,List<string>>(Plan.CI);
        var sourceFor=new Dictionary<string,CameraInfo>(Plan.CI);
        foreach(var f in a.Sample(candidate.Keys,"XML",ct)){
            CameraInfo info=Metadata.FromXml(f)??new CameraInfo();
            if(candidate[f]!=null){
                string v=candidate[f];seen.Add(v);
                if(!info.Complete)sourceFor[videos[v][0]]=info;
            }
            votes.Add(info);
        }
        foreach(var kv in videos){
            ct.ThrowIfCancellationRequested();
            if(xmlFor.ContainsKey(kv.Key)&&!seen.Contains(kv.Key))continue;
            foreach(string f in kv.Value){
                if(seen.Contains(kv.Key)&&!sourceFor.ContainsKey(f))continue;
                string ext=Path.GetExtension(f).TrimStart('.').ToUpperInvariant();
                List<string> values;if(!fallback.TryGetValue(ext,out values))fallback[ext]=values=new List<string>();
                values.Add(f);
            }
        }
        foreach(var group in fallback)foreach(string path in a.Sample(group.Value,group.Key,ct)){
            var embedded=Metadata.Video(path);
            CameraInfo prior;
            if(sourceFor.TryGetValue(path,out prior))prior.Fill(embedded);else votes.Add(embedded);
        }
        var jpgBases=new HashSet<string>(jpg.Select(Base),Plan.CI);
        var partial=new Dictionary<string,CameraInfo>(Plan.CI);
        foreach(string f in a.Sample(jpg,"JPG",ct)){
            CameraInfo info=Metadata.Photo(f,true)??new CameraInfo();
            votes.Add(info);
            if(!info.Complete)partial[Base(f)]=info;
        }
        foreach(var group in raws.Where(f=>!jpgBases.Contains(Base(f))||partial.ContainsKey(Base(f))).GroupBy(f=>Path.GetExtension(f).TrimStart('.').ToUpperInvariant())){
            foreach(string path in a.Sample(group,group.Key,ct)){
                var raw=Metadata.Photo(path,false);
                if(raw==null)continue;
                CameraInfo j;
                if(partial.TryGetValue(Base(path),out j))j.Fill(raw);else votes.Add(raw);
            }
        }
        a.Resolve(votes);
        return a;
    }
    public void Resolve(List<CameraInfo> votes){
        var day=votes.Where(x=>x.Date.HasValue).Select(x=>x.Date).Min();
        if(day.HasValue)Date=day.Value.ToString("yyMMdd",CultureInfo.InvariantCulture);
        var models=votes.Where(x=>x.Model!="").GroupBy(x=>x.Model,Plan.CI)
          .Select(g=>new{Model=g.Key,N=g.Count(),Xml=g.Count(z=>z.Priority>=4),List=g.ToList()})
          .OrderByDescending(x=>x.N).ThenByDescending(x=>x.Xml).ThenBy(x=>x.Model).ToList();
        bool tie=models.Count>1&&models[0].N==models[1].N&&models[0].Xml==models[1].Xml;
        Mixed=models.Count>1;
        Summary=string.Join("  /  ",models.Take(6).Select(x=>x.Model+" × "+x.N))+(models.Count>6?" …":"");
        if(models.Count>0&&!tie){
            Model=models[0].Model;
            var numbers=models[0].List.Where(x=>x.Serial!="").GroupBy(x=>x.Serial.TrimStart('0'),Plan.CI)
                .Select(g=>new{Value=g.First().Serial,N=g.Count(),Xml=g.Count(z=>z.Priority>=4)})
                .OrderByDescending(x=>x.N).ThenByDescending(x=>x.Xml).ToList();
            if(numbers.Count>1)Mixed=true;
            if(numbers.Count>1&&numbers[0].N==numbers[1].N&&numbers[0].Xml==numbers[1].Xml)Problem="同型号有多台机身且票数相同，请确认尾号。";
            else if(numbers.Count>0){
                string serial=numbers[0].Value;Tail=serial.Substring(serial.Length-3);
                if(numbers.Count>1)Summary+="    机身 "+string.Join("  /  ",numbers.Take(4).Select(n=>"…"+n.Value.Substring(n.Value.Length-3)+" × "+n.N));
            }
        }else if(tie)Problem="机型票数与 XML 票数相同，请选择本次使用的型号和尾号。";
        if(Problem==""&&!Ready)Problem="未读到"+string.Join("、",new[]{Date==""?"拍摄日期":null,Model==""?"相机型号":null,Tail==""?"机身尾号":null}.Where(s=>s!=null))+"，请手动补填。";
        Evidence=string.Join("、",votes.Select(x=>x.Source).Where(x=>x!="").Distinct());
        if(Summary=="")Summary="样本中没有可用的相机型号";
    }
}
sealed partial class Plan {
    public string SelectedOut;
    public CameraChoice Choice;
    public bool NeedCamera=>Choice!=null&&!Choice.Ready;
    public void SetDestination(string day,string model,string suffix,CancellationToken ct,bool manual=true){
        string target=SelectedOut;
        if(Choice!=null){
            string error=Choice.Validate(day,model,suffix);if(error!=null)throw new IOException(error);
            target=Path.Combine(SelectedOut,day+"-"+model+"-"+suffix);
            if(!Eq(Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(target)),Path.TrimEndingDirectorySeparator(SelectedOut)))throw new IOException("无效的相机目录名。");
        }
        if(In(Root,target)||In(target,Root))throw new IOException("输入与输出目录不能相同或相互包含。");
        CheckDir(target);
        int existing=0;
        var taken=new HashSet<string>(CI);
        foreach(var item in Items){
            ct.ThrowIfCancellationRequested();
            string dest=Path.Combine(target,item.Rel);
            if(!taken.Add(dest)||File.Exists(dest)||Directory.Exists(dest))existing++;
        }
        foreach(string sub in Items.Select(x=>x.Sub).Distinct())CheckDir(Path.Combine(target,sub));
        if(Choice!=null){
            Choice.Date=day;Choice.Model=model;Choice.Tail=suffix;Choice.Manual=manual;
        }
        Out=target;Existing=existing;
    }
    public void Configure(bool enabled,List<string> files,CancellationToken ct){
        SelectedOut=Out;
        foreach(var item in Items)Bytes=checked(Bytes+item.Size);
        if(enabled){
            Choice=CameraChoice.Identify(files,Items,ct);
            if(Choice.Model!="")Cameras.Add(Choice.Model);
            if(NeedCamera)return;
        }
        SetDestination(Choice?.Date,Choice?.Model,Choice?.Tail,ct,false);
    }
}
