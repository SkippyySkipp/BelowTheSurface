using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        internal sealed partial class PackVista
        {
            sealed partial class DistrictStage
            {
                // Each district has a recognisable skyline and a distinct
                // pair of working stations. These are existing authored
                // marine kits with their original material assignments.
                static readonly string[] Skyline={
                    "TrestleBellhouse","TrestleStall","HarpSpan",
                    "NacreTunnel","HarpFan","CurioRibs",
                    "CalderaNeedle","CalderaGrove","CalderaFold",
                    "DovecoteArch","VesperArch","DovecoteQuay",
                    "WhorlFringe","WhorlPlume","WhorlCoil",
                    "ShrikeTower","OspreyStack","StillwaterTower",
                    "VoluteFrame","MartenRotunda","VoluteAwning",
                    "MartenLiner","MartenBridge","CurlewRib",
                    "ShearHouse","VesperArch","ShearSeat",
                    "BrinePlatform","PuffinCabin","BrineGate"
                };
                static readonly string[] DestinationProps={
                    "CalderaStove","TrestleStall", "TrestleBellhouse","SiskinGuide", "DovecoteSeeds","TrestleBinnacle",
                    "ChorusClam","ChorusStrand", "ChimeRibbon","NacreFan", "HarpFan","CurioRibs",
                    "CalderaPulley","DovecoteChart", "CalderaFunnel","CalderaFlask", "ShrikeFresnel","CalderaBothy",
                    "DovecoteKey","DovecoteGrille", "DovecoteChart","DovecoteSeeds", "TrestleBinnacle","CinchLock",
                    "WhorlFringe","ChorusClam", "WhorlPlume","DunlinPulse", "NacreFan","WhorlCoil",
                    "WayfarerSkiff","WrenHull", "WrenHull","WayfarerSkiff", "OspreyBarge","WrenHull",
                    "VoluteLift","HarpBasket", "ChorusClam","VoluteFrame", "VoluteFloor","ChimeRim",
                    "BrineClock","MatchbookBell", "PloverRail","PuffinBed", "WrenHull","CutwaterProw",
                    "ChorusShoal","SepiaMantle", "ChorusShoal","ChorusScuttle", "SkateBody","StillwaterKeeper",
                    "StillwaterKeeper","StillwaterKeeper", "PuffinCase","PuffinBed", "StillwaterKeeper","StillwaterKeeper"
                };
                // Different silhouettes at each of the thirty outer landings.
                // Everything here uses the original model's relief and wear maps.
                static readonly string[] OuterSkyline={
                    "GannetCrossing","TrestleStall","TrestleBellhouse",
                    "CormorantKelp","NacreTunnel","CurioRibs",
                    "CalderaFold","CalderaNeedle","CalderaBothy",
                    "TrestleBellhouse","DovecoteQuay","VesperArch",
                    "WhorlPlume","WhorlFringe","WhorlCoil",
                    "StillwaterTower","OspreyStack","ShrikeTower",
                    "VoluteAwning","VoluteFrame","MartenRotunda",
                    "MartenLiner","CurlewRib","MartenBridge",
                    "HarpSpan","ShearHouse","PuffinDining",
                    "PuffinCabin","PuffinDining","BrinePlatform"
                };
                static readonly string[] OuterProps={
                    "DavitFrame","TrestleStall", "CalderaFlask","DovecoteSeeds", "TrestleBellhouse","TrestleCover",
                    "ChorusClam","NacreFan", "ChorusStrand","ChorusScuttle", "HarpFan","CurioRibs",
                    "CalderaFunnel","CalderaPulley", "CalderaRim","TrestleBinnacle", "OspreyMast","CalderaBothy",
                    "BrineClock","ChimeRim", "DovecoteChart","DovecoteKey", "PuffinCase","CinchLock",
                    "WhorlFringe","DunlinPulse", "WhorlPlume","WhorlSensor", "WhorlCoil","ChorusShoal",
                    "WrenHull","OspreyBarge", "WayfarerSkiff","WrenHull", "OspreyBarge","WayfarerSkiff",
                    "VoluteLift","NacreFan", "VoluteFrame","ChorusShoal", "ChorusClam","VoluteAwning",
                    "CurlewWheel","LacewingRose", "PloverBelt","PloverValve", "MartenBridge","WrenHull",
                    "ChorusShoal","SepiaMantle", "SkateBody","StillwaterKeeper", "ChorusShoal","StillwaterKeeper",
                    "PuffinCase","StillwaterKeeper", "CalderaStove","MatchbookBell", "StillwaterKeeper","PuffinBed"
                };
                string Crown=>outer?OuterSkyline[CurrentMap]:Skyline[CurrentMap];

                // Low secondary forms carry the silhouette into the terrain.
                // Leave the inside of each corner free for the moving party.
                void Foothold(int i,Vector3 at,float yaw,bool large)
                {
                    float size=large?.93f:.48f;
                    var foot=at+new Vector3(-.25f,0,.15f)*size;
                    if(pack==4)
                    {
                        SetPiece(i%3==0?"WhorlFringe":"WhorlPlume",foot,size*(.73f+.18f*Mathf.Sin(i)),yaw,.13f);
                        return;
                    }
                    SetPiece("HarpStone",at,size*(.89f+.26f*Mathf.Sin(i*3.64f)),yaw,.082f,32);
                    if(pack is 3 or 9 && i%3!=1)return;
                    if(pack==6 || i%4==2)
                        SetPiece("CormorantKelp",foot,size*1.51f,yaw,.11f,37);
                    else SetPiece(i%3==0?"NacreFan":"HarpFlutes",foot,size*(1+.37f*Mathf.Cos(i)),yaw,.08f,i%3==0?33:31);
                }

                void LandingLight(Transform marker,Vector3 spot)
                {
                    var lamp=LightAt("Pilot light",new Color(1,.56f,.192f),3.8f,2.95f);
                    lamp.transform.localPosition=spot;
                    lamp.transform.SetParent(marker,true);
                    lamp.shadows=LightShadows.None;
                }
                void Palette()
                {
                    // Keep brass warm against a different prevailing fill at
                    // each stop. Avoid washing the probe or the lens in white.
                    if(pack==5)return;
                    Color reflected=pack switch
                    {
                        0=>new Color(.31f,.85f,.96f),1=>new Color(.19f,.94f,.73f),
                        2=>new Color(.51f,.73f,1f),3=>new Color(.14f,.76f,.73f),
                        4=>new Color(.64f,.18f,.47f),6=>new Color(.24f,.96f,.88f),
                        7=>new Color(.51f,.79f,.78f),8=>new Color(.51f,.56f,.98f),
                        _=>new Color(.31f,.44f,.92f)
                    };
                    fill.color=reflected;
                    Color amber=pack is 4 or 9?new Color(1,.57f,.32f):new Color(1,.79f,.52f);
                    key.color=Color.Lerp(key.color,amber,outer?.71f:.23f+site*.22f);
                    key.intensity*=pack is 4 or 9?.8f:1-.04f*site;
                }
                static readonly string[] ExitProps={
                    "TrestleBellhouse","NacreTunnel","CalderaBothy","DovecoteArch","WhorlCoil",
                    "ShrikeTower","VoluteFrame","VesperDerrick","ShearHouse","BrinePlatform"
                };
                static readonly string[] Treasures={
                    "DovecoteChart","NightwatchPearl","CalderaFlask","DovecoteKey","ChorusClam",
                    "PuffinCase","ChorusScuttle","CurlewWheel","MartenLens","BrineClock"
                };
                readonly Transform[] encounters=new Transform[2];
                readonly Vector3[] offsets=new Vector3[30];
                readonly Vector3[] tags=new Vector3[30];
                // Up to 30 cells, the 22 shore pieces and the distant light.
                const int SightCount=30+22+1;
                readonly Transform[] landmarks=new Transform[SightCount];
                readonly Vector3[] landmarkAt=new Vector3[SightCount];
                readonly float[] landmarkRadius=new float[SightCount],landmarkTop=new float[SightCount];
                readonly Transform[] companions=new Transform[3];
                readonly Transform[] routeLights=new Transform[30];
                Transform craft,scope,flood,portFin,starFin,wake;
                float waterRise,height;
                int shownVersion=-1;
                int CurrentMap=>pack*3+site;
                string ScenicProp(char tile)
                {
                    if(tile=='A' || tile=='B')return (outer?OuterProps:DestinationProps)[2*CurrentMap+(tile=='A'?0:1)];
                    if(tile=='?')return outer?"SwallowFloat":Treasures[pack];
                    if(tile=='E')return ExitProps[pack];
                    if(tile=='@')return pack==9?"BrineClock":pack==3?"DovecoteQuay":Floating?"OspreyMark":"TrestleBinnacle";
                    if(tile=='G')return pack==3?"DovecoteGrille":pack==9?"BrineGate":"SemaphoreGate";
                    if(tile=='~')return "ChorusRipple";
                    return pack switch
                    {
                        0=>tile=='+'?"HarpSpan":"AukIce",1=>tile=='+'?"ChorusClam":"NacreFan",
                        2=>tile=='+'?"CalderaFunnel":"CalderaGrove",3=>tile=='+'?"MartenBridge":"HarpSpan",
                        4=>tile=='+'?"WhorlFringe":"WhorlPlume",6=>"ChorusShoal",
                        7=>tile=='+'?"CurlewWheel":"DavitFrame",9=>"BrineClock",_=>"HarpFlutes"
                    };
                }
                static Bounds BoundsOf(Transform obj)
                {
                    var parts=obj.GetComponentsInChildren<MeshRenderer>();
                    var result=parts[0].bounds;
                    for(int i=1;i<parts.Length;i++)result.Encapsulate(parts[i].bounds);
                    return result;
                }
                void MonitorSight(int index,Transform model,Vector3 at,float width)
                {
                    var bounds=BoundsOf(model);
                    landmarks[index]=model;
                    landmarkAt[index]=at;
                    landmarkTop[index]=root.InverseTransformPoint(bounds.max).y;
                    landmarkRadius[index]=Mathf.Min(width*.68f,
                        Mathf.Sqrt(bounds.extents.x*bounds.extents.x+bounds.extents.z*bounds.extents.z));
                }
                void DistrictReef(int i,Vector3 at,float yaw)
                {
                    var prop=Crown;
                    float width=pack==4?3.12f:2.66f;
                    if(pack==0 && (!outer || i%2==0) || i%2==1 && pack is 1 or 6 or 8)prop="CinchWall";
                    if(pack==5 && i%3!=0)prop="OspreyStack";
                    // Stalls along the old quay, with the timekeepers' bell
                    // houses high on the perimeter. Leave the cart lane open.
                    if(outer && pack==3 && site==0)
                    {
                        prop=i%3==0?"DovecoteQuay":"TrestleStall";
                        width=i%3==0?2.64f:2.37f;
                    }
                    if(pack==7 && i%3==1)prop="CurlewRib";
                    if(pack is 2 or 5 && prop is not "OspreyStack")
                        at.y=SeatIslet(at,3.49f,yaw);
                    else if(Floating)
                    {
                        at.y=-Floor(at)-(pack==7?.21f:.18f);
                        if(pack==5)reefs.Add(new Vector3(at.x,at.z,.46f));
                    }
                    var cliff=SetPiece(prop,at,width,pack is 3 or 9?9:yaw,pack is 0 or 1?.17f:.03f,prop=="CinchWall"?32:0);
                    MonitorSight(i,cliff,at,width);
                    if(!Floating)shadePads.Add(new Vector4(at.x,at.z,width*.72f,width*.65f));
                    if(pack==4)
                    {
                        Foothold(i,at+new Vector3(.91f,0,-.7f),yaw,true);
                        Foothold(i+1,at+new Vector3(-.69f,0,.85f),yaw+114,true);
                    }
                    else if(pack is 0 or 1 or 6 or 8)
                    {
                        at.y=0;
                        Foothold(i,at+new Vector3(-.89f,0,.91f),yaw,true);
                        Foothold(i+3,at+new Vector3(.91f,0,-.71f),yaw+67,true);
                    }
                }
                // Base the water line on the exported central saddle (Wayfarer, 0.25 m).
                // The seven outcrops around that saddle are taller and should flank
                // the building, never be used as the floor of its doorway.
                readonly System.Collections.Generic.List<Vector3> reefs=new(42);
                Texture2D shallows;
                float SeatIslet(Vector3 at,float width,float turn)
                {
                    var stone=SetPiece("WayfarerIsland",at,width,turn,0);
                    float s=stone.localScale.x;
                    stone.localPosition=new Vector3(at.x,-.043f,at.z);
                    reefs.Add(new Vector3(at.x,at.z,s*.79f));
                    return .20f*s-.043f-Floor(at);
                }

                // Bake the actual island footprints once on entry. Dynamic waves
                // sample one channel instead of walking every reef at every pixel.
                void BakeBanks()
                {
                    const int size=256;
                    const float unit=32f/size;
                    var data=new byte[size*size];
                    foreach(var reef in reefs)
                    {
                        float reach=reef.z+2.1f;
                        int left=Mathf.Max(0,Mathf.FloorToInt((reef.x-reach+16)/unit));
                        int right=Mathf.Min(size-1,Mathf.CeilToInt((reef.x+reach+16)/unit));
                        int lower=Mathf.Max(0,Mathf.FloorToInt((reef.y-reach+16)/unit));
                        int upper=Mathf.Min(size-1,Mathf.CeilToInt((reef.y+reach+16)/unit));
                        for(int z=lower;z<=upper;z++)
                        for(int x=left;x<=right;x++)
                        {
                            float dx=(x+.5f)*unit-16-reef.x,dz=(z+.5f)*unit-16-reef.y;
                            float dist=Mathf.Sqrt(dx*dx+dz*dz)-reef.z;
                            int cell=z*size+x;
                            data[cell]=(byte)Mathf.Max(data[cell],Mathf.RoundToInt(255*Mathf.Clamp01((2.1f-dist)/3f)));
                        }
                    }
                    shallows=new Texture2D(size,size,TextureFormat.R8,false,true)
                        {name="Expedition shallows",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
                    shallows.SetPixelData(data,0);
                    shallows.Apply(false,true);
                    pool.SetTexture("_DistrictReefs",shallows);
                    pool.SetFloat("_District",1);
                    pool.SetVector("_DistrictMood",new Vector4(pack,site,outer?1:0,0));
                }

                void Shore()
                {
                    for(int i=0;i<22;i++)
                    {
                        float u=(i+.19f*Mathf.Sin(i*2.07f+site))*2*Mathf.PI/22;
                        float shelf=.38f*Mathf.Sin(i*1.77f+CurrentMap);
                        var at=new Vector3((12.39f+shelf)*Mathf.Cos(u),0,(10.82f+shelf)*Mathf.Sin(u));
                        bool skyline=(i+site)%5==0 || i==6;
                        string stone=skyline?Crown:Floating?"WayfarerIsland":pack==4?"WhorlPlume":"HarpStone";
                        float width=(skyline?4.54f:2.58f)+.72f*Mathf.Sin(i+site);
                        if(Floating)
                        {
                            if(!skyline)
                            {
                                if(i%3!=1)SeatIslet(at,width,i*47);
                                continue;
                            }
                            at.y=pack==7?-Floor(at)-.37f:SeatIslet(at,5.38f,i*57);
                        }
                        var shore=SetPiece(stone,at,width,pack==3 || pack==9?i%2*90:i*47,
                            skyline?.13f:.21f,stone=="HarpStone"?32:0);
                        MonitorSight(30+i,shore,at,width);
                        if(Floating)continue;
                        if(pack==4)
                        {
                            Foothold(i,at*.875f,i*35,true);
                            continue;
                        }
                        // Let the upper silhouettes break into smaller pieces at
                        // the foot instead of forming an evenly spaced picket.
                        if(skyline)
                        {
                            var apron=at*.92f+new Vector3(-Mathf.Sin(u),0,Mathf.Cos(u))*(width*.29f);
                            SetPiece("HarpStone",apron,1.46f+.21f*Mathf.Sin(i),i*23,.28f,32);
                        }
                        at*=.888f;
                        SetPiece(i%2==0?"NacreFan":"CormorantKelp",at,1.64f+Mathf.Sin(i*4.27f)*.59f,i*31,.1f,i%2==0?33:37);
                    }
                    if(pack is 2 or 5)
                    {
                        var p=new Vector3(-4.41f,0,12.54f);
                        p.y=SeatIslet(p,6.6f,17);
                        var tower=SetPiece("ShrikeTower",p,3.94f,-26,.055f);
                        MonitorSight(52,tower,p,3.94f);
                    }
                }
                void Station(PackRun r,int i,Vector3 at,char tile)
                {
                    if(tile=='~')
                    {
                        if(!Floating)at.y=pack is 3 or 8 or 9?Floor(at)+.063f:WaterLine+.015f;
                        var current=view.Fit("ChorusRipple",root,at+Vector3.up*.023f,.93f);
                        pin[i]=current;
                        tags[i]=at+Vector3.up*.21f;
                        return;
                    }
                    string id=ScenicProp(tile);
                    bool target=tile is 'A' or 'B';
                    bool meeting=outer && tile=='?';
                    bool afloat=pack==5 && target || pack==7 && target && site==2 || meeting && Floating;
                    var shoulder=at+new Vector3(1.30f,0,1.32f);
                    if(Floating && !afloat)
                    {
                        // The sand undulates below the water. Keep the
                        // surrounding crown of the islet just above the waves.
                        shoulder.y=SeatIslet(shoulder,2.29f,28);
                    }
                    else if(afloat)shoulder.y=-Floor(shoulder)-.086f;
                    if(meeting && !Floating)
                    {
                        var baseRock=SetPiece("HarpStone",shoulder,1.08f,29,.12f,32);
                        shoulder.y=root.InverseTransformPoint(BoundsOf(baseRock).max).y-Floor(shoulder)-.024f;
                    }
                    float size=target || tile=='E'?1.41f:tile=='?'?(meeting?1.17f:.795f):1.08f;
                    var placed=pin[i]=SetPiece(id,shoulder,size,tile=='G'?0:19,.041f);
                    if(!Floating && tile!='?' && tile!='G' && !(target && pack==8))
                        shadePads.Add(new Vector4(shoulder.x,shoulder.z,size*.73f,size*.64f));
                    var bounds=BoundsOf(placed);
                    if(meeting)LandingLight(placed,root.InverseTransformPoint(bounds.center)+Vector3.up*.32f);
                    offsets[i]=placed.localPosition-at;
                    tags[i]=root.InverseTransformPoint(bounds.center+Vector3.up*bounds.extents.y)+Vector3.up*.19f;
                    if(!target)return;
                    encounters[tile=='A'?0:1]=placed;
                    if(pack==7 && site!=2)
                    {
                        var duplicate=Instantiate(placed,actor,false);
                        duplicate.name="Recovered section";
                        duplicate.localScale*=.54f;
                        duplicate.localRotation=Quaternion.identity;
                        duplicate.localPosition=Vector3.zero;
                        var cargo=BoundsOf(duplicate);
                        duplicate.localPosition=Vector3.up*.04f-actor.InverseTransformPoint(
                            cargo.center-Vector3.up*cargo.extents.y);
                        companions[tile=='A'?0:1]=duplicate;
                    }
                }
                void RailBed(PackRun r)
                {
                    // Rails meet at the same gauge as the scaled Puffin
                    // wheels. Leave a seam between the two sets of sleepers.
                    for(int i=0;i<30;i++)for(int d=2;d<=3;d++)
                    {
                        int n=PackRun.NeighbourCell(i,d);
                        if(n<0 || r.RegionTile(i)=='#' || r.RegionTile(n)=='#')continue;
                        var center=(Place(i)+Place(n))*.5f;
                        var span=view.Fit("BrineTrack",root,center+Vector3.up*(.18f+.012f*(d-2)),1,d==2?0:90);
                        span.localScale=new Vector3(.446f,.419f,Pitch/6);
                    }
                }
                Transform SizeActor(Transform obj,float width,bool ground)
                {
                    obj.gameObject.SetActive(true);
                    obj.localPosition=Vector3.zero;
                    var bounds=BoundsOf(obj);
                    float scale=width/Mathf.Max(.01f,bounds.size.x,bounds.size.z,bounds.size.y);
                    Vector3 point=bounds.center;
                    if(ground)point.y=bounds.min.y;
                    obj.localPosition=-actor.InverseTransformPoint(point)*scale;
                    obj.localScale*=scale;
                    return obj;
                }
                Transform Yacht(Transform parent,float scale)
                {
                    var launch=NewPart("Spritsail",parent,Vector3.zero);
                    view.Fit("WayfarerSkiff",launch,Vector3.zero);
                    view.Fit("WayfarerSail",launch,new Vector3(0,.127f,.067f));
                    launch.localScale=Vector3.one*scale;
                    return launch;
                }
                void MountCraft(PackRun r)
                {
                    switch(pack)
                    {
                        case 1:
                            for(int i=0;i<3;i++)
                            {
                                var animal=Instantiate(view.players[i],actor,false);
                                animal.localRotation=Quaternion.identity;
                                companions[i]=SizeActor(animal,i==0?1.98f:i==1?2.44f:2.87f,false);
                            }
                            portFin=companions[1].Find("Wing");
                            starFin=companions[1].GetChild(companions[1].childCount-1);
                            break;
                        case 2:
                            craft=Instantiate(view.balloon,actor,false);
                            craft.localRotation=Quaternion.identity;
                            SizeActor(craft,3.22f,false);
                            key.color=new Color(1,.86f,.69f);
                            break;
                        case 3:
                            craft=SizeActor(view.Fit("GannetCart",actor,Vector3.zero),1.76f,true);
                            scope=Yacht(actor,1.53f);
                            break;
                        case 4:
                            craft=view.Fit("WhorlProbe",actor,Vector3.zero,2.85f);
                            scope=view.Fit("WhorlSensor",craft,new Vector3(0,0,-.198f));
                            if(r.Type==1)view.Fit("WhorlSensor",craft,Vector3.zero,.82f,180);
                            key.color=new Color(1,.66f,.52f);
                            fill.color=new Color(.72f,.28f,1);
                            break;
                        case 5:
                            craft=Yacht(actor,1.79f);
                            scope=view.Fit("ShrikeFresnel",craft,new Vector3(0,.278f,-.303f),.38f);
                            key.color=new Color(.65f,.72f,1);
                            fill.color=new Color(1,.47f,.12f);
                            break;
                        case 6:
                            craft=view.Fit("VoluteLift",actor,Vector3.zero,.79f);
                            view.Fit("StillwaterKeeper",actor,Vector3.zero,.66f);
                            view.Fit("StillwaterHelmet",actor,Vector3.up*.97f,.66f);
                            var line=view.Fit("CalderaHawser",actor,Vector3.up*1.46f);
                            line.localScale=new Vector3(1,8,1);
                            companions[0]=view.Fit("ChorusShoal",actor,Vector3.zero,.74f);
                            companions[1]=view.Fit("ChorusShoal",actor,Vector3.zero,.95f);
                            break;
                        case 7:
                            craft=view.Fit("WrenHull",actor,Vector3.zero,.84f);
                            scope=view.Fit("WrenMotor",actor,new Vector3(0,.084f,-1.149f),.84f);
                            break;
                        case 8:
                            craft=view.Fit("ShearDolly",actor,Vector3.zero,1.16f);
                            scope=view.Fit("MartenLens",actor,Vector3.up*1.315f,.935f);
                            break;
                        case 9:
                            RailBed(r);
                            craft=view.Fit("PuffinEngine",actor,Vector3.zero,.67f);
                            break;
                    }
                    if(pack is 3 or 5 or 7)
                    {
                        wake=view.Fit("ChorusRipple",root,Vector3.zero);
                        TintStudy(wake,40);
                    }
                }
                void MoveCraft(PackRun r,Vector3 p,float speed,float dt)
                {
                    float t=Time.unscaledTime,wave=Mathf.Sin(t*1.81f),rate=dt==0?1:1-Mathf.Exp(-dt*7);
                    float y=Floor(p);
                    switch(pack)
                    {
                        case 1:
                            for(int i=0;i<3;i++)companions[i].gameObject.SetActive(r.regionGear==i);
                            if(portFin)portFin.localRotation=Quaternion.Euler(0,0,12*wave);
                            if(starFin)starFin.localRotation=Quaternion.Euler(0,0,-12*wave);
                            if(view.skin)
                            {
                                view.skin.SetVector("_Pose",new Vector4(14,t*2.315f,.018f,.84f));
                                view.skin.SetVector("_Bend",new Vector4(.18f*wave,.051f*Mathf.Cos(t*.824f),.25f,1));
                            }
                            y+=.84f+.092f*wave;
                            break;
                        case 2:
                            y=1.26f+r.regionGear*.908f+.097f*wave;
                            craft.localRotation=Quaternion.Euler(-6*speed,0,4*wave);
                            break;
                        case 3:
                            bool later=r.regionGear==1;
                            waterRise=Mathf.Lerp(waterRise,later?.54f:WaterLine,rate);
                            flood.localPosition=Vector3.up*waterRise;
                            craft.gameObject.SetActive(!later);scope.gameObject.SetActive(later);
                            if(later)y=Mathf.Max(y,waterRise-.083f+.021f*wave);
                            break;
                        case 4:
                            scope.localRotation=Quaternion.Euler(0,180,t*84);
                            y+=.82f+.05f*wave;
                            fill.intensity=26+7*wave;
                            break;
                        case 5:
                            y=-.107f+.022f*wave;
                            scope.localRotation=Quaternion.Euler(0,t*86,0);
                            break;
                        case 6:
                            y+=.49f+.073f*wave;
                            for(int j=0;j<2;j++)
                            {
                                companions[j].gameObject.SetActive(r.regionGear==j+1);
                                companions[j].localPosition=new Vector3(Mathf.Sin(t)*.39f,.52f,-1.12f);
                            }
                            break;
                        case 7:
                            y=.034f+.018f*wave;
                            scope.localRotation=Quaternion.Euler(0,180+7*wave*speed,0);
                            for(int i=0;i<2;i++)if(companions[i])companions[i].gameObject.SetActive(r.regionGear==i+1);
                            break;
                        case 8:
                            y+=.09f;
                            int frame=r.RegionShot;
                            if(frame==0)frame=(r.regionJobs&1)==0?1:2;
                            var sight=encounters[frame-1].position-actor.position;
                            sight.y=0;
                            if(sight.sqrMagnitude>.0001f)scope.rotation=Quaternion.Slerp(scope.rotation,Quaternion.LookRotation(-sight),rate);
                            break;
                        case 9:y=.373f;break;
                    }
                    height=Mathf.Lerp(height,y,rate);
                    actor.localPosition=p+Vector3.up*height;
                    if(wake)
                    {
                        wake.gameObject.SetActive(speed>.065f && (pack!=3 || r.regionGear==1));
                        wake.localPosition=p+Vector3.up*(pack==3?waterRise+.024f:.029f);
                        wake.localRotation=actor.localRotation;
                        wake.localScale=new Vector3(.8f,1,1.51f+.08f*wave);
                    }
                }
                void ReadShore(PackRun r,float dt)
                {
                    bool changed=shownVersion!=r.version;
                    shownVersion=r.version;
                    for(int i=0;i<30;i++)
                    {
                        char tile=r.RegionTile(i);
                        if(changed && routeLights[i]!=null)
                        {
                            bool near=System.Math.Abs(cell%6-i%6)+System.Math.Abs(cell/6-i/6)==1;
                            routeLights[i].gameObject.SetActive(near && r.DistrictPass(i));
                        }
                        if(!pin[i])continue;
                        if(changed && tile=='~')TintStudy(pin[i],r.RoughOpen?40:55);
                        if(changed && tile=='G')pin[i].gameObject.SetActive(!r.GateOpen);
                        if(changed && tile=='?')pin[i].gameObject.SetActive((r.regionJobs&8)==0);
                        if(tile!='A' && tile!='B')continue;
                        int bit=tile=='A'?1:2;
                        if(changed && pack is 5 or 7)pin[i].gameObject.SetActive((r.regionJobs&bit)==0 && (pack!=7 || r.regionGear!=bit));
                        if(pack==8)
                        {
                            var mark=Place(r.RegionSubject(tile));
                            var wanted=mark+offsets[i]+Vector3.up*(.36f+.063f*Mathf.Sin(Time.unscaledTime*2.12f+i));
                            var delta=Vector3.Lerp(pin[i].localPosition,wanted,dt==0?1:1-Mathf.Exp(-6*dt))-pin[i].localPosition;
                            pin[i].localPosition+=delta;tags[i]+=delta;
                        }
                    }
                }
                void ClearSight(Vector3 eye,Vector3 focus)
                {
                    Vector3 ray=eye-focus;
                    float spanXZ=ray.x*ray.x+ray.z*ray.z;
                    if(spanXZ<.0001f)return;
                    float inverseLength=1/Mathf.Sqrt(spanXZ);
                    for(int i=0;i<SightCount;i++)
                    {
                        if(!landmarks[i])continue;
                        var point=landmarkAt[i];
                        float along=((point.x-focus.x)*ray.x+(point.z-focus.z)*ray.z)/spanXZ;
                        var crossing=focus+along*ray;
                        float dx=crossing.x-point.x,dz=crossing.z-point.z;
                        // A wide roof can cut across the cart even when its
                        // centre is behind the camera. Test the near rim of
                        // the whole footprint against the sight line instead.
                        float width=landmarkRadius[i]+.79f;
                        float chord=width*width-dx*dx-dz*dz;
                        bool obscured=false;
                        if(chord>0 && along>0)
                        {
                            float rim=Mathf.Max(0,along-Mathf.Sqrt(chord)*inverseLength);
                            obscured=rim<1 && focus.y+rim*ray.y<landmarkTop[i]+.99f;
                        }
                        if(landmarks[i].gameObject.activeSelf==obscured)landmarks[i].gameObject.SetActive(!obscured);
                    }
                }
            }
        }
    }
}
