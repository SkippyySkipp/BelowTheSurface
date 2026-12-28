using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        VisualElement regionOverlay;
        Button districtToggle;
        int regionTicket=-1;
        internal static int RegionInput(PackRun run,PackVista view=null)
        {
            var k=Application.isFocused?Keyboard.current:null;
            if(k==null)return -1;
            if(k.digit6Key.wasPressedThisFrame)return 5;
            if(!run.InRegion)return -1;
            if(k.digit1Key.wasPressedThisFrame)return 0;
            if(k.digit2Key.wasPressedThisFrame)return 1;
            if(k.digit3Key.wasPressedThisFrame)return 2;
            if(k.digit4Key.wasPressedThisFrame)return 3;
            if(k.digit5Key.wasPressedThisFrame)return 4;
            if(run.regionView!=2)return -1;
            if(view!=null && view.Traversing)
            {
                int held=view.TravelKey(k);
                if(held>=0)return held;
                return k.spaceKey.wasPressedThisFrame?4:-1;
            }
            if(k.aKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame)return 0;
            if(k.wKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame)return 1;
            if(k.sKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame)return 2;
            if(k.dKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame)return 3;
            return k.spaceKey.wasPressedThisFrame?4:-1;
        }
        void HideRegion()
        {
            production?.LeaveDistrict();
            if(districtToggle!=null)districtToggle.style.display=DisplayStyle.None;
            if(regionOverlay==null)return;
            regionOverlay.RemoveFromHierarchy();regionOverlay=null;
            if(researchLens)researchLens.enabled=true;
            if(walkBar!=null)walkBar.style.display=DisplayStyle.Flex;
            regionTicket=-1;
        }
        void ChangeDistrictCamera()
        {
            if(observing!=20 || !ledgerOpen || production==null || regionOverlay==null ||
                !MarketDesk(OwnBerth,local,out var home) || home.pack is not {InRegion:true,regionView:2} play)return;
            production.DistrictView(play,regionOverlay);
            regionTicket=-1;
        }
        void RegionStep(PackRun play,Berth home,bool owner)
        {
            if(PackVista.TogglePressed())ChangeDistrictCamera();
            if(regionOverlay==null || home.packSerial!=regionTicket)
            {
                regionTicket=home.packSerial;
                production.SyncDistrict(play);
                regionOverlay=DrawRegionChart(ledger.Q<Image>("basin"),play);
                regionOverlay.style.display=production.Traversing?DisplayStyle.None:DisplayStyle.Flex;
                researchLens.enabled=production.Traversing;
                districtToggle.style.display=play.regionView==2?DisplayStyle.Flex:DisplayStyle.None;
                districtToggle.text=production.Traversing?"V  Chart":"V  Traverse";
                if(walkBar!=null)walkBar.style.display=DisplayStyle.None;
                if(swimBar!=null)swimBar.style.display=DisplayStyle.None;
                ledger.Q<Label>("inhabitant").text=play.Status();
                benchHelp.text=owner?play.Guide()+(production.Traversing?"\n"+play.RegionDevice+"   ·   "+play.RegionRule:""):
                    "The captain charts the next passage.";
                var actions=play.Actions();
                for(int i=0;i<stationKeys.Length;i++)
                {
                    var button=stationKeys[i];
                    bool visible=i<actions.Length && actions[i].Length!=0;
                    button.userData=regionTicket;
                    button.SetEnabled(owner && visible);
                    button.style.display=visible?DisplayStyle.Flex:DisplayStyle.None;
                    if(visible)button.text=(i+1)+"  "+actions[i];
                }
            }
            if(production.Traversing)production.DrawDistrict(play,Mathf.Min(.1f,Time.unscaledDeltaTime));
            int key=RegionInput(play,production);
            if(owner && key>=0)ChooseStation(key);
        }
        // Both entrances share the same chart and hit targets. The sheet
        // scales inside the existing image rather than moving the controls.
        internal static VisualElement DrawRegionChart(VisualElement parent,PackRun run)
        {
            var view=parent.Q<DistrictSheet>("district-sheet");
            if(view==null){view=new DistrictSheet();parent.Add(view);}
            view.Show(run);
            return view;
        }
        sealed class DistrictSheet:VisualElement
        {
            readonly VisualElement paper;
            readonly Label[] cells=new Label[30];
            readonly Label area,instrument,title,left,right,rules,aid,finds,records,legend;
            PackRun route;
            static readonly Color Ink=new Color32(8,30,42,255),Sea=new Color32(10,50,65,255),
                Line=new Color32(39,89,103,255),Fog=new Color32(166,205,211,255),
                White=new Color32(251,242,210,255),Gold=new Color32(255,189,93,255),
                Blue=new Color32(114,202,249,255),Jade=new Color32(105,229,193,255),
                Warning=new Color32(246,135,104,255);
            static Vector2 Point(int cell)=>new Vector2(72+(cell%6)*91,77+(cell/6)*75);
            Label Text(float x,float y,float width,float height,int size,Color color,bool bold=false,bool center=false)
            {
                var item=new Label{enableRichText=false,pickingMode=PickingMode.Ignore};
                var s=item.style;
                s.position=Position.Absolute;s.left=x;s.top=y;s.width=width;s.height=height;
                s.marginTop=s.marginBottom=s.marginLeft=s.marginRight=0;
                s.paddingTop=s.paddingBottom=s.paddingLeft=s.paddingRight=0;
                s.fontSize=size;s.color=color;s.whiteSpace=WhiteSpace.Normal;
                s.unityFontStyleAndWeight=bold?FontStyle.Bold:FontStyle.Normal;
                s.unityTextAlign=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
                paper.Add(item);
                return item;
            }
            internal DistrictSheet()
            {
                name="district-sheet";pickingMode=PickingMode.Ignore;
                style.position=Position.Absolute;style.left=style.top=style.bottom=style.right=0;
                style.overflow=Overflow.Hidden;style.backgroundColor=Ink;
                style.alignItems=Align.Center;style.justifyContent=Justify.Center;
                paper=new VisualElement{pickingMode=PickingMode.Ignore};
                paper.style.width=1040;paper.style.height=454;paper.style.flexShrink=0;
                Add(paper);
                RegisterCallback<GeometryChangedEvent>(e=>
                {
                    float fit=Mathf.Min(e.newRect.width/1040f,e.newRect.height/454f);
                    paper.style.scale=new Scale(new Vector3(fit,fit,1));
                });
                paper.generateVisualContent+=DrawSea;
                area=Text(20,6,340,28,17,Gold,true);
                instrument=Text(356,6,215,28,17,Jade,true,true);
                for(int i=0;i<30;i++)
                {
                    var p=Point(i);
                    cells[i]=Text(p.x-36,p.y-18,72,36,18,White,true,true);
                }
                legend=Text(16,413,564,34,17,Fog,false,true);
                title=Text(611,10,419,42,25,White,true);
                left=Text(612,60,415,30,20,Gold,true);
                right=Text(612,97,415,30,20,Blue,true);
                rules=Text(612,134,403,86,19,White);
                aid=Text(612,226,410,34,19,Jade,true);
                finds=Text(612,274,403,77,18,Fog);
                records=Text(612,369,405,72,18,White);
            }
            static string TimeText(int t)=>t==0?"open":t>=1023?"1023+":t.ToString();
            internal void Show(PackRun run)
            {
                route=run;
                int page=run.regionPage,flags=run.RegionRecord(page);
                area.text=run.trial?"PRACTICE   /   "+(run.regionView==4?"ARRIVED":run.regionView==3?"PAUSED":"IN FIELD"):
                    (run.Drifting?"DRIFT":run.regionReverse?"RETURN":run.Beyond?"OUTER":"OUTWARD")+"   /   "+(page+1)+" OF 3   ·   "+
                    (run.regionView==5?"DECIDE":run.regionView==4?"FILED":run.regionView==3?"PAUSED":run.regionView==1?"ATLAS":"IN FIELD");
                instrument.text=run.regionView==1?"NORTH UP":run.RegionDevice+
                    (run.RegionShot==0?"":run.RegionShot==1?"   ·   A in range":"   ·   B in range");
                title.text=run.RegionMap.Name;
                left.text="A    "+run.RegionMap.Amber+((run.regionJobs&1)!=0?"   /   Done":"");
                right.text="B    "+run.RegionMap.Blue+((run.regionJobs&2)!=0?"   /   Done":"");
                rules.text=run.regionView==5?run.RegionStory.Question:run.RegionRule;
                aid.text=run.regionView==5?"Choose your response below":run.RegionOutcome;
                finds.text=run.Beyond?run.ReachNotes:(run.regionJobs&8)!=0 || (flags&4)!=0?"Found   ·   "+run.RegionMap.Discovery:
                    run.trial?"Visit the ? before you head for OUT.":"Seek the ? before you leave. Reach OUT to record this route and its discovery.";
                records.text=run.Beyond && (run.Drifting || !run.InField || run.regionView==5)?run.ReachLedger:run.trial?"Trial   ·   Replay as often as you like.\nPractice results are temporary.":flags==0?"Finish a crossing to set a best time.\nDistrict log   0 / 4":
                    "Best turns   ·   Out "+TimeText(run.RegionTime(page,false))+"   ·   Return "+TimeText(run.RegionTime(page,true))+
                    "\nLeads   "+((flags&3)==3?"A and B":(flags&1)!=0?"A":"B")+"   ·   District log   "+
                    Inventory.HarborLog.Bits(flags&15)+" / 4";
                legend.text="Tide "+(run.RegionTide+1)+" / 3   ·   "+(run.RoughOpen?"Waves passable":"Waves closed")+
                    "   ·   "+(run.GateOpen?"Gate open":"Gate shut")+"   ·   Ring marks you";
                for(int i=0;i<30;i++)
                {
                    var label=cells[i];
                    char symbol=Symbol(i);
                    label.text=symbol switch
                    {
                        'A' or 'B'=>symbol.ToString(),'@'=>"IN",'E'=>"OUT",'G'=>run.GateOpen?"OPEN":"GATE",
                        '+'=>"+",'-'=>"−",'?'=>"?",_=>""
                    };
                    label.style.color=symbol is 'A' or 'B' or '?'?Ink:!run.DistrictPass(i)?Warning:
                        symbol=='E'?Gold:symbol=='@'?Jade:White;
                    label.style.fontSize=symbol is '+' or '-'?31:symbol is 'A' or 'B' or '?'?22:symbol=='G'?14:15;
                }
                paper.MarkDirtyRepaint();
            }
            char Symbol(int i)
            {
                char tile=route.RegionTile(i);
                // Shoals change the tool or stop the train in other packs.
                // Here they are open water. Keep sight lines unmarked.
                if(route.game is 5 or 8 && tile is '+' or '-')tile='.';
                if(route.game!=8)return tile;
                if((route.regionJobs&1)==0 && i==route.RegionSubject('A'))return 'A';
                if((route.regionJobs&2)==0 && i==route.RegionSubject('B'))return 'B';
                return tile is 'A' or 'B'?'.':tile;
            }
            static void Stroke(Painter2D pen,Vector2 from,Vector2 to,Color color,float width)
            {
                pen.strokeColor=color;pen.lineWidth=width;
                pen.BeginPath();pen.MoveTo(from);pen.LineTo(to);pen.Stroke();
            }
            static void Ring(Painter2D pen,Vector2 p,float radius,Color color,float width=0)
            {
                pen.BeginPath();pen.Arc(p,radius,Angle.Degrees(0),Angle.Degrees(360));pen.ClosePath();
                if(width>0){pen.strokeColor=color;pen.lineWidth=width;pen.Stroke();}
                else {pen.fillColor=color;pen.Fill();}
            }
            static void Island(Painter2D pen,Vector2 p,int seed)
            {
                // Layered sounding contours keep each reef legible in a
                // thumbnail, even if the reefs on either side touch.
                for(int k=0;k<3;k++)
                {
                    pen.BeginPath();
                    for(int j=0;j<14;j++)
                    {
                        float angle=j*Mathf.PI/7;
                        float size=29-k*6+4*Mathf.Sin(seed+j*5.17f);
                        var v=p+new Vector2(1.24f*size*Mathf.Cos(angle),size*Mathf.Sin(angle));
                        if(j==0)pen.MoveTo(v);else pen.LineTo(v);
                    }
                    pen.ClosePath();
                    pen.fillColor=k==0?Line:k==1?new Color32(85,132,127,255):new Color32(144,158,125,255);
                    pen.Fill();
                }
            }
            void DrawSea(MeshGenerationContext output)
            {
                if(route==null)return;
                var pen=output.painter2D;
                pen.BeginPath();pen.MoveTo(new Vector2(0,0));pen.LineTo(new Vector2(584,0));
                pen.LineTo(new Vector2(584,454));pen.LineTo(new Vector2(0,454));pen.ClosePath();
                pen.fillColor=Sea;pen.Fill();
                for(int i=0;i<7;i++)Stroke(pen,new Vector2(26+i*91,39),new Vector2(26+i*91,414),Line,1);
                for(int i=0;i<6;i++)Stroke(pen,new Vector2(26,39+i*75),new Vector2(572,39+i*75),Line,1);
                for(int i=0;i<30;i++)
                {
                    if((route.regionTrail&(1<<i))==0)continue;
                    for(int dir=2;dir<4;dir++)
                    {
                        int next=PackRun.NeighbourCell(i,dir);
                        if(next>=0 && (route.regionTrail&(1<<next))!=0)Stroke(pen,Point(i),Point(next),Jade,3);
                    }
                }
                for(int i=0;i<30;i++)
                {
                    var p=Point(i);char tile=Symbol(i);
                    bool seen=(route.regionTrail&(1<<i))!=0;
                    if(tile=='#'){Island(pen,p,i+route.game*31+route.regionPage*11);continue;}
                    if(tile is 'A' or 'B' or '?')
                    {
                        Color ink=tile=='A'?Gold:tile=='B'?Blue:Jade;
                        int flag=tile=='A'?1:tile=='B'?2:8;
                        Ring(pen,p,19,(route.regionJobs&flag)!=0?Fog:ink);
                        if((route.regionJobs&flag)==0)Ring(pen,p,23,ink,1.7f);
                    }
                    else if(tile=='~')
                    {
                        Ring(pen,p,21,Sea);
                        for(int row=-1;row<=1;row++)
                        {
                            pen.strokeColor=route.RoughOpen?Blue:Warning;pen.lineWidth=2.6f;
                            pen.BeginPath();
                            for(int j=-18;j<=18;j+=2)
                            {
                                var t=p+new Vector2(j,row*9+2.9f*Mathf.Sin(j*.31f));
                                if(j==-18)pen.MoveTo(t);else pen.LineTo(t);
                            }
                            pen.Stroke();
                        }
                    }
                    else if(tile=='.')Ring(pen,p,seen?6:3,seen?Jade:Line);
                    else
                    {
                        float radius=tile=='G'?25:23;
                        Ring(pen,p,radius,Ink);
                        Ring(pen,p,radius,route.DistrictPass(i)?tile=='E'?Gold:Line:Warning,2);
                    }
                }
                var marker=Point(route.InField?route.regionCell:route.RegionGoal('@'));
                Ring(pen,marker,29,White,3.4f);
                Ring(pen,marker+Vector2.right*29,5,White);
                Stroke(pen,new Vector2(612,54),new Vector2(1014,54),Line,1);
                Stroke(pen,new Vector2(612,267),new Vector2(1014,267),Line,1);
                Stroke(pen,new Vector2(612,360),new Vector2(1014,360),Line,1);
            }
        }
    }
}
