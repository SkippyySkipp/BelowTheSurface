#if UNITY_EDITOR
using System;
using System.Text;
using BelowTheSurface.Inventory;
using UnityEngine;

public partial class HousingCheck
{
    static string CastawayEscape(OffingBook book,int place,int kit,bool all=true,bool chart=true)
    {
        int seed=book.VoyageSeed(1,place,0);
        var shore=new CastawayRun(seed,book.escape);
        var code=new StringBuilder("S");
        void Step(char key)
        {
            if(!shore.Act(key))throw new InvalidOperationException("Castaway route at "+shore.at+" refused "+key);
            code.Append(key);
        }
        void Go(int cell)
        {
            while(shore.at%7!=cell%7)Step(shore.at%7<cell%7?'D':'A');
            while(shore.at/7!=cell/7)Step(shore.at<cell?'W':'S');
        }
        void Ford(char key)
        {
            while(shore.Ford!=3)Step('Q');
            Step(key);Step(key);
        }
        void Gather(int item)
        {
            if((shore.held&1<<item)!=0)return;
            Go(shore.stations[item]);Step('F');
        }
        Step((char)('1'+kit));
        for(int i=0;i<3;i++)if(i==kit || all)Gather(i*2);
        Go(10);Ford('W');
        for(int i=0;i<3;i++)if(i==kit || all)Gather(i*2+1);
        if(chart)Gather(6);
        Go(24);Ford('S');
        Go(CastawayRun.Wreck);Step('F');
        foreach(int wheel in kit==0?new[]{0,1,2}:kit==1?new[]{2,1,0}:new[]{1,0,2})
            while(shore.dials[wheel]!=0)Step((char)('1'+wheel));
        if(!shore.Built)throw new InvalidOperationException("Rig stayed loose");
        var boat=new SidePass(1,seed,kit,shore);
        code.Append('.').Append((char)('0'+kit)).Append("000000");
        while(!boat.lost && !boat.home && boat.ticks<360)
        {
            float diff=boat.Gate(boat.leg)-boat.x;
            int input=Mathf.Abs(diff)<.049f?1:diff>0?2:0;
            if(!boat.Move(input))break;
            code.Append((char)('0'+input));
        }
        return code.ToString();
    }
    void VerifyCastawayCrew()
    {
        var book=new HarborLog();
        var log=book.Offing;
        var camp=new CastawayRun(42,0);
        Check(!camp.Act('F') && !camp.Act('S') && !camp.Act('!') && camp.moves==0 && camp.held==0,
            "no launch without supplies, no walking offshore");
        Check(camp.Act('W') && camp.Ford==3 && camp.Act('Q') && !camp.Act('W') &&
            camp.Act('Q') && camp.Act('Q') && camp.Act('W') && camp.Act('W') && camp.at==24,
            "wait for the sandbar, then step clear even as the tide shifts");
        for(int i=camp.moves;i<CastawayRun.MaxMoves;i++)camp.Act('Q');
        Check(!camp.Act('Q') && camp.moves==CastawayRun.MaxMoves,"shore transcript has a bounded tide");
        int port=431;
        string departure=CastawayEscape(log,port,0);
        int split=departure.IndexOf('.');
        Check(!log.Save(book,1,port,"SF"+departure.Substring(split)) &&
            !log.Save(book,1,port,departure.Substring(0,split+1)+"1"+departure.Substring(split+2)) &&
            !log.Save(book,1,port,departure+"1") && log.revision==0 && log.escape==0,
            "a skipped camp, substituted rig or trailing input cannot log a win");
        Check(log.Save(book,1,port,departure) && log.escape==1 && log.shoreFinds==1 && log.shoreWins==1 &&
            log.shoreRoutes==0 && log.Best(1)>900,"first charted crossing grants the shore bonus and the next opening");
        var saved=JsonUtility.FromJson<OffingBook>(JsonUtility.ToJson(log));
        int initial=saved.VoyageSeed(1,port,0);
        Check(new CastawayRun(initial,saved.escape).held==1 && saved.shoreFinds==1 && saved.shoreWins==1,
            "windward camp retains a mast after reload");
        bool routes=true;
        // Traverse every directed pair of openings, including same-rig rematches.
        foreach(int kit in new[]{0,1,1,2,2,0,2,1,0})
        {
            string tape=CastawayEscape(saved,port,kit);
            routes&=tape.Length<=367 && saved.Save(book,1,port,tape) && saved.escape==kit+1;
        }
        Check(routes && saved.shoreRoutes==511 && saved.shoreFinds==7 && saved.shoreWins==10 &&
            saved.VoyageSeed(1,port,0)!=initial,"nine return combinations and a different rematch at the same island");
        bool possible=true;
        for(int previous=0;previous<=3;previous++)
        for(int kit=0;kit<3;kit++)
        for(int seed=-3;seed<=3;seed++)
        {
            var replay=new OffingBook{escape=previous};
            string tape=CastawayEscape(replay,seed,kit,false,false);
            possible&=replay.Save(book,1,seed,tape) && replay.shoreFinds==0 && replay.shoreWins==1;
        }
        Check(possible,"all three rigs can leave every opening without the optional chart or extra salvage");
        var practice=new OffingBook();
        Check(practice.Save(book,1,port,departure.Substring(split+1)) && practice.wins==1 && practice.shoreWins==0 && practice.escape==0 &&
            practice.shoreFinds==0 && practice.Best(1)<log.Best(1),"the original skiff practice cannot claim shore bonuses");
    }
}
#endif
