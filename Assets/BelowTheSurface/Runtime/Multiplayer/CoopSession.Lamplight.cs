using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed class LampStroke
        {
            internal Diver author;
            internal readonly List<Vector3> points=new(128);
            bool raised=true;
            internal void Leave()=>raised=true;
            internal void Ink(Vector3 at)
            {
                if(points.Count>=(raised?127:128) || !float.IsFinite(at.sqrMagnitude))return;
                if(raised && points.Count>0)points.Add(Vector3.positiveInfinity);
                raised=false;points.Add(at);
            }
            // Build the trail in image space after the shutter closes. Never write back to a live camera.
            internal void Print(Color32[] page,int width,int height,Transform eye,float tangent,bool gold)
            {
                int px=0,py=0;
                bool join=false;
                foreach(var pt in points)
                {
                    if(!float.IsFinite(pt.sqrMagnitude)){join=false;continue;}
                    var p=eye.InverseTransformPoint(pt);
                    if(p.z<.25f || p.z>34){join=false;continue;}
                    int x=Mathf.RoundToInt(width*.5f+p.x*height*.5f/(p.z*tangent));
                    int y=Mathf.RoundToInt(height*.5f+p.y*height*.5f/(p.z*tangent));
                    if(x<0 || y<0 || x>=width || y>=height){join=false;continue;}
                    int steps=join?Mathf.Max(Mathf.Abs(x-px),Mathf.Abs(y-py)):1;
                    if(steps>98)steps=1;
                    for(int i=1;i<=steps;i++)
                    {
                        int cx=px+(x-px)*i/steps,cy=py+(y-py)*i/steps;
                        for(int j=-6;j<=6;j++)
                        for(int k=-6;k<=6;k++)
                        {
                            int d=j*j+k*k;
                            if(d>36 || (uint)(cx+j)>=width || (uint)(cy+k)>=height)continue;
                            int n=(cy+k)*width+cx+j;
                            var sample=page[n];
                            float strength=d==0?.75f:.31f/(d+1);
                            page[n]=new Color32((byte)(sample.r+(255-sample.r)*strength*(gold?1:.35f)),
                                (byte)(sample.g+(255-sample.g)*strength*(gold?.83f:1)),
                                (byte)(sample.b+(255-sample.b)*strength*(gold?.45f:1)),255);
                        }
                    }
                    join=true;px=x;py=y;
                }
            }
        }
        LampStroke currentStroke,previousStroke;
        readonly Dictionary<int,LampStroke> partnerStrokes=new();
        readonly List<int> withdrawnPens=new(Capacity);
        // Bind the shutter to the people who opted in at the start. A new
        // occupant of the same seat cannot inherit an invitation or a trail.
        readonly Dictionary<int,Diver> exposureGuests=new();
        bool timedExposure;
        bool CanPrint(int id,Diver author)=>author!=null && author!=local && id!=MyBerth &&
            berths.TryGetValue(id,out var card) && card.id==id && card.portrait &&
            (school.Replica ? Time.unscaledTime-lastWorldAt<=.8f :
                peers.TryGetValue(id,out var peer) && peer.Harbor.arrived && peer.Harbor.card==card) &&
            Source(id)==author && author.Health && !author.Health.IsDead &&
            (!timedExposure || exposureGuests.TryGetValue(id,out var invited) && invited==author);
        void StartExposure()
        {
            foreach(var entry in berths)
            {
                var author=Source(entry.Key);
                if(CanPrint(entry.Key,author))exposureGuests[entry.Key]=author;
            }
            timedExposure=true;
        }
        void ReviewExposure()
        {
            // Check every frame, even between samples of a moving lamp.
            withdrawnPens.Clear();
            foreach(var pair in exposureGuests)
                if(!CanPrint(pair.Key,pair.Value))withdrawnPens.Add(pair.Key);
            foreach(int id in withdrawnPens)
            {
                exposureGuests.Remove(id);
                partnerStrokes.Remove(id);
            }
        }
        float nextStroke;
        bool doublePrint;
        void PaintLight(bool layer)
        {
            ArmCamera(6);
            if(shutter<=0)return;
            currentStroke=new LampStroke();
            doublePrint=layer;nextStroke=0;
        }
        void CancelLight()
        {
            currentStroke=null;partnerStrokes.Clear();doublePrint=false;
            exposureGuests.Clear();withdrawnPens.Clear();timedExposure=false;
        }
        void TraceLamps()
        {
            if(currentStroke==null || Time.unscaledTime<nextStroke)return;
            nextStroke=Time.unscaledTime+.053f;
            void Trace(Diver d,LampStroke line)
            {
                if(d==null || d.Health.IsDead || d.Profile.Optic<=0 || !d.Profile.OpticOn){line.Leave();return;}
                var eye=d.Motor.View;
                float length=d==local?6:.267f;
                if(d==local && Physics.Raycast(eye.position,eye.forward,out var obstacle,6,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    length=Mathf.Max(.32f,obstacle.distance-.041f);
                line.Ink(eye.position+eye.forward*length);
            }
            Trace(local,currentStroke);
            foreach(var pair in berths)
            {
                if(pair.Key==MyBerth || !pair.Value.portrait)continue;
                var author=Source(pair.Key);
                if(!CanPrint(pair.Key,author))continue;
                if(!partnerStrokes.TryGetValue(pair.Key,out var pen))partnerStrokes[pair.Key]=pen=new LampStroke{author=author};
                Trace(author,pen);
            }
        }
        void DevelopLights(Texture2D image,Camera basis)
        {
            if(currentStroke==null){CancelLight();return;}
            if(image)
            {
                var pixels=image.GetPixels32();
                float scale=Mathf.Tan(PlateFov(basis)*Mathf.Deg2Rad*.5f);
                void Draw(LampStroke stroke,bool gold)=>stroke?.Print(pixels,image.width,image.height,basis.transform,scale,gold);
                if(doublePrint)Draw(previousStroke,false);
                foreach(var pair in partnerStrokes)
                    if(CanPrint(pair.Key,pair.Value.author))Draw(pair.Value,false);
                Draw(currentStroke,true);
                image.SetPixels32(pixels);image.Apply(false);
                previousStroke=currentStroke;
            }
            CancelLight();
        }
    }
}
