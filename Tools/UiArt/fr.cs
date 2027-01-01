using System;using System.Collections.Generic;using System.Drawing;using System.Drawing.Imaging;using System.Runtime.InteropServices;
public class Im{public int W,H;public float[] D;public Im(int w,int h){W=w;H=h;D=new float[w*h*4];}
 public static Im Load(string f){using(var b=new Bitmap(f)){var r=new Im(b.Width,b.Height);var l=b.LockBits(new Rectangle(0,0,r.W,r.H),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);var p=new byte[r.W*r.H*4];Marshal.Copy(l.Scan0,p,0,p.Length);b.UnlockBits(l);for(int i=0;i<p.Length;i+=4){r.D[i]=p[i+2]/255f;r.D[i+1]=p[i+1]/255f;r.D[i+2]=p[i]/255f;r.D[i+3]=p[i+3]/255f;}return r;}}
 public void Save(string f){Bleed();var p=new byte[W*H*4];for(int i=0;i<p.Length;i+=4){p[i]=B(D[i+2]);p[i+1]=B(D[i+1]);p[i+2]=B(D[i]);p[i+3]=B(D[i+3]);}using(var b=new Bitmap(W,H,PixelFormat.Format32bppArgb)){var l=b.LockBits(new Rectangle(0,0,W,H),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);Marshal.Copy(p,0,l.Scan0,p.Length);b.UnlockBits(l);b.Save(f);}}
 // give fully transparent pixels a neighbour's colour so edges do not darken when scaled
 void Bleed(){for(int pass=0;pass<4;pass++){var o=(float[])D.Clone();for(int y=1;y<H-1;y++)for(int x=1;x<W-1;x++){int i=(y*W+x)*4;if(D[i+3]>0.004f||D[i]+D[i+1]+D[i+2]>0&&pass>0)continue;float r=0,g=0,b=0,n=0;foreach(int j in new[]{i-4,i+4,i-W*4,i+W*4})if(D[j+3]>0.004f||D[j]+D[j+1]+D[j+2]>0){r+=D[j];g+=D[j+1];b+=D[j+2];n++;}if(n>0){o[i]=r/n;o[i+1]=g/n;o[i+2]=b/n;}}D=o;}}
 static byte B(float v){return (byte)(v<=0?0:v>=1?255:v*255+.5f);}
 // bilinear, premultiplied
 public void Get(float x,float y,float[] c){x=Math.Max(0,Math.Min(W-1.001f,x));y=Math.Max(0,Math.Min(H-1.001f,y));int a=(int)x,b=(int)y;float u=x-a,v=y-b;c[0]=c[1]=c[2]=c[3]=0;for(int k=0;k<4;k++){int i=((b+(k>>1))*W+a+(k&1))*4;float w=((k&1)==1?u:1-u)*((k>>1)==1?v:1-v)*D[i+3];c[0]+=D[i]*w;c[1]+=D[i+1]*w;c[2]+=D[i+2]*w;c[3]+=w;}}
 public void Put(int x,int y,float[] p){int i=(y*W+x)*4;float a=p[3];if(a<=0.0005f)return;D[i]=p[0]/a;D[i+1]=p[1]/a;D[i+2]=p[2]/a;D[i+3]=a;}
}
public static class Fr{
 static float SS(float a,float b,float v){v=(v-a)/(b-a);v=v<0?0:v>1?1:v;return v*v*(3-2*v);}
 static float Max(Im m,int i){return Math.Max(m.D[i],Math.Max(m.D[i+1],m.D[i+2]));}
 static float Map(float x,float a,float b,float add){float e=b+add;return x<a?x:x<e?a+(x-a)*(b-a)/(e-a):x-add;}
 static Im KeyBlack(Im m){int W=m.W,H=m.H;var bg=new bool[W*H];var q=new Queue<int>();Action<int,int> push=(x,y)=>{if(x<0||y<0||x>=W||y>=H)return;int k=y*W+x;if(bg[k])return;if(Max(m,k*4)>.16f)return;float r=m.D[k*4],o=Math.Max(m.D[k*4+1],m.D[k*4+2]);if(r>.10f&&r>o*3.2f)return;bg[k]=true;q.Enqueue(k);};
  for(int x=0;x<W;x++){push(x,0);push(x,H-1);}for(int y=0;y<H;y++){push(0,y);push(W-1,y);}
  for(int k=0;k<W*H;k++)if(Max(m,k*4)<.055f)push(k%W,k/W);
  while(q.Count>0){int k=q.Dequeue();int x=k%W,y=k/W;push(x-1,y);push(x+1,y);push(x,y-1);push(x,y+1);}
  // distance (up to 4px) from background; the glow there is light on black, so turn it into alpha
  var d=new int[W*H];for(int i=0;i<d.Length;i++)d[i]=bg[i]?0:99;for(int p=0;p<4;p++){var e=(int[])d.Clone();for(int y=1;y<H-1;y++)for(int x=1;x<W-1;x++){int k=y*W+x;e[k]=Math.Min(d[k],1+Math.Min(Math.Min(d[k-1],d[k+1]),Math.Min(d[k-W],d[k+W])));}d=e;}
  for(int k=0;k<W*H;k++){if(d[k]>4)continue;int i=k*4;float mx=Max(m,i);float a=Math.Min(1,mx/.62f);if(d[k]>0)a=Math.Max(a,d[k]/5f);if(a<.02f){m.D[i]=m.D[i+1]=m.D[i+2]=m.D[i+3]=0;continue;}for(int c=0;c<3;c++)m.D[i+c]=Math.Min(1,m.D[i+c]/a);m.D[i+3]=a;}
  return m;}
 public const int D1=400,D2=478;
 static Im Widen(Im m){var o=new Im(m.W+D1+D2,m.H);var a=new float[4];var b=new float[4];for(int y=0;y<o.H;y++){float t=SS(212,250,y);for(int x=0;x<o.W;x++){float top=Map(x,410,485,D1);if(x>1250+D1)top=Map(x-D1,1250,1460,D2);float low=Map(x,560,1240,D1+D2);if(t<1)m.Get(top,y,a);if(t>0)m.Get(low,y,b);if(t<=0)Array.Copy(a,b,4);else if(t<1)for(int c=0;c<4;c++)b[c]=a[c]+(b[c]-a[c])*t;o.Put(x,y,b);}}return o;}
 // everything that is ornament in the lower left corner and along the bottom edge
 static Im FrontOf(Im m){int W=m.W,H=m.H;var paper=new bool[W*H];var q=new Queue<int>();int s0=400*W+900;paper[s0]=true;q.Enqueue(s0);
  while(q.Count>0){int k=q.Dequeue();foreach(int n in new[]{k-1,k+1,k-W,k+W}){if(n<0||n>=W*H||paper[n])continue;int i=n*4,j=k*4;float r=m.D[i],g=m.D[i+1],b=m.D[i+2];if(m.D[i+3]<.95f||r<.74f||r-b>.215f||r-b<.02f)continue;if(Math.Abs(r-m.D[j])+Math.Abs(g-m.D[j+1])+Math.Abs(b-m.D[j+2])>.075f)continue;paper[n]=true;q.Enqueue(n);}}
  var f=new float[W*H];for(int k=0;k<W*H;k++)f[k]=paper[k]?0:1;var h=new float[W*H];
  for(int y=1;y<H-1;y++)for(int x=1;x<W-1;x++){float s=0;for(int u=-1;u<=1;u++)for(int v=-1;v<=1;v++)s+=f[(y+u)*W+x+v];h[y*W+x]=Math.Max(0,(s/9-.35f)/.65f);}
  var o=new Im(W,H);for(int y=0;y<H;y++)for(int x=0;x<W;x++){int k=y*W+x;float side=SS(296,345,y)*(1-SS(430,470,x)),bot=SS(546,549,y);float a=h[k]*Math.Max(side,bot);if(a<=0)continue;for(int c=0;c<3;c++)o.D[k*4+c]=m.D[k*4+c];o.D[k*4+3]=m.D[k*4+3]*a;}return o;}
 static void Hue(float r,float g,float b,out float h,out float s,out float v){v=Math.Max(r,Math.Max(g,b));float mn=Math.Min(r,Math.Min(g,b)),d=v-mn;s=v>0?d/v:0;h=0;if(d<=0)return;if(v==r)h=60*((g-b)/d);else if(v==g)h=60*((b-r)/d+2);else h=60*((r-g)/d+4);if(h>180)h-=360;}
 static void Rgb(float h,float s,float v,out float r,out float g,out float b){h=((h%360)+360)%360/60;int i=(int)h;float f=h-i,p=v*(1-s),q=v*(1-s*f),t=v*(1-s*(1-f));r=g=b=0;switch(i){case 0:r=v;g=t;b=p;break;case 1:r=q;g=v;b=p;break;case 2:r=p;g=v;b=t;break;case 3:r=p;g=q;b=v;break;case 4:r=t;g=p;b=v;break;default:r=v;g=p;b=q;break;}}
 static Im Recolor(Im m,float hue,float sat,float gain){var o=new Im(m.W,m.H);for(int i=0;i<m.D.Length;i+=4){float r=m.D[i],g=m.D[i+1],b=m.D[i+2],h,s,v;Hue(r,g,b,out h,out s,out v);float w=(h<0?1-SS(40,70,-h):1-SS(13,27,h))*SS(.16f,.36f,s);float R,G,B;Rgb(hue+h*.35f,Math.Min(1,s*sat),Math.Min(1,v*gain+.02f*w),out R,out G,out B);o.D[i]=r+(R-r)*w;o.D[i+1]=g+(G-g)*w;o.D[i+2]=b+(B-b)*w;o.D[i+3]=m.D[i+3];}return o;}
 static void Patch(Im m,int x0,int y0,int x1,int y1,int dx,int dy){var c=(float[])m.D.Clone();for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++){float t=SS(0,9,Math.Min(Math.Min(x-x0,x1-1-x),Math.Min(y-y0,y1-1-y)));int i=(y*m.W+x)*4,j=((y+dy)*m.W+x+dx)*4;for(int k=0;k<4;k++)m.D[i+k]=c[i+k]+(c[j+k]-c[i+k])*t;}}
 // walk back and forth over a clean stretch instead of smearing it
 static float Fold(float y,float a,float b,int trips){float L=b-a;if(y<=b)return y;float e=b+2*L*trips;if(y>=e)return y-2*L*trips;float t=(y-b)%(2*L);return t<L?b-t:a+(t-L);}
 // smooth membrane fill of a small spot on the watercolour
 static void Fill(Im m,float[] poly,int x0,int y0,int x1,int y1){var L=new List<int>();for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++)if(Poly(poly,x,y)>0)L.Add((y*m.W+x)*4);for(int k=0;k<4000;k++)foreach(int i in L)for(int c=0;c<3;c++)m.D[i+c]=(m.D[i-4+c]+m.D[i+4+c]+m.D[i-m.W*4+c]+m.D[i+m.W*4+c])*.25f;}
 static Im Tall(Im m,int add){var o=new Im(m.W,m.H+add);var a=new float[4];var b=new float[4];for(int y=0;y<o.H;y++){float l=Map(y,225,250,add),r=Fold(y,193,258,1),z=Fold(y,217,249.5f,2);for(int x=0;x<o.W;x++){float t=SS(392,430,x);if(t<1)m.Get(x,l,a);if(t>0)m.Get(x,r,b);float t2=SS(1560,1640,x);if(t2>0){m.Get(x,z,a);for(int c=0;c<4;c++)b[c]+=(a[c]-b[c])*t2;}if(t<=0)Array.Copy(a,b,4);else if(t<1)for(int c=0;c<4;c++)b[c]=a[c]+(b[c]-a[c])*t;o.Put(x,y,b);}}return o;}
 static float Poly(float[] p,float x,float y){int hit=0;for(int u=0;u<4;u++)for(int v=0;v<4;v++){float X=x+(u+.5f)/4,Y=y+(v+.5f)/4;bool c=false;int n=p.Length/2;for(int i=0,j=n-1;i<n;j=i++)if((p[i*2+1]>Y)!=(p[j*2+1]>Y)&&X<(p[j*2]-p[i*2])*(Y-p[i*2+1])/(p[j*2+1]-p[i*2+1])+p[i*2])c=!c;if(c)hit++;}return hit/16f;}
 static Im Cut(Im m,float[] poly,int x0,int y0,int w,int h){var o=new Im(w,h);for(int y=0;y<h;y++)for(int x=0;x<w;x++){int i=((y+y0)*m.W+x+x0)*4,j=(y*w+x)*4;for(int c=0;c<3;c++)o.D[j+c]=m.D[i+c];o.D[j+3]=m.D[i+3]*Poly(poly,x+x0,y+y0);}return o;}
 static Im Lit(Im m){var o=new Im(m.W,m.H);for(int i=0;i<m.D.Length;i+=4){float v=Max(m,i);float w=1-SS(.25f,.55f,v);float[] g={.40f,.075f,.07f};for(int c=0;c<3;c++)o.D[i+c]=m.D[i+c]+(g[c]*(.75f+v)-m.D[i+c])*w;o.D[i+3]=m.D[i+3];}return o;}
 public static void All(string s,string o){
  var red=Widen(KeyBlack(Im.Load(s+"red.png")));var fr=FrontOf(red);red.Save(o+"Frame_Ally.png");fr.Save(o+"Frame_Ally_Front.png");
  Recolor(red,217,.95f,.88f).Save(o+"Frame_Enemy.png");Recolor(fr,217,.95f,.88f).Save(o+"Frame_Enemy_Front.png");
  Recolor(red,163,.80f,.86f).Save(o+"Frame_Neutral.png");Recolor(fr,163,.80f,.86f).Save(o+"Frame_Neutral_Front.png");
  var lo=Im.Load(s+"lotus.png");
  Cut(lo,new float[]{1773,324,1781,322,1811,340,1840,325,1848,329,1845,338,1811,375,1804,370,1776,333},1762,312,96,72).Save(o+"NextMark.png");
  float[] pl={524,76.5f,680,76.5f,688,82.5f,700,102.5f,727,120,702.5f,138,693,151.5f,683,160.5f,524,160.5f};var half=Cut(lo,pl,532,74,198,90);var bar=new Im(396,90);for(int y=0;y<90;y++)for(int x=0;x<198;x++)for(int c=0;c<4;c++){float v=half.D[(y*198+x)*4+c];bar.D[(y*396+198+x)*4+c]=v;bar.D[(y*396+197-x)*4+c]=v;}bar.Save(o+"Bar.png");Lit(bar).Save(o+"Bar_On.png");
  Fill(lo,new float[]{1760,316,1860,316,1860,340,1822,388,1800,388,1760,338},1758,312,1862,392);lo.Save(o+"Frame_Narration.png");Tall(lo,130).Save(o+"Frame_Narration_Tall.png");
  var hi=Im.Load(s+"hill.png");Patch(hi,1782,384,1868,458,-88,0);hi.Save(o+"Frame_System.png");}
 public static void Sheet(string o,string f,string who,string who2){using(var b=new Bitmap(1920,2900))using(var g=Graphics.FromImage(b)){g.Clear(Color.FromArgb(214,186,140));g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;Action<string,float,float,float,bool> D=(n,x,y,k,fl)=>{using(var i=Image.FromFile(n)){float w=i.Width*k,h=i.Height*k;if(fl)g.DrawImage(i,x+w,y,-w,h);else g.DrawImage(i,x,y,w,h);}};Action<string,float,float> P=(n,x,y)=>{using(var i=Image.FromFile(n))g.DrawImage(i,x,y,660,660);};
  float t=280;D(o+"Frame_Ally.png",10,t,.66f,false);P(who,45,t+440-70-660);D(o+"Frame_Ally_Front.png",10,t,.66f,false);
  t=980;D(o+"Frame_Enemy.png",10,t,.66f,true);P(who2,1215,t+440-70-660);D(o+"Frame_Enemy_Front.png",10,t,.66f,true);
  D(o+"Frame_Neutral.png",10,1420,.45f,true);D(o+"NextMark.png",1500,1440,1,false);D(o+"Bar.png",1350,1540,1,false);D(o+"Bar_On.png",1350,1640,1,false);
  D(o+"Frame_Narration.png",40,1720,.92f,false);D(o+"Frame_System.png",40,2210,.5f,false);D(o+"Frame_Narration_Tall.png",980,2210,.5f,false);D(o+"Frame_Ally_Front.png",10,2560,.66f,false);b.Save(f);}}
}
