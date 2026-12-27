#if UNITY_EDITOR
using UnityEngine;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;

public partial class HousingCheck
{
    void VerifyWreckCrew()
    {
        SignalTable Open(Playbill house,int design)
        {
            var table=new SignalTable();
            table.Begin(0,design,0,914,1,1000,house);
            table.Act(0,4,1001);
            return table;
        }
        bool Swim(SignalTable t,int useGaps)
        {
            bool Press(int key)=>t.Act(t.turn,key,1200);
            if(t.OutsideHull && !Press(8))return false;
            int direction=t.wreckRow==0?1:-1;
            for(int leg=0;leg<12 && !t.End;leg++)
            {
                if(t.wreckRow==0)direction=1;
                if(t.wreckRow==10)direction=-1;
                int frame=(t.wreckRow+direction)/2;
                bool low=(useGaps&(1<<frame))!=0;
                if(low!=t.wreckLow && !Press(12))return false;
                int lane=low?t.WreckGap(frame):t.Safe(frame);
                for(int x=0;x<2 && t.wreckLane!=lane;x++)if(!Press(t.wreckLane<lane?9:8))return false;
                int move=direction>0?11:10;
                if(!Press(move) || !t.End && !Press(move))return false;
            }
            return t.won && t.wreckGates==31 && t.step==5 && t.tilt==0;
        }
        var hull=new DivePlot{kind=1,holes=7,first=2,roll=-88,tint=2,lenses=39,opened=true,flood=7};
        string original=JsonUtility.ToJson(hull);
        var book=new Playbill();
        book.FitBorrowed(hull);
        var swim=Open(book,8);
        Check(swim.SwimCopy && swim.WreckRoll==-88 && swim.WreckCuts==7 && swim.WreckFirst==2 &&
            swim.WreckTint==2 && swim.WreckLight(0)==3 && swim.WreckLight(1)==1 && swim.WreckLight(2)==2,
            "negative roll, three cuts and lens positions survive a copy");
        Check(swim.Act(1,28,1002) && !swim.Act(1,5,1003) && !swim.Act(1,11,1004) &&
            swim.Act(0,5,1005) && swim.Act(0,5,1006) && swim.OutsideHull && swim.wreckEntry==2,
            "keeper picks a real side entrance and guests wait their turn");
        Check(swim.Act(0,3,1010) && !swim.copy && swim.Act(1,3,1010) && swim.copy &&
            swim.Remove(1) && swim.Act(1,28,1011) && !swim.copy && !swim.VotedWreck(1),
            "departure and rejoining invalidate the seat's old sharing choice");
        Check(swim.Act(1,3,1012) && swim.copy && Swim(swim,21) && swim.score==7 &&
            SignalTable.ValidTracing(swim.route) && !swim.Act(1,8,1210),"side entry revisits a frame without a second stamp");
        book.File(swim);
        string shared=book.tracing;
        Check(JsonUtility.ToJson(hull)==original && shared==swim.route && book.tracedEntry==2,
            "only the opted-in route is filed, with the source hull untouched");
        book=JsonUtility.FromJson<Playbill>(JsonUtility.ToJson(book));
        var adopted=Open(book,8);
        Check(adopted.HasTracing && adopted.formerEntry==2 && adopted.formerStrokes==swim.wreckStrokes &&
            adopted.Act(0,6,1010) && adopted.SealedPass && adopted.Act(0,6,1011) &&
            adopted.wreckRule==2 && adopted.WreckGuide(0)==adopted.WreckGap(0),"promote a proved route after reload");
        Check(adopted.Act(0,3,1012) && Swim(adopted,21) && adopted.score==10 && adopted.RouteDelta==0,
            "make the shortcut official for a fresh crew");
        var compare=Open(book,8);
        Check(compare.Act(0,3,1012) && Swim(compare,0) && compare.RouteDelta==3,
            "compare exactly the three different first-pass crossings");
        var plain=Open(book,8);
        Check(Swim(plain,0) && !plain.copy && plain.route=="" && plain.RouteDelta<0,"no private recording");
        book.File(plain);
        Check(book.tracing==shared && Open(book,9).formerRoute==null,"a private run keeps the prior public example isolated by plan");
        var closed=Open(book,8);
        closed.Act(0,6,1010);
        closed.Act(0,12,1011);
        for(int n=0;n<3;n++)closed.Act(0,11,1012+n);
        Check(closed.lost && !closed.won && closed.tilt==3 && closed.step==0 && closed.wreckRow==0 &&
            !closed.Act(0,5,1019),"three impacts against a sealed gate break only the practice parcel");
        var joining=Open(book,8);
        joining.Act(0,3,1010);
        int start=joining.Safe(0);
        if(start!=1)joining.Act(0,start==0?8:9,1011);
        joining.Act(0,11,1012);
        Check(joining.step==1 && joining.route.Length==5 && joining.Act(3,28,1013) && joining.route=="" &&
            !joining.copy && !joining.Act(3,3,1014) && !joining.Act(0,6,1014),"joining mid-route clears an incomplete trace and locks the rule");
        book.tracing="10983";
        Check(!Open(book,8).HasTracing,"invalid route never becomes a guide");
        int solved=0;
        for(int cuts=0;cuts<8;cuts++)
        for(int design=0;design<27;design++)
        {
            hull.holes=cuts;hull.roll=(design%3-1)*83;hull.first=design/9;
            var board=new Playbill();
            board.FitBorrowed(hull);
            int count=2+HarborLog.Bits(cuts);
            int seen=0;
            for(int i=0;i<count;i++)
            {
                var run=Open(board,design);
                for(int j=0;j<i;j++)run.Act(0,5,1002);
                if(run.wreckEntry>=2 && (cuts&(1<<(run.wreckEntry-2)))==0)continue;
                if((seen&(1<<run.wreckEntry))!=0)continue;
                seen|=1<<run.wreckEntry;
                if(Swim(run,(design+cuts+i)%32))solved++;
            }
        }
        Check(solved==756,"all 756 combinations of setup, cut mask and entrance are swimmable");
    }
}
#endif
