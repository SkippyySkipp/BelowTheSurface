#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;

public partial class HousingCheck
{
    // Run with -mooringCrew in the isolated HousingCheck scene. Use the
    // actual character controller, live boat and harbor colliders throughout.
    void VerifyMooringCrew()
    {
        var peers=(IDictionary)Get(session,"peers");
        var island=((IDictionary)Get(session,"homesArt"))[1];
        var boat=p.Boat;
        var passage=boat.PassagePoint.Value;
        var rig=motor.GetComponent<DiveInteraction>();
        var hud=motor.GetComponent<FishingHUD>();
        var diver=Get(peer,"Diver");
        float Pier()=>18.38f+b.pierDepth;
        void Refresh()
        {
            Call(session,"HarborArt");
            Call(hud,"UpdateSigns");
            Physics.SyncTransforms();
            Call(OceanRenderer.Active,"ApplySettings");
        }
        void CheckTimber(string name)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            var root=(Transform)Get(island,"root");
            var oak=Resources.Load<Material>("Haven/Saltglass");
            var parts=root.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith(name,StringComparison.Ordinal)).ToArray();
            bool DeckSurface(MeshRenderer part)
            {
                var mesh=part.GetComponent<MeshFilter>().sharedMesh;
                var finish=new MaterialPropertyBlock();
                part.GetPropertyBlock(finish);
                return (name=="Cove" || finish.GetFloat("_Offshore")==4) && part.sharedMaterials.All(m=>m==oak) &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent) &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color) &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1) &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord2);
            }
            Check(oak && parts.Length>=2 && parts.All(DeckSurface),name+" shares the dock material, grain, occlusion and lamp channels");
        }
        void Place(BoatTestPlayer actor,float z)
        {
            actor.RestoreMotion(b.World(new Vector3(0,.19f,z)),Vector3.zero,0,0,10,null);
            actor.SetNetworkState(false,true,0);
            Physics.SyncTransforms();
        }
        void Walk(BoatTestPlayer actor,bool outwards,int hz,string label)
        {
            int rev=actor.BoardingRevision;
            float end=Pier();
            float target=outwards?end+(boat.HasWorkDeck?3.22f:3.31f):end-.67f;
            var feet=actor.transform.position;
            bool continuous=true;
            for(int j=0;j<hz*4;j++)
            {
                float forward=-b.Local(feet).z;
                bool stop=outwards?forward>=target:forward<=target;
                actor.StepNetworkInput(stop?Vector2.zero:Vector2.up*.59f,0,b.heading+(outwards?180:0),13,false,1f/hz);
                continuous&=!actor.IsSwimming && Vector3.Distance(feet,actor.transform.position)<.39f;
                feet=actor.transform.position;
                if(stop && actor.Velocity.sqrMagnitude<.0001f && actor.IsGrounded)break;
            }
            var at=b.Local(actor.transform.position);
            bool reached=outwards?-at.z>=target-.03f && at.y<-.53f:-at.z<=target+.03f && at.y>.07f;
            Check(continuous && reached && actor.IsGrounded && actor.BoardingRevision==rev &&
                !actor.Aboard && actor.GetComponent<FishingProfile>().AtHarbor,
                label+"  "+hz+" Hz  feet "+at+"  end "+end);
        }
        Refresh();
        var signs=(UnityEngine.UI.Text[])Get(hud,"signs");
        Check(signs.All(label=>label && !label.transform.parent.gameObject.activeSelf),"sea-only station signs hidden at harbor");
        CheckTimber("Cove");
        CheckTimber("SkiffGangway");
        Frame("SkiffThreshold",new Vector3(-.54f,1.71f,-Pier()+.91f),new Vector3(0,-.049f,-Pier()-.61f),62);
        Frame("SkiffGangway",new Vector3(-3.7f,2.24f,-16.05f),new Vector3(0,.04f,-20.08f),55);
        Act(1);
        Check(p.AtHarbor && b.dock==1,"lodge cannot trigger departure");
        Place(motor,-Pier()+1);
        Call(session,"DisplayHarbor");
        Check(rig.PierAction=="Set Sail","pier shortcut offered");
        Act(1);
        Check(!p.AtHarbor && !boat.PassagePoint.HasValue && Vector3.Distance(boat.transform.position,passage)<.05f &&
            Vector3.Distance(motor.transform.position,boat.PlayerSpawns[0].position)<.05f,"pier shortcut resumes voyage");
        Call(hud,"UpdateSigns");
        Check(signs.All(label=>label && label.transform.parent.gameObject.activeSelf),"sea stations return on departure");
        Call(session,"DockAt",peer,peer);
        Refresh();
        Place(motor,-Pier()+1);
        Walk(motor,true,60,"walk aboard before crew departure");
        var localFeet=motor.transform.position;
        int before=motor.BoardingRevision;
        Call(session,"SimulateHarbor");
        Check(p.AtHarbor && motor.BoardingRevision==before && Vector3.Distance(localFeet,motor.transform.position)<.01f,
            "ordinary harbor tick leaves a waiting sailor in place");
        Check(!(bool)Call(session,"ClearToRefit",b),"refit waits until the boarding lane is empty");
        var guest=Call(session,"SpawnDiver",1,true);
        var gp=(FishingProfile)Get(guest,"<Profile>k__BackingField");
        gp.Load("qa.mooring."+Guid.NewGuid().ToString("N"));
        var gm=gp.GetComponent<BoatTestPlayer>();
        var visitor=Activator.CreateInstance(peer.GetType(),true);
        Set(visitor,"Diver",guest);Set(visitor,"Seat",1);Set(visitor,"Id",2);
        peers.Add(2,visitor);
        Call(session,"ArriveAtHarbor",2,visitor);
        var guestCard=(CoopSession.Berth)Get(Get(visitor,"Harbor"),"card");
        Place(gm,-Pier()+1);
        int revision=gm.BoardingRevision;
        gm.Replica=true;
        session.AcceptOwnerPose(2,new ClientAuthPlayerController.Frame{sequence=1,revision=revision,
            point=Vector3.up*.12f,flags=ClientAuthPlayerController.Grounded|ClientAuthPlayerController.Riding});
        Check(gm.BoardingRevision!=revision && !gm.Aboard && !session.MayDrive(2,0) && gp.AtHarbor,
            "a shore pose cannot claim the voyage hull");
        gm.Replica=false;
        Call(session,"BoardAtPier",visitor);
        Refresh();
        var waiting=(Transform)Get(island,"boardingHull");
        Check(!gp.AtHarbor && p.AtHarbor && b.shipDock==0 && waiting && waiting.gameObject.activeInHierarchy &&
            boat.WaterToHull==waiting.worldToLocalMatrix &&
            !waiting.GetComponentInChildren<BoatController>() && !waiting.GetComponentInChildren<Rigidbody>() &&
            waiting.GetComponentInChildren<Collider>() && (SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null ||
            waiting.GetComponentInChildren<MeshRenderer>()),"passive harbor copy keeps the dock walkable with one voyage");
        for(int j=0;j<40;j++)motor.StepNetworkInput(Vector2.zero,0,b.heading,0,false,1f/60);
        Call(session,"DisplayHarbor");
        Check(motor.BoardingRevision==before && Vector3.Distance(motor.transform.position,localFeet)<.09f &&
            motor.IsGrounded && rig.PierAction=="Join Crew","teammate leaves without pulling the waiting sailor along");
        Frame("CrewGangway",new Vector3(0,1.83f,-16.31f),new Vector3(0,-.44f,-21.3f),66);
        Walk(motor,false,60,"walk off while crew away");
        Walk(motor,true,60,"walk back while crew away");
        Act(1);
        Check(!p.AtHarbor && !gp.AtHarbor && b.dock==0 && guestCard.dock==0 &&
            Vector3.Distance(boat.transform.position,passage)<.05f,"deck joins the same voyage");
        Call(session,"DockAt",visitor,visitor);
        Refresh();
        Check(gp.AtHarbor && !p.AtHarbor && !boat.PassagePoint.HasValue &&
            boat.WaterToHull==boat.transform.worldToLocalMatrix,"one crew member can return independently");
        Place(gm,-Pier()+1);
        Walk(gm,true,30,"remote walk onto hidden host-side deck");
        Call(session,"DockAt",peer,peer);
        Refresh();
        Check(b.shipDock==1 && guestCard.shipDock==1 && !waiting.gameObject.activeSelf &&
            (bool)Call(session,"AtPier",guestCard,guest),"last sailor home restores the live deck under the guest");
        peers.Remove(2);
        gp.gameObject.SetActive(false);
        Destroy(gp.gameObject);
        for(int tier=1;tier<=BoatPrefab.HullCount;tier++)
        {
            if(tier>1)Check(boat.TryUpgradeHull(tier),"real refit "+tier);
            Call(session,"SizePier",b,boat);
            Refresh();
            float end=Pier();
            if(tier==3)
            {
                foreach(string part in new[]{"WharfDeck","WharfPost","WharfRail","WorkGangway"})CheckTimber(part);
                Frame("WorkGangway",new Vector3(-4.34f,2.93f,-end+2.64f),new Vector3(0,.28f,-end-1.78f),57);
                Frame("WorkThreshold",new Vector3(-.54f,1.71f,-end+.91f),new Vector3(0,-.049f,-end-.61f),62);
            }
            Place(motor,-end+1);
            var slip=boat.transform.position;
            Call(boat.GetComponent<BoatController>(),"FixedUpdate");
            Walk(motor,true,tier%2==0?60:30,"walk on "+tier);
            Check((bool)Call(session,"AtPier",b,diver) && boat.PassagePoint==passage &&
                Vector3.Distance(slip,boat.transform.position)<.01f,"board prompt and stable mooring "+tier);
            motor.SetNetworkState(false,false,0);
            Check(!(bool)Call(session,"AtPier",b,diver),"airborne launch rejected "+tier);
            motor.SetNetworkState(false,true,0);
            Walk(motor,false,tier%2==0?30:60,"walk off "+tier);
        }
        Walk(motor,true,60,"last workboat launch");
        var plank=boat.transform.InverseTransformPoint(motor.transform.position);
        var facing=Quaternion.Inverse(boat.transform.rotation)*motor.transform.forward;
        Act(1);
        Check(!p.AtHarbor && b.shipDock==0 && motor.DeckFrame==boat.transform &&
            Vector3.Distance(boat.transform.InverseTransformPoint(motor.transform.position),plank)<.025f &&
            Vector3.Dot(facing,Quaternion.Inverse(boat.transform.rotation)*motor.transform.forward)>.999f,
            "walk-on departure preserves deck position and view");
    }
}
#endif
