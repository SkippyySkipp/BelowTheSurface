using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        float pitCheck;
        PitChamber chimes;
        void SoundBelow(FarSound bank)
        {
            if(!school.Replica && bank.throat==default && Time.time>=pitCheck)
            {
                pitCheck=Time.time+73;
                bank.throat=FarSound.Sounding(OceanRenderer.Active);
                if(bank.throat!=default){bank.revision++;SaveCut();}
            }
            var point=bank.throat;
            float gap=server || local==null?float.PositiveInfinity:SeaRange(local.Body.position,point);
            if(!school.Replica)
                foreach(var pair in peers)gap=Mathf.Min(gap,SeaRange(pair.Value.Diver.Body.position,point));
            if(chimes!=null && (point!=chimes.at || gap>94)){chimes.Remove();chimes=null;}
            if(point==default || gap>88)return;
            chimes??=new PitChamber(point,transform,server);
            if(!server && local!=null)chimes.Show(local.Motor.View.position,TideClock);
        }
        int SoundingFocus(Diver d,FarSound bank)
        {
            if(!Diving(d))return -1;
            var eye=d.Motor.View;
            for(int i=0;i<=6;i++)
            {
                var delta=bank.throat+FarSound.Rest(i)-eye.position;
                if(delta.sqrMagnitude<6.76f && Vector3.Dot(delta.normalized,eye.forward)>.89f &&
                    !school.Obstructed(eye,delta*.93f))return 24+i;
            }
            return -1;
        }
        internal static bool InsidePit(FarSound bank,Vector3 position)
        {
            if(bank is not {revision:>0} || bank.throat==default)return false;
            var q=position-bank.throat;
            return q.x*q.x+q.z*q.z<9.7f*9.7f && q.y<=4 && q.y>=-FarSound.Span-.3f;
        }
        internal static int AirStation(Vector3 relative,float rimDepth,float rating)
        {
            // Prefer the surface to a longer detour. A closer ledge below
            // the suit warning line is never safe low-air guidance.
            int nearest=-1;
            float depth=rimDepth-relative.y;
            float best=depth*depth;
            for(int i=0;i<6;i++)
            {
                var valve=FarSound.Rest(i);
                if(rimDepth-valve.y+7>rating)continue;
                float gap=(relative-valve).sqrMagnitude;
                if(gap>=best)continue;
                nearest=i;best=gap;
            }
            return nearest;
        }
        string PressureCall(TideVault v,HarborLog h,Transform eye)
        {
            var bank=v?.sound;
            if(!InsidePit(bank,eye.position))return null;
            var q=eye.position-bank.throat;
            float depth=local.Profile.SeaLevel-eye.position.y;
            int first=0;
            while(first<6 && (h.sounding&(1<<first))!=0)first++;
            float rim=local.Profile.SeaLevel-bank.throat.y;
            if(local.Profile.DepthLimit-depth<7)
                return "Pressure limit   ·   Turn back   /   Hold Space in the centre for lift";
            if(local.Vitals.OxygenNormalized<=.35f)
            {
                int nearest=AirStation(q,rim,local.Profile.DepthLimit);
                return nearest<0?"Low air   ·   Rise to the surface with Space in the centre":
                    $"Low air   ·   Valve {nearest+1}   "+SignalBearing(eye,bank.throat+FarSound.Rest(nearest))+"   ·   Space in centre to rise";
            }
            if(h.sounding==127)return "Sun glass recovered   ·   Ascend in the centre with Space";
            float aim=rim+FarSound.Drops[first];
            string goal=first==6?"Sun glass":"Ledge "+(first+1);
            if(aim+2>local.Profile.DepthLimit)return $"Turn around   ·   Next shelf {aim:0} m beyond rating   ·   Rise in centre";
            return $"{goal}   ·   {aim:0} m   /   "+Bearing(eye,bank.throat+FarSound.Rest(first))+"   ·   Space in centre to rise";
        }
        sealed class PitChamber
        {
            internal readonly Vector3 at;
            readonly Transform root,rim,floor,ribbon;
            readonly Transform[] sleeves=new Transform[6],ledges=new Transform[6];
            readonly int[] bands={-1,-1,-1,-1,-1,-1};
            readonly Light glow;
            readonly Transform[] haze=new Transform[3];
            readonly Material mist;
            readonly Mesh disk;
            internal PitChamber(Vector3 position,Transform parent,bool server)
            {
                at=position;
                root=NewPart("Sounding pit",parent,Vector3.zero);
                root.SetPositionAndRotation(at,Quaternion.identity);
                for(int i=0;i<24;i++)
                {
                    var wall=NewPart("Stone",root,Vector3.zero);
                    wall.localRotation=Quaternion.Euler(0,i*15,0);
                    Block(wall,new Vector3(0,-184,11.13f),new Vector3(3.59f,369,4.69f));
                }
                var bottom=root.gameObject.AddComponent<CapsuleCollider>();
                bottom.direction=1;bottom.radius=.49f;bottom.height=2;
                bottom.center=Vector3.down*360.508f;
                Block(root,Vector3.down*364,new Vector3(18,8,18));
                for(int i=0;i<6;i++)
                {
                    var perch=NewPart("Air station",root,FarSound.Rest(i));
                    perch.localRotation=Quaternion.Euler(0,i*60,0);
                    Block(perch,new Vector3(0,-1.588f,.15f),new Vector3(3.14f,.47f,4.41f));
                    Block(perch,new Vector3(0,.012f,.57f),new Vector3(1.826f,2.386f,.712f));
                    if(server)continue;
                    var detail=ledges[i]=NewPart("Coupling",perch,Vector3.zero);
                    FoundryPart("ChimeLedge",detail,Vector3.zero);
                    var dial=SoundingPart("Valve",detail,Vector3.back*.278f);
                    dial.localScale=Vector3.one*2.331f;
                    dial.localRotation=Quaternion.Euler(-90,0,0);
                }
                if(server)return;
                mist=new Material(Resources.Load<Shader>("Haven/ShaftMist"));
                disk=new Mesh{name="Chime silt layer",vertices=new[]{new Vector3(-1,0,-1),new Vector3(1,0,-1),
                    new Vector3(-1,0,1),new Vector3(1,0,1)},triangles=new[]{0,1,2,1,3,2}};
                disk.RecalculateBounds();
                for(int layer=0;layer<haze.Length;layer++)
                {
                    var sheet=haze[layer]=NewPart("Silt",root,Vector3.zero);
                    sheet.localScale=Vector3.one*9.55f;
                    sheet.gameObject.AddComponent<MeshFilter>().sharedMesh=disk;
                    var film=sheet.gameObject.AddComponent<MeshRenderer>();
                    film.sharedMaterial=mist;
                    film.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                rim=FoundryPart("ChimeRim",root,Vector3.zero);
                floor=FoundryPart("ChimeGlass",root,Vector3.down*FarSound.Span);
                ribbon=NewPart("Wanderers",root,Vector3.zero);
                FoundryPart("ChimeRibbon",ribbon,Vector3.zero);
                for(int k=0;k<sleeves.Length;k++)
                {
                    sleeves[k]=NewPart("Stratum",root,Vector3.zero);
                    FoundryPart("ChimeSleeve",sleeves[k],Vector3.zero);
                }
                glow=NewPart("Valve light",root,Vector3.zero).gameObject.AddComponent<Light>();
                glow.type=LightType.Point;glow.range=9;glow.intensity=4.1f;
                glow.color=new Color(.174f,.816f,.991f);glow.shadows=LightShadows.None;
            }
            static void Visible(Transform t,bool yes)
            {
                if(yes!=t.gameObject.activeSelf)t.gameObject.SetActive(yes);
            }
            internal void Show(Vector3 eye,float clock)
            {
                var p=eye-at;
                float depth=-p.y;
                for(int i=0;i<haze.Length;i++)
                {
                    float z=depth+24+13*i;
                    Visible(haze[i],z>6 && z<FarSound.Span-.34f);
                    haze[i].localPosition=Vector3.down*z;
                }
                Visible(rim,depth<58);Visible(floor,depth>FarSound.Span-63);
                int first=Mathf.Clamp(Mathf.FloorToInt(depth/20)-2,0,12);
                for(int k=0;k<6;k++)
                {
                    int n=first+k;
                    int slot=n%6;
                    if(bands[slot]==n)continue;
                    var part=sleeves[slot];
                    part.localPosition=Vector3.down*(n*20);
                    part.localRotation=Quaternion.Euler(0,147*n,0);
                    if(n==17)part.localScale=new Vector3(1,1.75f,1);
                    else part.localScale=Vector3.one;
                    bands[slot]=n;
                }
                int nearest=0;
                for(int i=0;i<6;i++)
                {
                    Visible(ledges[i],Mathf.Abs(depth-FarSound.Drops[i])<65);
                    if(Mathf.Abs(depth-FarSound.Drops[i])<Mathf.Abs(depth-FarSound.Drops[nearest]))nearest=i;
                }
                glow.enabled=Mathf.Abs(depth-FarSound.Drops[nearest])<19;
                var lamp=FarSound.Rest(nearest);
                glow.transform.localPosition=new Vector3(lamp.x*.72f,lamp.y+1.29f,lamp.z*.72f);
                float drift=clock*.283f;
                ribbon.localPosition=Vector3.down*(60*Mathf.Clamp(Mathf.RoundToInt(depth/60),0,5)+36+Mathf.Sin(drift)*9);
                ribbon.localRotation=Quaternion.Euler(4*Mathf.Sin(drift),-clock*31,3);
            }
            internal void Remove()
            {
                RemoveWatchPart(root);
                if(mist)Destroy(mist);
                if(disk)Destroy(disk);
            }
        }
    }
}
