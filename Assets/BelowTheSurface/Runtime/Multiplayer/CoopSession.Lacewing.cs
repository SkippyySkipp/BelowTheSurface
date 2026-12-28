using BelowTheSurface.Ocean;
using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed partial class CoveView
        {
            sealed class Arbor
            {
                internal readonly Transform frame;
                internal readonly List<(Transform shoot,Vector3 size,float slow)> tips=new();
                internal readonly int form,cut,cover;
                internal readonly bool ghost;
                internal float lastSize=-1;
                internal bool high;
                internal Arbor(Transform parent,TideWorks w,bool server,bool preview)
                {
                    frame=NewPart(preview?"Projected reef":"Lacewing nursery",parent,TideWorks.Reef);
                    form=w.shape;cut=w.pattern;cover=w.shade;ghost=preview;
                    int bays=form==1?1:4;
                    for(int j=0;j<bays;j++)
                    {
                        float rise=form==2?j*.528f:0;
                        var arch=NewPart("Rib",frame,new Vector3(0,rise,(j-(bays-1)*.5f)*1.48f));
                        if(!preview)for(int s=-1;s<=1;s+=2)
                            Block(arch,new Vector3(1.332f*s,.766f,0),new Vector3(.193f,1.76f,.317f));
                        if(form==2 && j<3)
                        {
                            if(!preview)
                            {
                                var ramp=NewPart("Walkway",arch,new Vector3(0,.223f,.74f));
                                ramp.localRotation=Quaternion.Euler(-19.64f,0,0);
                                Block(ramp,Vector3.zero,new Vector3(2.461f,.122f,1.596f));
                            }
                            if(!server)FoundryPart("LacewingFlight",arch,new Vector3(0,.073f,.74f));
                        }
                        if(server)continue;
                        FoundryPart("LacewingArch",arch,Vector3.zero);
                        if(cover==2 || cover==1 && j%2==0)
                            FoundryPart("LacewingSail",arch,Vector3.up*3.681f).localScale=new Vector3(1,1,cover==1?.58f:1.39f);
                        // Every branch points away from a 2.24 metre opening.
                        for(int i=0;i<11;i++)
                        {
                            float a=Mathf.PI*(i-2)/6;
                            bool side=i<2 || i>8;
                            if(cut==1 && (i==8 || i==9 || i==10) || cut==2 && (j*3+i)%11>=5 ||
                                cut==3 && (i<3 || i>7))continue;
                            var v=side?Vector3.right*(i<2?-1:1):new Vector3(-Mathf.Cos(a),Mathf.Sin(a),0);
                            var at=side?new Vector3(1.362f*v.x,.632f+Mathf.Min(i,10-i)*.487f,0):
                                v*1.383f+Vector3.up*1.55f;
                            at.z=(i%2==0?-.14f:.15f);
                            var shoot=NewPart("Staghorn",arch,at);
                            float turn=i*71.34f+j*43.156f;
                            shoot.localRotation=Quaternion.FromToRotation(Vector3.up,v)*Quaternion.Euler(0,turn,0);
                            bool gold=(i%3==1)^(j%2==0);
                            FoundryPart(gold?"LacewingGold":"LacewingRose",shoot,Vector3.zero);
                            float s=.687f+.396f*Mathf.Abs(Mathf.Sin(turn));
                            if(cover==2 && !side)s*=.67f;
                            if(cover==0 && i==5)s*=.79f;
                            tips.Add((shoot,new Vector3(s,.866f*s,s),.32f*Mathf.Abs(Mathf.Cos(turn))));
                        }
                    }
                    if(preview)foreach(var piece in frame.GetComponentsInChildren<Renderer>())
                    {
                        var block=new MaterialPropertyBlock();
                        piece.GetPropertyBlock(block);
                        block.SetVector("_Petrel",new Vector4(0,0,0,26));
                        SaltglassFinish.Apply(piece,block);
                    }
                }
                internal void Grow(float size,float distance)
                {
                    bool close=distance<(high?42:37)*(high?42:37);
                    if(high==close && Mathf.Abs(size-lastSize)<.005f)return;
                    high=close;lastSize=size;
                    foreach(var (shoot,scale,delay) in tips)
                    {
                        shoot.gameObject.SetActive(close);
                        float u=Mathf.InverseLerp(delay,1,size);
                        shoot.localScale=scale*Mathf.Lerp(.158f,1,u);
                    }
                }
            }
            Arbor frames,projection;
            void ShowGarden(TideWorks w,float distance,CoopSession game,(int,int) id,DivePlot plot)
            {
                void Show(ref Arbor current,TideWorks settings,bool ghost)
                {
                    if(current!=null && (settings==null || settings.shape!=current.form ||
                        settings.pattern!=current.cut || settings.shade!=current.cover))
                    {
                        RemoveWatchPart(current.frame);current=null;
                    }
                    if(settings==null || settings.shape==0)return;
                    current??=new Arbor(root,settings,server,ghost);
                    if(!server)current.Grow(ghost || settings.preview>Now?1:settings.Growth(Now),distance);
                }
                Show(ref frames,w,false);
                TideWorks draft=null;
                if(!server && game.ledgerOpen && game.chapter==3 && game.listingGroup==12 && id.Item1==game.MyBerth &&
                    game.yardRow==id.Item2 && game.layoutSeed==plot.seed)
                    TideWorks.Unpack(game.layoutCode,out draft,out _,out _,out _);
                Show(ref projection,draft,true);
                if(frames!=null && !server)
                {
                    // Hide only the opaque art during projection. The real lane stays solid.
                    bool hidden=projection!=null;
                    if(hidden!=masked)
                    {
                        masked=hidden;
                        foreach(var r in frames.frame.GetComponentsInChildren<MeshRenderer>(true))r.forceRenderingOff=hidden;
                    }
                }
                else masked=false;
            }
            bool masked;
        }
    }
}
