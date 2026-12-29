using System;
using BelowTheSurface.Multiplayer;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Object=UnityEngine.Object;

namespace BelowTheSurface.Player
{
    internal sealed class ExpansionCabin : IDisposable
    {
        readonly TidalShelf shelf;
        readonly bool localStudy=false;

#if BTS_LOCAL_CAMPAIGN_STUDY && UNITY_STANDALONE_WIN && !UNITY_EDITOR && !UNITY_SERVER
        // A private title-screen fixture for the QA player. No platform identity,
        // commerce, host license, world save or synchronized room uses this provider.
        sealed class StudyProfile : IHarborPass
        {
            public ulong Observer=>Application.companyName=="UnchartedPlayerQA"?1UL:0;
            public DockRight Read(int index,out ulong account)
            {
                account=(uint)index<TidalShelf.Count?Observer:0;
                return account==0?DockRight.Unavailable:DockRight.Active;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CheckStudy()
        {
            if(!Application.isBatchMode || !Array.Exists(Environment.GetCommandLineArgs(),a=>a=="-campaignProbe"))return;
            try
            {
                using var cabin=new ExpansionCabin(new VisualElement(),null,null,()=>{});
                if(!cabin.localStudy || cabin.shelf.Observer!=1 ||
                    cabin.shelf.Begin(TidalShelf.Count,false,0,out _)!=null)throw new InvalidOperationException("Profile");
                for(int i=0;i<TidalShelf.Count;i++)
                {
                    cabin.Select(i);
                    if(!cabin.launch.enabledSelf)throw new InvalidOperationException("Launch "+i);
                    cabin.Begin(false);
                    var run=cabin.playing;
                    if(run.game!=i || run.trial || run.Span!=6 || !run.Sane || !cabin.shelf.Permit(run,cabin.owner))
                        throw new InvalidOperationException("Campaign "+i);
                    cabin.Select(i);
                    cabin.Begin(true);
                    if(!cabin.playing.trial || cabin.playing.Span!=3 || cabin.owner!=0)
                        throw new InvalidOperationException("Trial "+i);
                }
                Debug.Log("CAMPAIGN STUDY PASS 10 campaigns and 10 trials");
                Application.Quit(0);
            }
            catch(Exception error){Debug.LogException(error);Application.Quit(1);}
        }
#endif
        readonly VisualElement box,left,right,toolbar,controls,library;
        readonly VisualElement pause;
        readonly Button resume;
        readonly Label pauseNote;
        readonly Button[] list=new Button[TidalShelf.Count],actions=new Button[6];
        readonly Label[] actionNames=new Label[6];
        VisualElement expedition;
        readonly Button trial,launch,save,load,choosePlan,design,walk,swim,rotate,districtToggle;
        readonly Label title,detail,rights,tag,status,story,price,guide;
        string overview,walkRequest;
        readonly TextField recipe;
        readonly Image image;
        readonly Transform anchor;
        readonly Camera camera;
        readonly RenderTexture target;
        readonly Action close;
        Transform stage;
        CoopSession.PackVista scene;
        PackRun playing;
        ulong owner,displayedAccount;
        DockRight displayedAccess;
        int replacing=-1;
        int page,model,slot;
        float next;
        bool panel,atlas,paused;
        TidalShelf.Watch watching;
        ulong reader;
        internal bool Open=>panel;
        static VisualElement Add(VisualElement parent,string style)
        {
            var el=new VisualElement();el.AddToClassList(style);parent.Add(el);return el;
        }
        static Label Copy(VisualElement parent,string text,string style)
        {
            var l=new Label(text){enableRichText=false};l.AddToClassList(style);parent.Add(l);return l;
        }
        static Button Pick(VisualElement parent,string text,Action handler,string style="pass-key")
        {
            var b=new Button(handler){text=text};b.AddToClassList(style);parent.Add(b);return b;
        }
        internal ExpansionCabin(VisualElement root,Transform mount,IHarborPass source,Action onClose)
        {
#if BTS_LOCAL_CAMPAIGN_STUDY && UNITY_STANDALONE_WIN && !UNITY_SERVER && !UNITY_EDITOR
            if(onClose!=null && (source==null || source is SteamDiveLobby) && Application.companyName=="UnchartedPlayerQA")
            {
                source=new StudyProfile();
                localStudy=true;
            }
#endif
            shelf=new TidalShelf(source);close=onClose;
            box=Add(root,"pass-shelf");box.name="expansion-shelf";
            box.styleSheets.Add(Resources.Load<StyleSheet>("Haven/ExpansionCabin"));
            left=Add(box,"pass-list");
            Copy(left,"EXPANSIONS","pass-eyebrow");
            Copy(left,"Standalone voyages","pass-caption");
            for(int i=0;i<list.Length;i++)
            {
                int k=i;
                list[k]=Pick(left,TidalShelf.Titles[k],()=>Select(k),"pass-choice");
            }
            var spacer=Add(left,"pass-space");
            Pick(left,localStudy?"Check profile":"Restore access",()=>
            {
                if(!SameReader())return;
                if(controls.style.display.value!=DisplayStyle.Flex || !shelf.Permit(playing,owner))Select(page);
                else RefreshAccess();
                var access=displayedAccess;
                story.text=localStudy?"Local campaign records are stored on this PC.":access==DockRight.Unconfigured?"Local trials only. Steam purchases are disabled in this build.":
                    "Access checked. "+TidalShelf.Label(access);
            });
            Pick(left,"Back to title",()=>close?.Invoke(),"pass-exit");
            right=Add(box,"pass-display");
            var head=Add(right,"pass-row");
            title=Copy(head,"","pass-title");price=Copy(head,"","pass-label");
            detail=Copy(right,"","pass-copy");
            image=new Image{scaleMode=ScaleMode.ScaleToFit};
            image.AddToClassList("pass-screen");
            right.Add(image);
            status=Copy(right,"","pass-hint");
            status.focusable=true;
            status.tabIndex=-1;
            guide=Copy(right,"","pass-copy");
            story=Copy(right,"","pass-feedback");
            controls=Add(right,"pass-row");
            for(int i=0;i<actions.Length;i++)
            {
                int n=i;
                actions[i]=Pick(controls,"",()=>Drive(n));
                actions[i].AddToClassList("pass-station");
                Copy(actions[i],(i+1).ToString(),"pass-number").pickingMode=PickingMode.Ignore;
                actionNames[i]=Copy(actions[i],"","pass-action-label");
                actionNames[i].pickingMode=PickingMode.Ignore;
            }
            toolbar=Add(right,"pass-row");
            trial=Pick(toolbar,"Try voyage",()=>Begin(true));
            launch=Pick(toolbar,"Start",()=>Begin(false));
            tag=Copy(toolbar,"","pass-caption");
            design=Pick(toolbar,"Change design",()=>{model=(model+1)%27;Select(page);});
            rotate=Pick(toolbar,"Rotate",()=>scene?.Orbit(.534f));
            swim=Pick(toolbar,"Swim",()=>
            {
                scene.Swim(playing,!scene.Swimming);
                Refresh(true);
            });
            walk=Pick(toolbar,"Walk deck",ChangeView);
            districtToggle=Pick(toolbar,"V   Traverse",ChangeDistrictCamera);
            library=Add(right,"pass-row");
            recipe=new TextField{maxLength=10};
            recipe.AddToClassList("pass-recipe");library.Add(recipe);
            Pick(library,"Use code",()=>{
                if(!SameReader())return;
                if(TidalShelf.Import(page,recipe.value,out int choice)){model=choice;Select(page);}
                else story.text="Use a design code for this expansion.";
            });
            choosePlan=Pick(library,"Plan 1",ChoosePlan);
            load=Pick(library,"Load",LoadPlan);
            save=Pick(library,"Save plan",SavePlan);
            rights=Copy(right,"","pass-caption");
            pause=Add(box,"pass-pause");
            pause.name="voyage-pause";
            pause.style.display=DisplayStyle.None;
            var card=Add(pause,"pass-pause-card");
            Copy(card,"Voyage paused","pass-hint");
            pauseNote=Copy(card,"","pass-copy");
            resume=Pick(card,"Resume",()=>SetPaused(false));
            Pick(card,"Return to shelf",()=>Select(page),"pass-exit");
            anchor=new GameObject("Expansion studio").transform;
            anchor.SetParent(mount,false);anchor.localPosition=new Vector3(0,4860,0);
            camera=new GameObject("Studio lens").AddComponent<Camera>();
            camera.transform.SetParent(anchor,false);
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.027f,.121f,.158f);
            camera.nearClipPlane=.023f;
            target=new RenderTexture(1464,608,24){name="Expansion preview"};
            target.Create();
            camera.targetTexture=target;image.image=target;
            panel=true;
            Select(0);
        }
        bool SameReader()
        {
            if(displayedAccount==shelf.Observer)return true;
            Select(page);
            story.text="Steam account changed. Previous plans and voyages are kept separately.";
            return false;
        }
        void ChoosePlan()
        {
            if(!SameReader())return;
            slot=(slot+1)%6;
            choosePlan.text="Plan "+(slot+1);
            replacing=-1;
            story.text=shelf.Plan(page,slot,out int stored,displayedAccount:displayedAccount)?
                "Plan "+(slot+1)+" holds design "+(stored+1)+". Load to preview.":"Plan "+(slot+1)+" is empty.";
        }
        void LoadPlan()
        {
            if(!SameReader())return;
            replacing=-1;
            if(shelf.Plan(page,slot,out int stored,displayedAccount:displayedAccount)){model=stored;Select(page);}
            else story.text="Plan "+(slot+1)+" is empty or unavailable.";
        }
        void SavePlan()
        {
            if(!SameReader())return;
            if(shelf.Plan(page,slot,out int stored,displayedAccount:displayedAccount) && stored!=model && replacing!=stored)
            {
                replacing=stored;
                story.text="Replace plan "+(slot+1)+" (design "+(stored+1)+") with design "+(model+1)+"? Press Save plan again.";
                return;
            }
            replacing=-1;
            story.text=shelf.Plan(page,slot,out _,model,displayedAccount)?"Plan "+(slot+1)+" saved on this PC.":"Plan unavailable.";
        }
        void ChangeView()
        {
            if(!SameReader())return;
            if(page==0){scene.WalkDeck(!scene.Walking);UpdateWalk();return;}
            if(page==7){scene.InspectBay(playing,!scene.OnLiner);Refresh(true);return;}
            if(page==9){scene.WalkRail(playing,!scene.InAisle);Refresh(true);return;}
            if(page==6){scene.VisitPark(playing,!scene.Touring);Refresh(true);return;}
            if(page==3){scene.Street(playing,!scene.WalkingCity);Refresh(true);return;}
            if(page==2){scene.Helm(playing,!scene.Piloting);Refresh(true);return;}
            if(page!=1)return;
            if(atlas){Select(page);return;}
            if(controls.style.display.value!=DisplayStyle.Flex)
            {
                reader=shelf.Observer;
                var book=shelf.Begin(1,true,model,out _);
                book.visited=shelf.Pages(reader);
                book.frames=shelf.Studies(reader);
                if(book.visited==0){Select(page);return;}
                atlas=true;
                Show(book,true);
            }
            scene.Fieldbook(playing,!scene.Reading);
            Refresh(true);
        }
        internal void Select(int id)
        {
            if(id<0 || id>=list.Length)return;
            if(paused)SetPaused(false);
            ulong current=shelf.Observer;
            if(displayedAccount!=current)
            {
                displayedAccount=current;
                slot=model=0;
                choosePlan.text="Plan 1";
            }
            replacing=-1;
            page=id;owner=reader=0;atlas=false;
            for(int i=0;i<list.Length;i++)list[i].EnableInClassList("pass-current",page==i);
            title.text=TidalShelf.Titles[id];
            price.text=localStudy?"Offline campaign study":"Proposed USD "+(TidalShelf.Cents[id]/100f).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)+"   ·   Playtest";
            detail.text=TidalShelf.Jobs[id];
            tag.text="Design "+(model+1);
            recipe.SetValueWithoutNotify(TidalShelf.Export(id,model));
            Show(shelf.Begin(id,true,model,out _),false);
            RefreshAccess();
        }
        void RefreshAccess()
        {
            var access=displayedAccess=shelf.Check(page,out _);
            rights.text=(localStudy?"Local profile   ·   No purchases   ·   ":
                TidalShelf.Label(access)+"   ·   No purchases   ·   Host + 5 crew   ·   ")+TidalShelf.Roles[page];
            bool active=access==DockRight.Active;
            var state=active?shelf.Campaign(page,out _,out _):CampaignRead.Unavailable;
            launch.SetEnabled(state is CampaignRead.Empty or CampaignRead.Current or CampaignRead.Previous);
            save.SetEnabled(active);load.SetEnabled(active);choosePlan.SetEnabled(active);
            launch.text=access==DockRight.Install?"Install in Steam":state switch
            {
                CampaignRead.Current=>"Continue",CampaignRead.Previous=>"Resume backup",
                CampaignRead.Unreadable=>"Save unavailable",_=>"Start"
            };
            if(state==CampaignRead.Unreadable)story.text="This campaign could not be read. Your local records are preserved. Try a trial or restore a backup.";
            if(state==CampaignRead.Previous)story.text="The last save could not be read. Resume backup opens the previous checkpoint.";
        }
        void Show(PackRun run,bool active)
        {
            if(!active && run.game==6)run.parkA=57;
            playing=run;
            watching=page==1 && !run.trial?new TidalShelf.Watch(shelf,run):null;
            scene?.Dispose();
            if(stage){stage.gameObject.SetActive(false);Object.Destroy(stage.gameObject);}
            stage=new GameObject(TidalShelf.Titles[page]).transform;stage.SetParent(anchor,false);
            scene=new CoopSession.PackVista(stage,camera,run);
            controls.style.display=active?DisplayStyle.Flex:DisplayStyle.None;
            library.style.display=active?DisplayStyle.None:DisplayStyle.Flex;
            walk.style.display=active && page is 0 or 1 || !active && page==1 && shelf.Pages(shelf.Observer)>0?
                DisplayStyle.Flex:DisplayStyle.None;
            trial.style.display=atlas?DisplayStyle.None:DisplayStyle.Flex;
            walk.text=page==1?"Field notes":"Walk deck";
            trial.text=active?"End voyage":"Try voyage";
            design.style.display=active?DisplayStyle.None:DisplayStyle.Flex;
            launch.style.display=active?DisplayStyle.None:DisplayStyle.Flex;
            tag.text=active ? "Esc  Pause" : "Design "+(run.model+1);
            story.text=active?"":run.Guide();
            Refresh(active);
        }
        void Begin(bool shortTrip)
        {
            if(!SameReader())return;
            if(controls.style.display.value==DisplayStyle.Flex){Select(page);return;}
            PackRun run;
            if(shortTrip)run=shelf.Begin(page,true,model,out owner);
            else
            {
                var state=shelf.Campaign(page,out owner,out run);
                if(state==CampaignRead.Empty)run=shelf.Begin(page,false,model,out owner);
                if(owner!=displayedAccount){Select(page);return;}
            }
            if(run==null){Select(page);return;}
            Show(run,true);
        }
        void ChangeDistrictCamera()
        {
            if(!panel || !playing.InRegion || playing.regionView!=2 || expedition==null)return;
            scene.DistrictView(playing,expedition);
            Refresh(true);
        }
        void Refresh(bool active)
        {
            bool canTravel=active && playing.InRegion && playing.regionView==2;
            if(active)scene.SyncDistrict(playing);else scene.LeaveDistrict();
            districtToggle.style.display=canTravel?DisplayStyle.Flex:DisplayStyle.None;
            districtToggle.text=scene.Traversing?"V  Chart":"V  Traverse";
            if(expedition!=null && !playing.InRegion)
            {
                expedition.RemoveFromHierarchy();expedition=null;
                camera.enabled=true;
                walk.style.display=active && page is 0 or 1 || !active && page==1 && shelf.Pages(shelf.Observer)>0?
                    DisplayStyle.Flex:DisplayStyle.None;
            }
            status.text=active?playing.Status():"Design "+(playing.model+1)+"    /    "+TidalShelf.Roles[page];
            guide.text=active?playing.Guide():localStudy?"Start a six-stop voyage or try three stops. Campaigns save on this PC.":
                "Try three stops here. Use the dock for a crew session. Saved campaigns require verified access.";
            swim.style.display=page==1 && active && !playing.done && !scene.Reading?DisplayStyle.Flex:DisplayStyle.None;
            rotate.style.display=scene.Swimming || playing.Escort?DisplayStyle.None:DisplayStyle.Flex;
            if(page==1)walk.text=atlas?"Close notes":!active?"My notes":scene.Reading?"Back to pod":"Field notes";
            if(scene.Reading)
            {
                detail.text=TidalShelf.Jobs[1];
                status.text=playing.WildTitle(scene.leaf);
                guide.text=playing.WildText(scene.leaf);
                story.text=playing.WildCaption(scene.leaf);
                for(int i=0;i<actions.Length;i++)
                {
                    actions[i].SetEnabled(i<2);
                    actions[i].style.display=i<2?DisplayStyle.Flex:DisplayStyle.None;
                    actionNames[i].text=i==0?"Previous":i==1?"Next":"";
                }
                return;
            }
            var options=playing.Actions();
            for(int i=0;i<actions.Length;i++)
            {
                string label=i==5 && playing.OffersPractice?"Practice":i<options.Length?options[i]:"";
                actions[i].style.display=label.Length==0?DisplayStyle.None:DisplayStyle.Flex;
                actionNames[i].text=label;
                actions[i].SetEnabled(label.Length!=0);
            }
            if(playing.InRegion)
            {
                camera.enabled=scene.Traversing;
                walk.style.display=rotate.style.display=DisplayStyle.None;
                detail.text=scene.Traversing?playing.RegionRule:playing.RegionItinerary;
                story.text=scene.Traversing?playing.RegionDevice+"   ·   "+playing.RegionOutcome+
                    "   ·   Tide "+(playing.RegionTide+1)+" / 3":playing.RegionFootnote;
                expedition=CoopSession.DrawRegionChart(image,playing);
                expedition.style.display=scene.Traversing?DisplayStyle.None:DisplayStyle.Flex;
                return;
            }
            // The task changes on a command, not on a camera frame. Keep it
            // visible alongside the movement keys in the first-person views.
            overview=playing.Charting?playing.ChartHelp:
                playing.passage!=0 || playing.outing!=0?playing.RouteNote:TidalShelf.Jobs[page];
            walkRequest=playing.OnCourse?"WASD   ·   O overview   ·   "+overview:null;
            if(active)detail.text=overview;
            if(playing.done && scene.Swimming)scene.Swim(playing,false);
            if(active)story.text=playing.Report.Length>0?playing.Report:playing.Details;
            if(active && page==0)UpdateWalk();
            else if(active && page==1)UpdatePod();
            else if(active && page==2)UpdateFlight();
            else if(active && page==3)UpdateStreet();
            else if(active && page==7)UpdateYard();
            else if(active && page==6)UpdatePark();
            else if(active && page==9)UpdateRail();
            else foreach(var button in actions)button.SetEnabled(true);
        }
        void UpdateYard()
        {
            bool aboard=CoopSession.PackVista.MayInspect(playing);
            if(scene.OnLiner && !aboard)scene.InspectBay(playing,false);
            walk.style.display=aboard?DisplayStyle.Flex:DisplayStyle.None;
            walk.text=scene.OnLiner?"Overview":"Walk deck";
            rotate.style.display=scene.OnLiner?DisplayStyle.None:DisplayStyle.Flex;
            detail.text=scene.OnLiner?walkRequest??"WASD to move   ·   Arrows to look   ·   O for overview":overview;
            guide.text=scene.OnLiner?scene.SurveyHint(playing):playing.Guide();
            for(int n=0;n<5;n++)actions[n].SetEnabled(scene.AtStation(playing,n));
        }
        void UpdateRail()
        {
            bool available=CoopSession.PackVista.CanWalkRail(playing);
            if(scene.InAisle && !available)scene.WalkRail(playing,false);
            walk.style.display=available?DisplayStyle.Flex:DisplayStyle.None;
            walk.text=scene.InAisle?"Overview":"Walk";
            rotate.style.display=scene.InAisle?DisplayStyle.None:DisplayStyle.Flex;
            detail.text=scene.InAisle?walkRequest??"WASD or arrows to walk   ·   O for overview":overview;
            guide.text=scene.InAisle?scene.RailHint(playing):playing.Guide();
            status.text=scene.InAisle?scene.RailLocation(playing):playing.Status();
            var captions=playing.Actions();
            for(int i=0;i<5;i++)
            {
                actionNames[i].text=scene.RailLabel(playing,i,captions[i]);
                actions[i].SetEnabled(scene.AtStation(playing,i));
            }
        }
        void UpdatePark()
        {
            if(playing.done && scene.Touring)scene.VisitPark(playing,false);
            walk.style.display=playing.done?DisplayStyle.None:DisplayStyle.Flex;
            walk.text=scene.Touring?"Overview":"Walk";
            rotate.style.display=scene.Touring?DisplayStyle.None:DisplayStyle.Flex;
            detail.text=scene.Touring?walkRequest??"WASD or arrows to walk   ·   O for overview":overview;
            guide.text=scene.Touring?scene.ParkGuide(playing):playing.Guide();
            for(int i=0;i<5;i++)actions[i].SetEnabled(scene.AtStation(playing,i));
        }
        void UpdateStreet()
        {
            bool outAtNight=playing.phase<2 && !playing.done;
            if(!outAtNight && scene.WalkingCity)scene.Street(playing,false);
            walk.style.display=outAtNight?DisplayStyle.Flex:DisplayStyle.None;
            walk.text=scene.WalkingCity?"Overview":playing.phase==0?"Walk":"Swim";
            rotate.style.display=scene.WalkingCity?DisplayStyle.None:DisplayStyle.Flex;
            detail.text=scene.WalkingCity?walkRequest??"WASD or arrows to explore   ·   O for overview":overview;
            guide.text=scene.WalkingCity?scene.StreetGuide(playing):playing.Guide();
            for(int i=0;i<5;i++)actions[i].SetEnabled(scene.AtStation(playing,i));
        }
        void UpdateFlight()
        {
            bool pilot=playing.phase==0 && !playing.done;
            if(!pilot && scene.Piloting)scene.Helm(playing,false);
            walk.style.display=pilot?DisplayStyle.Flex:DisplayStyle.None;
            walk.text=scene.Piloting?"Overview":"Fly";
            rotate.style.display=scene.Piloting?DisplayStyle.None:DisplayStyle.Flex;
            detail.text=scene.Piloting?walkRequest??"WASD or arrows to fly   ·   O for overview":overview;
            guide.text=scene.Piloting?scene.WindGuide(playing):playing.Guide();
            for(int i=0;i<5;i++)actions[i].SetEnabled(scene.AtStation(playing,i));
        }
        void UpdatePod()
        {
            bool follow=scene.Swimming;
            swim.text=follow?"Overview":"Swim";
            rotate.style.display=follow?DisplayStyle.None:DisplayStyle.Flex;
            detail.text=follow?walkRequest??"WASD or arrows to swim   ·   O for overview":overview;
            if(follow)guide.text=scene.Guidance(playing);
            else if(!scene.Reading)guide.text=playing.Guide();
            for(int i=0;i<5;i++)actions[i].SetEnabled(scene.AtStation(playing,i));
        }
        void UpdateWalk()
        {
            walk.text=scene.Walking?"Overview":"Walk deck";
            for(int i=0;i<5;i++)actions[i].SetEnabled(scene.AtStation(playing,i));
            if(scene.Walking && !playing.done)
            {
                detail.text=walkRequest??"WASD to walk   ·   Right-drag or arrows to look   ·   O for overview";
                guide.text=playing.phase==2?playing.Guide():scene.Wayfinding(playing);
            }
            else
            {
                detail.text=overview;
                guide.text=playing.Guide();
            }
        }
        void Drive(int key)
        {
            if(!SameReader())return;
            if(!shelf.Permit(playing,owner)){Select(page);return;}
            if(scene.Reading)
            {
                if(key is 0 or 1)scene.Page(key==0?-1:1);
                Refresh(true);
                return;
            }
            if(!playing.InRegion && key!=5)
            {
                if(!scene.AtStation(playing,key))return;
                key=scene.RailKey(playing,key);
            }
            if(key<0)return;
            int previous=playing.version;
            if(key==5 && playing.OffersPractice)playing.StartPractice();
            else playing.Act(key,true);
            if(previous==playing.version)return;
            watching?.Observe(playing);
            if(scene.design!=playing.model){detail.text=TidalShelf.Jobs[page];Show(playing,true);}
            else Refresh(true);
            if(!playing.trial && !shelf.Save(playing,owner))story.text="Save unavailable. Check access and local storage.";
        }
        void SetPaused(bool value)
        {
            paused=value;
            left.SetEnabled(!value);
            right.SetEnabled(!value);
            pause.style.display=value?DisplayStyle.Flex:DisplayStyle.None;
            // Do not leave the player's next Submit on the End voyage button.
            if(!value){status.Focus();return;}
            pauseNote.text=playing.trial ? "Returning to the shelf ends this trial." :
                "Resume here or return to the shelf. Continue loads your last saved checkpoint.";
            resume.Focus();
        }

        internal void Back()
        {
            if(!panel)return;
            if(paused){SetPaused(false);return;}
            if(scene.Reading){ChangeView();return;}
            if(controls.style.display.value==DisplayStyle.Flex){SetPaused(true);return;}
            if(replacing>=0){replacing=-1;story.text="Replacement canceled.";return;}
            close?.Invoke();
        }

        // The shelf and the harbor desk use the same six keys. Hidden actions,
        // unavailable stations and digits typed into a design code never fire.
        bool Shortcut(Keyboard keys)
        {
            if(keys==null || paused || controls.style.display.value!=DisplayStyle.Flex)return false;
            for(int i=0;i<actions.Length;i++)
            {
                if(!keys[Key.Digit1+i].wasPressedThisFrame)continue;
                if(actions[i].enabledInHierarchy && actions[i].style.display.value==DisplayStyle.Flex)
                    Drive(i);
                return true;
            }
            return false;
        }

        internal void Tick()
        {
            if(!panel)return;
            if(Time.unscaledTime>=next)
            {
                next=Time.unscaledTime+2;
                if(!SameReader())return;
                if(!shelf.Permit(playing,owner)){Select(page);story.text="Access changed. Your prior save is preserved.";return;}
                if(shelf.Check(page,out _)!=displayedAccess)RefreshAccess();
            }
            if(paused || Shortcut(Application.isFocused?Keyboard.current:null))return;
            if(controls.style.display.value==DisplayStyle.Flex && (playing.CanExplore || playing.OffersPractice) && !scene.Reading)
            {
                if(playing.InRegion && CoopSession.PackVista.TogglePressed()){ChangeDistrictCamera();return;}
                if(scene.Traversing)scene.DrawDistrict(playing,Mathf.Min(.1f,Time.unscaledDeltaTime));
                int input=CoopSession.RegionInput(playing,scene);
                if(input>=0){Drive(input);return;}
                if(playing.InRegion)return;
            }
            float dt=Mathf.Min(.1f,Time.unscaledDeltaTime);
            if(page==0 && controls.style.display.value==DisplayStyle.Flex)
            {
                scene.ReadWalk(dt);
                UpdateWalk();
            }
            if(page==1 && !scene.Reading && controls.style.display.value==DisplayStyle.Flex)
            {
                bool previous=scene.Swimming;
                scene.ReadPod(playing,dt);
                if(previous || scene.Swimming)UpdatePod();
            }
            if(page==7 && controls.style.display.value==DisplayStyle.Flex)
            {
                bool board=scene.OnLiner;
                scene.ReadYard(playing,dt);
                if(board || scene.OnLiner)UpdateYard();
            }
            if(page==9 && controls.style.display.value==DisplayStyle.Flex)
            {
                bool walking=scene.InAisle;
                scene.ReadRail(playing,dt);
                if(walking || scene.InAisle)UpdateRail();
            }
            if(page==6 && controls.style.display.value==DisplayStyle.Flex)
            {
                bool visiting=scene.Touring;
                scene.ReadPark(playing,dt);
                if(visiting || scene.Touring)UpdatePark();
            }
            if(page==4 && controls.style.display.value==DisplayStyle.Flex)
            {
                int move=CoopSession.PackVista.ProbeKey(playing);
                if(move>=0)Drive(move);
            }
            if(page==3 && controls.style.display.value==DisplayStyle.Flex)
            {
                bool roaming=scene.WalkingCity;
                scene.ReadStreet(playing,dt);
                if(roaming || scene.WalkingCity)UpdateStreet();
            }
            if(page==2 && controls.style.display.value==DisplayStyle.Flex)
            {
                bool piloting=scene.Piloting;
                scene.ReadHelm(playing,dt);
                if(piloting || scene.Piloting)UpdateFlight();
            }
            scene.Draw(playing,dt);
            if(scene.Subtitle!=null && story.text!=scene.Subtitle)story.text=scene.Subtitle;
        }
        public void Dispose()
        {
            if(!panel)return;
            panel=false;
            box.RemoveFromHierarchy();scene?.Dispose();
            if(camera){camera.enabled=false;camera.targetTexture=null;}
            if(target){target.Release();Object.Destroy(target);}
            if(anchor){anchor.gameObject.SetActive(false);Object.Destroy(anchor.gameObject);}
        }
    }
}
