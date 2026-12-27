using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        static bool AtCup(Diver d,DivePlot site)
        {
            var point=site.Den+Vector3.up*.251f;
            var eye=d.Motor.View;
            return (point-eye.position).sqrMagnitude>=1.36f*1.36f && Aimed(eye,point,3.3f,.896f);
        }
        void TendPuzzle(DivePlot site,int id)
        {
            var puzzle=site.puzzle;
            if(puzzle==null || !site.Named || !peers.TryGetValue(id,out var keeper) ||
                puzzle.placed==puzzle.props && puzzle.copy==0)return;
            bool quiet=true;
            foreach(var other in peers.Values)
                if((other.Diver.Body.position-site.Den).sqrMagnitude<11*11){quiet=false;break;}
            if(puzzle.Step(FulmarLine.Clock,quiet,CanVisit(keeper.Diver) && AtCup(keeper.Diver,site)))
            {
                site.revision++;
                keeper.Diver.Profile.SaveHarbor();nextHarbor=0;
            }
        }
        void PuzzleOrder(int id,Peer visitor,DivePlot site,CoopInput input)
        {
            if(id!=input.rescueTarget || !site.Named || !CanVisit(visitor.Diver) || !AtCup(visitor.Diver,site) ||
                FieldFocus(visitor.Diver,site)!=5 || visitor.Diver.Profile.Harbor.Cove(input.aquarium)!=site)return;
            var puzzle=site.Puzzle;
            int before=puzzle.shown;
            if(!puzzle.Act(input.slot,input.specimen,site.seed,FulmarLine.Clock))return;
            site.revision++;
            visitor.Diver.Profile.SaveHarbor();nextHarbor=0;
            Tell(id,input.slot switch
            {
                80=>"Leave eleven metres of quiet water. Come back to see the arrangement.",
                81 when before!=2 && puzzle.shown==0=>"Try the sequence again.",
                81 when puzzle.Learnt=>"The latch is familiar. Assemble the drum.",
                81=>"The tenant watches the brass tabs.",
                82=>"Keep the drum in sight as it repeats the sequence.",
                _=>"A new sequence is ready."
            });
        }
        sealed partial class CoveView
        {
            Transform playground,puzzleDrum,hinge,face;
            readonly Transform[] examples=new Transform[3],buttons=new Transform[3];
            void Puzzles(DivePlot site,float t)
            {
                if(site.puzzle==null || !site.Named)
                {if(playground)playground.gameObject.SetActive(false);return;}
                if(!playground)
                {
                    playground=NewPart("Puzzle shelf",cup,Vector3.zero);
                    var stand=FoundryPart("NacreBank",playground,new Vector3(0,.006f,-.079f));
                    stand.localScale=new Vector3(.113f,.185f,.213f);
                    TintStudy(stand,32);
                    puzzleDrum=NewPart("Foraging puzzleDrum",playground,new Vector3(-.261f,.026f,-.307f));
                    face=FoundryPart("ThimbleDrum",puzzleDrum,Vector3.zero);
                    hinge=NewPart("Hinge",puzzleDrum,new Vector3(0,.141f,.156f));
                    FoundryPart("ThimbleLid",hinge,Vector3.zero);
                    for(int k=0;k<3;k++)
                    {
                        examples[k]=FoundryPart("Thimble"+DenPuzzle.Items[k],playground,Vector3.zero);
                        float angle=(k-1)*.567f;
                        buttons[k]=NewPart("Bolt",puzzleDrum,new Vector3(Mathf.Sin(angle)*.165f,.083f,-Mathf.Cos(angle)*.165f));
                        FoundryPart("ThimbleTab",buttons[k],Vector3.zero);
                    }
                }
                playground.gameObject.SetActive(true);
                var puzzle=site.puzzle;
                int steps=puzzle.built?puzzle.solution:puzzle.shown;
                puzzleDrum.gameObject.SetActive(puzzle.Ready);
                hinge.gameObject.SetActive(puzzle.built);
                face.gameObject.SetActive(puzzle.Ready);
                float speed=1-Mathf.Exp(-Time.deltaTime*5);
                hinge.localRotation=Quaternion.Slerp(hinge.localRotation,Quaternion.Euler(steps==3?112:0,0,0),speed);
                for(int k=0;k<3;k++)
                {
                    var piece=examples[k];
                    piece.gameObject.SetActive((puzzle.props&(1<<k))!=0);
                    piece.localPosition=puzzle.Arrangement(site.seed,k);
                    bool pressed=false;
                    for(int j=0;j<steps;j++)if(puzzle.Button(site.seed,j)==k)pressed=true;
                    buttons[k].localRotation=Quaternion.Slerp(buttons[k].localRotation,Quaternion.Euler(pressed?-58:0,-(k-1)*32,0),speed);
                }
                if(puzzle.built && steps<3 && confidence>.67f)
                {
                    var target=buttons[puzzle.Button(site.seed,steps)].position;
                    var reach=arms[5];
                    var delta=baby.InverseTransformDirection(target-reach.position);
                    reach.localRotation=Quaternion.LookRotation(delta)*Quaternion.Euler(-10,0,0);
                    reach.localScale=new Vector3(1,.913f,Mathf.Clamp(delta.magnitude*3.68f,.5f,2.33f))*(1+.047f*Mathf.Sin(t*8));
                }
            }
        }
    }
}
