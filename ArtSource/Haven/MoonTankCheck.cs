#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;

public partial class HousingCheck
{
    // In NacreTrial after CloseLedger and before restoring the previous tank list.
    void VerifyMoonTank(CoopSession.Berth card)
    {
        int revision=card.book.Nacre.revision;
        int layout=card.book.Nacre.layout;
        var owner=card.dock;
        var root=((IDictionary)Get(session,"homesArt"))[card.id];
        object current=null;
        try
        {
            card.dock=card.id;
            Set(root,"layout",int.MinValue);
            Call(session,"BuildHome",card);
            root=((IDictionary)Get(session,"homesArt"))[card.id];
            Call(session,"ShowPlots",true);
            var room=(Transform)Get(root,"root");
            Check(room.gameObject.activeInHierarchy,"display lodge active");
            var plan=(HousePlan)Get(root,"plan");
            var panes=room.GetComponentsInChildren<MeshRenderer>(true).Where(x=>x.name=="Saltwater").ToArray();
            var block=new MaterialPropertyBlock();
            float Read(MeshRenderer glass,string field){glass.GetPropertyBlock(block);return block.GetFloat(field);}
            var original=panes.Select(g=>Read(g,"_ShowBubbles")).ToArray();
            var lamps=room.GetComponentsInChildren<Light>(true).Where(l=>l.name=="Reef light" || l.name=="Lagoon glow" || l.name=="Coral vivarium").ToArray();
            var color=lamps.Select(l=>l.color).ToArray();
            var power=lamps.Select(l=>l.intensity).ToArray();
            bool Clean()=>panes.All(g=>Read(g,"_StudyMoon")==0) && lamps.Select((v,i)=>v.color==color[i] && v.intensity==power[i]).All(ok=>ok);
            Check(panes.Length>=plan.tanks.Length && lamps.Length>=plan.tanks.Length && Clean(),"original glass and lamps available");
            for(int tank=0;tank<plan.tanks.Length;tank++)
            {
                Call(session,"OpenChapter",1,0);
                Call(session,"ViewMoonTank",tank);
                current=Get(session,"moonTank");
                Check(current!=null && (bool)Get(current,"moon") && (int)Get(current,"index")==tank,"viewing actual walk-through tank "+tank);
                if(current==null)break;
                var shell=(Transform)Get(current,"shell");
                var glass=panes.Where(g=>Read(g,"_StudyMoon")==1).ToArray();
                Check(glass.Length==1 && (room.InverseTransformPoint(glass[0].transform.position)-plan.tanks[tank].Centre).sqrMagnitude<.001f &&
                    lamps.Where((v,i)=>v.intensity!=power[i]).Count()==1 && panes.Select((v,i)=>Read(v,"_ShowBubbles")==original[i]).All(same=>same),
                    "color filter isolated to one tank, filtration unchanged");
                if(tank==0)Check(((IList)Get(current,"residents")).Count>0,"night shift binds actual residents");
                var focus=plan.tanks[tank].Centre;
                void Photograph(string label)
                {
                    if(tank==0)VaultFrame(label,room.TransformPoint(focus+new Vector3(.43f,-.36f,-4.36f)),room.TransformPoint(focus),59);
                }
                Photograph("NacreNight");
                var prior=shell.localPosition;
                Call(current,"Change",false,(layout+1)%6);
                Check(Clean() && prior!=shell.localPosition && card.book.Nacre.layout==layout,"same exhibit in daylight with unsaved shelter move");
                Photograph("NacreDay");
                Call(current,"Change",true,(layout+3)%6);
                Check(!Clean() && !shell.GetComponentsInChildren<Collider>(true).Any(),"night again, shell cannot block a passage");
                Call(session,"UpdateMoonTank",false);
                Check(Get(session,"moonTank")==null && Get(root,"night")==null && !shell.gameObject.activeSelf && Clean(),
                    "leaving restores original tank lighting and clears the preview");
            }
            Check(card.book.Nacre.revision==revision && card.book.Nacre.layout==layout,"no record from temporary sky or layout");
        }
        finally
        {
            Call(session,"EndMoonTank");Call(session,"CloseLedger");card.dock=owner;
            Call(session,"ShowPlots",owner>0);
            Set(root,"layout",int.MinValue);
        }
    }
}
#endif
