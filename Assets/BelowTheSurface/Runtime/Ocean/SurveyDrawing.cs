using System;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    // Draw only in-game observations. Never accept pixels from the network.
    internal sealed class SurveyDrawing
    {
        const int Width=1024, Height=512;
        static readonly Color32 Ink=new(29,54,67,255), Sea=new(35,113,122,255), Rose=new(174,52,30,255),
            Shade=new(72,123,117,255), Graph=new(165,157,122,255), Light=new(254,238,194,255);
        readonly Color32[] pixels=new Color32[Width*Height];
        void Dab(int x,int y,int r,Color32 c)
        {
            for(int i=-r;i<=r;i++)for(int j=-r;j<=r;j++)
                if(i*i+j*j<=r*r && (uint)(x+i)<Width && (uint)(y+j)<Height)
                    pixels[x+i+Width*(y+j)]=c;
        }
        void Rule(Vector2 a,Vector2 b,Color32 ink,int pen=1,int dash=0)
        {
            int length=1+Mathf.CeilToInt(Vector2.Distance(a,b));
            for(int i=0;i<=length;i++)
            {
                if(dash>0 && i/dash%2!=0)continue;
                Vector2 w=Vector2.Lerp(a,b,(float)i/length);
                Dab(Mathf.RoundToInt(w.x),Mathf.RoundToInt(w.y),pen,ink);
            }
        }
        void Arc(Vector2 p,float r,Color32 c,int pen=1,float span=6.2831853f)
        {
            int count=Mathf.Max(16,(int)(r*span));
            for(int i=0;i<=count;i++)
            {
                float a=i*span/count;
                Dab((int)(p.x+r*Mathf.Cos(a)),(int)(p.y+r*Mathf.Sin(a)),pen,c);
            }
        }
        void Landmark(Vector2 o,int port)
        {
            void Mark(int x,int y,int a,int b,int w=1)=>Rule(o+new Vector2(x,y),o+new Vector2(a,b),Ink,w);
            Mark(-48,-25,48,-25);
            for(int i=0;i<5;i++)Mark(5*i-42,-29-i*3,34-i*7,-29-i*3,0);
            switch(port)
            {
                case 0:
                    Mark(-17,-25,-11,19,2);Mark(17,-25,11,19,2);
                    Mark(-16,19,16,19,2);Mark(-12,19,-12,33);Mark(12,19,12,33);
                    Mark(-16,33,0,43);Mark(16,33,0,43);Mark(-15,33,15,33);
                    Mark(-12,0,13,5,3);Mark(-14,-14,14,-9,3);
                    for(int j=0;j<5;j++)Mark(14,26,45,8+j*8,0);
                    Dab((int)o.x,(int)o.y+26,5,Rose);break;
                case 1:
                    for(int j=0;j<4;j++)Mark(-33+22*j,-25,-33+22*j,4,2);
                    Mark(-42,4,42,4,3);Mark(-36,4,-36,17);Mark(-6,4,-6,17);
                    Mark(-36,17,-6,17);Mark(6,4,18,47,2);Mark(31,4,18,47,2);
                    for(int j=0;j<4;j++)Mark(9+j*2,8+7*j,28-j*2,17+7*j);
                    break;
                case 2:
                    Mark(-29,-19,-29,14,2);Mark(29,-19,29,14,2);Mark(-35,14,35,14,2);
                    for(int j=0;j<3;j++){Mark(21*j-23,4,21*j-23,-9,4);Arc(o+new Vector2(21*j-22,-20),6,Ink);}
                    Mark(-35,14,0,25);Mark(35,14,0,25);break;
                case 3:
                    Mark(-40,-9,37,2,3);Mark(-40,-9,-33,11,2);Mark(-39,11,-17,7);
                    Mark(-7,-7,17,27,2);Mark(9,-3,17,27);Mark(35,-6,35,11);
                    Mark(-9,-8,-16,-21,2);break;
                case 4:
                    for(int j=-1;j<=1;j++){Mark(j*28,-25,j*28,19-10*Mathf.Abs(j),5);Arc(o+new Vector2(j*28,26-10*Mathf.Abs(j)),7,Rose);}
                    Mark(-37,-25,37,-25,3);break;
                default:
                    Mark(-38,-7,43,-7,2);Mark(-38,-7,-27,-24,2);Mark(43,-7,28,-24,2);
                    Mark(0,-7,0,41,2);Mark(0,40,29,2);Mark(29,2,0,0);Mark(-4,29,-27,0);Mark(-27,0,-4,0);break;
            }
        }
        void Compass(Vector2 p)
        {
            Arc(p,39,Ink);Arc(p,33,Sea,0);
            for(int i=0;i<32;i++)
            {
                float angle=Mathf.PI*i/16;
                var v=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                var n=new Vector2(v.y,-v.x);
                Rule(p+v*36,p+v*(i%4==0?45:39),Ink);
                if(i%4>0)continue;
                var tip=p+v*(i%8==0?46:27);
                Rule(tip,p+n*5,i==8?Rose:Ink,1);
                Rule(tip,p-n*5,Ink,0);Rule(tip,p,i==8?Rose:Sea,2);
            }
            Dab((int)p.x,(int)p.y,5,Rose);
        }
        void Trace(FieldAtlas data,int part,int high)
        {
            int offset=part*5, edge=part==0?69:512, end=edge+443;
            int source=part==0?data.first:data.middle;
            int goal=part==0?data.middle:data.last;
            int bow=(part==0?data.bow:data.second-1)-1;
            int level=part==0?0:33;
            var prev=new Vector2(edge,259+level);
            for(int i=1;i<=96;i++)
            {
                float t=i/96f;
                var here=new Vector2(edge+443*t,259+level+(1-2*part)*33*t+bow*61*4*t*(1-t));
                if(i%4!=0)Rule(prev,here,Rose,1);
                prev=here;
            }
            if(part==0)Landmark(new Vector2(edge+8,335+level),source);
            Landmark(new Vector2(end-8,part==0?391:335),goal);
            for(int i=0;i<6;i++)
            {
                var v=new Vector2(edge+i*443f/6,224);
                Rule(v,v-Vector2.up*151,Shade,0,4);
            }
            Rule(new Vector2(edge,195),new Vector2(end,195),Ink,1);
            prev=new Vector2(edge,part==0?179:152);
            for(int j=0;j<5;j++)
            {
                int k=j+offset;
                int x=edge+(j+1)*443/6;
                float t=(j+1)/6f;
                int y=(int)(259+level+(1-2*part)*33*t+bow*61*4*t*(1-t));
                bool read=k<data.readings;
                Arc(new Vector2(x,y),7,Ink);
                Dab(x,y,5,read?Rose:Light);
                if(!read || data.depths==null || data.depths.Length<=k)continue;
                var now=new Vector2(x,195-122f*data.depths[k]/high);
                for(int d=(int)prev.x;d<=x;d+=4)
                {
                    float z=Mathf.Lerp(prev.y,now.y,Mathf.InverseLerp(prev.x,x,d));
                    Rule(new Vector2(d,195),new Vector2(d,z),Shade,1);
                    Rule(new Vector2(d,z-6),new Vector2(d+9,60),Graph,0);
                }
                Rule(prev,now,Ink,2);
                Rule(now,new Vector2(x,y-11),Sea,0,5);
                Arc(now,5,Ink);Dab(x,(int)now.y,3,Light);
                prev=now;
            }
            if(data.Layer(offset)<0)return;
            for(int d=(int)prev.x;d<=end;d+=4)
            {
                float z=Mathf.Lerp(prev.y,152,Mathf.InverseLerp(prev.x,end,d));
                Rule(new Vector2(d,195),new Vector2(d,z),Shade,1);
                Rule(new Vector2(d,z-6),new Vector2(d+9,60),Graph,0);
            }
            Rule(prev,new Vector2(end,152),Ink,2);
            for(int j=0;j<3;j++)
            {
                int y=43+j*6+data.Layer(offset)*4;
                Rule(new Vector2(edge,y),new Vector2(end,y+2),j==1?Rose:Ink,0,9);
            }
        }
        // All three chart types use the same unmarked stock. Only this
        // deterministic grain and grid are shared. Keep ink in the instance.
        static Color32[] stock;
        static System.Random grain;
        static int prepared;
        internal static void PreparePaper(int rows=16)
        {
            if(prepared==Height)return;
            stock??=new Color32[Width*Height];
            grain??=new System.Random(742);
            int end=Math.Min(Height,prepared+rows);
            for(int y=prepared;y<end;y++)for(int x=0;x<Width;x++)
            {
                int dx=Math.Min(x,1023-x);
                int d=Math.Min(dx,Math.Min(y,511-y));
                int m=Math.Min(0,d-35)+grain.Next(-7,7)-Math.Max(0,14-Math.Abs(512-x));
                if(x%51==0 || y%51==0)m-=16;
                stock[x+y*Width]=new Color32((byte)(231+m),(byte)(208+m),(byte)(155+m),255);
            }
            prepared=end;
            if(prepared==Height)grain=null;
        }
        void Paper()
        {
            PreparePaper(Height);
            Array.Copy(stock,pixels,stock.Length);
            for(int inset=14;inset<=22;inset+=8)
            {
                var ll=new Vector2(inset,inset);var ur=new Vector2(1023-inset,511-inset);
                var lr=new Vector2(ur.x,ll.y);var ul=new Vector2(ll.x,ur.y);
                Rule(ll,lr,Ink);Rule(lr,ur,Ink);Rule(ur,ul,Ink);Rule(ul,ll,Ink);
            }
        }
        internal Texture2D Paint(FieldAtlas data)
        {
            Paper();
            for(int j=0;j<40;j++)
            {
                int x=26+j*25;
                Rule(new Vector2(x,489),new Vector2(x,484-j%4*4),Sea,j%4==0?1:0);
            }
            Compass(new Vector2(86,428));
            for(int j=0;j<11;j++)
            {
                var prev=new Vector2(149,399);
                for(int k=0;k<=52;k++)
                {
                    var p=new Vector2(153+k*5,390+Mathf.Sin(k*.21f+j*.13f)*23+j*4);
                    if(k>0)Rule(prev,p,Shade,0);
                    prev=p;
                }
            }
            if(data.Started)
            {
                int high=30;
                if(data.depths!=null)foreach(int depth in data.depths)high=Math.Max(high,depth);
                Trace(data,0,high);
                if(data.second>0)Trace(data,1,high);
                if(data.seam)
                {
                    var q=new Vector2(512,151);
                    Arc(q,27,Rose,2);Arc(q,23,Ink,1);
                    for(int j=0;j<3;j++)Rule(q+new Vector2(-14,j*7-7),q+new Vector2(14,j*7-7),j==data.plate?Rose:Ink,j==data.plate?3:1);
                }
            }
            else
            {
                for(int j=0;j<6;j++)
                {
                    var p=new Vector2(198+309*(j%3),296-141*(j/3));
                    Arc(p,67,Shade,0);Landmark(p,j);
                    if((data.archive&(31<<(j*5)))!=0)Arc(p,58,Rose,1);
                }
            }
            return Print();
        }
        // A field sketch of the same headland family used by OuterIsles.
        // Only the sight and paid-out length appear before the player's fix.
        void ShoreStudy(int style,int metres)
        {
            const int middle=772,water=224;
            Vector2 Pt(int x,int y)=>new(middle+x,water+y);
            for(int j=0;j<9;j++)
            {
                int x=-162+j*12,y=-8-j*7;
                Rule(Pt(x,y),Pt(-x+8,y),j%3==0?Sea:Graph,0,5+j*2);
            }
            bool arch=style is 3 or 4;
            bool ice=style>=6;
            int peak=style switch{0=>79,1=>103,2=>141,3=>132,4=>177,5=>168,_=>121};
            for(int x=-170;x<=170;x++)
            {
                float u=Mathf.Abs(x)/170f;
                float rough=Mathf.Sin(.25f*x+style)*4+Mathf.Cos(.57f*x)*2;
                float top=peak*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.27f,1,u)));
                if(ice)top*=.56f+.31f*Mathf.Cos(.18f*x)+.24f*Mathf.Sin(.075f*x+style);
                else top+=9*Mathf.Sin(.053f*x+style)+3*Mathf.Cos(.15f*x);
                int y=Mathf.Max(1,Mathf.RoundToInt(top+rough));
                int bottom=arch && Mathf.Abs(x)<42?(int)(peak*.68f*Mathf.Sqrt(1-x*x/1764f)):0;
                Rule(Pt(x,bottom),Pt(x,y),ice?Light:Shade,0);
                if(x%6==0)Rule(Pt(x,bottom),Pt(x,y*4/5),ice?Graph:Sea,0,5);
                if(arch && bottom>0)Dab(middle+x,water+bottom,2,Ink);
                Dab(middle+x,water+y,1,Ink);
                if(style==1 && x%8==0 && u<.74f)
                {
                    Rule(Pt(x-5,y),Pt(x,y+16),Ink,2);Rule(Pt(x+4,y),Pt(x,y+16),Ink,2);
                }
            }
            if(style is 0 or 4)
            {
                var peakPoint=Pt(0,peak+(style==0?22:6));
                if(style==0)Landmark(peakPoint,0);
                else
                {
                    Rule(peakPoint,peakPoint+Vector2.up*25,Ink,2);
                    Dab(middle,(int)peakPoint.y+25,6,Rose);
                }
            }
            if(style is 2 or 5)
                for(int k=-1;k<=1;k+=2)
                    for(int j=0;j<4;j++)Rule(Pt(k*38+j*3,peak-17),Pt(k*49+j*3,0),Light,j==0?2:1);
            Rule(Pt(-185,0),Pt(185,0),Ink,2);
            // Knots at one metre, longer lashings at five.
            int knots=Mathf.Clamp(metres,1,24);
            Rule(Pt(-163,-116),Pt(163,-116),Ink,2);
            for(int k=0;k<=knots;k++)
            {
                int x=-163+326*k/knots;
                int h=k%5==0?15:6;
                Rule(Pt(x,-116-h),Pt(x,-116+h),k%5==0?Rose:Ink,2);
            }
        }

        internal Texture2D Transect(Inventory.CurrentStudy data)
        {
            Paper();
            var pin=new Vector2(267,256);
            float reach=data.revealed?Mathf.Max(data.rope,(data.mark-data.origin).magnitude):20;
            Vector2 Locate(Vector3 p)
            {
                var distance=p-data.origin;
                return pin+new Vector2(distance.x,distance.z)*(179/Mathf.Max(1,reach));
            }
            Compass(pin);
            for(int r=60;r<=180;r+=60)Arc(pin,r,Graph);
            if(data.Sight(data.origin,out var shore))
            {
                var sight=shore.position-data.origin;
                var ray=new Vector2(sight.x,sight.z).normalized;
                var tip=pin+ray*204;
                Rule(pin+ray*49,tip,Shade,2,8);
                Arc(tip,9,Ink,2);
                Dab((int)tip.x,(int)tip.y,4,Sea);
                for(int j=0;j<36;j++)
                {
                    float angle=j*Mathf.PI/18;
                    Vector2 tick=new(Mathf.Sin(angle),Mathf.Cos(angle));
                    Rule(pin+tick*180,pin+tick*(j%3==0?193:185),j==0?Rose:Ink,j%3==0?2:1);
                }
            }
            if(data.revealed)
            {
                var guess=Locate(data.mark);var target=Locate(data.destination);
                Rule(pin,guess,Rose,1,7);Rule(pin,target,Sea,2,6);Rule(target,guess,Ink);
                Arc(target,10,Sea,3);Arc(guess,13,Rose,2);
                Rule(guess-Vector2.one*7,guess+Vector2.one*7,Rose,2);
                Rule(guess+new Vector2(-7,7),guess+new Vector2(7,-7),Rose,2);
            }
            if((data.shoal || data.known==0 && !data.revealed) && data.coastSide!=0)
            {
                ShoreStudy(shore.style,Mathf.RoundToInt(data.rope));
                return Print();
            }
            var start=new Vector2(774,258);
            Compass(start);
            for(int i=1;i<=3;i++)Arc(start,52*i,Graph);
            for(int k=0;k<3;k++)
            {
                var dye=k==0?Sea:k==1?Rose:Ink;
                var key=new Vector2(578,428-26*k);
                for(int j=0;j<=k;j++)Dab((int)key.x+11*j,(int)key.y,4,dye);
                if((data.known&(1<<k))==0)continue;
                var p=start;
                for(int i=1;i<=12;i++)
                {
                    var v=data.Path(k,i)-data.origin;
                    var next=start+new Vector2(v.x,v.z)*12;
                    Rule(p,next,dye,2);
                    if(i%3==0)Arc(next,i==12?9:4,dye,1);
                    p=next;
                }
            }
            return Print();
        }
        internal Texture2D Wake(Vector2[] line)
        {
            Paper();Compass(new Vector2(88,433));
            Vector2 Map(Vector2 p)=>new Vector2(102+17*p.y,254-p.x*9.58f);
            for(int i=0;i<3;i++)
            {
                var c=Map(new Vector2(i==1?-3.18f:3.18f,10+i*14));
                Rule(c-Vector2.up*42,c+Vector2.up*42,Sea,3);
                Arc(c,49,Graph);Arc(c,53,Graph);
            }
            for(int k=1;k<line.Length;k++)
            {
                var a=Map(line[k-1]);var b=Map(line[k]);
                Rule(a,b,Rose,2);
                if(k%4==0)Arc(a,6,Ink);
            }
            return Print();
        }
        Texture2D Print()
        {
            var texture=new Texture2D(Width,Height,TextureFormat.RGBA32,true){name="Survey sheets",wrapMode=TextureWrapMode.Clamp,anisoLevel=4};
            texture.SetPixels32(pixels);texture.Apply(true,true);
            return texture;
        }
    }
}
