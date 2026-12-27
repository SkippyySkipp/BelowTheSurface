#if UNITY_EDITOR
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyGuidanceCrew()
    {
        var bank=new FarSound{revision=2,throat=new Vector3(134,-14,28)};
        var vault=new TideVault{sound=bank};
        var card=new CoopSession.Berth{id=2,book=new HarborLog{passagePin=7}};
        Vector3 away=bank.throat+Vector3.right*103;
        const string escape="Low air   ·   Twin lights   ·   Turn left";
        bool Pin(float air)=>CoopSession.PitWaypoint(vault,card,away,air);
        string Warning()=>CoopSession.WarningControls(escape,card,17,63);
        Check(Pin(.36f) && !Pin(.35f) && !Pin(.15f) && Warning()==escape,
            "remote pit tracking yields at the return threshold");
        Check(CoopSession.InsidePit(bank,bank.throat+Vector3.up*4) &&
            CoopSession.InsidePit(bank,bank.throat+Vector3.down*FarSound.Span) &&
            !CoopSession.InsidePit(bank,bank.throat+Vector3.down*(FarSound.Span+1)) &&
            !CoopSession.PitWaypoint(vault,card,bank.throat,.9f),
            "pit markers never replace local pressure and valve warnings");
        card.link=new CoopSession.Pairing{kind=CoopSession.PairKind.Air,from=1,to=2,ticket=14};
        Check(!Pin(.75f) && Warning().StartsWith(escape) && Warning().Contains("[Y] Accept"),
            "incoming offer keeps the mine exit and acceptance key");
        card.link.agreed=true;
        Check(!Pin(.8f) && Warning().StartsWith(escape) && Warning().Contains("63 → 17") &&
            Warning().Contains("[Y] Release"),"recipient sees exit, both tanks and release");
        card.id=1;
        Check(Warning().Contains("17 → 63"),"donor sees correct tank direction");
        card.link.kind=CoopSession.PairKind.Line;
        Check(Warning().StartsWith(escape) && Warning().Contains("[Y] Release") && !Warning().Contains("→"),
            "taut tether keeps its release key without a false air transfer");
        card.link=null;
        card.lifting=true;
        Check(!Pin(.97f) && Warning().StartsWith(escape) && Warning().Contains("[L] Vent"),
            "vest vent remains visible alongside an urgent local warning");
        card.lifting=false;
        Check(Pin(.97f),"remote trail resumes after recovery");
        card.book.passagePin=0;
        Check(!Pin(.97f),"untracked pit stays quiet");
    }
}
#endif
