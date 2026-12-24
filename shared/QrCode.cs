using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

/// <summary>QR Code encoder (ISO/IEC 18004), byte mode, all 40 sizes, medium error correction where it fits. Everything stays on the PC.</summary>
sealed class QrCode {
 public readonly int Size,Version;readonly bool[,] dark,fixedCell;readonly int level; // level: 0 low, 1 medium
 static readonly int[][] perBlock={new[]{7,10,15,20,26,18,20,24,30,18,20,24,26,30,22,24,28,30,28,28,28,28,30,30,26,28,30,30,30,30,30,30,30,30,30,30,30,30,30,30},new[]{10,16,26,18,24,16,18,22,22,26,30,22,22,24,24,28,28,26,26,26,26,28,28,28,28,28,28,28,28,28,28,28,28,28,28,28,28,28,28,28}};
 static readonly int[][] blocks={new[]{1,1,1,1,1,2,2,2,2,4,4,4,4,4,6,6,6,6,7,8,8,9,9,10,12,12,12,13,14,15,16,17,18,19,19,20,21,22,24,25},new[]{1,1,1,2,2,4,4,4,5,5,5,8,9,9,10,10,11,13,14,16,17,17,18,20,21,23,25,26,28,29,31,33,35,37,38,40,43,45,47,49}};
 public bool this[int x,int y]{get{return dark[y,x];}}
 static int RawBits(int v){int n=(16*v+128)*v+64;if(v>=2){int a=v/7+2;n-=(25*a-10)*a-55;if(v>=7)n-=36;}return n;}
 static int DataBytes(int v,int l){return RawBits(v)/8-perBlock[l][v-1]*blocks[l][v-1];}
 public static int Capacity {get{return DataBytes(40,0)-3;}}
 public QrCode(string text){
  var data=Encoding.UTF8.GetBytes(text);if(data.Length==0)throw new ArgumentException("There is nothing to put in the code.");if(data.Length>Capacity)throw new ArgumentException("That is too long for one QR code.");
  int version=0;for(level=1;level>=0&&version==0;level--)for(int v=1;v<=40;v++)if(4+(v<10?8:16)+data.Length*8<=DataBytes(v,level)*8){version=v;break;}level++;Version=version;Size=17+4*version;dark=new bool[Size,Size];fixedCell=new bool[Size,Size];
  var bits=new List<bool>();Action<int,int> add=(value,count)=>{for(int i=count-1;i>=0;i--)bits.Add((value>>i&1)==1);};add(4,4);add(data.Length,version<10?8:16);foreach(var b in data)add(b,8);int room=DataBytes(version,level)*8;add(0,Math.Min(4,room-bits.Count));add(0,(8-bits.Count%8)%8);for(int pad=0xEC;bits.Count<room;pad^=0xEC^0x11)add(pad,8);
  var words=new byte[bits.Count/8];for(int i=0;i<bits.Count;i++)if(bits[i])words[i>>3]|=(byte)(128>>(i&7));Patterns();Place(Protect(words));
  int best=0,least=Int32.MaxValue;for(int m=0;m<8;m++){Mask(m);Format(m);int score=Score();if(score<least){least=score;best=m;}Mask(m);}Mask(best);Format(best);
 }
 static byte Multiply(int a,int b){int z=0;for(int i=7;i>=0;i--){z=(z<<1)^((z>>7)*0x11D);z^=((b>>i)&1)*a;}return (byte)z;}
 static byte[] Divisor(int degree){var r=new byte[degree];r[degree-1]=1;int root=1;for(int i=0;i<degree;i++){for(int j=0;j<degree;j++){r[j]=Multiply(r[j],root);if(j+1<degree)r[j]^=r[j+1];}root=Multiply(root,2);}return r;}
 static byte[] Remainder(byte[] data,byte[] divisor){var r=new byte[divisor.Length];foreach(var b in data){int factor=b^r[0];Array.Copy(r,1,r,0,r.Length-1);r[r.Length-1]=0;for(int i=0;i<r.Length;i++)r[i]^=Multiply(divisor[i],factor);}return r;}
 byte[] Protect(byte[] data){
  int count=blocks[level][Version-1],ecc=perBlock[level][Version-1],raw=RawBits(Version)/8,shorts=count-raw%count,length=raw/count;var divisor=Divisor(ecc);var parts=new List<byte[]>();int k=0;
  for(int i=0;i<count;i++){var chunk=data.Skip(k).Take(length-ecc+(i<shorts?0:1)).ToArray();k+=chunk.Length;var check=Remainder(chunk,divisor);var block=new byte[length+1];Array.Copy(chunk,block,chunk.Length);Array.Copy(check,0,block,block.Length-ecc,ecc);parts.Add(block);}
  var result=new List<byte>();for(int i=0;i<=length;i++)for(int j=0;j<parts.Count;j++)if(i!=length-ecc||j>=shorts)result.Add(parts[j][i]);return result.ToArray();
 }
 void Fix(int x,int y,bool on){dark[y,x]=on;fixedCell[y,x]=true;}
 int[] Alignment(){if(Version==1)return new int[0];int n=Version/7+2,step=(Version*8+n*3+5)/(n*4-4)*2;var p=new int[n];p[0]=6;for(int i=n-1,at=Size-7;i>=1;i--,at-=step)p[i]=at;return p;}
 void Patterns(){
  for(int i=0;i<Size;i++){Fix(6,i,i%2==0);Fix(i,6,i%2==0);}foreach(var c in new[]{new[]{3,3},new[]{Size-4,3},new[]{3,Size-4}})for(int dy=-4;dy<=4;dy++)for(int dx=-4;dx<=4;dx++){int d=Math.Max(Math.Abs(dx),Math.Abs(dy)),x=c[0]+dx,y=c[1]+dy;if(x>=0&&x<Size&&y>=0&&y<Size)Fix(x,y,d!=2&&d!=4);}
  var at=Alignment();for(int i=0;i<at.Length;i++)for(int j=0;j<at.Length;j++){if(i==0&&j==0||i==0&&j==at.Length-1||i==at.Length-1&&j==0)continue;for(int dy=-2;dy<=2;dy++)for(int dx=-2;dx<=2;dx++)Fix(at[i]+dx,at[j]+dy,Math.Max(Math.Abs(dx),Math.Abs(dy))!=1);}
  Format(0);if(Version<7)return;int rem=Version;for(int i=0;i<12;i++)rem=(rem<<1)^((rem>>11)*0x1F25);int bits=Version<<12|rem;for(int i=0;i<18;i++){bool on=(bits>>i&1)==1;int a=Size-11+i%3,b=i/3;Fix(a,b,on);Fix(b,a,on);}
 }
 void Format(int mask){
  int data=(level==1?0:1)<<3|mask,rem=data;for(int i=0;i<10;i++)rem=(rem<<1)^((rem>>9)*0x537);int bits=(data<<10|rem)^0x5412;Func<int,bool> bit=i=>(bits>>i&1)==1;
  for(int i=0;i<=5;i++)Fix(8,i,bit(i));Fix(8,7,bit(6));Fix(8,8,bit(7));Fix(7,8,bit(8));for(int i=9;i<15;i++)Fix(14-i,8,bit(i));for(int i=0;i<8;i++)Fix(Size-1-i,8,bit(i));for(int i=8;i<15;i++)Fix(8,Size-15+i,bit(i));Fix(8,Size-8,true);
 }
 void Place(byte[] data){int i=0;for(int right=Size-1;right>=1;right-=2){if(right==6)right=5;for(int vert=0;vert<Size;vert++)for(int j=0;j<2;j++){int x=right-j;bool up=((right+1)&2)==0;int y=up?Size-1-vert:vert;if(!fixedCell[y,x]&&i<data.Length*8){dark[y,x]=(data[i>>3]>>(7-(i&7))&1)==1;i++;}}}}
 void Mask(int m){for(int y=0;y<Size;y++)for(int x=0;x<Size;x++){if(fixedCell[y,x])continue;bool flip;switch(m){case 0:flip=(x+y)%2==0;break;case 1:flip=y%2==0;break;case 2:flip=x%3==0;break;case 3:flip=(x+y)%3==0;break;case 4:flip=(x/3+y/2)%2==0;break;case 5:flip=x*y%2+x*y%3==0;break;case 6:flip=(x*y%2+x*y%3)%2==0;break;default:flip=((x+y)%2+x*y%3)%2==0;break;}dark[y,x]^=flip;}}
 int Score(){
  int score=0,on=0;for(int turn=0;turn<2;turn++)for(int a=0;a<Size;a++){int length=0;bool last=false;int history=0;for(int b=0;b<Size;b++){bool c=turn==0?dark[a,b]:dark[b,a];if(turn==0&&c)on++;if(b>0&&c==last){length++;if(length==5)score+=3;else if(length>5)score++;}else{length=1;last=c;}history=(history<<1|(c?1:0))&0x7FF;if(b>=10&&(history==0x5D0||history==0x05D))score+=40;}}
  for(int y=0;y<Size-1;y++)for(int x=0;x<Size-1;x++){bool c=dark[y,x];if(c==dark[y,x+1]&&c==dark[y+1,x]&&c==dark[y+1,x+1])score+=3;}return score+(int)Math.Abs((double)on*20/(Size*Size)-10)*10;
 }
 /// <summary>Always dark on white with the standard quiet edge, because phone cameras need the contrast.</summary>
 public BitmapSource Picture(int wanted){int edge=4,cells=Size+edge*2,cell=Math.Max(2,(wanted+cells-1)/cells),side=cells*cell;var pixels=new byte[side*side];for(int y=0;y<side;y++)for(int x=0;x<side;x++){int cx=x/cell-edge,cy=y/cell-edge;pixels[y*side+x]=cx>=0&&cy>=0&&cx<Size&&cy<Size&&dark[cy,cx]?(byte)0:(byte)255;}var image=BitmapSource.Create(side,side,96,96,PixelFormats.Gray8,null,pixels,side);image.Freeze();return image;}
}
