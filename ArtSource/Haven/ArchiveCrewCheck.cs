#if UNITY_EDITOR
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyArchiveCrew()
    {
        const string original="guest.first-sailor-private",arrival="guest.replacement-private";
        var log=new HarborLog();
        var shop=log.Loft;
        Check(shop.FindNook(original,1,1)==1 && shop.Furnish(1,13,false,original),
            "the first guest mounts a design on a vacant shelf");
        int revision=shop.revision;
        Check(shop.FindNook(arrival,1,1)==2 && shop.FindNook(arrival,1,5)==3 &&
            !shop.Furnish(1,5,false,arrival) && !shop.Furnish(1,0,true,arrival) &&
            !shop.Furnish(1,5,false) && shop.revision==revision && shop.Nook(1)==14,
            "a reused seat and a pending invitation cannot overwrite an absent sailor");
        Check(shop.Furnish(2,8,false,arrival) && !shop.Furnish(4,5,false,arrival),
            "a new guest can claim an empty nook but not a second one");
        var saved=JsonUtility.FromJson<SaltLoft>(JsonUtility.ToJson(shop));
        Check(saved.FindNook(original,5,1)==1 && saved.FindNook(arrival,1,1)==2 &&
            saved.Furnish(1,17,false,original) && saved.Nook(1)==18 && saved.Nook(2)==9,
            "nook assignments follow their owners across reload and a different seat");
        Check(saved.Furnish(1,0,true,original) && saved.Furnish(2,0,true) &&
            saved.archive==9 && (saved.history&1<<17)!=0 && saved.FindNook(arrival,4,1)==4,
            "guest and keeper archive their designs and clear the saved assignment");
        var legacy=new SaltLoft{berths=new[]{1,2,3,4,5,6}};
        Check(legacy.FindNook(arrival,1,0)<0 && !legacy.Furnish(1,1,false,arrival) &&
            !legacy.Furnish(1,1,false) && legacy.Furnish(1,0,true) && legacy.FindNook(arrival,4,0)==1 &&
            legacy.Furnish(1,9,false,arrival) && legacy.Nook(1)==10 && legacy.archive==2,
            "unknown legacy owners require explicit keeper archival before reuse");

        const string proof="1132224";
        var board=new SignalTable();
        bool valid=board.Begin(7,16,0,710,13,1000,log.Theatre);
        foreach(char key in proof)valid&=board.Act(0,key-'1',1100);
        log.Theatre.File(board);
        Check(valid && board.won && log.Theatre.Room(16)?.trail==proof,"the keeper has a genuine saved proof");
        shop.wharf=12;shop.wharfHull=2;shop.edition=7;
        var card=new CoopSession.Berth{id=1,name="Archive",book=log,nookSlot=2,theatre=board};
        string guestPacket=card.Snapshot(false),ownerPacket=card.Snapshot(true);
        var visitor=JsonUtility.FromJson<CoopSession.Berth>(guestPacket);
        var keeper=JsonUtility.FromJson<CoopSession.Berth>(ownerPacket);
        Check(!guestPacket.Contains(original) && !guestPacket.Contains(arrival) &&
            !ownerPacket.Contains(original) && !ownerPacket.Contains(arrival) && visitor.nookSlot==0 && keeper.nookSlot==2 &&
            visitor.book.Loft.Nook(1)==14 && visitor.book.Loft.wharf==12 && visitor.book.Loft.wharfHull==2 &&
            visitor.book.Loft.edition==0 && keeper.book.Loft.edition==7,"no guest identities on either wire, public designs remain usable");
        Check(!guestPacket.Contains(proof) && !(visitor.book.Theatre.hatchCards?.Count>0) &&
            string.IsNullOrEmpty(visitor.theatre.route) && visitor.theatre.won && visitor.theatre.presses==7 &&
            visitor.book.Theatre.clear==log.Theatre.clear,"visitors see the finished room without the inputs or past solutions");
        Check(keeper.book.Theatre.Room(16)?.trail==proof && keeper.theatre.route==proof && board.route==proof &&
            shop.FindNook(original,4,0)==1 && card.Snapshot(false)==guestPacket,
            "projection never mutates stored proofs, guest bindings or live controls");
        var fresh=new SignalTable();
        Check(fresh.Begin(7,16,0,710,14,1000,keeper.book.Theatre) && fresh.proven && fresh.Act(1,28,1100) &&
            fresh.Act(1,4,1200) && fresh.stage==6 && fresh.mark==0,"a guest still receives one host-selected clue");
        var relay=card.theatre=new SignalTable();
        relay.Begin(5,1,0,16,1,900,keeper.book.Theatre);
        Check(relay.Act(1,28,901),"board the expedition");
        foreach(char leg in "13212")Check(relay.Act(relay.turn,leg-'1',902),"take one chart leg");
        var sealedLeg=JsonUtility.FromJson<CoopSession.Berth>(card.Snapshot(false)).theatre;
        Check(sealedLeg.route=="00002" && sealedLeg.samples==0 && relay.route=="13212",
            "keep the chart sealed and hand off the most recent sounding");
        Check(relay.Act(relay.turn,2,903) && relay.won,"dock after six legs");
        Check(JsonUtility.FromJson<CoopSession.Berth>(card.Snapshot(false)).theatre.route=="132123",
            "the expedition table still shares its public chart");
    }
}
#endif
