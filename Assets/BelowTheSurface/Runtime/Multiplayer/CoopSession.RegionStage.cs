using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        internal sealed partial class PackVista
        {
            // Local presentation only. Both views send the same cell, tool
            // and wait commands. Orbit, key repeat and interpolation never
            // enter the campaign save or advance its clock.
            DistrictStage expeditionStage;
            internal bool Traversing=>expeditionStage is {OnChart:false};
            internal void SyncDistrict(PackRun run)
            {
                if(expeditionStage==null)return;
                if(run.game!=game || run.regionView is not (2 or 3 or 5)){LeaveDistrict();return;}
                // Reading the log or answering a story prompt should not reset
                // the player's orbit or make them switch back to 3D each time.
                expeditionStage.ReadChart(run.regionView!=2);
            }
            internal static bool TogglePressed()=>Application.isFocused && Keyboard.current?.vKey.wasPressedThisFrame==true;
            internal void DistrictView(PackRun run,VisualElement chart)
            {
                if(expeditionStage!=null){LeaveDistrict();return;}
                if(!lens || run.regionView!=2 || !run.Sane || run.game!=game || chart?.parent==null)return;
                expeditionStage=new DistrictStage(this,run,chart.parent);
                lens.enabled=true;
                DrawDistrict(run,0);
            }
            internal void LeaveDistrict()
            {
                expeditionStage?.Dispose();
                expeditionStage=null;
            }
            internal int TravelKey(Keyboard keyboard)=>expeditionStage.StepKey(keyboard);
            internal void DrawDistrict(PackRun r,float dt)
            {
                if(!Traversing)return;
                if(r.regionView!=2 || r.game!=game){LeaveDistrict();return;}
                // A remote viewer can miss the atlas packet between two active
                // crossings. Rebuild the terrain before drawing the new positions.
                if(!expeditionStage.Matches(r))
                {
                    var host=expeditionStage.Host;
                    LeaveDistrict();
                    if(host==null || !lens || !r.Sane)return;
                    expeditionStage=new DistrictStage(this,r,host);
                    lens.enabled=true;
                    dt=0;
                }
                expeditionStage.Draw(r,dt);
            }

            sealed partial class DistrictStage
            {
                const float Pitch=3.28f,Deck=.245f;
                readonly PackVista view;
                readonly Camera camera;
                readonly Transform root,actor;
                readonly int pack,site;
                readonly bool outer,reversed;
                readonly string tiles;
                internal VisualElement Host=>markers.parent;
                internal bool OnChart { get; private set; }
                internal void ReadChart(bool open)
                {
                    if(open==OnChart)return;
                    markers.style.display=open?DisplayStyle.None:DisplayStyle.Flex;
                    heldDirection=heldOrigin=-1;
                    OnChart=open;
                }
                internal bool Matches(PackRun r)=>r.regionPage==site && r.Beyond==outer &&
                    r.regionReverse==reversed && r.RegionMap.Tiles==tiles;
                readonly Vector3 savedEye;
                readonly Quaternion savedAngle;
                readonly bool savedEnabled;
                readonly VisualElement markers;
                readonly Label[] labels=new Label[30];
                readonly Vector2[] visibleLabels=new Vector2[30];
                readonly Transform[] pin=new Transform[30];
                readonly Light fill,key;
                readonly Vector2[] shoals=new Vector2[30];
                int shoalCount;
                Mesh terrain,waterMesh;
                Material pool;
                PackVista town;
                Vector3 source,goal,look;
                Quaternion bearing=Quaternion.identity;
                int cell,heldDirection=-1,heldOrigin=-1;
                float elapsed,span,turn,zoom,pace,repeatAt;
                bool Floating=>pack is 2 or 5 or 7;
                static Vector3 Place(int i)=>new Vector3((i%6-2.5f)*Pitch,0,(2-i/6)*Pitch);
                internal DistrictStage(PackVista owner,PackRun run,VisualElement parent)
                {
                    view=owner;camera=view.lens;pack=run.game;site=run.regionPage;outer=run.Beyond;
                    reversed=run.regionReverse;tiles=run.RegionMap.Tiles;
                    savedEnabled=camera.enabled;
                    savedEye=camera.transform.localPosition;savedAngle=camera.transform.localRotation;
                    // The existing set stays exactly as it was, beyond the 90 m
                    // far plane. Reuse its water backdrop and the live target.
                    root=NewPart("Expedition · "+run.RegionMap.Name,view.space,Vector3.up*152);
                    actor=NewPart("Travelling party",root,Vector3.zero);
                    markers=new VisualElement{name="district-bearings",pickingMode=PickingMode.Ignore};
                    markers.style.position=Position.Absolute;
                    markers.style.left=markers.style.right=markers.style.top=markers.style.bottom=0;
                    markers.style.overflow=Overflow.Hidden;
                    parent.Add(markers);
                    var help=Tag("Q / E orbit   ·   Shift zoom   ·   R centre",new Color32(242,232,198,255),293);
                    help.style.left=8;help.style.top=6;
                    key=LightAt("Amber shaft",new Color(1,.812f,.605f),51,18);
                    fill=LightAt("Water bounce",new Color(.223f,.79f,1),28,14);
                    for(int i=0;i<30;i++)if(run.RegionTile(i)=='~')
                    {
                        var p=Place(i);shoals[shoalCount++]=new Vector2(p.x,p.z);
                    }
                    Neighbourhood(run);
                    Bed();
                    if(Floating)BakeBanks();
                    Assemble(run);
                    Palette();
                    source=goal=look=Place(cell=run.regionCell);
                    actor.localPosition=goal;
                }
                Light LightAt(string name,Color color,float strength,float range)
                {
                    var light=NewPart(name,root,Vector3.zero).gameObject.AddComponent<Light>();
                    light.type=LightType.Point;light.color=color;light.range=range;light.intensity=strength;
                    return light;
                }
                // Keep wavelets in the marked channels. Tissue has a deeper
                // fold than sand, so the top of its pools sits a little lower.
                float WaterLine=>Floating?0:pack==4?-.286f:-.205f;
                float Floor(Vector3 p)
                {
                    float x=p.x,z=p.z;
                    float fall=Mathf.Max(0,Mathf.Max(Mathf.Abs(x)-10,Mathf.Abs(z)-8));
                    float ripples=.023f*Mathf.Sin(4.7f*z+Mathf.Cos(2.8f*x))+.019f*Mathf.Cos(3.68f*x+2*z);
                    float y=.078f*Mathf.Sin(x*1.23f+.81f*z+site)+.05f*Mathf.Cos(1.733f*z-.38f*x)+ripples;
                    if(pack is 3 or 8 or 9)y*=.53f;
                    if(pack==4)y+=.073f*Mathf.Sin(5.26f*x+2.82f*Mathf.Sin(1.89f*z+.5f));
                    if(Floating)y-=.57f;
                    else if(pack is not (3 or 8 or 9))for(int i=0;i<shoalCount;i++)
                    {
                        float dx=shoals[i].x-x,dz=shoals[i].y-z;
                        y-=(pack==4?.72f:.553f)*Mathf.SmoothStep(0,1,1-(dx*dx*.36f+dz*dz*.8f));
                    }
                    // Keep a continuous sloping shoulder below the outer stones.
                    // The steeper drop starts behind them, beyond the swim lane.
                    float outerFall=Mathf.Max(fall,Mathf.Sqrt(x*x+z*z)-11.38f);
                    float shelf=Mathf.Max(0,outerFall+.46f*Mathf.Sin(x*1.32f+z*1.59f)-3.18f);
                    return y-.064f*fall-.14f*shelf*shelf;
                }
                // Stamp a short contact shadow into the existing occlusion channel.
                // Exclude the party, floating animals and all removable pickups.
                readonly System.Collections.Generic.List<Vector4> shadePads=new(96);
                void GroundShade(Color32[] paint,int count,float pitch)
                {
                    foreach(var pad in shadePads)
                    {
                        int left=Mathf.Max(0,Mathf.FloorToInt((pad.x-pad.z)/pitch)+count/2);
                        int right=Mathf.Min(count,Mathf.CeilToInt((pad.x+pad.z)/pitch)+count/2);
                        int lower=Mathf.Max(0,Mathf.FloorToInt((pad.y-pad.w)/pitch)+count/2);
                        int upper=Mathf.Min(count,Mathf.CeilToInt((pad.y+pad.w)/pitch)+count/2);
                        for(int z=lower;z<=upper;z++)
                        for(int x=left;x<=right;x++)
                        {
                            float dx=((x-count/2)*pitch-pad.x)/pad.z;
                            float dz=((z-count/2)*pitch-pad.y)/pad.w;
                            float contact=Mathf.Clamp01(1-dx*dx-dz*dz);
                            int k=z*(count+1)+x;
                            byte shade=(byte)Mathf.Min(paint[k].r,255-93*contact*contact);
                            paint[k]=new Color32(shade,shade,shade,255);
                        }
                    }
                    shadePads.Clear();
                }
                void Bed()
                {
                    const int count=192;
                    const float pitch=35.28f/count;
                    var vertices=new Vector3[(count+1)*(count+1)];
                    var uv=new Vector2[vertices.Length];
                    var blend=new Vector2[vertices.Length];
                    var colors=new Color32[vertices.Length];
                    var indices=new int[count*count*6];
                    for(int j=0,n=0;j<=count;j++)
                    for(int i=0;i<=count;i++,n++)
                    {
                        float x=(i-count/2)*pitch,z=(j-count/2)*pitch;
                        // Drop the far ring below the water backdrop. The inner
                        // vertices retain their spacing for contact shadows.
                        float rim=Mathf.Max(0,Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))-14);
                        float apron=1+.023f*rim*rim;
                        var p=new Vector3(x*apron,0,z*apron);
                        p.y=Floor(p);
                        vertices[n]=p;
                        uv[n]=new Vector2(x*.125f,z*.125f);
                        float wave=.5f+.5f*Mathf.Cos(1.38f*x+.94f*z+Mathf.Sin(1.67f*z));
                        blend[n]=new Vector2(4,wave);
                        byte shade=(byte)(209+37*wave);
                        colors[n]=new Color32(shade,shade,shade,255);
                        if(i==count || j==count)continue;
                        int a=n+count+1,k=6*(j*count+i);
                        indices[k]=n;indices[k+1]=a;indices[k+2]=n+1;
                        indices[k+3]=n+1;indices[k+4]=a;indices[k+5]=a+1;
                    }
                    GroundShade(colors,count,pitch);
                    terrain=new Mesh{name="Intertidal bars",vertices=vertices,uv=uv,uv2=blend,
                        uv3=new Vector2[vertices.Length],colors32=colors,triangles=indices};
                    terrain.RecalculateNormals();terrain.RecalculateTangents();terrain.RecalculateBounds();
                    terrain.UploadMeshData(true);
                    var bed=NewPart("Seabed",root,Vector3.zero);
                    bed.gameObject.AddComponent<MeshFilter>().sharedMesh=terrain;
                    bed.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Resources.Load<Material>("Haven/Saltglass");
                    var tint=new MaterialPropertyBlock();
                    tint.SetVector("_Petrel",new Vector4(outer?2:1,pack,site,60));
                    SaltglassFinish.Apply(bed.GetComponent<MeshRenderer>(),tint);
                    // SlackWater uses local XY as its wave coordinates. A
                    // radial skirt lets the far water fade into the backdrop.
                    const int sides=64;
                    var sea=new Vector3[sides+1];
                    var fan=new int[sides*3];
                    for(int i=0;i<sides;i++)
                    {
                        float theta=2*i*Mathf.PI/sides;
                        sea[i+1]=new Vector3(.5f*Mathf.Cos(theta),.5f*Mathf.Sin(theta),0);
                        fan[3*i]=0;fan[3*i+1]=1+(i+1)%sides;fan[3*i+2]=i+1;
                    }
                    waterMesh=new Mesh{name="District waterline",vertices=sea,triangles=fan};
                    waterMesh.RecalculateBounds();waterMesh.UploadMeshData(true);
                    var water=flood=NewPart("Flood channels",root,Vector3.up*WaterLine);
                    water.localRotation=Quaternion.Euler(90,0,0);water.localScale=Vector3.one*49;
                    water.gameObject.AddComponent<MeshFilter>().sharedMesh=waterMesh;
                    pool=new Material(Resources.Load<Shader>("Haven/SlackWater"));
                    if(Floating)pool.SetFloat("_Chart",1);
                    water.gameObject.AddComponent<MeshRenderer>().sharedMaterial=pool;
                }
                // Imported pivots vary, so fit the complete rendered bounds,
                // then seat the base in the actual local sand or waterline.
                Transform SetPiece(string id,Vector3 p,float width,float yaw,float sunk=.04f,int finish=0)
                {
                    var model=view.Fit(id,root,p,1,yaw);
                    var parts=model.GetComponentsInChildren<MeshRenderer>();
                    var bounds=parts[0].bounds;
                    for(int i=1;i<parts.Length;i++)bounds.Encapsulate(parts[i].bounds);
                    float scale=width/Mathf.Max(.01f,bounds.size.x,bounds.size.z,bounds.size.y*.74f);
                    model.localScale=Vector3.one*scale;
                    var localBase=root.InverseTransformPoint(new Vector3(bounds.center.x,bounds.min.y,bounds.center.z));
                    p.y=Floor(p)+p.y-sunk;
                    model.localPosition=p-(localBase-model.localPosition)*scale;
                    if(!Floating && finish!=0 && id is "HarpStone" or "CinchWall" or "HarpFlutes" or "NacreFan" or "CormorantKelp")
                        shadePads.Add(new Vector4(p.x,p.z,.29f+bounds.extents.x*scale,.29f+bounds.extents.z*scale));
                    if(finish!=0)TintStudy(model,finish);
                    return model;
                }
                void Neighbourhood(PackRun r)
                {
                    for(int i=0;i<30;i++)
                    {
                        Vector3 p=Place(i);
                        float yaw=(i*97+site*23)%360;
                        char tile=r.RegionTile(i);
                        if(tile=='#'){DistrictReef(i,p,yaw);continue;}
                        var lightPoint=p;
                        lightPoint.y=Floating?.035f:pack==9?.41f:Mathf.Max(WaterLine+.04f,Floor(p)+.079f);
                        routeLights[i]=view.Fit("ChorusRipple",root,lightPoint,.42f);
                        TintStudy(routeLights[i],40);
                        if(tile=='.' || pack is 5 or 8 && tile is '+' or '-')
                        {
                            if(!Floating)
                            {
                                var corner=p+new Vector3(1.45f,0,1.39f);
                                Foothold(i,corner,yaw,false);
                            }
                            continue;
                        }
                        Station(r,i,p,tile);
                        labels[i]=Tag("",Color.white,54);
                    }
                    Shore();
                }
                void Assemble(PackRun r)
                {
                    if(pack!=0){MountCraft(r);return;}
                    town=new PackVista(actor,null,r);
                    actor.localScale=Vector3.one*Deck;
                }
                void StepTown(PackRun run,float speed)
                {
                    town.crown.localPosition=Vector3.up*(run.regionGear==0?1.32f:.47f);
                    town.crown.localRotation=Quaternion.Euler(0,0,2.3f*Mathf.Sin(pace)*speed);
                    for(int i=0;i<6;i++)
                    {
                        float side=i<3?-1:1;
                        float t=pace+(i%2)*Mathf.PI;
                        float lift=.85f*speed*Mathf.Max(0,Mathf.Sin(t));
                        Vector3 pad=town.fixedFeet[i]-Vector3.forward*(Mathf.Cos(t)*1.06f*speed);
                        Vector3 ground=root.InverseTransformPoint(actor.TransformPoint(pad));
                        pad.y=(Floor(ground)-actor.localPosition.y)/Deck+.217f+lift;
                        var socket=town.crown.localPosition+town.crown.localRotation*Socket(i);
                        float length=Mathf.Max(2.176f,(socket-pad).magnitude-1.824f);
                        var bend=Knee(socket,pad,side,length);
                        Link(town.joint[i],socket,bend,2.042f);
                        Link(town.piston[i],bend,pad,2.176f);
                        town.toe[i].localPosition=pad;
                        town.toe[i].localRotation=Quaternion.Euler(16*lift,0,8*side*lift);
                    }
                }
                Label Tag(string text,Color ink,float width)
                {
                    var label=new Label(text){enableRichText=false,pickingMode=PickingMode.Ignore};
                    var s=label.style;s.position=Position.Absolute;s.width=width;s.height=25;
                    s.color=ink;s.fontSize=15;s.unityFontStyleAndWeight=FontStyle.Bold;s.unityTextAlign=TextAnchor.MiddleCenter;
                    s.backgroundColor=new Color(.017f,.076f,.116f,.87f);
                    s.borderTopLeftRadius=s.borderBottomRightRadius=s.borderTopRightRadius=s.borderBottomLeftRadius=6;
                    markers.Add(label);
                    return label;
                }
                void PositionTags(PackRun r)
                {
                    float w=markers.contentRect.width,h=markers.contentRect.height;
                    if(!(w>0 && h>0))return;
                    float wide=Mathf.Min(w,h*camera.aspect),high=wide/camera.aspect;
                    int count=0;
                    for(int layer=0;layer<2;layer++)
                    for(int i=0;i<30;i++)
                    {
                        var label=labels[i];if(label==null)continue;
                        char tile=r.RegionTile(i);
                        bool job=tile is 'A' or 'B' || outer && tile=='?' && r.CanMeet;
                        if(job!=(layer==0))continue;
                        bool seen=(tile=='A' && (r.regionJobs&1)!=0 || tile=='B' && (r.regionJobs&2)!=0 || tile=='?' && (r.regionJobs&8)!=0);
                        var p=camera.WorldToViewportPoint(root.TransformPoint(tags[i]));
                        float x=(w-wide)*.5f+p.x*wide,y=(h-high)*.5f+(1-p.y)*high;
                        bool visible=p.z>0 && p.x>.03f && p.x<.97f && p.y>.06f && p.y<.94f && !seen && (x>313 || y>48);
                        if(!seen && p.z>0 && job && !visible)
                        {
                            x=Mathf.Clamp(x,(w-wide)*.5f+35,(w+wide)*.5f-35);
                            y=Mathf.Clamp(y,x>313?24:62,(h+high)*.5f-24);
                            visible=true;
                        }
                        if(visible && Mathf.Abs(x-w*.5f)<high*.315f && Mathf.Abs(y-h*.5f)<high*.19f)
                        {
                            if(job)y=h*.5f-high*.29f;
                            else visible=false;
                        }
                        for(int n=0;n<count && visible;n++)
                        {
                            if(Mathf.Abs(x-visibleLabels[n].x)>58 || Mathf.Abs(y-visibleLabels[n].y)>28)continue;
                            if(job)y=visibleLabels[n].y+(y<h*.5f?29:-29);
                            else visible=false;
                        }
                        label.style.display=visible?DisplayStyle.Flex:DisplayStyle.None;
                        if(!visible)continue;
                        visibleLabels[count++]=new Vector2(x,y);
                        label.style.left=x-28;label.style.top=y-13;
                        label.text=tile switch {'A'=>"A",'B'=>"B",'E'=>"OUT",'@'=>"IN",'G'=>r.GateOpen?"OPEN":"GATE",'~'=>"TIDE",'+'=>"+",'-'=>"−",_=>"?"};
                        Color ink=!r.DistrictPass(i)?new Color32(255,143,117,255):tile=='A'?new Color32(255,198,109,255):
                            tile=='B'?new Color32(108,211,255,255):new Color32(217,241,219,255);
                        label.style.color=ink;
                    }
                }
                internal int StepKey(Keyboard k)
                {
                    int key=k.aKey.isPressed || k.leftArrowKey.isPressed?0:k.wKey.isPressed || k.upArrowKey.isPressed?1:
                        k.sKey.isPressed || k.downArrowKey.isPressed?2:k.dKey.isPressed || k.rightArrowKey.isPressed?3:-1;
                    if(key<0){heldDirection=-1;return -1;}
                    // A reef or an unanswered network order must not submit
                    // a fresh checkpoint every frame the button stays down.
                    if(elapsed<span || key==heldDirection && (heldOrigin==cell || Time.unscaledTime<repeatAt))return -1;
                    heldDirection=key;heldOrigin=cell;repeatAt=Time.unscaledTime+.31f;
                    return key;
                }
                internal void Draw(PackRun r,float dt)
                {
                    if(r.regionCell!=cell)
                    {
                        source=goal;goal=Place(cell=r.regionCell);
                        span=.41f+(goal-source).magnitude*.094f;elapsed=0;
                        bearing=Quaternion.LookRotation(goal-source);
                    }
                    elapsed=Mathf.Min(span,elapsed+dt);
                    float u=span==0?1:elapsed/span;
                    Vector3 p=Vector3.Lerp(source,goal,Mathf.SmoothStep(0,1,u));
                    float speed=Mathf.Clamp01(Mathf.Sin(u*Mathf.PI)*2.8f);
                    pace+=dt*speed*22;
                    actor.localRotation=Quaternion.RotateTowards(actor.localRotation,bearing,dt*493);
                    ReadShore(r,dt);
                    if(town!=null)
                    {
                        actor.localPosition=p+Vector3.up*(Floor(p)+Deck*1.75f);
                        StepTown(r,speed);
                    }
                    else MoveCraft(r,p,speed,dt);
                    var keyboard=Application.isFocused?Keyboard.current:null;
                    if(keyboard!=null)
                    {
                        turn+=(keyboard.eKey.ReadValue()-keyboard.qKey.ReadValue())*dt*86;
                        zoom=Mathf.MoveTowards(zoom,keyboard.leftShiftKey.isPressed?1:0,dt*3);
                        if(keyboard.rKey.wasPressedThisFrame)turn=0;
                    }
                    look=Vector3.Lerp(look,p,dt==0?1:1-Mathf.Exp(-13*dt));
                    float sight=pack switch {0=>.27f,1 or 2 or 4=>0,6 or 8=>.77f,_=>.56f};
                    var focus=look+Vector3.up*(actor.localPosition.y+sight);
                    var offset=Quaternion.Euler(0,turn,0)*new Vector3(-3.23f,4.33f,-5.52f)*Mathf.Lerp(pack is 2 or 5?1.32f:1.16f,.67f,zoom);
                    camera.transform.position=root.TransformPoint(focus+offset);
                    camera.transform.LookAt(root.TransformPoint(focus));
                    ClearSight(focus+offset,focus);
                    key.transform.localPosition=focus+new Vector3(-3.8f,5.62f,-3.67f);
                    fill.transform.localPosition=focus+new Vector3(3.21f,3.36f,3.073f);
                    PositionTags(r);
                }
                internal void Dispose()
                {
                    markers.RemoveFromHierarchy();
                    if(camera)
                    {
                        camera.transform.localPosition=savedEye;camera.transform.localRotation=savedAngle;
                        camera.enabled=savedEnabled;
                    }
                    RemoveWatchPart(root);
                    if(terrain)Destroy(terrain);
                    if(waterMesh)Destroy(waterMesh);
                    if(pool)Destroy(pool);
                    if(shallows)Destroy(shallows);
                }
            }
        }
    }
}
