using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        float nextSteering;
        bool helmDown;
        void CrewHelm(PackRun game,Berth home,Berth me)
        {
            var input=production.HelmInput(game);
            var snapshot=home.airship;
            production.FollowAirship(game,snapshot,Time.unscaledDeltaTime);
            if(game.done || game.phase!=0){helmDown=false;return;}
            bool active=input.sqrMagnitude>.001f;
            if(!active && !helmDown || active && Time.unscaledTime<nextSteering)return;
            if(snapshot is {pilot:>0} && snapshot.pilot!=me.id){helmDown=false;return;}
            var msg=new CoopInput{type="skyHelm",slot=game.leg,revision=home.packSerial,specimen=game.seed,
                rescueTarget=home.id,x=input.x,z=input.y};
            if(school.Replica)Send(msg);
            else if(peers.TryGetValue(me.id,out var peer))SteerAirship(me.id,peer,msg);
            nextSteering=Time.unscaledTime+.104f;
            helmDown=active;
        }
        bool SteerAirship(int id,Peer peer,CoopInput input)
        {
            var sailor=peer.Harbor.card;
            if(!peer.Harbor.arrived || sailor==null || sailor.id!=id || sailor.dock==0 ||
                peer.Diver.Health.IsDead || !float.IsFinite(input.x+input.z) ||
                Mathf.Abs(input.x)>1 || Mathf.Abs(input.z)>1 ||
                !MarketDesk(sailor,peer.Diver,out var b) || b.dock!=b.id || b.id!=input.rescueTarget ||
                !peers.TryGetValue(b.id,out var host) || !AtHomePier(b,host.Diver.Body.position) ||
                b.pack is not {game:2,done:false,phase:0} trip || !trip.Sane || input.revision!=b.packSerial ||
                trip.leg!=input.slot || trip.seed!=input.specimen)return false;
            var axis=Vector2.ClampMagnitude(new Vector2(input.x,input.z),1);
            if(b.airship==null && axis.sqrMagnitude<.001f)return false;
            var route=b.airship??=new PackVista.Airship{harbor=b.id,leg=trip.leg,seed=trip.seed};
            if(!route.Matches(trip))return false;
            if(route.pilot!=0 && route.pilot!=id && Time.unscaledTime<route.renew)return false;
            route.steering=axis;
            route.pilot=axis.sqrMagnitude>.001f?id:0;
            route.renew=Time.unscaledTime+.63f;
            return true;
        }
        void FlyTogether(Peer keeper,Berth home)
        {
            var route=home.airship;
            if(Race || home.dock!=home.id || !AtHomePier(home,keeper.Diver.Body.position) || !route.Matches(home.pack))
            {
                home.airship=null;
                return;
            }
            float now=Time.unscaledTime;
            // A keyboard release or a lost pilot yields the wheel. A guest never
            // supplies displacement, elapsed time, height or a mooring position.
            if(route.pilot!=0 && (now>=route.renew || !peers.TryGetValue(route.pilot,out var crew) ||
                crew.Diver.Health.IsDead || crew.Harbor.card.dock!=home.id || !AtHomePier(crew.Harbor.card,crew.Diver.Body.position)))
            {
                route.pilot=0;
                route.steering=default;
            }
            route.Sail(home.pack,route.steering,Time.unscaledDeltaTime,route.pilot!=0);
            if(now<route.broadcast)return;
            route.broadcast=now+(route.pilot==0 && route.pressure.sqrMagnitude<.001f?.43f:.128f);
            route.serial=home.packSerial;
            string payload=null;
            foreach(var pair in peers)
            {
                var guest=pair.Value;
                if(guest.Diver==local || !guest.Harbor.arrived || guest.Harbor.card.dock!=home.id)continue;
                payload??=JsonUtility.ToJson(route);
                SendTo(pair.Key,new CoopState{type="skyCourse",feedback=payload});
            }
        }
        void ReadAirship(string data)
        {
            if(string.IsNullOrEmpty(data) || data.Length>620)return;
            var route=JsonUtility.FromJson<PackVista.Airship>(data);
            if(route==null || !route.Valid || !berths.TryGetValue(route.harbor,out var host) ||
                OwnBerth?.dock!=route.harbor || !route.Matches(host.pack) || route.serial!=host.packSerial)return;
            host.airship=route;
        }

        internal sealed partial class PackVista
        {
            // A solo title voyage and a lodge voyage use the same flight model.
            // Only the host advances the shared one. A client sends steering input.
            Transform chain,front,landing;
            readonly Transform[] peaks=new Transform[3],landmarks=new Transform[3];
            Airship flight=new();
            internal Vector2 FlightPosition=>flight.ground;
            int launchLeg=-1;
            internal bool Piloting { get; private set; }
            internal static Vector2 Delta(PackRun r,int i)=>new((i-1)*12.86f+(r.Roll(i+7)-1)*1.39f,
                (i==1?7.83f:1.741f)+(r.Roll(i+3)-1)*2.31f);
            static Vector3 Level(Vector2 p,float y)=>new(p.x,y,p.y);
            static float FrontEdge(float age)=>Mathf.MoveTowards(-18.1f,-6.37f,age*.807f);
            void BuildChain()
            {
                chain=NewPart("Saltglass wind map",space,Vector3.zero);
                for(int i=0;i<3;i++)
                {
                    var peak=peaks[i]=NewPart("Lake",chain,Vector3.zero);
                    var caldera=Instantiate(crag,peak,false);
                    caldera.localRotation=Quaternion.Euler(0,i*61,0);
                    TintStudy(caldera,41);
                    var water=Instantiate(craterLake,peak,false);
                    var tint=new MaterialPropertyBlock();
                    tint.SetFloat("_Lake",1);
                    water.GetComponent<MeshRenderer>().SetPropertyBlock(tint);
                }
                var pier=new Vector3(-3.2f,-3.71f,-13.51f);
                Fit("WayfarerIsland",chain,pier,4.38f);
                Fit("CirrusTower",chain,pier+Vector3.up*.584f,1.452f);
                for(int n=0;n<4;n++)
                {
                    var spot=pier+new Vector3(Mathf.Cos(n*1.54f)*1.861f,.49f,Mathf.Sin(n*1.54f)*1.861f);
                    Fit("CirrusHome",chain,spot,.883f,72*n);
                }
                landing=Fit("ChorusRipple",chain,Vector3.zero,2.58f);
                TintStudy(landing,40);
                front=NewPart("Closing wind",chain,Vector3.zero);
                for(int i=-1;i<=1;i+=2)
                    TintStudy(Fit("CalderaFunnel",front,new Vector3(12.32f*i,0,Mathf.Sin(i*1.39f)),.739f+.209f*Mathf.Sin(i),104*i),42);
            }
            internal void Helm(PackRun r,bool active)
            {
                if(game!=2)return;
                Piloting=active && r.phase==0 && !r.done;
                if(Piloting && !chain)BuildChain();
                spin=0;
                if(chain)chain.gameObject.SetActive(Piloting);
                filter.localScale=Vector3.one*(Piloting?92:49);
                crag.gameObject.SetActive(!Piloting);
                craterLake.gameObject.SetActive(!Piloting);
                outerIslets.gameObject.SetActive(!Piloting);
                surge.SetFloat("_Chart",Piloting?2:1);
                if(!Piloting)surge.SetVector("_ReefA",new Vector4(0,0,6.16f,6.16f));
                for(int i=0;i<3;i++)
                {
                    landmarks[i].SetParent(Piloting?peaks[i]:blocks,false);
                    landmarks[i].gameObject.SetActive(Piloting || i==r.Mooring);
                }
                if(Piloting)
                {
                    if(launchLeg!=r.leg)Launch(r);
                    else SetCoast(r);
                }
                if(!Piloting)skyCut=-1;
            }
            void Launch(PackRun r)
            {
                launchLeg=r.leg;
                flight=new Airship();
                SetCoast(r);
            }
            void SetCoast(PackRun r)
            {
                for(int i=0;i<3;i++)
                {
                    var peak=peaks[i];
                    var xy=Delta(r,i);
                    peak.localPosition=Level(xy,0);
                    float width=i==1?1.09f:i==0?.82f:.873f;
                    float depth=i==1?.965f:i==0?.92f:1.083f;
                    peak.localScale=new Vector3(width,1,depth);
                    surge.SetVector(i==0?"_ReefA":i==1?"_ReefB":"_ReefC",new Vector4(xy.x,xy.y,6.16f*width,6.16f*depth));
                }
            }
            internal Vector2 HelmInput(PackRun run)
            {
                if(game!=2)return default;
                if(run.done || run.phase!=0)
                {
                    if(Piloting)Helm(run,false);
                    launchLeg=-1;
                    return default;
                }
                var keys=Application.isFocused?Keyboard.current:null;
                if(keys?.oKey.wasPressedThisFrame==true)Helm(run,!Piloting);
                if(!Piloting || keys==null)return default;
                return new Vector2((keys.dKey.isPressed || keys.rightArrowKey.isPressed?1:0)-(keys.aKey.isPressed || keys.leftArrowKey.isPressed?1:0),
                    (keys.wKey.isPressed || keys.upArrowKey.isPressed?1:0)-(keys.sKey.isPressed || keys.downArrowKey.isPressed?1:0));
            }
            internal void ReadHelm(PackRun run,float dt)
            {
                if(game==2)Sail(run,HelmInput(run),dt);
            }
            internal void Sail(PackRun r,Vector2 axis,float dt)
            {
                if(!Piloting || r.phase!=0 || r.done)return;
                if(launchLeg!=r.leg)Launch(r);
                flight.Sail(r,axis,dt);
            }
            internal void FollowAirship(PackRun r,Airship route,float dt)
            {
                if(!Piloting || route==null || !route.Matches(r))return;
                if(launchLeg!=r.leg)Launch(r);
                float w=(flight.ground-route.ground).sqrMagnitude>4?1:1-Mathf.Exp(-18*dt);
                flight.ground=Vector2.Lerp(flight.ground,route.ground,w);
                flight.course=Mathf.LerpAngle(flight.course,route.course,w);
                flight.roll=Mathf.Lerp(flight.roll,route.roll,w);
                flight.altitude=Mathf.Lerp(flight.altitude,route.altitude,w);
                flight.pressure=route.pressure;
                flight.gale=route.gale;
                flight.warning=route.warning;
            }
            [System.Serializable] internal sealed class Airship
            {
                public int harbor,seed,leg,pilot,serial;
                public Vector2 pressure,ground=new(0,-12.4f);
                public float course,roll,altitude=3.61f,gale,warning;
                internal Vector2 steering;
                internal float renew,broadcast;
                internal bool Matches(PackRun r)=>r is {game:2,done:false,phase:0} && r.seed==seed && r.leg==leg;
                internal bool Valid=>float.IsFinite(course+roll+altitude+gale+warning+ground.x+ground.y+pressure.x+pressure.y) &&
                    Mathf.Abs(ground.x)<=18.26f && ground.y is >=-16.5f and <=13.77f && altitude is >=3.6f and <=8.7f &&
                    Mathf.Abs(roll)<=14.01f && pressure.sqrMagnitude<64 && gale>=0;
                internal bool Above(PackRun r)=>r.Mooring!=r.Vortex && (ground-Delta(r,r.Mooring)).sqrMagnitude<4.71f &&
                    Mathf.Abs(altitude-3.61f-r.first*.82f)<.16f;
                internal void Sail(PackRun r,Vector2 axis,float dt,bool drift=true)
                {
                    dt=Mathf.Clamp(dt,0,.1f);
                    warning=Mathf.Max(0,warning-dt);
                    if(gale>0 || axis.sqrMagnitude>.01f)gale+=dt;
                    float wind=drift?(r.second-1+r.Crosswind)*.826f:0;
                    float speed=r.Airframe==2?5.46f:r.Airframe==0?4.416f:4.984f;
                    var force=Vector2.ClampMagnitude(axis,1)*speed+Vector2.right*wind;
                    pressure=Vector2.MoveTowards(pressure,force,dt*(r.Airframe==0?12.1f:8.83f));
                    ground+=pressure*dt;
                    var slip=ground-Delta(r,r.Vortex);
                    if(slip.sqrMagnitude<18.49f)
                    {
                        // A collision slides the ship around the column. Steering
                        // tangentially is always possible, including on a calm day.
                        Vector2 n=slip.sqrMagnitude<.0001f?Vector2.down:slip.normalized;
                        ground=Delta(r,r.Vortex)+n*4.3f;
                        pressure-=Mathf.Min(0,Vector2.Dot(pressure,n))*n;
                        warning=1.27f;
                    }
                    ground.x=Mathf.Clamp(ground.x,-18.25f,18.25f);
                    ground.y=Mathf.Clamp(ground.y,FrontEdge(gale)+1.67f,13.76f);
                    float facing=pressure.sqrMagnitude>.1f?Mathf.Atan2(pressure.x,pressure.y)*Mathf.Rad2Deg:course;
                    roll=Mathf.MoveTowards(roll,Mathf.Clamp(-Mathf.DeltaAngle(course,facing)*.23f,-14,14),dt*76);
                    course=Mathf.MoveTowardsAngle(course,facing,dt*(r.Airframe==0?135:94));
                    // Rise on the updraft over the high northern escarpments.
                    // Clear the entire envelope and trailing cable before crossing.
                    float safe=3.61f+r.first*.82f;
                    for(int i=0;i<3;i++)
                    {
                        var north=ground-Delta(r,i);
                        float range=Mathf.Max(0,Mathf.Abs(north.x)-3.94f);
                        float distance=new Vector2(range,north.y-4.2f).magnitude;
                        float height=i==2?8.683f:i==0?7.268f:6.438f;
                        safe=Mathf.Max(safe,Mathf.Lerp(height,3.61f,Mathf.SmoothStep(0,1,(distance-1.89f)/2.066f)));
                    }
                    altitude=Mathf.MoveTowards(altitude,safe,dt*(safe>altitude?15.882f:7.51f));
                }
            }
            internal bool OverLake(PackRun r)=>Piloting && !r.done && r.phase==0 && flight.Above(r);
            internal string WindGuide(PackRun r)
            {
                if(r.Mooring==r.Vortex)return "Waterspout ahead   ·   Choose Change lake";
                if(flight.warning>0)return "The funnel pushes back   ·   Steer around its edge";
                if(OverLake(r))return r.SkyReady?"On the ridge   ·   Moor here":r.Guide();
                var offset=Delta(r,r.Mooring)-flight.ground;
                string horizontal=Mathf.Abs(offset.x)>1.24f?offset.x<0?"west":"east":"";
                string vertical=Mathf.Abs(offset.y)>1.24f?offset.y<0?"south":"north":"";
                if(horizontal.Length==0 && vertical.Length==0)return "Hold until the balloon levels";
                return "Fly "+vertical+horizontal+"   ·   "+Mathf.CeilToInt(offset.magnitude*10)+" m to the lake   ·   "+r.SkyTrim;
            }
            void FlyMap(PackRun r,float t,float drift,out Vector3 eye,out Vector3 focus)
            {
                if(launchLeg!=r.leg)Launch(r);
                storm.localPosition=Level(Delta(r,r.Vortex),0);
                landing.gameObject.SetActive(r.Mooring!=r.Vortex);
                landing.localPosition=Level(Delta(r,r.Mooring),1.392f);
                landing.localRotation=Quaternion.Euler(0,t*26,0);
                surge.SetFloat("_Gale",FrontEdge(flight.gale));
                front.localPosition=new Vector3(0,-3.45f,FrontEdge(flight.gale));
                hero.localPosition=Level(flight.ground,flight.altitude+.05f*drift);
                hero.localRotation=Quaternion.Euler(1.741f*drift,flight.course-68,flight.roll);
                var axle=hero.localPosition+hero.localRotation*pulley.localPosition;
                lift.localScale=Vector3.one*.438f;
                lift.localPosition=axle+new Vector3(-.039f*flight.pressure.x,-.697f,-.047f*flight.pressure.y);
                Link(plumb,lift.localPosition+Vector3.up*.4f,axle,1);
                // Give the pilot a little look-ahead from the launch. Ease
                // back in over the ridge without obscuring the mooring ring.
                float approach=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-11,1,flight.ground.y));
                focus=Level(flight.ground,2.44f)+Vector3.forward*(3.418f+1.51f*approach);
                eye=focus+new Vector3(.037f,15.829f,-15.013f)*(1.062f+.131f*approach);
            }
        }
    }
}
