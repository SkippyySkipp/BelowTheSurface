using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        Transform plummet;
        int chartStart,chartEnd=1,chartArc=1,tearAt=-1;
        string ChartAuthor=>ExpeditionMode && journal is {storyComplete:true} && journal.completed?.Contains("finale")==true?"Dad":"Pilot";
        static bool AtFlag(Diver d,FieldAtlas pages)
        {
            if(d.Profile.AtHarbor || d.Health.IsDead || d.Profile.OverLimit || d.Motor.InGuardianAttack || d.Motor.Struggling ||
                d.Motor.Carried || d.Motor.Carrying || d.Motor.Climbing || d.Motor.Pulling || !d.Motor.enabled ||
                pages==null || !pages.Active && !pages.AtSeam || pages.target==default)return false;
            return Aimed(d.Motor.View,pages.target+Vector3.up*.63f,6.1f,.897f);
        }
        void ShowFlag(TideVault v)
        {
            if(server)return;
            var pages=OwnBerth?.book?.atlas;
            if(local==null || pages==null || pages.world!=v.seed || !pages.Active && !pages.AtSeam ||
                (pages.target-local.Body.position).sqrMagnitude>118*118)
            {
                if(plummet && plummet.gameObject.activeSelf)plummet.gameObject.SetActive(false);
                return;
            }
            if(!plummet)plummet=FoundryPart("VellumFloat",transform,Vector3.zero);
            if(!plummet.gameObject.activeSelf)plummet.gameObject.SetActive(true);
            float clock=TideClock;
            plummet.SetPositionAndRotation(pages.target+Vector3.up*(.136f+.097f*Mathf.Sin(clock*1.826f)),
                Quaternion.Euler(Mathf.Sin(clock)*6,clock*11,Mathf.Cos(clock*1.47f)*4));
        }
        void SeeSheet(FieldAtlas pages)
        {
            StopViewing();
            inspection=new SurveyDrawing().Paint(pages);
            observing=9;
            ledger.Q("observatory").style.display=DisplayStyle.Flex;
            ledger.Q("house-shop").style.display=DisplayStyle.None;
            ledger.Q<Label>("inhabitant").text=pages.Started?ChartAuthor+"   /   "+FieldAtlas.Ports[pages.first]+"   ·   "+
                FieldAtlas.Ports[pages.middle]+(pages.second==0?"":"   ·   "+FieldAtlas.Ports[pages.last]):"Landmarks   /   Departure ports in red";
            if(pages.Joined && pages.witnessed && pages.cover>0 && pages.target==default)
                ledger.Q<Label>("inhabitant").text=FieldAtlas.Title(pages.cover)+"   ·   "+pages.Profile;
            ledger.Q<Button>("leave-pool").text="Back to the atlas";
            var pane=ledger.Q<Image>("basin");
            pane.scaleMode=ScaleMode.ScaleToFit;
            pane.image=inspection;
        }
        void ChartOrder(int id,Peer peer,CoopInput input,FarSound site)
        {
            var d=peer.Diver;
            var h=d.Profile.Harbor;
            var a=h.Atlas;
            if(d.Health.IsDead || h!=peer.Harbor.card.book || Time.unscaledTime<peer.NextDiveAction ||
                input.revision!=a.revision || d.Motor.InGuardianAttack || ReservedForMason(ActiveWatch,id))return;
            int op=input.slot,n=input.specimen;
            if(op is 11 or 13 or 14 && QuayFocus(d,site)!=34)return;
            peer.NextDiveAction=Time.unscaledTime+.32f;
            string message;
            if(op==11)
            {
                if(n is <0 or >=60 || !a.Next(Wreck,h,n/10,n%10,input.aquarium,d.Profile.SeaLevel))
                {Tell(id,"Choose two known landmarks and a line through open water.");return;}
                h.Pin(10);
                message="Follow the pennants   ·   "+a.Leg;
            }
            else if(op==12)
            {
                if(!AtFlag(d,a) || !a.Ping(Wreck,d.Profile.SeaLevel,d.Motor.View.position,n))return;
                message=a.witnessed?"Shoreline confirmed. Bind the atlas at Stillwater.":
                    a.Active?$"Depth {a.depths[a.readings-1]*.1f:0.0} m   ·   Mark {a.readings}":
                    FieldAtlas.Beds[a.Layer(a.second==0?0:5)]+"   ·   Return to the wall chart.";
                if(d==local){DiveAudio.Play("EchoBlip",.46f);d.Interaction.PlayDiveAction(false);}
            }
            else if(op==13)
            {
                if(!a.Join(Wreck,d.Profile.SeaLevel))return;
                message=FieldAtlas.Beds[a.plate]+"   ·   One more sounding, between the outer landmarks.";
                h.Pin(10);
            }
            else if(op==14 || op==15)
            {
                if(!a.Close(op==14))return;
                message=op==14?"Bound   ·   "+FieldAtlas.Title(a.cover):"Sheet removed. Completed lines stay on file.";
                if(h.passagePin==10)h.Pin(0);
            }
            else if(op==16)
            {
                h.Pin(h.passagePin==10?0:10);
                message=h.passagePin==10?"Atlas bearing set.":"Atlas bearing cleared.";
            }
            else return;
            h.quayRevision++;
            a.revision++;
            nextHarbor=0;d.Profile.SaveHarbor();Tell(id,message);
        }

        sealed class WallChart
        {
            internal readonly Transform board;
            readonly Transform seal;
            readonly Mesh surface;
            readonly Material linen;
            int version=-1;
            Texture2D map;
            internal WallChart(Transform room,bool hostOnly)
            {
                board=NewPart("Unfinished atlas",room,FieldAtlas.Board-Charter.Hall);
                board.localRotation=FieldAtlas.Facing;
                Block(board,new Vector3(0,0,.049f),new Vector3(2.127f,1.17f,.165f));
                if(hostOnly)return;
                FoundryPart("VellumFrame",board,Vector3.zero);
                seal=FoundryPart("VellumSeal",board,Vector3.back*.095f+Vector3.down*.37f);
                const int n=64;
                var verts=new Vector3[2*n+2];
                var paper=new Vector2[verts.Length];
                var triangles=new int[6*n];
                for(int i=0;i<=n;i++)
                {
                    float t=(float)i/n;
                    float x=(t-.5f)*2.064f;
                    float z=-.062f+.017f*Mathf.Pow(Mathf.Max(0,1-Mathf.Abs(x)*19),2)+.004f*Mathf.Sin(14*x);
                    int k=i*2;
                    verts[k]=new Vector3(x,-.532f,z);verts[k+1]=new Vector3(x,.532f,z);
                    paper[k]=new Vector2(t,0);paper[k+1]=new Vector2(t,1);
                    if(i==n)continue;
                    triangles[6*i]=k;triangles[6*i+1]=k+1;triangles[6*i+2]=k+2;
                    triangles[6*i+3]=k+2;triangles[6*i+4]=k+1;triangles[6*i+5]=k+3;
                }
                surface=new Mesh{name="Rolled sheets",vertices=verts,uv=paper,triangles=triangles};
                surface.RecalculateNormals();
                linen=new Material(Resources.Load<Shader>("Haven/ChartLinen"));
                linen.SetTexture("_Tooth",Resources.Load<Texture2D>("Haven/PetrelRelief"));
                var paperModel=NewPart("Stitched sheets",board,Vector3.zero).gameObject;
                paperModel.AddComponent<MeshFilter>().sharedMesh=surface;
                paperModel.AddComponent<MeshRenderer>().sharedMaterial=linen;
            }
            internal void Show(FieldAtlas data,float time)
            {
                if(!seal)return;
                if(version!=data.revision)
                {
                    if(map)Destroy(map);
                    map=new SurveyDrawing().Paint(data);
                    linen.SetTexture("_Drawing",map);
                    version=data.revision;
                    seal.gameObject.SetActive(data.Joined || data.bound>0 && !data.Started);
                }
                seal.localRotation=Quaternion.Euler(0,180,5*Mathf.Sin(2*time));
            }
            internal void Remove()
            {
                if(surface)Destroy(surface);
                if(linen)Destroy(linen);
                if(map)Destroy(map);
            }
        }
    }
}
