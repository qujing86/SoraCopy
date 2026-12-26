const fs=require('fs'),path=require('path'),zlib=require('zlib'),crypto=require('crypto');
const root=process.argv[2], target=process.argv[3];
if(!root||!target||path.basename(root)!=='SoraCopy.app')throw Error('usage: node zip-mac.cjs /path/to/SoraCopy.app /path/to/out.zip');
const local=[],central=[],table=new Uint32Array(256);let offset=0,count=0;
for(let i=0;i<256;i++){let v=i;for(let k=0;k<8;k++)v=(v&1)?(0xedb88320^(v>>>1)):v>>>1;table[i]=v;}
function crc(buf){let v=0xffffffff;for(const b of buf)v=(v>>>8)^table[(v^b)&255];return (v^0xffffffff)>>>0}
function append(file,name){
 const stat=fs.statSync(file);
 if(stat.isDirectory()){
  for(const child of fs.readdirSync(file).sort())append(path.join(file,child),name+'/'+child);
  return;
 }
 const bytes=fs.readFileSync(file),compressed=zlib.deflateRawSync(bytes,{level:6});
 const filename=Buffer.from(name),now=stat.mtime,head=Buffer.alloc(30);
 head.writeUInt32LE(0x04034b50);head.writeUInt16LE(20,4);head.writeUInt16LE(0x0800,6);head.writeUInt16LE(8,8);
 head.writeUInt16LE((now.getHours()<<11)|(now.getMinutes()<<5)|(now.getSeconds()>>1),10);
 head.writeUInt16LE(((now.getFullYear()-1980)<<9)|((now.getMonth()+1)<<5)|now.getDate(),12);
 head.writeUInt32LE(crc(bytes),14);head.writeUInt32LE(compressed.length,18);head.writeUInt32LE(bytes.length,22);head.writeUInt16LE(filename.length,26);
 const dir=Buffer.alloc(46);dir.writeUInt32LE(0x02014b50);dir.writeUInt16LE(0x031e,4);head.copy(dir,6,4,30);
 const mode=name.includes('/Contents/MacOS/')?0o100755:0o100644;
 dir.writeUInt32LE(mode*65536,38);dir.writeUInt32LE(offset,42);
 local.push(head,filename,compressed);central.push(dir,filename);count++;offset+=30+filename.length+compressed.length;
 if(!zlib.inflateRawSync(compressed).equals(bytes))throw Error('zip check: '+name)
}
append(root,'SoraCopy.app');
const end=Buffer.alloc(22);end.writeUInt32LE(0x06054b50);end.writeUInt16LE(count,8);end.writeUInt16LE(count,10);
end.writeUInt32LE(central.reduce((n,e)=>n+e.length,0),12);end.writeUInt32LE(offset,16);
fs.writeFileSync(target,Buffer.concat([...local,...central,end]));
console.log(count,'files',fs.statSync(target).size,'bytes SHA256',crypto.createHash('sha256').update(fs.readFileSync(target)).digest('hex'));
