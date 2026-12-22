// Original vector-inspired app mark. Render at four samples per axis.
const fs=require('fs'),z=require('zlib'),path=require('path');
function word(n){let b=Buffer.alloc(4);b.writeUInt32BE(n>>>0);return b}
function chunk(id,payload){
 const b=Buffer.concat([Buffer.from(id),payload]);let crc=-1;
 for(const x of b){crc^=x;for(let i=0;i<8;i++)crc=(crc>>>1)^((crc&1)?0xedb88320:0)}
 return Buffer.concat([word(payload.length),b,word(~crc)])
}
function sample(x,y){
 const u=Math.abs(x-50);
 if(Math.hypot(Math.max(u-26,0),Math.max(Math.abs(y-50)-26,0))>23)return null;
 const bg=[18+0.12*y,73+0.8*(100-y),191+0.43*(100-y)];
 if(u>33||y<14+u*.31||y>84-.44*u-.012*u*u||u>33-Math.pow(Math.max(y-46,0)/6,2))return bg;
 const r=Math.hypot(u,y-64);
 if((y<64&&u<.69*r&&((r>=26&&r<32)||(r>=13&&r<19)))||r<5)return [18,99,196];
 return y>69?[104,246,219]:[245,253,255]
}
function png(n){
 let data=Buffer.alloc((4*n+1)*n);
 for(let y=0;y<n;y++)for(let x=0;x<n;x++){
 let a=0,c=[0,0,0];for(let j=0;j<4;j++)for(let i=0;i<4;i++){
 let s=sample(100*(x+(i+.5)/4)/n,100*(y+(j+.5)/4)/n);
 if(s){a++;for(let k=0;k<3;k++)c[k]+=s[k]}}
 let offset=(4*n+1)*y+x*4+1;
 if(a){for(let k=0;k<3;k++)data[offset+k]=Math.round(c[k]/a);data[offset+3]=Math.round(a*255/16)}
 }
 return Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk('IHDR',Buffer.concat([word(n),word(n),Buffer.from([8,6,0,0,0])])),chunk('IDAT',z.deflateSync(data)),chunk('IEND',Buffer.alloc(0))])
}
const sizes=[16,24,32,48,64,128,256],images=sizes.map(png);
const hdr=Buffer.alloc(6+sizes.length*16);hdr[2]=1;hdr[4]=sizes.length;let pos=hdr.length;
sizes.forEach((n,i)=>{const a=6+i*16;hdr[a]=hdr[a+1]=n&255;hdr[a+4]=1;hdr[a+6]=32;hdr.writeUInt32LE(images[i].length,a+8);hdr.writeUInt32LE(pos,a+12);pos+=images[i].length});
const save=(name,data)=>fs.writeFileSync(path.join(__dirname,'../assets',name),data);
save('Guard.ico',Buffer.concat([hdr,...images]));save('Guard.png',images[6]);
