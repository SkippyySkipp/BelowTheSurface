using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        static readonly Vector3 CaseAt=new(.586f,.958f,.351f);
        Transform fieldBell,bellFlag;
        Inkwash juvenile;
        sealed class KeepsakeTray
        {
            internal readonly Transform tray;
            readonly Transform[] parts=new Transform[3];
            int order=-1;
            internal KeepsakeTray(Transform desk)
            {
                tray=NewPart("Voyage in a matchbox",desk,CaseAt);
                FoundryPart("MatchbookTray",tray,Vector3.zero);
                for(int i=0;i<3;i++)parts[i]=FoundryPart("Matchbook"+Matchbook.Objects[i],tray,Vector3.zero);
            }
            internal void Sort(Matchbook box)
            {
                if(order==box.recipe)return;
                order=box.recipe;
                for(int i=0;i<3;i++)parts[box.Item(i)-1].localPosition=new Vector3((1-i)*.114f,.001f,.001f)+Vector3.up*.029f;
            }
        }
        bool AllowTray(Diver d,Berth b)
        {
            if(!TryLodge(b,out var lodge) || !InLodge(lodge,d.Body.position))return false;
            Vector3 spot=lodge.book.Plan.Desk;
            spot.y=lodge.book.Plan.floor;
            spot=lodge.World(spot+DeskRotation*(CaseAt+Vector3.up*.051f));
            return (spot-d.Motor.View.position).sqrMagnitude<2.18f*2.18f;
        }
        void StudyTray(Berth b)
        {
            if(!AllowTray(local,b) || !homesArt.TryGetValue(b.dock,out var island) || island.box==null)return;
            var tray=island.box.tray;
            island.box.Sort(b.book.Keepsakes);
            var lens=NewPart("Trip preview",transform,Vector3.zero).gameObject.AddComponent<Camera>();
            lens.enabled=false;
            lens.transform.position=tray.TransformPoint(new Vector3(0,.241f,.274f));
            lens.transform.LookAt(tray.position+Vector3.up*.034f);
            lens.nearClipPlane=.012f;lens.farClipPlane=2.2f;lens.aspect=16f/9;lens.fieldOfView=42;
            bool before=crop;
            try
            {
                StopViewing();crop=false;
                inspection=Expose(lens);
                if(!inspection)return;
                observing=9;
                ledger.Q("observatory").style.display=DisplayStyle.Flex;
                ledger.Q("house-shop").style.display=DisplayStyle.None;
                ledger.Q<Label>("inhabitant").text=b.book.Keepsakes.List;
                ledger.Q<Button>("leave-pool").text="Back to planning";
                var pane=ledger.Q<Image>("basin");
                pane.scaleMode=ScaleMode.ScaleToFit;
                pane.image=inspection;
            }
            finally{crop=before;Destroy(lens.gameObject);}
        }
        string ChangeTrip(Berth b,Diver d,CoopInput input)
        {
            var h=b.book;
            var trip=h.Keepsakes;
            if(trip.revision!=input.revision || input.slot!=81 && !AllowTray(d,b))return null;
            string notice;
            if(input.slot==79 && trip.Shift(input.specimen))notice=Matchbook.Outings[trip.recipe];
            else if(input.slot==80 && !trip.underway)
            {
                trip.underway=true;trip.step=0;h.Pin(14);
                notice="Sail to the south of Petrel. "+trip.Hint+".";
            }
            else if(input.slot==81 && trip.underway)
            {
                if(input.specimen==1){h.Pin(14);notice="Return to the field test.";}
                else
                {
                    trip.underway=false;trip.step=0;
                    if(h.passagePin==14)h.Pin(0);
                    notice="Notes saved. All three pieces are at home.";
                }
            }
            else return null;
            h.quayRevision++;trip.revision++;
            d.Profile.SaveHarbor();return notice;
        }
        static bool NearStudy(Diver d,Matchbook trip,TideVault v,float time)
        {
            if(trip is not {underway:true} || v==null || d.Profile.AtHarbor || !Diving(d) || d.Motor.InGuardianAttack ||
                d.Health.IsDead || d.Profile.OverLimit || d.Motor.Struggling || d.Motor.Carried || d.Motor.Carrying)return false;
            var mark=trip.Aim(v,d.Profile.SeaLevel,time);
            return Aimed(d.Motor.View,mark,trip.Task>2?2.75f:7.484f,trip.Task>2?.89f:.962f);
        }
        static bool ProfileView(Diver d,Matchbook trip,TideVault v,float time)
        {
            var rel=d.Motor.View.position-trip.Aim(v,d.Profile.SeaLevel,time);
            return rel.sqrMagnitude>=2.1f*2.1f && Mathf.Abs(Vector3.Dot(rel.normalized,trip.Tangent(time)))<.651f;
        }
        void OutingOrder(int id,Peer p,CoopInput input)
        {
            var d=p.Diver;
            var h=d.Profile.Harbor;
            var trip=h.matchbook;
            var v=Wreck;
            if(trip==null || p.Harbor.card.book!=h || input.revision!=trip.revision || !NearStudy(d,trip,v,TideClock) || h.passagePin!=14 ||
                input.aquarium!=trip.step || Time.unscaledTime<p.NextDiveAction || input.specimen!=trip.Task ||
                trip.Task==1 && !ProfileView(d,trip,v,TideClock) || p.Harbor.card.spinning && trip.Loaded)return;
            var eye=d.Motor.View;
            if(school.Obstructed(eye,(trip.Aim(v,d.Profile.SeaLevel,TideClock)-eye.position)*.88f))return;
            if(!trip.Count(input.specimen))return;
            p.NextDiveAction=Time.unscaledTime+.42f;
            trip.revision++;
            if(!trip.underway && h.passagePin==14){h.Pin(0);h.quayRevision++;}
            d.Profile.SaveHarbor();nextHarbor=0;
            Tell(id,trip.underway?trip.Hint:"Finished   ·   "+trip.List+"   /   "+HarborLog.Bits(trip.completed)+" of 6 arrangements.");
            if(d==local)d.Interaction.PlayDiveAction(false);
        }
        string TripPrompt(bool pressed)
        {
            var trip=OwnBerth.book.matchbook;
            if(OwnBerth.book.passagePin!=14 || !NearStudy(local,trip,Wreck,TideClock))return null;
            int task=trip.Task;
            if(task==1 && !ProfileView(local,trip,Wreck,TideClock))return "Keep 2 m back and watch for a broadside pass";
            string hint=trip.Hint;
            if(pressed)
            {
                if(task==2)
                {
                    var image=Expose(local.Motor.View.GetComponent<Camera>());
                    if(!image)return "Lens unavailable";
                    if(proof)Destroy(proof);
                    proof=image;
                }
                DiveAudio.Play(task==2?"Click":"EchoBlip",.37f);
                PortCommand(26,task,trip.revision,trip.step);
            }
            return $"[{local.Interaction.InteractKey}] "+hint;
        }
        void CheckTrips(TideVault v)
        {
            if(!school.Replica)
            {
                foreach(var pair in peers)
                {
                    var d=pair.Value.Diver;
                    var h=d.Profile.Harbor;
                    if(h.matchbook is not {underway:true,Loaded:true} trip)continue;
                    bool lost=d.Health.IsDead || d.Profile.AtHarbor || pair.Value.Harbor.card.spinning ||
                        (d.Body.position-Matchbook.Trial(v,d.Profile.SeaLevel)).sqrMagnitude>16*16;
                    if(!lost)continue;
                    trip.step=0;trip.revision++;d.Profile.SaveHarbor();nextHarbor=0;
                    Tell(pair.Key,"The bell sounded. Retrieve it again, without the scooter.");
                }
            }
            if(server || local==null)return;
            var active=OwnBerth?.book?.matchbook;
            float sea=local.Profile.SeaLevel;
            bool show=active is {underway:true} && !local.Profile.AtHarbor && (local.Body.position-v.origin).sqrMagnitude<48*48;
            if(!show)
            {
                if(juvenile!=null)juvenile.root.gameObject.SetActive(false);
                if(fieldBell)fieldBell.gameObject.SetActive(false);
                if(bellFlag)bellFlag.gameObject.SetActive(false);
                return;
            }
            if(juvenile==null)
            {
                juvenile=new Inkwash(transform);
                fieldBell=FoundryPart("MatchbookBell",transform,Vector3.zero);
                fieldBell.localScale=Vector3.one*4.26f;
                bellFlag=FoundryPart("VellumFloat",transform,Vector3.zero);
                bellFlag.localScale=Vector3.one*.616f;
            }
            juvenile.root.gameObject.SetActive(true);fieldBell.gameObject.SetActive(true);
            var center=Matchbook.Trial(v,sea);
            Vector3 animal=center+active.Swim(v,sea,TideClock);
            animal.y=Mathf.Clamp(Mathf.Max(animal.y,Seafloor.Height(animal)+.83f),sea-4.1f,sea-.62f);
            juvenile.Swim(animal,active.Tangent(TideClock),TideClock);
            var stand=center+Vector3.right*(active.Carry && active.step>=2?4.37f:-4.37f);
            stand.y=Mathf.Clamp(Mathf.Max(stand.y,Seafloor.Height(stand)+.83f),sea-4.1f,sea-.62f);
            var view=local.Motor.View;
            bool hand=active.Loaded;
            fieldBell.localScale=Vector3.one*(hand?1.84f:4.26f);
            fieldBell.position=hand?view.TransformPoint(new Vector3(-.251f,-.267f,.572f)):stand-Vector3.up*.142f;
            fieldBell.rotation=Quaternion.Euler(0,180,Mathf.Sin(TideClock*1.6f)*7);
            bellFlag.gameObject.SetActive(hand);
            if(hand)bellFlag.position=active.Aim(v,sea,TideClock)-Vector3.up*.27f;
        }
    }
}
