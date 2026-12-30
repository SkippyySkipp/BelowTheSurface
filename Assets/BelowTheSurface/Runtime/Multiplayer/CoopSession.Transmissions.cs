using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        const string Frequency = "LastSignal/Frequency/";
        AudioSource receiver;
        ResourceRequest diveLoad;
        MeridianStage diveSite;
        Vector3 signalOrigin, signalMark;
        float routeZ, nextRadioReading, captionUntil, responseAt;
        int plotted, announced, siteModel;
        string radioTitle, radioStep, radioCaption;
        bool showMark;
        Rect radioCard;
        float captionStart;
        bool voicedRadio;
        string airing,radioWords;
        FishingHUD replaying;
        float lastPlay=-10;

        void StopAiring()
        {
            airing=radioWords=null;
            replaying=null;
            radioCaption=null;
            voicedRadio=false;
            captionUntil=0;
            typewriter.Reset();
            if(receiver)receiver.Stop();
            dialogue.Silence();
        }

        void ReplayLog(int tier)
        {
            if(!ExpeditionMode || stage!=null || signalLoad!=null || local==null ||
                journal?.recordings?.Contains(tier)!=true || Time.unscaledTime-lastPlay<.45f)return;
            var f=System.Array.Find(screenplay.fragments,x=>x.tier==tier);
            if(f==null)return;
            if(replaying && airing==$"MER_log_T{tier:00}"){StopAiring();return;}
            ReceiveRadio($"MER_log_T{tier:00}","Dad  /  "+f.text,8);
            replaying=local.Profile.GetComponent<FishingHUD>();
        }

        // A moored hull can be walked from the ramp before departure. Its
        // crew is still ashore for story objectives and cannot use the sea radio.
        bool RadioAvailable() => !leaving && !panel && local!=null && local.Motor && local.Motor.enabled &&
            local.Profile && !local.Profile.AtHarbor &&
            !local.Health.IsDead && !local.Motor.MenuOpen && !local.Inventory.MenuOpen &&
            !local.Inventory.IsOpen && !local.Motor.InGuardianAttack && local.Interaction.enabled && (!DiveDisplay.Active || !DiveDisplay.Active.IsLoading);

        void ClearTransmission()
        {
            StopAiring();
            if(receiver)Destroy(receiver);
            receiver=null;
            diveSite?.Dispose();
            diveSite=null;
            diveLoad=null;
            radioTitle=radioStep=radioCaption=null;
            showMark=false;
            announced=plotted=0;
            captionUntil=nextRadioReading=0;
            typewriter.Reset();
        }

        void ReceiveRadio(string clip,string text,float duration)
        {
            if(!ExpeditionMode || stage!=null || signalLoad!=null || clip==airing && Time.unscaledTime<captionUntil)return;
            StopAiring();
            if(clip!="Squelch")
            {
                lastPlay=Time.unscaledTime;
                airing=clip;
                radioWords=text.StartsWith("Dad  /  ")?text.Substring(8):text;
                dialogue.Warm(clip);
            }
            if(!receiver)
            {
                receiver=gameObject.AddComponent<AudioSource>();
                receiver.playOnAwake=false;
                receiver.spatialBlend=0;
                receiver.priority=24;
            }
            receiver.Stop();
            receiver.clip=Resources.Load<AudioClip>(Frequency+"Squelch");
            receiver.volume=DiveAudio.Effects*(clip=="Squelch"?.4f:.09f);
            if(receiver.clip)receiver.Play();
            radioCaption=text;
            captionStart=Time.unscaledTime;
            captionUntil=captionStart+duration;
            voicedRadio=clip!="Squelch";
            typewriter.Reset();
        }

        // Reconstruct a fixed dive from the chart on each clue and reload.
        // Leave clearance for survey landmarks. Two ledges of Mariana give
        // the final chapters distinct depths without leaving playable water.
        internal static Vector3 LocateSignal(int index,Chapter scene,Vector3 deck,float limit)
        {
            var sea=OceanRenderer.Active;
            var fix=index switch
            {
                1 => new Vector3(75,0,Seafloor.ShelfCenter(sea.FloorSeed,5,75)),
                2 => Soundings.Position(6)+Vector3.forward*56,
                3 => Soundings.Position(7)+Vector3.forward*58,
                4 => Soundings.Position(8)-Vector3.forward*158,
                _ => Soundings.Position(8)+Vector3.forward*66
            };
            var focus=MeridianStage.SiteFocus(index);
            var best=Vector3.zero;
            float lowest=float.MaxValue;
            for(int i=0;i<12;i++)
            {
                var p=fix+new Vector3(((i&1)==0?1:-1)*(4+5*(i/4)),0,(i&2)==0?9:-12);
                float bottom=Seafloor.Height(p);
                p.y=Mathf.Max(bottom+.22f,sea.Settings.waterLevel-limit+9);
                var contact=p+focus;
                var approach=contact+new Vector3(0,1,-3);
                float cost=Mathf.Abs(Seafloor.Height(p+Vector3.right*4)-bottom)
                         + Mathf.Abs(Seafloor.Height(p-Vector3.right*4)-bottom);
                if(Seafloor.Height(approach)>approach.y-1.4f ||
                   DeepWater.FreeWater(contact,1.1f)!=contact || DeepWater.FreeWater(approach,1.5f)!=approach ||
                   DeepWater.FreeWater(contact+Vector3.up*4,1.5f)!=contact+Vector3.up*4)cost+=1000;
                if(cost<lowest){best=p;lowest=cost;}
                if(cost<1)break;
            }
            if(lowest>=1000)
                best=DeepWater.FreeWater(best+focus+Vector3.up*5,3)-focus;
            return best;
        }

        static string SignalBearing(Transform eye,Vector3 mark)
        {
            Vector3 horizontal=mark;
            horizontal.y=eye.position.y;
            float level=mark.y-eye.position.y;
            if(Mathf.Abs(level)<3)return Bearing(eye,mark);
            string across=(horizontal-eye.position).sqrMagnitude<9 ? "On course" : Bearing(eye,horizontal);
            return $"{across}   /   {Mathf.Abs(level):0} m {(level>0?"up":"down")}";
        }

        internal static Vector3 CluePoint(Vector3 origin, float surface, int index)
        {
            // Triangulate from the sea surface and the monument, never from the moving camera.
            var p=origin+new Vector3(index==0 ? -9 : 8,0,index==0 ? 6 : -9);
            p.y=Mathf.Max(Seafloor.Height(p)+5,Mathf.Lerp(surface,origin.y,index==0 ? .34f : .74f));
            return DeepWater.FreeWater(p,2);
        }

        internal static bool WithinSignal(Vector3 delta,Vector3 forward,bool submerged,bool clear) =>
            submerged && clear && delta.sqrMagnitude<=4.5f*4.5f &&
            (delta.sqrMagnitude<.25f || Vector3.Dot(delta.normalized,forward)>.72f);

        // Course and arrival use both axes even after sailing past a clue.
        internal static string SignalCourse(Transform eye,Vector3 deck,Vector3 mark,bool moored)
        {
            var offset=mark-deck;
            offset.y=0;
            if(offset.sqrMagnitude>42*42)
                return "Sail toward the signal  /  "+Bearing(eye,eye.position+offset);
            return moored ? null : "Stay aboard until the boat stops";
        }

        void UpdateTransmission()
        {
            if(!ExpeditionMode || !RadioAvailable() ||
                chapterIndex>0 && (local.Profile.Learning && !ScreeningAvailable || !RouteOpen))return;
            var sea=OceanRenderer.Active;
            var ship=local.Profile.Boat;
            if(!ship || !sea || !sea.HasFloor)return;
            var eye=local.Motor.View;
            var scene=screenplay.scenes[chapterIndex];
            int tier=local.Profile.Suit.tier;
            var deck=ship.transform.position;
            float now=Time.unscaledTime;
            bool aboard=local.Profile.DeckDisplay;
            bool moored=ship.AtRest && ship.WinchDirection>=0;
            var touch=Touchscreen.current?.primaryTouch;
            var tap=touch?.position.ReadValue()??Vector2.zero;
            bool press=Keyboard.current?.vKey.wasPressedThisFrame==true ||
                       Gamepad.current?.dpad.up.wasPressedThisFrame==true ||
                       (touch?.press.wasPressedThisFrame==true && radioCard.Contains(new Vector2(tap.x,Screen.height-tap.y)));
            bool found=chapterIndex==0 || journal.recovered==scene.id;
            if(diveSite!=null)
            {
                if((eye.position-signalMark).sqrMagnitude>165*165)
                {
                    diveSite.Dispose();
                    diveSite=null;
                }
                else diveSite.Illuminate(siteModel,Time.time,found?Mathf.SmoothStep(0,1,(now-responseAt)/2):0);
            }
            if(now<nextRadioReading && !press)return;
            nextRadioReading=now+.12f;
            showMark=false;
            string key=(Gamepad.current!=null &&
                (Keyboard.current==null || Gamepad.current.lastUpdateTime>Keyboard.current.lastUpdateTime)) ?
                "[D-pad up]" : Keyboard.current!=null ? "[V]" : "Tap";
            radioTitle=$"MERIDIAN   /   {scene.site}";
            if(tier<scene.tier)
            {
                var log=journal.NextRecording(screenplay,chapterIndex,tier);
                var suit=System.Array.Find(local.Profile.Catalog.suits,s=>s.tier==scene.tier);
                radioStep=$"Find the signal with {suit?.displayName}  /  Suit {tier} of {scene.tier}";
                if(log!=null && aboard && now>=captionUntil)
                {
                    radioTitle=$"{key}  Listen to the radio";
                    if(press)SignalIntent(FragmentRadio);
                }
                return;
            }
            if(found)
            {
                string name=chapterIndex==0 ? "The first voyage" : scene.site;
                radioTitle=signalCrew>1 ? $"{name}   /   {readyCrew} of {signalCrew} ready" : name;
                radioStep=!aboard ? "Return to your boat  /  "+Bearing(eye,deck) :
                    !moored ? "Stop the boat to watch together" :
                    Preparing ? "Loading scene   /   "+key+"  Cancel" :
                    signalCrew==1 ? key+"  Play scene" :
                    readySelf ? "Waiting for crew   /   "+key+"  Cancel ready" : key+"  Get ready to watch";
                if(press && SafeDeck())ReadyForFilm();
                return;
            }
            if(journal.tuned!=scene.id)
            {
                if(announced!=chapterIndex)
                {
                    announced=chapterIndex;
                    ReceiveRadio("Squelch","Meridian calling  /  Incoming signal",3);
                }
                radioStep=!aboard ? "Return to the deck radio  /  "+Bearing(eye,deck) :
                    !moored ? "Stop the boat to tune in" : key+"  Listen to Dad";
                if(press && SafeDeck())SignalIntent(TuneRadio);
                return;
            }
            int collected=journal.Found(scene);
            var clue=collected<scene.clues.Length ? scene.clues[collected] : null;
            if(plotted!=chapterIndex)return;
            var delta=signalMark-eye.position;
            if(!aboard && delta.sqrMagnitude<130*130 && diveSite==null)
            {
                diveLoad??=Resources.LoadAsync<TextAsset>(Frequency+"Sites");
                if(diveLoad.isDone && diveLoad.asset is TextAsset data)
                {
                    diveSite=new MeridianStage(true);
                    diveSite.Deploy(data.bytes,siteModel,signalOrigin);
                    diveLoad=null;
                }
            }
            if(aboard && SignalCourse(eye,deck,signalMark,moored) is string course)
            {
                radioStep=course;
                return;
            }
            if(aboard && press)ReceiveRadio("MER_radio_"+scene.id,"Dad  /  "+scene.transmission,9.6f);
            bool near=delta.sqrMagnitude<=4.5f*4.5f;
            bool clear=near && diveSite!=null && !school.Obstructed(eye,delta);
            showMark=diveSite!=null && (near ? clear : delta.sqrMagnitude<55*55 && !school.Obstructed(eye,delta));
            bool canTake=WithinSignal(delta,eye.forward,local.Vitals.HeadUnderwater,clear) &&
                         local.Profile.CanReach(signalMark) && !Boats.DivingBell.Dry(eye.position);
            string target=clue==null ? scene.site : $"Clue {collected+1}/{scene.clues.Length}  /  {clue.name}";
            radioTitle=$"{target}   /   {sea.Settings.waterLevel-signalMark.y:0} m deep";
            radioStep=canTake ? key+"  "+(clue==null?scene.action:"Collect clue") :
                near ? "Face the glowing signal in open water" :
                aboard ? $"Dive here  /  {key} Replay radio" : SignalBearing(eye,signalMark);
            if(canTake && press)SignalIntent(collected);
        }

        void SiteRecovered()
        {
            responseAt=Time.unscaledTime;
            showMark=false;
            ReceiveRadio("Squelch",chapterIndex switch
            {
                1=>"Beacon decoded. A distress call is stored inside.",
                2=>"Tape recovered. The last entry is dated tomorrow.",
                3=>"Scan complete. A second heartbeat is moving through the light.",
                4=>"Two short, one long. Someone is knocking back.",
                _=>"The seal is open. Dad's last transmission is ready."
            },5);
        }

        GUIStyle radioFont;
        void DrawTransmission()
        {
            if(string.IsNullOrEmpty(radioStep))return;
            var safe=Screen.safeArea;
            safe.y=Screen.height-safe.yMax;
            float size=Mathf.Clamp(Mathf.Min(safe.width/1600,safe.height/900),.8f,2);
            float width=Mathf.Min(safe.width*.86f,510*size);
            radioFont??=new GUIStyle(GUI.skin.label) {
                font=Resources.Load<Font>("FredokaOne-Regular"),alignment=TextAnchor.MiddleCenter,
                wordWrap=true,richText=false
            };
            void Card(float y,string title,string body)
            {
                radioFont.fontSize=Mathf.RoundToInt(18*size);
                float h=radioFont.CalcHeight(new GUIContent(body),width-16);
                float head=title==null?0:23*size;
                var rect=new Rect(safe.center.x-width*.5f,y,width,head+h+10*size);
                GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
                    new Color(.018f,.05f,.072f,.8f),0,9*size);
                if(title!=null)
                {
                    radioCard=rect;
                    radioFont.normal.textColor=new Color(1,.73f,.33f);
                    GUI.Label(new Rect(rect.x,y+4*size,width,head),title,radioFont);
                }
                radioFont.normal.textColor=Color.white;
                if(title==null && !MeridianDialogue.Instant && !dialogue.HasNarration)
                    body=typewriter.Reveal(body,Time.unscaledTime-captionStart,captionUntil-captionStart,false,voicedRadio);
                radioFont.richText=title==null;
                GUI.Label(new Rect(rect.x+8,y+head+5*size,width-16,h),body,radioFont);
                radioFont.richText=false;
            }
            Card(safe.y+safe.height*.133f,radioTitle,radioStep);
            if(Time.unscaledTime<captionUntil && dialogue.ShowText)Card(safe.y+safe.height*.66f,null,radioCaption);
            if(!showMark)return;
            var camera=diveCamera;
            if(!camera)return;
            var screen=camera.WorldToScreenPoint(signalMark);
            if(screen.z<4.5f || !safe.Contains(new Vector2(screen.x,Screen.height-screen.y)))return;
            var pixel=new Rect(screen.x-6*size,Screen.height-screen.y-6*size,12*size,12*size);
            GUI.DrawTexture(pixel,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(1,.72f,.29f),2*size,6*size);
        }
    }
}
