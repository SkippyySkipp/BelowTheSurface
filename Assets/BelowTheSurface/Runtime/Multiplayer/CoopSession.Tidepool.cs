using BelowTheSurface.Inventory;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        Material poolWater;
        int repairTicket,repairStage,repairSite;
        // Keep the coping between each house's actual porch uprights.
        // The Pavilion has a narrow support at x=5.930, z=-7.421.
        static Vector3 PoolAt(HousePlan plan)=>plan.tier==1?new Vector3(3.51f,.108f,-10.49f):
            new Vector3(plan.tier==2?7.4f:plan.tier==3?5.12f:6.1f,plan.floor,-6.33f);

        internal static Transform FoundryPart(string name,Transform parent,Vector3 at)
        {
            var t=Haven("Marine"+name,parent,at);
            var block=new MaterialPropertyBlock();
            foreach(var r in t.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.GetPropertyBlock(block);
                bool shell=name.StartsWith("Moult",System.StringComparison.Ordinal) && name!="MoultNest";
                float finish=name is "WardrobeCasing" or "WardrobeLeaf" or "WardrobeStand"?57:
                    name.StartsWith("Supper",System.StringComparison.Ordinal)?58:
                    name=="WayfarerIsland"?59:
                    name=="NightwatchTendril"?16:shell?17:
                    name is "LacewingGold" or "LacewingRose"?25:name is "DemitasseHead" or "DemitasseArm"?18:name=="MatchbookTooth"?23:name=="MatchbookLens"?24:name=="DemitasseEye"?19:name=="DemitasseCup"?20:
                    name is "FulmarCrag" or "ParallaxNeedle" or "ParallaxSpit" or "ParallaxSpire"?21:3;
                block.SetVector("_Petrel",new Vector4(name.StartsWith("Regatta",System.StringComparison.Ordinal)?2:0,name=="TrestlePilot"?-2:0,name is "TidepoolReeds" or "DrifterBed"?-1:0,finish));
                SaltglassFinish.Apply(r,block);
            }
            return t;
        }
        // The broken pool has no rim along the collapsed south wall.
        // Use intact, accessible capstones common to every refurbishment.
        internal static Vector3 WashPoint(HousePlan plan,int stage,int colour)
        {
            float a=(colour==0?11.5f:colour==1?7.5f:3.5f)*Mathf.PI/12;
            // The original rim has twenty-nine uneven capstones. Later
            // repairs add a continuous 643 mm high coping.
            int rim=Mathf.FloorToInt(29*a/(Mathf.PI*2));
            float h=stage==0?.529f+.026f*Mathf.Sin(11*rim):.664f;
            return PoolAt(plan)+new Vector3(Mathf.Cos(a)*(plan.tier==1?1.148f:1.395f),h,
                Mathf.Sin(a)*(plan.tier==1?.673f:.872f));
        }
        int WashFocus(Berth berth,Diver player)
        {
            if(Race || berth==null || berth.dock==0 || player?.Profile==null || !player.Profile.AtHarbor ||
                !berths.TryGetValue(berth.dock,out var host) || !host.planted || host.book==null ||
                player.Motor.IsSwimming || player.Health.IsDead || !AtHomePier(berth,player.Body.position))return -1;
            var info=host.book;
            var eye=player.Motor.View;
            if((eye.position-host.World(PoolAt(info.Plan))).sqrMagnitude>19)return -1;
            if(berth.book==null)return -1;
            var cabinet=berth.book.Cabinet;
            for(int j=0;j<3;j++)
            {
                if(!cabinet.Stranded(j,info.poolStage))continue;
                var target=host.World(WashPoint(info.Plan,info.poolStage,j));
                var offset=target-eye.position;
                if(Aimed(eye,target,2.25f,.976f) && !school.Obstructed(eye,offset*.915f))return j;
            }
            return -1;
        }
        Island shownRim;
        string ShowWash(Berth berth)
        {
            Island island=null;
            if(!Race && berth?.book!=null && berth.dock!=0)homesArt.TryGetValue(berth.dock,out island);
            if(shownRim!=island)
            {
                if(shownRim!=null)foreach(var gem in shownRim.glassRim)if(gem)gem.gameObject.SetActive(false);
                shownRim=island;
            }
            if(island==null || !berths.TryGetValue(berth.dock,out var host) || host.book==null || !island.props)return null;
            var collection=berth.book.Cabinet;
            var stage=host.book.poolStage;
            bool close=(local.Body.position-host.World(PoolAt(island.plan))).sqrMagnitude<100;
            for(int j=0;j<3;j++)
            {
                var gem=island.glassRim[j];
                bool found=close && collection.Stranded(j,stage);
                if(found && (!gem || gem.parent!=island.props))
                {
                    gem=island.glassRim[j]=CurioPiece(j+3,island.props,WashPoint(island.plan,stage,j),.932f);
                    gem.localRotation=Quaternion.Euler(79,47+j*71,7);
                }
                if(gem && gem.gameObject.activeSelf!=found)gem.gameObject.SetActive(found);
            }
            int color=close?WashFocus(berth,local):-1;
            return color<0?null:"Sea glass   ·   "+PetrelCabinet.Names[3+color];
        }
        void Tidepool(Island a,int stage)
        {
            var frame=NewPart("Breakwater tidepool",a.props,PoolAt(a.plan));
            if(a.plan.tier==1)frame.localScale=new Vector3(.824f,1,.772f);
            // Keep the solid rim just below the shortest intact capstone so a
            // sightline to a real find never hits invisible stone above it.
            float solid=stage==0?.464f:.62f;
            // Follow the elliptical stone coping. A single bounding box
            // kept walkers off four empty corners after a house upgrade.
            Block(frame,new Vector3(0,solid*.5f,0),new Vector3(1.38f,solid,1.82f));
            foreach(int side in new[]{-1,1})
            {
                Block(frame,new Vector3(side*.898f,solid*.5f,0),new Vector3(.416f,solid,1.516f));
                Block(frame,new Vector3(side*1.238f,solid*.5f,0),new Vector3(.264f,solid,1.049f));
                Block(frame,new Vector3(side*1.428f,solid*.5f,0),new Vector3(.116f,solid,.612f));
            }
            if(server)return;
            FoundryPart("TidepoolStone",frame,Vector3.zero);
            FoundryPart(stage==0?"TidepoolDebris":"TidepoolFrame",frame,Vector3.zero);
            if(stage<2)return;
            FoundryPart("TidepoolReeds",frame,Vector3.zero);
            var water=GameObject.CreatePrimitive(PrimitiveType.Quad);
            water.name="Garden ripples";
            var collider=water.GetComponent<Collider>();
            collider.enabled=false;
            Destroy(collider);
            water.transform.SetParent(frame,false);
            water.transform.localPosition=.574f*Vector3.up;
            water.transform.localRotation=Quaternion.Euler(90,0,0);
            water.transform.localScale=new Vector3(2.72f,1.69f,1);
            var pane=water.GetComponent<MeshRenderer>();
            pane.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            if(!poolWater)poolWater=new Material(Resources.Load<Shader>("Haven/VaultWater"));
            pane.sharedMaterial=poolWater;
        }
        static void GardenSwim(HousePlan plan,Transform model,Transform tail,float t,int lane)
        {
            // One shared angular clock keeps even the longest allowed pair apart at the turns.
            float a=t*.318f+.13f*Mathf.Sin(t*.52f)+lane*(Mathf.PI*2/3);
            float x=Mathf.Cos(a),z=Mathf.Sin(a),beat=t*5.68f+lane;
            float wide=plan.tier==1?.666f:.872f,deep=plan.tier==1?.342f:.426f;
            model.localPosition=PoolAt(plan)+new Vector3(wide*x,.384f+.022f*Mathf.Sin(a*2+lane),deep*z);
            model.localRotation=Quaternion.LookRotation(new Vector3(-wide*z,.044f*Mathf.Cos(a*2+lane),deep*x))*
                Quaternion.Euler(0,3*Mathf.Sin(beat),0);
            if(tail)tail.localRotation=Quaternion.Euler(0,19*Mathf.Sin(beat-.79f),0);
        }
    }
}
