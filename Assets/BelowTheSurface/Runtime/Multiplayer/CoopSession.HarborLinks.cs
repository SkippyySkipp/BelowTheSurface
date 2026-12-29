using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // A single row parallel to the shipping lanes. Keep vacancies in place so a
        // join, departure or larger house never moves somebody else's home or boat.
        const float PlotPitch=74f, Crossing=-13.58f, HalfWalk=1.35f, PierSide=1.85f;
        readonly Berth[] neighbors=new Berth[Capacity];
        Vector3? firstPlot;
        float plotHeading;
        // Session-only. Rejoining clients get this value in the ordinary harbor card.
        readonly int shoreSeed=System.Guid.NewGuid().GetHashCode();

        bool PlaceCompetitiveHome(Berth b,Diver d)
        {
            if(!firstPlot.HasValue)
            {
                var sea=OceanRenderer.Active;
                var center=primary.boat.transform.position;
                center.y=d.Profile.SeaLevel+1.32f;
                // Reserve all six plots and the water under the connecting spans
                // before the first player spawns. Try both sides of the fleet.
                for(int i=0;i<128 && !firstPlot.HasValue;i++)
                {
                    int side=i%2==0?1:-1;
                    float heading=side*90;
                    var facing=Quaternion.Euler(0,heading,0);
                    var start=center+Vector3.right*(side*(3*LaunchSpacing+60+i/16*39))
                        +Vector3.forward*(side*(Capacity-1)*PlotPitch*.5f + ((i/2)%8-3)*36);
                    bool open=true;
                    for(int slot=0;slot<Capacity && open;slot++)
                    {
                        var plot=start+facing*Vector3.right*(slot*PlotPitch);
                        open=ClearPlot(sea,plot,facing);
                        if(slot==0)continue;
                        for(int j=1;open && j<8;j++)
                        {
                            var point=plot+facing*new Vector3(-j*PlotPitch/8,0,Crossing);
                            open=Seafloor.Height(point)<point.y-4 && !sea.ReefAt(point,6,out _);
                        }
                    }
                    if(open){firstPlot=start;plotHeading=heading;}
                }
                if(!firstPlot.HasValue)return false;
            }
            b.shoreSeed=shoreSeed;
            b.heading=plotHeading;
            b.coast=firstPlot.Value+b.Rotation*Vector3.right*(PlotPitch*b.seat);
            return true;
        }

        void TrackVisit(Peer person)
        {
            var own=person.Harbor.card;
            if(own.dock==0 || person.Diver.Health.IsDead)return;
            // Change the visited address only after reaching the destination.
            // The ship, profile and the rights to the desk stay with the owner.
            var feet=person.Diver.Body.position;
            foreach(var shore in berths.Values)
            {
                if(!shore.planted || shore.id==own.dock || !peers.ContainsKey(shore.id))continue;
                if(!OnShore(shore,feet))continue;
                var point=shore.Local(feet);
                if(Mathf.Abs(point.z-Crossing)<HalfWalk+.7f && Mathf.Abs(point.x)>PierSide)continue;
                own.dock=shore.id;
                nextHarbor=0;
                return;
            }
        }

        void LinkPiers()
        {
            System.Array.Clear(neighbors,0,neighbors.Length);
            foreach(var b in berths.Values)
                if(b.planted && (uint)b.seat<Capacity && homesArt.ContainsKey(b.id))neighbors[b.seat]=b;
            Berth next=null,last=null;
            // The lower seat owns the span. A gap left by a departing player is
            // bridged directly to the next occupied seat until it fills again.
            for(int seat=Capacity-1;seat>=0;seat--)
            {
                var b=neighbors[seat];
                if(b==null)continue;
                var a=homesArt[b.id];
                if(next!=null)Gate(homesArt[next.id],-1,false);
                Gate(a,1,next==null);
                int target=next?.id??0;
                if(a.bridgeTo!=target)
                {
                    if(a.bridge)
                    {
                        a.bridge.gameObject.SetActive(false);
                        Destroy(a.bridge.gameObject);
                        a.bridge=null;
                    }
                    a.bridgeTo=target;
                    if(next!=null)BuildBridge(a,b,next.seat);
                }
                if(Race){last??=b;next=b;}
                else Gate(a,-1,true);
            }
            if(next!=null)Gate(homesArt[next.id],-1,true);
            if(!server && OceanRenderer.Active)
            {
                var row=Vector4.zero;
                if(ViewingHarbor && next!=last)
                {
                    var first=next.World(Vector3.forward*Crossing);
                    row=new Vector4(first.x,first.z,last.coast.z-next.coast.z,PlotPitch);
                }
                OceanRenderer.Active.PierRow=row;
            }
        }

        void Gate(Island a,int side,bool closed)
        {
            var rope=side<0?a.leftGate:a.rightGate;
            if(!rope)
            {
                if(!closed || server)return;
                rope=Haven("WharfRail",a.root,new Vector3(1.7f*side,.14f,Crossing));
                rope.localRotation=Quaternion.Euler(0,90,0);
                rope.localScale=new Vector3(3.05f/3.7f,1,1);
                if(side<0)a.leftGate=rope;else a.rightGate=rope;
            }
            if(rope.gameObject.activeSelf!=closed)rope.gameObject.SetActive(closed);
        }

        void BuildBridge(Island a,Berth b,int lastSeat)
        {
            float distance=PlotPitch*(lastSeat-b.seat);
            float span=distance-2*PierSide;
            var root=a.bridge=NewPart("Pier bridge",a.root,new Vector3(PierSide,0,Crossing));
            // Use a continuous walking surface and two guard rails, even on a
            // headless host. The rendered bays can be culled independently.
            Block(root,new Vector3(span*.5f,.011f,0),new Vector3(span+.022f,.19f,2*HalfWalk));
            for(int s=-1;s<=1;s+=2)
                Block(root,new Vector3(span*.5f,.51f,s*(HalfWalk-.075f)),new Vector3(span,.86f,.15f));
            if(server)return;
            for(int k=b.seat;k<lastSeat;k++)
                DressChannel(root,b.shoreSeed,k,(k-b.seat+.5f)*PlotPitch-PierSide);
            int count=Mathf.RoundToInt(span/3.7f);
            float step=span/count;
            for(int j=0;j<count;j++)
            {
                float x=step*(j+.5f);
                var boards=Haven("WharfDeck",root,new Vector3(x,0,0));
                boards.localRotation=Quaternion.Euler(0,90,0);
                boards.localScale=new Vector3(2*HalfWalk/3.7f,1,step/3.7f);
                for(int side=-1;side<=1;side+=2)
                {
                    float z=side*(HalfWalk-.079f);
                    var rail=Haven("WharfRail",root,new Vector3(x,.099f,z));
                    rail.localScale=new Vector3(step/3.7f,1,1);
                    if(j%4==2)WharfLight(root,new Vector3(j*step,0,z));
                    else if(j>0)Haven("WharfPost",root,new Vector3(j*step,0,z));
                }
            }
            PierFootings.Gangway(root);
        }

        // Seed each physical gap independently. A joined or departed neighbor
        // changes the span, but the rocks outside the pier stay where they were.
        void DressChannel(Transform bridge,int seed,int gap,float x)
        {
            var water=NewPart("Channel "+gap,bridge,new Vector3(x,-1.32f,0));
            var rng=new System.Random(unchecked(seed+gap*48611));
            float Range(float low,float high)=>Mathf.Lerp(low,high,(float)rng.NextDouble());
            Transform Prop(string asset,Vector3 p,float turn,float size)
            {
                var t=Haven(asset,water,p,size);
                t.localRotation=Quaternion.Euler(0,180+turn,0);
                switch(asset)
                {
                    case "TideKey":SinkReef(t,Vector3.down*.97f,6.03f,5.19f,channel:true);break;
                    case "Outcrop":SinkReef(t,Vector3.down*.74f,4.22f,3.93f,channel:true);break;
                    case "Breakwater":
                        // The broken keel sits in the notch between the two
                        // high points. Leave the transom and open ribs visible.
                        SinkReef(t,new Vector3(.24f,-1.16f,.12f),5.54f,2.94f,6,channel:true);
                        break;
                }
                return t;
            }
            // Keep the 2.7 m walkway, estate wings and even the longest bows
            // clear. The landward side can be closer than the open boat slips.
            int side=rng.Next(2)==0?1:-1;
            var land=new Vector3(Range(-2.6f,2.6f),0,side>0?Range(12,18):-Range(14,20));
            var far=new Vector3(Range(-2.5f,2.5f),0,side<0?Range(11,17):-Range(14,21));
            int pattern=gap==0?0:1+((seed&3)+gap)%4;
            bool tower=pattern is 0 or 3;
            bool wreck=pattern is 0 or 1 or 4;
            float size=Range(.93f,1.21f);
            Prop("TideKey",land,Range(0,360),size);
            var crown=land+Vector3.up*(1.068f*size);
            if(tower)
            {
                float height=Range(.88f,1.19f);
                Prop("OldLight",crown,(side>0?0:180)+Range(-38,38),height);
                Prop("SeaPalm",crown+Vector3.right*2.24f*size,Range(-24,24),Range(.53f,.76f));
            }
            else
            {
                Prop("SeaPalm",crown+Vector3.right*.93f,Range(-60,60),Range(1.04f,1.54f));
                Prop("SeaPalm",crown-Vector3.right*.89f,Range(129,215),Range(.7f,1.04f));
                Prop("SeaPalm",crown+Vector3.forward*1.29f,Range(-114,-66),Range(.48f,.79f));
            }
            if(wreck)
            {
                // Present the broad side to a player walking down the bridge.
                Prop("Breakwater",far,Range(46,111)+(rng.Next(2)*180),Range(.93f,1.23f));
                Prop("Outcrop",far+new Vector3(1.85f,.28f,-side*4.65f),Range(0,360),Range(.57f,.79f));
            }
            else
            {
                float scale=Range(.56f,.89f);
                Prop("TideKey",far,Range(0,360),scale);
                Prop("SeaPalm",far+Vector3.up*scale,Range(0,360),Range(.71f,1.03f));
            }
            // Low skerries break the waterline without narrowing the channel.
            Prop("Outcrop",land+new Vector3(Range(-4.9f,-3.3f),.36f,-side*3.76f),Range(0,360),Range(.56f,.85f));
        }

        void ShowOwner(Berth b,Island a)
        {
            var eye=local.Motor.View;
            var label=a.ownerSign;
            var pos=b.Local(eye.position);
            if(!label)
            {
                label=a.ownerSign=HomeMarker(a.root,"House owner",b.id==MyBerth?
                    new Color32(255,181,85,255):new Color32(91,228,221,255));
                var name=a.ownerName=label.GetComponentInChildren<UnityEngine.UI.Text>();
                name.resizeTextMinSize=15;
                name.resizeTextMaxSize=35;
            }
            if(a.ownerName.text!=b.name)
            {
                a.ownerName.text=b.name;
                float width=Mathf.Clamp(a.ownerName.preferredWidth+38,138,432);
                a.ownerName.rectTransform.sizeDelta=new Vector2(width-20,54);
                label.sizeDelta=new Vector2(width,61);
                ((RectTransform)label.GetChild(0)).sizeDelta=new Vector2(width,5);
            }
            var distance=pos.magnitude;
            bool visible=!local.Motor.HelmInput && !ledgerOpen && !local.Motor.MenuOpen && !local.Inventory.IsOpen &&
                distance<425 && (pos.z< -8 || Mathf.Abs(pos.x)>a.plan.width+3 || pos.z>a.plan.back+4);
            // Seen lengthwise along a bridge, show the nearer neighbor instead
            // of drawing several names over the same roof.
            if(visible && Mathf.Abs(pos.x)>PlotPitch*.5f)
            {
                var bearing=new Vector2(pos.x,pos.z+4);
                foreach(var other in berths.Values)
                {
                    if(other==b || !other.planted)continue;
                    var closer=other.Local(eye.position);
                    var near=new Vector2(closer.x,closer.z+4);
                    if(near.sqrMagnitude>=bearing.sqrMagnitude ||
                        Vector2.Dot(near.normalized,bearing.normalized)<.986f)continue;
                    visible=false;
                    break;
                }
            }
            if(label.gameObject.activeSelf!=visible)label.gameObject.SetActive(visible);
            if(!visible)return;
            float height=a.plan.tier switch{1=>9.22f,2=>12.74f,3=>14.84f,_=>19.75f};
            float scale=Mathf.Clamp(distance*.00094f,.009f,.125f);
            label.localPosition=new Vector3(0,height+scale*42,-4);
            label.rotation=eye.rotation;
            label.localScale=Vector3.one*scale;
        }
    }
}
