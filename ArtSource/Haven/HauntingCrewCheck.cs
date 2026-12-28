#if UNITY_EDITOR
using BelowTheSurface.Inventory;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyHauntingCrew()
    {
     for(int i=0;i<27;i++){
        var p=new Playbill();var t=new SignalTable();
        Check(t.Begin(2,i,0,172,1,100,p),"setup");
        Check(t.Act(0,(i+1)%3,1111),"wrong theory");
        for(int j=0;j<3;j++){
          var masked=t.ForVisitor();
          Check(SignalTable.Digit(masked.layout,j)==SignalTable.Digit(i,j)&&masked.layout<(j==0?3:j==1?9:27),"future apparatus hidden");
          Check(t.Act(0,SignalTable.Digit(i,j),1111),"inspect");
        }
        Check(t.won&&t.tilt==1&&t.fooled==0,"existing route");
        t=new SignalTable();t.Begin(2,i,0,0,1,100,p);
        Check(t.Act(0,3,101)&&t.tilt==1,"inspector caught us");
        for(int j=0;j<3;j++){
          long when=1800+j*3500-j*839;
          Check(t.Act(0,3,when)&&!t.Act(0,3,when+5),"timed trick and debounce");
        }
        p.File(t);Check(t.won&&p.bestIllusions==3&&p.question==i+1,"solo winning card");
        Check(JsonUtility.FromJson<Playbill>(JsonUtility.ToJson(p)).bestIllusions==3,"save");
        for(int s=0;s<4;s++){
          t=new SignalTable();t.Begin(2,i,0,s,100,1,p);
          Check(!t.Act(1,4,100)&&t.Act(1,28,100)&&!t.Act(1,3,100)&&!t.Act(0,0,100),"join, no outside votes, no multiplayer timing");
          Check(t.Act(0,4,100)&&t.Act(1,SignalTable.Digit(i,0),101)&&t.Act(1,SignalTable.Digit(i,1),102),"two investigator turns");
          Check(!t.FourthGuest&&!t.Act(0,5,103),"single opt-in insufficient");
          Check(t.Act(1,4,103)&&t.FourthGuest==(s==0),"unanimous and occasional");
          Check(!t.Act(1,4,104)&&t.Act(1,6,104)&&!t.FourthGuest&&!t.Act(1,6,104)&&t.Act(1,4,104),"revocation and duplicates");
          Check(t.Remove(1)&&t.Act(1,28,105)&&!t.FourthGuest,"seat reuse");
          Check(t.Act(1,4,106)&&t.Act(0,5,107)==(s==0)&&!t.FourthGuest,"witness once");
          Check(t.Act(t.turn,SignalTable.Digit(i,2),108)&&t.won&&!t.FourthGuest,"finish");
        }
     }
    }
}
#endif
