#if UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;
using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;

public partial class HousingCheck
{
    // Refit the real hull. The five display-only boats do not receive Watch events.
    IEnumerator NightStudy()
    {
        Call(session,"LeavePier",Call(session,"CrewFor",0));
        Call(session,"SetSail",peer);
        Call(session,"ShowPlots",false);
        for(int i=0;i<6;i++)yield return null;
        p.GuideRequest(FishingProfile.Lesson.Skip);
        var hull=p.Boat;
        var t=hull.transform;
        var where=t.position+Vector3.forward*84;
        where.y=p.SeaLevel;
        int serial=712;
        for(int tier=1;tier<=BoatPrefab.HullCount;tier++)
        {
            if(tier>1)Check(hull.TryUpgradeHull(tier),"night refit "+tier);
            t.SetPositionAndRotation(where,Quaternion.identity);
            Physics.SyncTransforms();
            var rolling=new NightWatch{sign=NightWatch.Sign.Roll,start=9,finish=21,version=++serial,aboard=3,tier=tier};
            Call(session,"CountHands",hull,3,rolling,12f);
            var dial=(Transform)Get(session,"tallyBase");
            Check(dial.parent==t && ((int)Get(session,"lastHands"))==4 && !dial.GetComponentInChildren<Collider>(),"false count on deck "+tier);
            Check(Vector3.Distance(dial.position,hull.Bow(false))>2.7f &&
                Vector3.Distance(dial.position,hull.Bow(true))>1.35f && dial.localPosition.z<-.97f &&
                Vector3.Dot(dial.up,t.right)>.6f,"aft counter clear of both winch stations "+tier);
            Call(session,"CountHands",hull,3,rolling,21f);
            Check((int)Get(session,"lastHands")==3,"correct after trick "+tier);
            float half=hull.HasWorkDeck?hull.HalfBeam:1;
            float reach=hull.HasWorkDeck?Mathf.Max(hull.BowLength,hull.SternLength):3f;
            var twin=new NightWatch{sign=NightWatch.Sign.Twin,start=9,finish=24,version=++serial,
                point=where+new Vector3(11+2*half,0,47),escape=new Vector3(16,0,7),tier=tier};
            Call(session,"DrawWatch",twin,hull,14f);
            var art=(Transform)Get(session,"mirage");
            var lamp=(Transform)Get(session,"glow");
            var clone=art.Find("Reflected paint");
            var skin=hull.RiggingSource;
            var source=skin.GetComponent<MeshFilter>().sharedMesh;
            bool exact=clone && clone.GetComponent<MeshFilter>().sharedMesh==source &&
                clone.GetComponent<Renderer>().sharedMaterial==skin.sharedMaterial &&
                Vector3.Distance(clone.lossyScale,skin.transform.lossyScale)<.003f;
            Check(exact && !art.GetComponentInChildren<Collider>() && !art.GetComponentInChildren<MonoBehaviour>(),"matching untouchable twin "+tier);
            Check(lamp && Vector3.Dot(lamp.up,art.up)<-.99f,"inverted wick "+tier);
            var lens=twin.point+new Vector3(-1.8f*reach,Mathf.Max(1.84f,.52f*reach),2.02f*reach);
            if(tier<=3 || tier%3==0 || tier==17)
                VaultFrame("Phantom"+tier,lens,twin.point+Vector3.up*(tier>2?1.77f:.83f),46);
            float top=clone.GetComponent<Renderer>().bounds.max.y;
            twin.reveal=14;
            Call(session,"DrawWatch",twin,hull,18.2f);
            float sink=clone.GetComponent<Renderer>().bounds.max.y-p.SeaLevel;
            Check(sink<-.32f,"all rigging clears the trough before retirement "+tier);
            Call(session,"EndWatchView",false);
            bool mount=CoopSession.LimpetSeat(hull,out Vector3 seat);
            Debug.Log($"NIGHT HULL {tier} {source.name} scale={t.lossyScale} bow={hull.Bow(false)-where} eye={dial.position-where} seat={seat} top={top:F1} sink={sink:F2}");
            Check(mount && seat.x>0 && seat.y<-.1f,"shell mount beneath starboard "+tier);
            if(mount)
            {
                var attachment=new NightWatch{sign=NightWatch.Sign.Limpet,start=9,finish=24,version=++serial,tier=tier,point=seat};
                Call(session,"DrawWatch",attachment,hull,13f);
                t.SetPositionAndRotation(where+new Vector3(4,.1f,6),Quaternion.Euler(4,15,7));
                Call(session,"DrawWatch",attachment,hull,13.13f);
                var shell=(Transform)Get(session,"carapace");
                Check(Vector3.Distance(shell.position,t.TransformPoint(seat))<.002f,"shell stays with rolling hull "+tier);
                if(tier==3 || tier==8 || tier==15 || tier==18)
                    VaultFrame("Suction"+tier,shell.position+t.TransformDirection(2.65f,-.76f,.98f),shell.position,42);
                t.SetPositionAndRotation(where,Quaternion.identity);
                Call(session,"EndWatchView",false);
            }
            var beacon=new NightWatch{sign=NightWatch.Sign.Beacon,start=9,finish=34,version=++serial,
                point=where+new Vector3(7.3f+2*half,0,56),tier=tier};
            Call(session,"DrawWatch",beacon,hull,14.5f);
            var prism=(Transform)Get(session,"glow");
            Vector3 at=hull.Bow(false)+Vector3.up*1.52f;
            Vector3 look=beacon.point+Vector3.up*3.7f;
            Check(prism && Shader.GetGlobalVector("_BTS_Phantom").z>.97f &&
                Vector3.Angle(Vector3.forward,prism.position-at)<39 && !( (Transform)Get(session,"mirage")).GetComponentInChildren<Collider>(),"beacon and lit pulse from forecastle "+tier);
            if(tier==1 || tier==9 || tier==18)
                VaultFrame("Tower"+tier,at,look,48);
            Call(session,"DrawWatch",beacon,hull,16.5f);
            Check(Shader.GetGlobalVector("_BTS_Phantom").z<.02f,"reflection outlasts dark lamp "+tier);
            beacon.reveal=17;
            Call(session,"DrawWatch",beacon,hull,21.35f);
            bool below=true;
            foreach(var piece in prism.parent.GetComponentsInChildren<Renderer>())
                if(piece.bounds.max.y>=p.SeaLevel-.25f)below=false;
            Check(below,"entire beacon beneath the trough "+tier);
            Call(session,"EndWatchView",true);
            Check(Shader.GetGlobalVector("_BTS_Phantom")==Vector4.zero && !dial.gameObject.activeSelf,"watch leaves no ghost or reflection "+tier);
            yield return null;
        }
    }
}
#endif
