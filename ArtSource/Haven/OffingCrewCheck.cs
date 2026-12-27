#if UNITY_EDITOR
using System.Text;
using BelowTheSurface.Inventory;
using UnityEngine;

public partial class HousingCheck
{
    static string OffingEscape(OffingBook book,int kit,bool vent=false)
    {
        var dive=new OffingDive(book,kit);
        var code=new StringBuilder("D").Append((char)('0'+kit));
        while(!dive.home && !dive.lost)
        {
            bool below=dive.x<=dive.lip+93;
            char key=vent?OffingDive.Control(1,below?-1:1,false,dive.ticks==0):
                OffingDive.Control(-1,1,dive.ticks==0,false);
            if(!dive.Move(key))break;
            code.Append(key);
        }
        return code.ToString();
    }
    void VerifyOffingCrew()
    {
        var harbor=new HarborLog();
        var log=harbor.Offing;
        var start=new Vector3(87,-19,26);
        log.Remember(3,2,4,20,24,-14,new[]{start,start+Vector3.forward,start+Vector3.down*5},32,19,84,2,new[]{0,8,31});
        var copy=JsonUtility.FromJson<OffingBook>(JsonUtility.ToJson(log));
        Check(copy.safe==start && copy.safeAir==32 && copy.safeDepth==19 && copy.stamps[2]==31 &&
            copy.reserve==84 && copy.burden==2 && copy.track.Length==3,"private checkpoint and timed air alarm survive a reload");
        var plot=new OffingTrace(copy);
        Check(plot.timed && plot.End==31 && plot.At(0)==Vector3.zero && plot.At(4)==new Vector3(.5f,0,0) &&
            plot.At(44)==new Vector3(0,-5,0),"shared time and origin, interpolation and end hold");
        var older=new OffingBook();
        older.Remember(1,0,0,16,19,43,new[]{start,start+Vector3.forward});
        Check(!new OffingTrace(older).timed && older.Save(harbor,0,0,OffingEscape(older,0)),"legacy drill loads with estimated clock");
        for(int i=0;i<3;i++)
        {
            string lift=OffingEscape(log,i),vent=OffingEscape(log,i,true);
            Check(copy.Save(harbor,0,0,lift) && copy.Save(harbor,0,0,vent) &&
                !copy.Save(harbor,0,0,vent+"0") && !copy.Save(harbor,0,0,lift[..^1]),"both exits and exact finish "+i);
        }
        Check(copy.bellBest>0 && copy.ventBest>0 && copy.wins==6 && copy.taken==1 &&
            copy.Best(0)==Mathf.Max(copy.bellBest,copy.ventBest) && log.wins==0 && copy.burden==2,"two drill records, original load unchanged");
        int revision=copy.revision;
        Check(!copy.Save(harbor,0,0,"000000000000000") && !copy.Save(harbor,0,0,"D0ZZZ?ZZZZZZ") &&
            !copy.Save(harbor,0,0,"D3ZZZZZZZZZ") && copy.revision==revision,"no skiff, invalid input or invented suit");
        var holds=new OffingDive(copy,0);
        while(!holds.lost && !holds.home)holds.Move(OffingDive.Control(-1,1,false,false));
        Check(holds.lost && holds.x==OffingDive.BellX && holds.called<0 && holds.Air==0 &&
            !holds.Move('0'),"an uncalled bell cannot rescue a diver");
        var heavy=new OffingDive(copy,0);
        for(int i=0;i<30;i++)heavy.Move(OffingDive.Control(1,-1,false,false));
        Check(heavy.x<heavy.lip && heavy.Packed,"a laden diver cannot squeeze through the vent");
        for(int i=0;i<6;i++)heavy.Move(OffingDive.Control(1,-1,false,true));
        Check(!heavy.Packed && heavy.dropped==30 && heavy.x>=heavy.lip,"dropping practice cargo opens the vent");
        var early=new OffingDive(copy,0);
        var late=new OffingDive(copy,0);
        for(int i=0;i<copy.reserve;i++)
        {
            early.Move(OffingDive.Control(-1,1,i==0,false));
            late.Move(OffingDive.Control(-1,1,i==65,false));
        }
        Check(early.home && early.bell && early.Air>0 && late.lost && late.Wait>0,"identical swims, different bell timing");
        var slim=new OffingDive(copy,2);
        var spare=new OffingDive(copy,1);
        Check(!slim.Packed && spare.Packed && spare.initial>slim.initial && early.delay<spare.delay,"three separate training advantages");
        copy.Remember(8,0,0,1,120,367,new[]{start,start+Vector3.one},1,120,1,2,new[]{0,1});
        Check(!copy.Save(harbor,0,0,OffingEscape(copy,0)) && copy.Save(harbor,0,0,OffingEscape(copy,1,true)) &&
            copy.Save(harbor,0,0,OffingEscape(copy,1)) && copy.safe==start,"loan bottle keeps a late deep checkpoint playable");
    }
}
#endif
