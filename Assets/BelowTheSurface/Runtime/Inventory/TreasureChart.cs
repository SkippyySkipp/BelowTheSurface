using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Inventory
{
    // North-up plot of the actual shelf, sampled only when the journal is opened.
    internal sealed class TreasureChart : VisualElement
    {
        const int Columns=48, Rows=22;
        readonly float[,] depths=new float[Columns+1,Rows+1];
        readonly Label legend=new(), caption=new();
        Vector2 cross,bearing;
        float stride,interval;
        static readonly Color Gold=new Color32(255,186,85,255), Mint=new Color32(113,243,226,255);

        internal TreasureChart()
        {
            name="treasure-chart";
            style.height=340;
            style.marginLeft=12;
            style.marginRight=12;
            style.justifyContent=Justify.SpaceBetween;
            legend.style.color=Mint;
            caption.style.color=Gold;
            caption.style.alignSelf=Align.FlexEnd;
            Add(legend); Add(caption);
            generateVisualContent+=Draw;
        }

        internal void Plot(Transform diver,Vector3 target,string destination="Royal chest")
        {
            var delta=target-diver.position;
            stride=Mathf.Max(1,Mathf.Abs(delta.x)/38,Mathf.Abs(delta.z)/16);
            var center=(diver.position+target)*.5f;
            cross=new Vector2(delta.x,-delta.z)*(.5f/stride);
            bearing=new Vector2(diver.forward.x,-diver.forward.z).normalized;
            float sea=OceanRenderer.Active.Settings.waterLevel;
            float min=float.MaxValue,max=float.MinValue;
            for(int y=0;y<=Rows;y++)
                for(int x=0;x<=Columns;x++)
                {
                    var p=center+new Vector3(x-Columns*.5f,0,Rows*.5f-y)*stride;
                    float d=sea-Seafloor.Height(p);
                    depths[x,y]=d;
                    min=Mathf.Min(min,d);
                    max=Mathf.Max(max,d);
                }
            interval=Mathf.Max(.45f,(max-min)/11);
            legend.text=$"NORTH ↑     ·     Diver and heading     ·     Grid {stride*4:0.#} m";
            caption.text=$"×   {destination}     ·     {sea-target.y:0} m deep";
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext ctx)
        {
            var pen=ctx.painter2D;
            Vector2 center=contentRect.center;
            var scale=new Vector2((contentRect.width-24)/Columns,(contentRect.height-64)/Rows);
            Vector2 Grid(float x,float y)=>center+Vector2.Scale(new Vector2(x-Columns*.5f,y-Rows*.5f),scale);
            void Line(Vector2 a,Vector2 b){pen.MoveTo(a);pen.LineTo(b);}
            void Start(Color c,float w){pen.BeginPath();pen.strokeColor=c;pen.lineWidth=w;}
            Start(new Color(.8f,.93f,1,.13f),1);
            for(int i=0;i<=Columns;i+=4)Line(Grid(i,0),Grid(i,Rows));
            for(int i=1;i<=Rows;i+=4)Line(Grid(0,i),Grid(Columns,i));
            pen.Stroke();
            Start(new Color(.32f,.83f,.84f,.39f),1.35f);
            for(int y=0;y<Rows;y++)
                for(int x=0;x<Columns;x++)
                {
                    float a=depths[x,y],b=depths[x+1,y],c=depths[x+1,y+1],d=depths[x,y+1];
                    float low=Mathf.Min(Mathf.Min(a,b),Mathf.Min(c,d));
                    float high=Mathf.Max(Mathf.Max(a,b),Mathf.Max(c,d));
                    float firstBand=Mathf.Ceil(low/interval);
                    for(int band=0;band<12;band++)
                    {
                        float h=(firstBand+band)*interval;
                        if(!(h<high))break;
                        Vector2 first=default;
                        bool paired=false;
                        void Edge(float s,float t,Vector2 from,Vector2 to)
                        {
                            if((s<=h)==(t<=h))return;
                            var p=Vector2.Lerp(from,to,(h-s)/(t-s));
                            if(paired)Line(first,p);
                            else first=p;
                            paired=!paired;
                        }
                        Edge(a,b,Grid(x,y),Grid(x+1,y));
                        Edge(b,c,Grid(x+1,y),Grid(x+1,y+1));
                        Edge(c,d,Grid(x+1,y+1),Grid(x,y+1));
                        Edge(d,a,Grid(x,y+1),Grid(x,y));
                    }
                }
            pen.Stroke();
            Vector2 v=Vector2.Scale(cross,scale),start=center-v,end=center+v;
            Start(Gold,2);
            float length=v.magnitude*2;
            for(float t=16;t<length-15;t+=13)
                Line(Vector2.Lerp(start,end,t/length),Vector2.Lerp(start,end,(t+6)/length));
            pen.Stroke();
            Start(Gold,4);
            Line(end-new Vector2(9,9),end+new Vector2(9,9));
            Line(end-new Vector2(9,-9),end+new Vector2(9,-9));
            pen.Stroke();
            var f=Vector2.Scale(bearing,scale).normalized;
            var wing=new Vector2(f.y,-f.x)*8;
            Start(Mint,3);
            pen.MoveTo(start+f*12);pen.LineTo(start-f*8+wing);
            pen.LineTo(start-f*5);pen.LineTo(start-f*8-wing);pen.ClosePath();pen.Stroke();
        }
    }
}
