using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    // A pencil course only. The wheel, rudder, currents and physical stops
    // stay entirely under their ordinary simulation. Never steer for a player.
    internal sealed class IslandCourse
    {
        const int Grid=48;
        const float Margin=32;
        readonly SortedSet<(float score,int x,int z)> open=new();
        readonly Dictionary<Vector2Int,(float cost,Vector2Int parent)> visited=new();
        readonly List<Vector3> reverse=new();
        internal readonly List<Vector3> turns=new();
        Vector3 first,goal;
        int seed;
        internal bool Found {get;private set;}
        internal Vector3 Next=>turns.Count==0?goal:turns[0];

        internal static float Room(int seed,Vector3 p)
        {
            float gap=PassageAtlas.Distance(p);
            var bank=OffshoreBank.At(seed,p);
            if(bank.Exposed)gap=Min(gap,bank.BeachDistance(p));
            return gap;
        }

        internal static bool Clear(int seed,Vector3 start,Vector3 end)
        {
            int steps=Max(1,CeilToInt(Vector3.Distance(start,end)/10));
            // A course requested in shallow water may start inside the safety
            // margin. Only allow legs gaining water until the margin is met.
            float last=Min(Margin,Room(seed,start));
            for(int i=1;i<=steps;i++)
            {
                float gap=Room(seed,Vector3.Lerp(start,end,(float)i/steps));
                if(gap<last || gap<Margin && gap==last)return false;
                last=Min(gap,Margin);
            }
            return true;
        }
        Vector3 Point(Vector2Int p)=>first+new Vector3(p.x*Grid,0,p.y*Grid);
        public void Plot(int floor,Vector3 from,Vector3 to)
        {
            from.y=to.y=0;
            seed=floor;first=from;goal=to;
            turns.Clear();
            Found=Clear(seed,first,goal);
            if(Found)return;
            // A bounded search on the chart, followed by line-of-sight
            // shortening. Keep waypoints only at real changes of bearing.
            open.Clear();visited.Clear();reverse.Clear();
            visited.Add(default,(0,default));
            open.Add((Vector3.Distance(first,goal),0,0));
            for(int round=0;round<4096 && open.Count>0;round++)
            {
                var best=open.Min;open.Remove(best);
                var here=new Vector2Int(best.x,best.z);
                var p=Point(here);
                float cost=visited[here].cost;
                float remaining=Vector3.Distance(p,goal);
                if(remaining<Grid*2 && Clear(seed,p,goal))
                {
                    while(here!=Vector2Int.zero)
                    {
                        reverse.Add(Point(here));
                        here=visited[here].parent;
                    }
                    var last=first;
                    for(int i=reverse.Count-1;i>=0;i--)
                    {
                        var after=i>0?reverse[i-1]:goal;
                        if(Clear(seed,last,after))continue;
                        last=reverse[i];
                        turns.Add(last);
                    }
                    Found=true;
                    return;
                }
                for(int x=-1;x<=1;x++)
                for(int z=-1;z<=1;z++)
                {
                    if(x==0 && z==0)continue;
                    var next=here+new Vector2Int(x,z);
                    var q=Point(next);
                    if(ReturnCurrent.Radius(q)>ReturnCurrent.Warning)continue;
                    float length=cost+(x==0 || z==0?Grid:Grid*1.414214f);
                    bool seen=visited.TryGetValue(next,out var prev);
                    if(seen && prev.cost<=length+.001f || !Clear(seed,p,q))continue;
                    float estimate=Vector3.Distance(q,goal)*1.08f;
                    if(seen)open.Remove((prev.cost+estimate,next.x,next.y));
                    visited[next]=(length,here);
                    open.Add((length+estimate,next.x,next.y));
                }
            }
        }

        internal void Advance(int floor,Vector3 from,Vector3 to)
        {
            from.y=to.y=0;
            if(seed!=floor || (goal-to).sqrMagnitude>.01f)
            {
                Plot(floor,from,to);
                return;
            }
            if((from-first).sqrMagnitude>55*55)
            {
                if(!Found || !Clear(floor,from,Next))
                {
                    Plot(floor,from,to);
                    return;
                }
                first=from;
            }
            if(turns.Count>0 && (from-Next).sqrMagnitude<26*26)
            {
                var following=turns.Count>1?turns[1]:goal;
                if(Clear(floor,from,following))turns.RemoveAt(0);
                else if((from-Next).sqrMagnitude<6*6)Plot(floor,from,to);
            }
        }
    }
}
