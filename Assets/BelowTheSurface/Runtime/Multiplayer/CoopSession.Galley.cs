using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        int dish=1,checkFood,foodRevision=-1,chosenWindow,chosenDish;
        (int buyer,int revision,int season) reviewedCounter;
        string serveId;

        static Vector3 GalleyAnchor(HousePlan plan)=>new(plan.tier==1?5.29f:4.79f,plan.floor,plan.tier==1?-3.17f:-3.36f);
        static string KitchenHelp(Berth b)=>b.locker?"Close the diving locker before using the kitchen.":
            "Stand by the icebox or the desk on the ground floor of the crew lodge.";

        bool CanUseGalley(Berth b,Vector3 world)
        {
            if(Race || b?.book==null || b.locker || !CanStudy(b,world) || !AtHomePier(b,world))return false;
            if(!server && b.id==MyBerth && (observing>=0 || readingBook))return false;
            var lodge=berths[b.dock];
            var plan=lodge.book.Plan;
            var at=lodge.Local(world);
            if(Mathf.Abs(at.y-plan.floor)>1.2f)return false;
            // Measure from the working side of the appliances and the writing
            // surface. The shared building may be a different tier to the cook's.
            var counter=GalleyAnchor(plan)+new Vector3(-.46f,0,-.414f);
            var desk=plan.Desk;
            counter.y=desk.y=at.y;
            return (at-counter).sqrMagnitude<=2.5f*2.5f || (at-desk).sqrMagnitude<=2.15f*2.15f;
        }

        // A shared boat has one physical galley. Each cook works from their own
        // shelves. Idle observers can see a working cook's tray or simmering pan.
        Berth GalleyView(Berth lodge)
        {
            var mine=OwnBerth;
            if(mine?.dock==lodge.id && (mine.icebox || mine.book?.galley?.pan>0 ||
                ledgerOpen && chapter==0 && listingGroup is 3 or 4))return mine;
            Berth working=null;
            foreach(var cook in berths.Values)
            {
                if(cook.dock!=lodge.id || cook.book==null || !cook.icebox && !(cook.book.galley?.pan>0))continue;
                if(working==null || cook.icebox && !working.icebox ||
                    cook.icebox==working.icebox && cook.id<working.id)working=cook;
            }
            return working??lodge;
        }

        void AdvanceGalley(Diver d,Berth b,HarborLog h,long now)
        {
            var galley=h.Kitchen;
            b.orderWindow=GalleyLog.Window(now);
            if(b.icebox && !CanUseGalley(b,d.Body.position))b.icebox=false;
            b.fed=galley.Nourished(now);
            b.simmering=galley.Simmering(now);
            d.Motor.Roast=b.fed && galley.meal==2;
            if(galley.meal==1 && now>=galley.nextTick && now<=galley.until)
            {
                // No catch-up healing after long absences or when pressure is hurting the diver.
                galley.nextTick=now+10;
                if(!d.Health.IsDead && !d.Profile.OverLimit && !d.Motor.InGuardianAttack && !d.Motor.Struggling)
                    d.Health.RestoreHealth(1);
            }
        }

        sealed class GalleySet
        {
            internal readonly Transform root,hatch,lid;
            readonly Transform[] servings=new Transform[4];
            readonly int[] trayCook=new int[4];
            readonly string[] traySpecies=new string[4];
            readonly ushort[] traySkin=new ushort[4];
            bool cooking;
            float opening;
            int count=-1;

            internal GalleySet(Transform parent,HousePlan plan,bool server)
            {
                root=NewPart("Saltglass galley",parent,GalleyAnchor(plan));
                root.localRotation=Quaternion.Euler(0,90,0);
                Block(root,new Vector3(0,.867f,-.05f),new Vector3(.8f,1.73f,.764f));
                Block(root,new Vector3(.828f,.49f,0),new Vector3(.812f,.986f,.627f));
                if(server)return;
                var block=new MaterialPropertyBlock();
                Transform Part(string part,Transform at,Vector3 offset)
                {
                    var item=Haven("MarineGalley"+part,at,offset);
                    foreach(var mesh in item.GetComponentsInChildren<MeshRenderer>())
                    {
                        mesh.GetPropertyBlock(block);
                        block.SetVector("_Petrel",new Vector4(0,0,0,3));
                        mesh.SetPropertyBlock(block);
                    }
                    return item;
                }
                Part("Chest",root,Vector3.zero);
                hatch=NewPart("Refrigerator hinge",root,new Vector3(-.382f,0,-.363f));
                Part("Hatch",hatch,Vector3.zero);
                Part("Stove",root,Vector3.right*.828f);
                Part("Pan",root,new Vector3(.828f,.98f,0));
                lid=NewPart("Copper lid",root,new Vector3(.828f,1.174f,0));
                Part("Lid",lid,Vector3.zero);
                var light=NewPart("Stove light",root,new Vector3(.83f,1.52f,-.31f)).gameObject.AddComponent<Light>();
                light.range=1.37f;light.intensity=1.24f;light.color=new Color(1,.784f,.558f);
            }

            internal void Pose(Berth b,float clock,float dt)
            {
                if(!hatch)return;
                float goal=b.icebox?1:0;
                if(opening!=goal)
                {
                    if(opening==0 || opening==1)DiveAudio.Play("Click",.21f,hatch.position);
                    opening=Mathf.MoveTowards(opening,goal,dt*1.64f);
                    hatch.localRotation=Quaternion.Euler(0,111*Mathf.SmoothStep(0,1,opening),0);
                }
                var shelves=b.book.Kitchen.Cold;
                int visible=opening>.04f?Mathf.Min(shelves.Count,servings.Length):0;
                if(visible!=count)
                {
                    for(int i=0;i<servings.Length;i++)
                    {
                        if(!servings[i] && i<visible)
                        {
                            var tray=NewPart("Chilled specimen",root,new Vector3(0,.475f+i*.301f,0));
                            servings[i]=tray;
                        }
                        if(servings[i])servings[i].gameObject.SetActive(i<visible);
                    }
                    count=visible;
                }
                if(cooking!=b.simmering)
                {
                    cooking=b.simmering;
                    DiveAudio.Play(cooking?"PressureVent":"Click",.28f,lid.position);
                }
                float lift=cooking?Mathf.Abs(Mathf.Sin(clock*11.3f))*.036f:0;
                if(b.book.Kitchen.pan>0 && !cooking)lift=.148f;
                lid.localPosition=Vector3.Lerp(lid.localPosition,new Vector3(.828f,1.174f+lift,0),1-Mathf.Exp(-dt*16));
                lid.localRotation=Quaternion.Euler(lift*118,cooking?3*Mathf.Sin(clock*5):0,lift*71);
            }

            internal void Stock(Berth b,CoopSession session)
            {
                if(!hatch || opening<.04f)return;
                var shelf=b.book.Kitchen.Cold;
                for(int i=0;i<count && i<shelf.Count;i++)
                {
                    var stand=servings[i];
                    var entry=shelf[i];
                    // Two public snapshots can both have a tray called tray-4-0.
                    // Include the cook and species, even if the shelf count is unchanged.
                    if(trayCook[i]==b.id && traySkin[i]==(entry?.fish.Appearance??0) && traySpecies[i]==entry?.species)continue;
                    foreach(Transform child in stand){child.gameObject.SetActive(false);Destroy(child.gameObject);}
                    trayCook[i]=b.id;traySkin[i]=entry?.fish.Appearance??0;traySpecies[i]=entry?.species;
                    if(entry==null)continue;
                    var kind=session.Resolve(entry.species);
                    if(!kind || !kind.HasModel || !kind.IsFish)continue;
                    var model=kind.SpawnModel(stand).transform;
                    foreach(var c in model.GetComponentsInChildren<Collider>())c.enabled=false;
                    CatchAppearance.Apply(model,entry.fish.Appearance);
                    model.localRotation=Quaternion.Euler(0,90,74);
                    model.localScale=Vector3.one*FishSchool.ModelScale(.399f);
                    model.localPosition=Vector3.down*.06f;
                }
            }
        }
    }
}
