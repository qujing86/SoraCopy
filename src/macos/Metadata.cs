using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Globalization;
using System.Collections.Generic;

sealed class CameraInfo {
    public string Model="",Serial="",Source="";
    public DateTime? Date;
    public int Priority;
    public bool Complete=>Model!=""&&Serial!=""&&Date.HasValue;
    public static string SerialText(string text){
        string s=(text??"").Trim().Trim('\0').Trim().ToUpperInvariant();
        if(s.Length>48 || !Regex.IsMatch(s,@"^[A-Z0-9][A-Z0-9\- ]*[A-Z0-9]{2}$")||
           Regex.IsMatch(s,@"^(?:0+|X+|UNKNOWN|UNDEFINED|NONE|NULL|NOT SET|NOT AVAILABLE|NO SERIAL NUMBER)$"))return "";
        return s;
    }
    public static string Short(string value){
        string s=(value??"").Normalize(NormalizationForm.FormKC).Trim().ToUpperInvariant().Replace("Α","A");
        if(s.Length>100||s.Length==0)return "";
        s=Regex.Replace(s,@"\s+(?:VER(?:SION)?\.?|V)\s*\d+(?:\.\d+)+.*$","");
        s=Regex.Replace(s,@"^(?:SONY(?: CORPORATION)?|CANON(?: INC\.?)?|NIKON(?: CORPORATION)?)[\s_-]*","");
        s=Regex.Replace(s,@"^(?:DIGITAL CAMERA |CINEMA EOS |EOS[\s-]*|ALPHA\s*(?=[A0-9]))",m=>m.Value.StartsWith("ALPHA")?"A":"");
        s=Regex.Replace(s,@"\s+","").Replace("_","").Replace("-","");
        s=Regex.Replace(s,@"^ILCE","A");
        s=Regex.Replace(s,@"^(ILME|DSC|PXW|PMW|VLOGCAM)(?=[A-Z0-9])","");
        s=Regex.Replace(s,@"^AA(?=\d)","A");
        s=Regex.Replace(s,@"^(A(?:1|7R?|7S|7C|9)|ZVE10|RX(?:1R?|10|100)|R[0-9]+|Z[0-9]+)M(?=\d)","$1");
        s=Regex.Replace(s,@"(MARK|MK)(?=\d|I|V|X)","");
        var m=Regex.Match(s,@"^(.+[0-9][RSCXD]?)(VIII|VII|VI|IV|III|II|V|IX|X|I)([A]?|S)$");
        if(m.Success){
            var gen=Array.IndexOf(new[]{"","I","II","III","IV","V","VI","VII","VIII","IX","X"},m.Groups[2].Value);
            s=m.Groups[1].Value+gen+m.Groups[3].Value;
        }
        if(!Regex.IsMatch(s,@"^[A-Z0-9]{1,30}$")||Cards.InSet(s,"UNKNOWN","NULL","NA","NONE","CAMERA","NOTAVAILABLE","DIGITALCAMERA","UNDEFINED"))return "";
        return s;
    }
    public static DateTime? Day(string v){
        var m=Regex.Match(v??"", @"^\s*((?:19|20)\d\d)[.:/\-]?([01]\d)[.:/\-]?([0-3]\d)");
        if(!m.Success)return null;
        DateTime d;
        return DateTime.TryParseExact(m.Groups[1].Value+m.Groups[2].Value+m.Groups[3].Value,"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out d)&&d.Year>=1980?(DateTime?)d:null;
    }
    public void Fill(CameraInfo b){
        if(b==null)return;
        // Lower priority data cannot replace the XML model, or supply a mismatched body's serial.
        if(Model==""&&b.Model!=""){Model=b.Model;Source=b.Source;Priority=b.Priority;}
        if(Serial==""&&(b.Model==""||Model==b.Model))Serial=b.Serial;
        if(!Date.HasValue)Date=b.Date;
    }
}
static class Metadata {
    static string Key(string s)=>s.Replace("-","").Replace("_","").ToLowerInvariant();
    static void Put(CameraInfo d,string name,string val){
        if(string.IsNullOrWhiteSpace(val)||val.Length>180)return;
        switch(Key(name)){
          case "model":case "modelname":case "cameramodelname":case "cameramodel":case "devicemodel":case "devicemodelname":case "systemkind":case "manufacturermodelname":
             if(d.Model=="")d.Model=CameraInfo.Short(val);break;
          case "serialno":case "serialnumber":case "cameraserialnumber":case "cameraserialno":case "bodyserialnumber":case "deviceserialnumber":case "deviceserialno":case "bodyserialno":
             if(d.Serial=="")d.Serial=CameraInfo.SerialText(val);break;
          case "creationdate":case "creationdatetime":case "datetimeoriginal":case "createdate":case "recordingdatetime":case "recordingdate":case "capturedate":case "datecreated":case "startdatetime":case "creationtime":case "startdate":
             if(!d.Date.HasValue)d.Date=CameraInfo.Day(val);break;
          case "cameraattributes":
             var m=Regex.Match(val,@"^(.+?)\s+([A-Z0-9]{3,32})(?:\s+Ver.*)?$",RegexOptions.IgnoreCase);
             if(m.Success){Put(d,"model",m.Groups[1].Value);Put(d,"serialno",m.Groups[2].Value);}break;
        }
    }
    static CameraInfo Xml(Stream source,string origin,int priority){
        var d=new CameraInfo{Priority=priority,Source=origin};
        var cfg=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=8388608};
        using(var r=XmlReader.Create(source,cfg)){
            int suppressed=-1;string current="";
            while(r.Read()){
                if(suppressed>=0){if(r.NodeType==XmlNodeType.EndElement&&r.Depth==suppressed)suppressed=-1;continue;}
                if(r.NodeType==XmlNodeType.Element){
                    string tag=Key(r.LocalName),hint=r.GetAttribute("name")??"";
                    if(tag.Contains("lens")||tag.Contains("objective")||hint.IndexOf("Lens",StringComparison.OrdinalIgnoreCase)>=0||
                       tag=="media"||tag=="attached"||tag=="memorycard"){
                        if(!r.IsEmptyElement)suppressed=r.Depth;current="";continue;
                    }
                    current=(tag=="item"||tag=="meta"||tag=="property")&&hint!=""?hint:tag;
                    if(r.HasAttributes){
                        while(r.MoveToNextAttribute()){
                            string key=Key(r.LocalName);
                            if(key=="value"||key=="content")Put(d,current,r.Value);
                            else if(key!="name" && (tag=="device"||tag=="camera"||tag=="camerainfo"||tag=="recorder"||tag=="system"||tag=="equipment"||tag=="description"||tag=="clip"||tag=="metadata"||tag=="shootingdevice"||key.StartsWith("camera")||key.StartsWith("body")||key.StartsWith("device")||key.StartsWith("creation")||key=="datetimeoriginal"))Put(d,key,r.Value);
                        }
                        r.MoveToElement();
                    }
                    if(r.IsEmptyElement)current="";
                }else if(r.NodeType==XmlNodeType.Text||r.NodeType==XmlNodeType.CDATA){Put(d,current,r.Value);}
                else if(r.NodeType==XmlNodeType.EndElement)current="";
            }
        }
        return d;
    }
    public static CameraInfo FromXml(string path){
        try{
            using(var f=File.OpenRead(path))return f.Length>8388608?null:Xml(f,"配套 XML",5);
        }catch(XmlException){return null;}catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}catch(ArgumentException){return null;}
    }
    static byte[] Read(Stream f,long off,int n){
        if(off<0||n<0||off>f.Length-n||n>1048576)throw new InvalidDataException();
        var a=new byte[n];f.Position=off;
        for(int p=0;p<n;){int k=f.Read(a,p,n-p);if(k==0)throw new EndOfStreamException();p+=k;}
        return a;
    }
    static uint U(byte[] a,int off,int n,bool le=false){
        if(off<0||off>a.Length-n)throw new InvalidDataException();
        uint x=0;for(int i=0;i<n;i++)x=(x<<8)|a[off+(le?n-1-i:i)];return x;
    }
    static readonly int[] Sizes={0,1,1,2,4,8,1,1,2,4,8,4,8,4};
    static string Text(byte[] a,int off,int len)=>Encoding.ASCII.GetString(a,off,len).Trim('\0',' ','\r','\n','\t');
    static CameraInfo Tiff(byte[] b,int start,string name){
        var d=new CameraInfo{Source=name,Priority=name=="JPG EXIF"?3:2};
        string original="",digitized="",make="",makerSerial="";
        int maker=-1;
        Action<int,int,bool,int> dir=null;
        dir=(basis,offset,little,mode)=>{
            long raw=(long)basis+offset;
            if(offset<0||raw>b.Length-2)return;
            int p=(int)raw,count=(int)U(b,p,2,little);
            if(count>2048)return;
            for(int i=0;i<count;i++){
                int q=p+2+12*i;if(q>b.Length-12)break;
                int tag=(int)U(b,q,2,little),format=(int)U(b,q+2,2,little);
                uint n=U(b,q+4,4,little),val=U(b,q+8,4,little);
                if(format==0||format>=Sizes.Length||n>1048576)continue;
                if(mode==0&&tag==0x8769&&val<=b.Length){dir(basis,(int)val,little,1);continue;}
                int size=(int)n*Sizes[format];long pos=size<=4?q+8:basis+(long)val;
                if(pos>=b.Length||size<=0)continue;
                int j=(int)pos;
                if(tag==0x927c&&mode<=1){maker=j;continue;}
                if(size>192||j>b.Length-size)continue;
                string text=Text(b,j,size);
                if(mode==2){
                    if((tag==0x1d||tag==0xa0)&&format==2)makerSerial=CameraInfo.SerialText(text);
                }else if(mode==3){
                    if(tag==12&&format==4&&n==1&&val>0)makerSerial=val.ToString("D10",CultureInfo.InvariantCulture);
                }else{
                    switch(tag){
                     case 0x010f: make=text;break;
                     case 0x0110: Put(d,"model",text);break;
                     case 0xa431: Put(d,"serialno",text);break;
                     case 0x9003: original=text;break;
                     case 0x9004: digitized=text;break;
                    }
                }
            }
        };
        Func<int,int,bool> root=(at,mode)=>{
            if(at<0||at>b.Length-8)return false;
            string order=Text(b,at,2);
            if(order!="II"&&order!="MM")return false;
            bool le=order=="II";if(U(b,at+2,2,le)!=42)return false;
            dir(at,(int)U(b,at+4,4,le),le,mode);return true;
        };
        if(!root(start,0))return d;
        if(d.Serial==""&&maker>=0&&maker<b.Length-20){
            if(Text(b,maker,5)=="Nikon")root(maker+10,2);
            else if(Plan.Eq(make,"Canon"))dir(start,maker-start,b[start]==73,3);
            d.Serial=makerSerial;
        }
        d.Date=CameraInfo.Day(original)??CameraInfo.Day(digitized);
        return d;
    }
    public static CameraInfo Photo(string path,bool jpg){
        try{
            using(var f=File.OpenRead(path)){
                if(f.Length<8)return null;
                var head=Read(f,0,8);
                if(head[0]==255&&head[1]==216){
                    long p=2;
                    for(int z=0;z<80&&p<f.Length-4;z++){
                        byte[] h=Read(f,p,4);if(h[0]!=255||h[1]==218||h[1]==217)break;
                        if(h[1]==255){p++;continue;}
                        int len=(int)U(h,2,2);if(len<2||p+len+2>f.Length)break;
                        if(h[1]==225&&len>=16){
                            byte[] a=Read(f,p+4,len-2);
                            if(Text(a,0,6)=="Exif")return Tiff(a,6,"JPG EXIF");
                        }
                        p+=len+2;
                    }
                }else if(!jpg){
                    if(head[0]==73||head[0]==77)return Tiff(Read(f,0,(int)Math.Min(524288,f.Length)),0,"RAW EXIF");
                    if(Text(head,4,4)=="ftyp")return MovieBoxes(f);
                }
            }
        }catch(Exception e)when(e is IOException||e is UnauthorizedAccessException||e is InvalidDataException||e is ArgumentException){}
        return null;
    }
    static CameraInfo MovieBoxes(Stream f){
        var a=new CameraInfo{Priority=1,Source="视频元数据"};
        DateTime? movieDate=null;int budget=400,bytes=1572864;
        Action<long,long,int> walk=null;
        walk=(off,end,level)=>{
            if(level>6)return;
            while(off<=end-8&&budget-->0&&bytes>0&&!a.Complete){
                var h=Read(f,off,8);string name=Text(h,4,4);
                long n=U(h,0,4),skip=8;
                if(n==1){var more=Read(f,off+8,8);if(U(more,0,4)>int.MaxValue)return;n=((long)U(more,0,4)<<32)+U(more,4,4);skip=16;}
                else if(n==0)n=end-off;
                if(n<skip||n>end-off)return;
                long data=off+skip,stop=off+n,len=n-skip;
                if(Cards.InSet(name,"moov","udta","NCDT","CNTH","CANP"))walk(data,stop,level+1);
                else if(name=="uuid"&&len>16)walk(data+16,stop,level+1);
                else if(name=="meta"&&len>4)walk(data+4,stop,level+1);
                else if(name=="mvhd"&&len>=12){
                    var date=Read(f,data,12);
                    if(date[0]==0||U(date,4,4)==0){
                        uint sec=U(date,date[0]==1?8:4,4);
                        if(sec>0){var day=new DateTime(1904,1,1).AddSeconds(sec);if(day.Year>=1980)movieDate=day.Date;}
                    }
                }else if(len>=1&&len<1048576&&len<=bytes&&Cards.InSet(name,"CNMN","cmnm","modl","slno","SNum","NCTG","CMT1","CMT2","CMT3","CNDA","XMP_","xml")){
                    var b=Read(f,data,(int)len);bytes-=b.Length;
                    if(name=="NCTG"){
                        for(int k=0;k<=b.Length-8;){
                            uint tag=U(b,k,4);int fmt=(int)U(b,k+4,2),cnt=(int)U(b,k+6,2);k+=8;
                            if(fmt<=0||fmt>=Sizes.Length)break;
                            int sz=cnt*Sizes[fmt];if(k>b.Length-sz)break;
                            if(sz>0&&sz<160){
                                string v=Text(b,k,sz);
                                if(tag==2)Put(a,"model",v);if(tag==0x110a431||tag==0x200001d)Put(a,"serialno",v);
                                if(tag==0x12||tag==0x1109003)a.Date=CameraInfo.Day(v)??a.Date;
                                else if(tag==0x11&&!a.Date.HasValue)a.Date=CameraInfo.Day(v);
                            }
                            k+=sz;
                        }
                    }else if(name.StartsWith("CMT"))a.Fill(Tiff(b,0,"RAW EXIF"));
                    else if(name=="CNDA"){int ix=Encoding.ASCII.GetString(b).IndexOf("Exif\0\0",StringComparison.Ordinal);if(ix>=0)a.Fill(Tiff(b,ix+6,"视频 EXIF"));}
                    else if(name=="xml"||name=="XMP_"){try{using(var ms=new MemoryStream(b))a.Fill(Xml(ms,"内嵌 XML",4));}catch(XmlException){}}
                    else Put(a,name=="SNum"||name=="slno"?"serialno":"model",Text(b,0,b.Length));
                }
                off=stop;
            }
        };
        walk(0,f.Length,0);if(!a.Date.HasValue)a.Date=movieDate;return a;
    }
    public static CameraInfo Video(string path){
        var d=new CameraInfo{Source="视频文件头",Priority=1};
        try{
            using(var f=File.OpenRead(path)){
                byte[] data=Read(f,0,(int)Math.Min(f.Length,65536));
                var s=Encoding.GetEncoding(28591).GetString(data);
                int pos=s.IndexOf("<NonRealTimeMeta",StringComparison.Ordinal);
                if(pos>=0){
                    int end=s.IndexOf("</NonRealTimeMeta>",pos,StringComparison.Ordinal);
                    if(end>=pos)using(var ms=new MemoryStream(data,pos,end+18-pos))d.Fill(Xml(ms,"内嵌 XML",4));
                }
                if(!d.Complete&&data.Length>=8&&Text(data,4,4)=="ftyp")d.Fill(MovieBoxes(f));
            }
            if(d.Model=="")d.Model=CameraInfo.Short(Cards.ModelHint(path));
        }catch(Exception ex)when(ex is IOException||ex is XmlException||ex is UnauthorizedAccessException||ex is InvalidDataException||ex is ArgumentException){}
        return d;
    }
}
