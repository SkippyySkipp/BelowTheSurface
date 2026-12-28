using BelowTheSurface.Inventory;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        // A studio can keep an owner-selected gesture track. Eight relative
        // heights and eight turns, each in [0, 7]. No IDs, world positions,
        // raw images, audio, or another diver's appearance enter the film.
        public int pitch,set,doubleAct,swimA,swimB,edit;
        public bool staged;
        public float premiere;
        static readonly string[] Locations={"Coral step","Kelp sound","Sunken quay"};
        static readonly string[] Cast={"No diver","Crossing","Hover","Dive path"};
        static readonly string[] Subjects={"Whale pair","Ray","Cuttlefish"};
        static readonly string[] Rigs={
            "Port","Centre","Starboard","Push in","Pull back","Crane up","Left arc","Right arc","Low pass"
        };
        static readonly string[] Scenes={
            "Fin shelter","Tandem glide","Tail turn","Calf rises","Separation","Reunion",
            "Low glide","Sand search","Wing sweep","Bank left","Shell pass","Lift off",
            "Hover","Mimicry","Jet away","Fin ripple","Shoal split","Fade to sand"
        };
        // Silent intertitles only. The first whale sequence uses the original
        // captions in PackRun. A caption follows its own scene through a swap.
        static readonly string[] Intertitles={
            "The calf swims up into the light.","The distance between them opens.","They settle into step again.",
            "A second trail rises out of the blue.","The little one slips out of reach.","Two wakes become one.",
            "The calf tries a shortcut.","Its escort missed the turn.","The escort catches up.",
            "A ray skims the reef.","Its mouth passes close to the sand.","A wave runs down each wing.",
            "A shadow slips across the seabed.","Nothing above it casts a shadow.","Two wings lift out of the dark.",
            "The sand has a new ceiling.","Someone is looking for lunch.","The entire table takes off.",
            "A bank begins at the wing tip.","A shell lies in the ray's path.","One final sweep lifts it clear.",
            "The trail bends left.","The shell under the wing is empty.","The trail ends in open water.",
            "The pilot takes a tight corner.","The clam misses its ride.","Seats are full on this flight.",
            "Fine fins hold the cuttlefish still.","A new pattern runs across its skin.","A jet sends it backwards.",
            "One shape hangs in the water.","Its markings change before our eyes.","It slips away from the light.",
            "The model holds perfectly still.","A quick change of costume.","The model leaves before the credits.",
            "The fins ripple along the mantle.","The school opens a passage.","Pale skin blends into the sand.",
            "Something stirs beside the reef.","The little fish give it room.","Only a patch of sand remains.",
            "The smallest swimmer waves.","An entire school makes way.","The guest of honour turns beige."
        };
        internal bool Casting=>!done && !staged && frames==0 && leg==0 && phase==0;
        internal bool Cutting=>phase==2 && !done;
        internal int FilmKind=>(Type+pitch)%3;
        internal int Backlot=>(Layout+set)%3;
        internal int FilmSubject=>set/3;
        // A new production can follow a silver school through the encounter.
        // The rig and card already travel with their scene. Older films keep
        // the original motion and intertitles until the next production.
        static readonly string[] ShoalCards={
            "Silver fry gather below the calf.","They find shelter between the whales.","The fluke sends them into the light.",
            "A silver trail leads the calf up.","The school splits around the gap.","Both halves follow the pair home.",
            "Something follows the calf.","There is a glint beneath each fin.","A silver shadow turns in the wake.",
            "The calf follows a second trail.","The trail divides.","The two trails meet beneath the pair.",
            "The calf has company.","Everybody wants the shaded seats.","The tail clears the front row.",
            "One whale knows a shortcut.","Half the school misses the turn.","At least everyone found the exit.",
            "Silver fish pace the ray.","They pick through the stirred sand.","The school rises over one wing.",
            "The fish bank with the ray.","One group stops at the shell.","They leave on the rising current.",
            "A ripple keeps pace with the ray.","Tiny tracks converge on the sand.","A wing uncovers a flash of silver.",
            "The trail doubles back.","It ends at the shell.","The witnesses disappear above the reef.",
            "The ray leads the morning commute.","The breakfast stop is brief.","One flap and lunch is airborne.",
            "The queue leans into the corner.","The clam has no seats left.","Everyone takes the next lift.",
            "A school circles the cuttlefish.","Its skin mirrors the passing shoal.","The fish make room for a jet.",
            "The school follows a ripple.","Two streams pass the mantle.","The fish mark a hidden outline.",
            "The circle has a still centre.","A flash travels across the mantle.","The ring breaks around an empty space.",
            "Silver points trace a signal.","A narrow passage appears.","The school remembers what the sand hides.",
            "Our star starts a fan club.","The fans get matching costumes.","The star takes the back exit.",
            "Ten arms wave to the crowd.","The fans part down the middle.","The autograph line ends at the sand."
        };
        internal int ShoalRig(int scene)=>3*((scene+Backlot)%3)+(FilmSubject+FilmKind+scene/3)%3;
        internal int ShoalCard(int scene)=>(scene+FilmKind+Backlot+FilmSubject)%3;
        internal bool ShoalTake(int scene,int rig,int card)=>plan==1 && rig==ShoalRig(scene) && card==ShoalCard(scene);
        internal bool ShoalShot(int i)=>i>=0 && i<frames && ShoalTake(SceneId(i),CameraMove(i),Shot(i)/9%3);
        internal int StoryPosition(int slot)=>slot/3*3+(slot+3-FilmKind)%3;
        internal int StoryLinks
        {
            get
            {
                int n=0;
                for(int i=0;i<frames;i++)if(ShoalShot(i) && SceneId(i)==StoryPosition(i))n++;
                return n;
            }
        }
        internal bool SilverCut=>frames==Span && StoryLinks==Span;
        internal int SilverPrints=>HarborLog.Bits((journal>>9)&511);
        string SilverTitle(int scene)=>ShoalCards[FilmSubject*18+FilmKind*6+scene];
        string CutNote
        {
            get
            {
                int scene=SceneId(edit);
                if(plan==0)return EditedCaption(edit);
                string cue=ShoalShot(edit)?scene==StoryPosition(edit)?"Linked":"Need shot "+(StoryPosition(edit)+1):
                    Rigs[ShoalRig(scene)]+" + card "+(ShoalCard(scene)+1);
                return EditedCaption(edit)+"   ·   "+cue;
            }
        }
        // Five bits per shot retain its position in the original encounter
        // and its camera family. The angle remains in the old 81-code strip.
        // A zero strip denotes a legacy edit in its existing playback order.
        int Slate(int i)=>visited>>(5*i)&31;
        internal int SceneId(int i)=>visited==0?i:(Slate(i)-1)%6;
        internal int CameraMove(int i)=>Shot(i)/27+(visited==0?0:3*((Slate(i)-1)/6));
        void LabelShot(int i,int mark)
        {
            int offset=i*5;
            visited=(visited&~(31<<offset))|(mark<<offset);
        }
        void MarkOldShots()
        {
            if(visited==0)for(int i=0;i<frames;i++)LabelShot(i,i+1);
        }
        internal string Intertitle(int scene,int caption)
        {
            int story=FilmSubject*2+scene/3;
            return story==0?Line(caption):Intertitles[(story-1)*9+FilmKind*3+caption];
        }
        internal string EditedCaption(int i)=>ShoalShot(i)?SilverTitle(SceneId(i)):Intertitle(SceneId(i),Shot(i)/9%3);
        internal bool FestivalCut
        {
            get
            {
                if(frames!=Span)return false;
                int families=0;
                for(int i=0;i<Span;i++)families|=1<<(CameraMove(i)/3);
                return families==7;
            }
        }
        internal bool FilmSane
        {
            get
            {
                if(game!=8)return !staged && pitch==0 && set==0 && doubleAct==0 && swimA==0 && swimB==0 && edit==0 && premiere==0;
                if(plan>1 || journal is <0 or >=262144 || pitch is <0 or >2 || set is <0 or >8 || doubleAct is <0 or >3 || choice>8 ||
                    swimA is <0 or >0xffffff || swimB is <0 or >0xffffff || edit<0 || edit>=Span ||
                    phase>2 || frames>Span || !float.IsFinite(premiere) || premiere<0 ||
                    doubleAct!=3 && (swimA!=0 || swimB!=0))return false;
                if(done!=(leg==Span) || frames!=(phase==2?Span:leg) || phase==2 && leg!=Span-1 || done && phase!=0)return false;
                if(visited>>(5*frames)!=0)return false;
                int seen=0;
                for(int i=0;i<Span;i++)
                {
                    if((Shot(i)>=0)!=(i<frames))return false;
                    if(visited==0 || i>=frames)continue;
                    int mark=Slate(i),id=SceneId(i);
                    if(mark is <1 or >18 || id>=frames || (seen&(1<<id))!=0)return false;
                    seen|=1<<id;
                }
                return true;
            }
        }
        internal bool FilmPermit(int n,bool owner)=>game!=8 || owner ||
            !done && !Cutting && (Casting?n<2 || n==2 && doubleAct!=3:n<3);
        internal void UseStudy(OffingBook study)
        {
            if(game!=8 || !Casting || study?.track==null || study.track.Length is <2 or >24 || study.near<=0)return;
            var line=study.track;
            Vector3 init=line[0],span=line[^1]-init;
            var side=Vector3.Cross(span,Vector3.up).normalized;
            float extent=.1f;
            foreach(var v in line)
            {
                float length=(v-init).magnitude;
                if(!float.IsFinite(length))return;
                extent=Mathf.Max(extent,length);
            }
            int Encode(float d)=>Mathf.Clamp(Mathf.RoundToInt(3.5f+3.5f*d/extent),0,7);
            int a=0,b=0;
            for(int j=0;j<8;j++)
            {
                var p=line[(line.Length-1)*j/7]-init;
                a|=Encode(p.y)<<(j*3);
                b|=Encode(Vector3.Dot(p,side))<<(j*3);
            }
            swimA=a;swimB=b;doubleAct=3;
        }
        internal Vector2 Gesture(float progress)
        {
            float v=Mathf.Clamp01(progress)*7;
            int left=Mathf.Min(6,(int)v);
            float Read(int code,int n)=>((code>>(3*n)&7)-3.5f)/3.5f;
            float Sample(int code)=>Mathf.Lerp(Read(code,left),Read(code,left+1),v-left);
            return new Vector2(Sample(swimB),Sample(swimA));
        }
        string FilmStatus()
        {
            if(Casting)return Genre+"   ·   "+Subjects[FilmSubject]+"   ·   "+Locations[Backlot]+"   ·   "+Cast[doubleAct];
            if(Cutting && plan==1)return "Edit "+(edit+1)+"   ·   Shot "+(SceneId(edit)+1)+"   ·   "+Rigs[CameraMove(edit)]+
                "   ·   Card "+(1+Shot(edit)/9%3)+"   ·   Silver "+StoryLinks+"/"+Span;
            if(Cutting)return "Edit "+(edit+1)+" / "+Span+"   ·   "+Scenes[6*FilmSubject+SceneId(edit)]+
                "   ·   "+Look[Shot(edit)%3]+"   ·   "+Rigs[CameraMove(edit)];
            return (leg+1)+" / "+Span+"   ·   "+Scenes[6*FilmSubject+leg]+"   ·   "+Look[first]+"   ·   "+Day[second]+
                "   ·   "+(phase==1?Rigs[choice]:"Set up")+(plan==1?"   ·   Card "+(third+1):"");
        }
        string FilmGuide()
        {
            if(Casting)return "Scout nine sets. Choose pitch and cast."+(trial?"":"   ·   "+SilverPrints+"/9 silver cuts");
            if(Cutting)return FestivalCut?"Festival cut ready. Premiere earns six extra studio points.":
                "Optional festival cut · Use a fixed angle, a push, pull or crane, and an arc or low pass.";
            if(plan==1)return Look[Good]+" at "+Day[Signal]+".   "+
                (phase==1 && ShoalTake(leg,choice,third)?"Silver shoal in frame. Shoot to keep.":
                    "Silver shoal   ·   "+Rigs[ShoalRig(leg)]+" + card "+(ShoalCard(leg)+1)+".");
            return "Film "+Look[Good]+" at "+Day[Signal]+". Frame cycles nine camera moves. Shoot to keep this one.";
        }
        string FilmDetail=>Casting?"At the lodge, Dive path uses the director’s saved approach. No faces or voices.":
            done?Genre+"   ·   "+frames+" shots":Cutting?CutNote:Intertitle(leg,third);
        string[] FilmControls()=>Casting?new[]{"Scout","Pitch","Double","Direct","Dive path"}:
            Cutting?new[]{"Next shot","Swap left","Caption","Angle","Premiere"}:new[]{"Lens","Light","Frame","Shoot","Caption"};
        void SetShot(int n,int code)
        {
            ref int reel=ref (n<3?ref stripA:ref stripB);
            int shift=8*(n%3);
            reel=(reel&~(255<<shift))|((code+1)<<shift);
        }
        bool FilmAction(int key)
        {
            if(Casting)
            {
                if(key==0)set=(set+4)%9;
                else if(key==1)pitch=Cycle(pitch);
                else if(key==2)
                {
                    doubleAct=doubleAct==3?0:Cycle(doubleAct);
                    swimA=swimB=0;
                }
                else if(key==3){staged=true;plan=1;}
                else Report=doubleAct==3?"Eight relative marks copied to a game double.":"At the lodge, use a saved low-air approach or choose Double for a stand-in.";
                return true;
            }
            if(Cutting)
            {
                if(key==4)
                {
                    if(FestivalCut)score+=6;
                    if(SilverCut && !trial)journal|=1<<(9+3*FilmSubject+FilmKind);
                    return Complete(FestivalCut?"Festival cut   ·   Six studio points":"Playing your film.");
                }
                MarkOldShots();
                int code=Shot(edit);
                if(key==0)edit=(edit+1)%Span;
                if(key==1)
                {
                    int other=(edit+Span-1)%Span;
                    int slate=Slate(edit);
                    LabelShot(edit,Slate(other));LabelShot(other,slate);
                    SetShot(edit,Shot(other)); SetShot(other,code);
                    edit=other;
                }
                if(key==2)SetShot(edit,code+(code/9%3==2?-18:9));
                if(key==3)
                {
                    int move=(CameraMove(edit)+1)%9;
                    LabelShot(edit,1+SceneId(edit)+6*(move/3));
                    SetShot(edit,(code+27)%81);
                }
                return true;
            }
            if(key==0){first=Cycle(first);phase=0;}
            else if(key==1){second=Cycle(second);phase=0;}
            else if(key==2){if(phase!=0)choice=(choice+1)%9;phase=1;}
            else if(key==4)third=Cycle(third);
            else if(key==3 && phase==1 && first==Good && second==Signal)
            {
                MarkOldShots();
                LabelShot(leg,1+leg+6*(choice/3));
                Cut();
                if(leg+1==Span){phase=2;edit=0;Report="Review each shot before the premiere.";}
                else return Complete("Take saved.");
            }
            else return Retry("Check the shot list.");
            return true;
        }
    }
}
