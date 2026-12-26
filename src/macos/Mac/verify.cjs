const fs=require('fs'),crypto=require('crypto'),path=require('path');
const hash=x=>crypto.createHash('sha256').update(x).digest();
const check=(v,label)=>{if(!v)throw new Error(label)};
for(const [arch,kind] of [['arm64',0x0100000c],['x64',0x01000007]]){
 const home=path.join(process.argv[2]||__dirname,'release-'+arch,'SoraCopy.app','Contents');
 const res=fs.readFileSync(path.join(home,'_CodeSignature','CodeResources'));
 const info=fs.readFileSync(path.join(home,'Info.plist'));
 check(res.toString().includes(hash(fs.readFileSync(path.join(home,'Resources','SoraCopy.icns'))).toString('base64')),'icon');
 check(res.toString().includes(hash(fs.readFileSync(path.join(home,'Resources','ThirdPartyNotices.txt'))).toString('base64')),'notices');
 for(const name of fs.readdirSync(path.join(home,'MacOS'))){
  const main=name==='SoraCopy';
  let b=fs.readFileSync(path.join(home,'MacOS',name));
  if(b.readUInt32BE(0)===0xcafebabe){
   let slice;
   for(let i=0;i<b.readUInt32BE(4);i++){
    const p=8+i*20;
    if(b.readUInt32BE(p)===kind){slice=b.subarray(b.readUInt32BE(p+8),b.readUInt32BE(p+8)+b.readUInt32BE(p+12));break;}
   }
   check(slice,'wrong platform '+name);b=slice;
  }
  check(b.readUInt32LE(0)===0xfeedfacf&&b.readUInt32LE(4)===kind,'CPU '+name);
  let sig;
  for(let count=b.readUInt32LE(16),off=32;count-->0;){
   if(b.readUInt32LE(off)===0x1d)sig=b.readUInt32LE(off+8);
   off+=b.readUInt32LE(off+4);
  }
  check(sig&&b.readUInt32BE(sig)===0xfade0cc0,'signature '+name);
  let start=sig+b.readUInt32BE(sig+16);
  for(let k=0;k<b.readUInt32BE(sig+8);k++){
   const p=sig+b.readUInt32BE(sig+16+k*8);
   if(b.readUInt32BE(p)===0xfade0c02&&b[p+37]===2){start=p;break}
  }
  let cd=b.subarray(start,start+b.readUInt32BE(start+4));
  const offset=cd.readUInt32BE(16),count=cd.readUInt32BE(28),length=cd.readUInt32BE(32),size=cd[36],page=1<<cd[39];
  check(cd.readUInt32BE(0)===0xfade0c02&&size===32&&cd[37]===2&&length===sig,'directory '+name);
  for(let j=0;j<count;j++){
   const digest=hash(b.subarray(j*page,Math.min((j+1)*page,length)));
   check(cd.subarray(offset+j*size,offset+(j+1)*size).equals(digest),'bad digest '+j);
  }
  if(main){
   check(cd.subarray(offset-size,offset).equals(hash(info)),'Info.plist');
   check(cd.subarray(offset-size*3,offset-size*2).equals(hash(res)),'resources');
   check(b.includes(Buffer.from('SoraCopy.dll'))&&b.includes(Buffer.from('Avalonia.Native.dll'))&&b.includes(Buffer.from('System.Private.CoreLib.dll')),'managed payload');
   let marker=b.indexOf(Buffer.from('8b1202b96a612038727b930214d7a03213f5b9e6efae3318ee3b2dce24b36aae','hex'));
   check(marker>8,'missing .NET bundle marker');
   if(marker>8){
     const pos=Number(b.readBigUInt64LE(marker-8));
     check(pos>10000&&pos<sig&&b.readUInt32LE(pos)>=6,'embedded bundle header');
     console.log(arch,'bundle entries',b.readUInt32LE(pos+8));
   }
  }else{
   check(res.toString().includes(hash(cd).subarray(0,20).toString('hex')),'nested '+name);
  }
  console.log(arch,name,count,'pages OK');
 }
}
