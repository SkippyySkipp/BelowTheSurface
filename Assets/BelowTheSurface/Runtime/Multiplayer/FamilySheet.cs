using BelowTheSurface.Ocean;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    // Rebuild a plate on demand from the existing reserve record. The marks stay
    // on paper, never in the nursery, specimen list or player photo collection.
    internal sealed class FamilySheet
    {
        internal const int W=1152,H=524,SourceW=768,SourceH=448;
        static readonly Color32 Ink=new(35,54,63,255),Sea=new(28,108,114,255),Rust=new(155,57,36,255),
            Chalk=new(255,243,201,255),Gold=new(210,137,36,255),Pencil=new(134,120,91,255);
        readonly Color32[] sheet=new Color32[W*H];
        Color32[] fish;
        int left,right,top,bottom;
        uint seed;
        internal static int Sightings(SilverRun run)=>run==null || string.IsNullOrEmpty(run.founder)?
            0:run.notes&((1<<Clamp(run.offspring,0,3))-1);
        internal static bool Unlocked(SilverRun r,int page)=>page==3?Sightings(r)==7:
            page is >=0 and <3 && (Sightings(r)&1<<page)!=0;
        // Same measured lengths as the free-swimming family in CoveView.
        internal static int LengthCm(int page)=>RoundToInt(41.6f+7.9f*page);
        internal static string Study(int page)=>page==0?"Gold ribbon":page==1?"Gill detail":"Tail markings";
        internal static string Location(int page)=>page switch
        {
            0=>"Look southwest, by the outer loop.",
            1=>"Follow the middle loop southwest of the post.",
            _=>"Look just south of the post on the inner loop."
        };
        static byte Byte(int n)=>(byte)(n<0?0:n>255?255:n);
        static Color32 Mix(Color32 a,Color32 b,int d)=>new(
            Byte(a.r+((b.r-a.r)*d>>8)),Byte(a.g+((b.g-a.g)*d>>8)),Byte(a.b+((b.b-a.b)*d>>8)),255);
        int Grain()
        {
            seed=unchecked(seed*1664525u+1013904223u);
            return (int)(seed>>24);
        }
        void Touch(int x,int y,Color32 ink,int strength=256)
        {
            if((uint)x>=W || (uint)y>=H)return;
            int i=y*W+x;
            sheet[i]=strength>=256?ink:Mix(sheet[i],ink,strength);
        }
        void Spot(int x,int y,int size,Color32 color,int strength=256)
        {
            for(int v=-size;v<=size;v++)for(int u=-size;u<=size;u++)
                if(v*v+u*u<=size*size)Touch(x+u,y+v,color,strength);
        }
        void Pen(int x,int y,int xx,int yy,Color32 color,int tip=0,int dash=0)
        {
            int length=Max(1,Max(Abs(x-xx),Abs(y-yy)));
            for(int k=0;k<=length;k++)if(dash==0 || k/dash%2==0)
                Spot(x+k*(xx-x)/length,y+k*(yy-y)/length,tip,color,182+(Grain()>>2));
        }
        void Circle(int x,int y,int r,Color32 color,int tip=0)
        {
            int n=Max(48,r*7);
            for(int k=0;k<n;k++)
            {
                float a=k*2*PI/n;
                Spot(x+RoundToInt(Cos(a)*r),y+RoundToInt(Sin(a)*r),tip,color);
            }
        }
        void Stock()
        {
            for(int y=0;y<H;y++)
            {
                int fibre=(Grain()>>6)-2;
                for(int x=0;x<W;x++)
                {
                    int edge=Min(Min(x,W-1-x),Min(y,H-1-y));
                    int grain=(Grain()>>4)-8+fibre-Max(0,33-edge);
                    if(x%48==0 || y%48==0)grain-=9;
                    sheet[y*W+x]=new Color32(Byte(240+grain),Byte(220+grain),Byte(172+grain),255);
                }
            }
            for(int n=12;n<=17;n+=5)
            {
                Pen(n,n,W-n,n,Pencil);Pen(n,H-n,W-n,H-n,Pencil);
                Pen(n,n,n,H-n,Pencil);Pen(W-n,n,W-n,H-n,Pencil);
            }
            for(int i=0;i<710;i++)Spot(22+Grain()*4+Grain()/3,25+Grain()*9/5,Grain()/122,Pencil,27);
        }
        static bool Key(Color32 p)=>p.a<40 || p.r>=208 && p.b>=208 && p.g<68;
        bool Specimen(Color32[] pixels)
        {
            if(pixels==null || pixels.Length!=SourceW*SourceH)return false;
            fish=pixels;left=SourceW;right=-1;bottom=SourceH;top=-1;
            for(int y=0;y<SourceH;y++)for(int x=0;x<SourceW;x++)
            {
                int i=y*SourceW+x;
                if(Key(fish[i])){fish[i]=default;continue;}
                left=Min(x,left);right=Max(x,right);bottom=Min(y,bottom);top=Max(y,top);
            }
            return right-left>10 && top-bottom>4 && (left>0 || right<SourceW-1 || bottom>0 || top<SourceH-1);
        }
        Color32 Source(int x,int y)=>(uint)x<SourceW && (uint)y<SourceH?fish[y*SourceW+x]:default;
        static int Contrast(Color32 a,Color32 b)=>Abs(a.r-b.r)+Abs(a.g-b.g)+Abs(a.b-b.b);
        void Pigment(int x,int y,int u,int v)
        {
            Color32 p=Source(u,v);
            if(p.a==0)
            {
                if(Source(u+2,v-2).a!=0)Touch(x,y,Ink,135);
                else if(Source(u-4,v+6).a!=0)Touch(x,y,Pencil,104);
                return;
            }
            var a=Source(u-2,v);var b=Source(u+2,v);var c=Source(u,v+2);var d=Source(u,v-2);
            if(a.a==0 || b.a==0 || c.a==0 || d.a==0){Touch(x,y,Ink,221);return;}
            int edge=Max(Contrast(a,b),Contrast(c,d));
            int stroke=Grain()>>4;
            int tone=stroke-7;
            var wash=new Color32(Byte((p.r&248)+tone+8),Byte((p.g&248)+tone+5),Byte((p.b&248)+tone),255);
            // Cross-hatching follows the shadow side of actual fins and cheek folds.
            int shade=p.r+2*p.g+p.b;
            if((x+y*2)%13<2 && shade<455 || (x*2-y+H)%17<2 && shade<300)wash=Mix(wash,Ink,100);
            if(edge>88)wash=Mix(wash,Ink,Min(179,edge/2));
            else if(stroke==15 && p.r>143)wash=Mix(wash,Chalk,61);
            Touch(x,y,wash,228+stroke);
        }
        void Portrait(int x,int y,float scale)
        {
            int rx=CeilToInt((right-left)*scale*.5f)+6,ry=CeilToInt((top-bottom)*scale*.5f)+6;
            int mid=(left+right)/2,level=(top+bottom)/2;
            for(int j=-ry;j<=ry;j++)for(int i=-rx;i<=rx;i++)
                Pigment(x+i,y+j,mid+RoundToInt(i/scale),level+RoundToInt(j/scale));
        }
        void Numeral(int x,int y,int page)
        {
            Circle(x,y,24,Rust,1);Circle(x,y,20,Rust);
            for(int i=0;i<=page;i++)
            {
                int u=x+7*i-page*7/2;
                Pen(u,y-10,u,y+10,Rust,1);
                Pen(u-3,y-10,u+3,y-10,Rust,1);Pen(u-3,y+10,u+3,y+10,Rust,1);
            }
        }
        // Ink the few labels directly into the page, so scaling the observatory
        // never detaches measurements from their ruling or changes the line breaks.
        static string Strokes(char c)=>c switch
        {
            '0' or 'O'=>"010516768581701001", '1'=>"144640 1070", '2'=>"0516768584230080",
            '3'=>"067685847343 7382817000", '4'=>"60660282", '5'=>"8606037382817000",
            '6'=>"8616050110708182731303", '7'=>"068620", '8'=>"73848576160504137382817010010213",
            '9'=>"00708185761605041383", 'A'=>"004680 2363", 'C'=>"8676160501107081",
            'D'=>"00066685816000", 'G'=>"861605011070818343", 'H'=>"0006 8086 0383",
            'E'=>"86060080 0363", 'F'=>"000686 0363",
            'I'=>"1676 4640 1070", 'L'=>"060080", 'M'=>"0006438680", 'N'=>"00068086",
            'P'=>"00067685837303", 'R'=>"00067685837303 4370", 'S'=>"861605136382711000",
            'T'=>"0686 4640", 'V'=>"064086", 'W'=>"0610437086", 'Y'=>"064386 4340",
            _=>""
        };
        void Caption(string word,int x,int y,Color32 ink,int size=2)
        {
            int pitch=size*7;
            x-=word.Length*pitch/2;
            foreach(char c in word)
            {
                int px=0,py=0;
                bool move=true;
                var path=Strokes(c);
                for(int n=0;n<path.Length;)
                {
                    if(path[n]==' '){n++;move=true;continue;}
                    int xx=path[n++]-'0',yy=path[n++]-'0';
                    int u=x+(xx*size+yy)/2,v=y+yy*size;
                    if(!move)Pen(px,py,u,v,ink,1);
                    px=u;py=v;move=false;
                }
                x+=pitch;
            }
        }
        void Ruler(int x,int y,int width,int page)
        {
            int cm=LengthCm(page);
            Pen(x-width/2,y,x+width/2,y,Ink,1);
            for(int i=0;i<=cm;i++)
            {
                int at=x-width/2+i*width/cm;
                Pen(at,y,at,y+(i%10==0?16:i%5==0?10:5),i%10==0?Rust:Ink,i%5==0?1:0);
            }
            for(int i=0;i<cm;i+=20)Pen(x-width/2+i*width/cm,y-5,x-width/2+Min(i+10,cm)*width/cm,y-5,Sea,2);
            Caption(cm+" CM",x,y-36,Ink);
        }
        void Path(SilverRun run,int x,int y,int page,float scale)
        {
            for(int k=0;k<3;k++)
            {
                if(!Unlocked(run,k))continue;
                Color32 color=k==0?Sea:k==1?Rust:Ink;
                for(int j=0;j<=94;j++)
                {
                    var p=run.Kin(k,20f,j*.117f);
                    int u=x+RoundToInt((p.x+2.96f)*scale),v=y+RoundToInt((p.z+4.62f)*scale);
                    if(j==0){Spot(u,v,6,color);Spot(u,v,2,Chalk);}
                    else if(j%4!=0)Spot(u,v,page==k || page==3?2:1,color);
                }
            }
        }
        void Inset(int page,float scale)
        {
            int u=left+RoundToInt((right-left)*(page==0?.52f:page==1?.723f:.272f));
            int lo=SourceH,hi=-1;
            for(int v=bottom;v<=top;v++)if(Source(u,v).a>0){lo=Min(lo,v);hi=Max(hi,v);}
            int center=hi<lo?(bottom+top)/2:(lo+hi)/2;
            if(page==0)
            {
                // Seek actual gold pigment in the middle of the flank. The ribbon
                // spacing changes with the founder, so a fixed inset can miss it.
                int score=0;
                for(int j=-(top-bottom)/10;j<=(top-bottom)/10;j++)
                for(int i=-(right-left)/9;i<=(right-left)/9;i++)
                {
                    int sx=(left+right)/2+i,sy=(bottom+top)/2+j;
                    var p=Source(sx,sy);
                    if(p.a==0 || p.g<70)continue;
                    int value=2*p.r+p.g-3*p.b-Abs(i)/2-Abs(j);
                    if(value<=score)continue;
                    score=value;u=sx;center=sy;
                }
            }
            int px=410+RoundToInt((u-(left+right)/2)*scale),py=280+RoundToInt((center-(bottom+top)/2)*scale);
            int x=958,y=341;
            Circle(px,py,38,Chalk,2);Circle(px,py,38,Rust,1);
            Pen(px+38,py,773,py,Rust,1,7);Pen(773,py,x-118,y,Rust,1,7);
            float zoom=Max(scale*3,1.23f);
            for(int j=-113;j<=113;j++)for(int i=-113;i<=113;i++)if(i*i+j*j<=113*113)
            {
                Touch(x+i,y+j,Chalk,133);
                Pigment(x+i,y+j,u+RoundToInt(i/zoom),center+RoundToInt(j/zoom));
            }
            Circle(x,y,113,Ink,1);Circle(x,y,118,Rust,1);
            for(int k=0;k<5;k++)
            {
                var sample=Source(u+(k-2)*6,center);
                if(sample.a==0)sample=k%2==0?Sea:Gold;
                for(int j=0;j<16;j++)Pen(861+41*k,194+j,888+41*k+Grain()%5,194+j,sample);
            }
        }
        internal Color32[] Draw(Color32[] pixels,SilverRun run,int reserve,int page)
        {
            if(!Unlocked(run,page) || !Specimen(pixels))return null;
            seed=unchecked((uint)(reserve+run.skin*531+page*3917));Stock();
            if(page==3)
            {
                float max=Min(317f/(right-left),228f/(top-bottom));
                for(int i=0;i<3;i++)
                {
                    int x=212+364*i;
                    if(i>0)Pen(x-182,131,x-182,468,Pencil,0,5);
                    float scale=max*LengthCm(i)/LengthCm(2);
                    Portrait(x,298,scale);
                    Numeral(x,459,i);Ruler(x,154,RoundToInt(scale*(right-left)),i);
                }
                Path(run,W/2,65,3,28);
                Caption("FAMILY "+run.skin,212,60,Rust);
                Caption("SWIM PATHS",940,60,Sea);
            }
            else
            {
                float scale=Min(683f/(right-left),324f/(top-bottom));
                Portrait(410,280,scale);
                Numeral(73,457,page);
                Caption("FAMILY "+run.skin,187,463,Ink);
                Caption("RELEASED ON VOYAGE "+Max(0,run.launched),560,463,Sea);
                Ruler(410,74,RoundToInt(scale*(right-left)),page);
                Pen(802,43,802,483,Pencil,0,6);
                Inset(page,scale);Path(run,958,109,page,40);
                Caption("SWIM PATHS",958,32,Sea);
            }
            return sheet;
        }
    }
}
