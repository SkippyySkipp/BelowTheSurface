#if UNITY_EDITOR
using System;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using UnityEngine;

public partial class HousingCheck
{
    // The second diver is already standing inside the skipper's house in the
    // shared-study fixture. Use the same host orders as an actual remote diver.
    void VerifyLockerCrew(CoopSession.Berth lodge,CoopSession.Berth visitor,
        FishingProfile owner,FishingProfile guest,Action<int,int,int> send)
    {
        var plan=lodge.book.Plan;
        var spot=lodge.World(new Vector3(-2.559f,plan.floor+.05f,plan.tier==1?-2.092f:-.719f));
        var look=lodge.Rotation*Vector3.left;
        bool Allowed(Vector3 at)=>(bool)Call(session,"CanUseLocker",visitor,at);
        Check(Allowed(spot) && CoopSession.FacingLocker(lodge,spot,look) &&
            !CoopSession.FacingLocker(lodge,spot,-look) && !Allowed(lodge.World(Vector3.back*15)),
            "visitor reaches the physical locker when facing it inside the lodge, never from the pier");
        var lobby=(SteamDiveLobby)Get(session,"steam");
        var previous=lobby.Mode;
        int dock=visitor.dock;
        try
        {
            lobby.Mode=SteamDiveLobby.Voyage.Competitive;
            send(68,1,0);
            Check(!visitor.locker && !Allowed(spot),"no competitive fittings");
            lobby.Mode=previous;
            visitor.dock=0;
            send(68,1,0);
            Check(!visitor.locker && !Allowed(spot),"standing inside without a berth is insufficient");
        }
        finally{lobby.Mode=previous;visitor.dock=dock;}
        int captain=owner.Optic,start=guest.Optic,change=start==0?1:0;
        int lamps=guest.LampLevel,vision=guest.VisionLevel,caseId=lodge.book.museum;
        long cash=guest.Balance;
        bool door=lodge.locker;
        send(68,2,0);
        send(69,change,start);
        Check(!visitor.locker && guest.Optic==start,"invalid latch command and closed rack refused");
        send(68,1,0);
        Check(visitor.locker && visitor.dressIndex==guest.SuitIndex && visitor.dressLens==start,
            "visiting diver sees their own suit and current mount");
        send(69,change,start+99);
        send(69,vision<2?-2:lamps+1,start);
        Check(guest.Optic==start && visitor.dressLens==start,"stale selection and unowned optics refused");
        send(69,change,start);
        Check(guest.Optic==change && visitor.dressLens==change && !guest.OpticOn &&
            owner.Optic==captain && lodge.locker==door,"fitting updates visitor and appearance only");
        send(62,1,0);
        send(54,caseId==1?2:1,lodge.book.museumRevision);
        Check(!visitor.icebox && lodge.book.museum==caseId,"locker access cannot open the galley or move the owner's case");
        send(69,start,change);
        send(68,0,0);
        Check(!visitor.locker && guest.Optic==start && visitor.dressLens==start &&
            guest.LampLevel==lamps && guest.VisionLevel==vision && guest.Balance==cash,
            "restoring a guest's gear leaves ownership and balance intact");
    }
}
#endif
