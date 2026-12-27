using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        Transform railRoom,driftRoom,sled,markerStick,measured,benchmark,package;
        Transform[] floats=new Transform[3];
        readonly Transform[] stations=new Transform[4];
        int selectedPad=-1,layoutShown=-1,shipShown;
        Berth Foreman
        {
            get
            {
                foreach(var other in berths.Values)if(other.seat==0)return other;
                return null;
            }
        }
        void ClearGuillemot()
        {
            RemoveWatchPart(railRoom);RemoveWatchPart(driftRoom);
            railRoom=driftRoom=null;layoutShown=-1;
        }
        void RailsAtSea(BoatPrefab vessel,DeckBook journal)
        {
            var deck=journal?.Read(vessel.HullTier);
            int code=DeckFit.Valid(deck?.layout??0)?deck.layout:0;
            if(layoutShown==code && shipShown==vessel.HullTier && (code==0 || railRoom && railRoom.parent==vessel.transform))return;
            RemoveWatchPart(railRoom);
            railRoom=null;
            shipShown=vessel.HullTier;
            layoutShown=code;
            System.Array.Clear(stations,0,stations.Length);
            if(code==0)return;
            railRoom=NewPart("Quick release rails",vessel.transform,Vector3.zero);
            for(int i=0;i<(vessel.HasWorkDeck?4:2);i++)
            {
                var root=NewPart(DeckFit.Marks[i],railRoom,DeckFit.Rail(vessel,i));
                root.localScale=Vector3.one*(vessel.HasWorkDeck?1:.681f);
                if(i%2==0)root.localRotation=Quaternion.Euler(0,180,0);
                stations[i]=root;
                FoundryPart("Guillemot"+DeckFit.Parts[DeckFit.Slot(code,i)],root,Vector3.zero);
            }
        }

        int RailFocus()
        {
            if(Race || !railRoom || !OnOwnBoat || !local.Motor.OnDeck || !DeckFit.Valid(layoutShown))return -1;
            for(int i=0;i<4;i++)
                if(stations[i] && Aimed(local.Motor.View,stations[i].TransformPoint(Vector3.up*.725f),2.07f,.981f))
                    return DeckFit.Slot(layoutShown,i);
            return -1;
        }
        bool RailShortcut()
        {
            if(panel || stage!=null || !Application.isFocused || local.Health.IsDead || local.Inventory.IsOpen ||
                local.Inventory.MenuOpen || local.Motor.MenuOpen || !local.Motor.enabled)return false;
            int tool=RailFocus();
            if(tool<0)return false;
            if(tool==0)
            {
                var bag=local.Inventory;
                for(int i=0;i<bag.Slots.Count;i++)
                {
                    var entry=bag.Slots[i];
                    if(entry.IsEmpty || !entry.Item.IsNet)continue;
                    if(bag.OnlineSelection!=null)bag.OnlineSelection(i);else bag.ToggleSlot(i);
                    return true;
                }
                HarborNotice("No net in your pack.");
            }
            if(tool==1)OpenChapter(1);
            if(tool==2){OpenChapter(2);listingGroup=4;FirstListing();OpenCast(0);}
            if(tool==3){OpenChapter(2);listingGroup=6;FirstListing();}
            return true;
        }

        static bool HasSoundingRoom(Vector3 at)
        {
            var ocean=OceanRenderer.Active;
            if(!ocean || !float.IsFinite(at.sqrMagnitude) || WinterLead.Overhead(at) || at.y-Seafloor.Height(at)<18)return false;
            for(int k=0;k<12;k++)
            {
                var dir=CurrentStudy.Radial(30*k);
                for(int j=1;j<=4;j++)
                {
                    var spot=at+dir*(j*7.98f);
                    if(at.y-Seafloor.Height(spot)<(j==1?15:j==2?10:6) || WinterLead.Overhead(spot))return false;
                }
            }
            return true;
        }
        bool SurveyTask(Diver d,DeckBook book,int op,int n)
        {
            if(Wreck==null || d.Profile.AtHarbor || !d.Profile.Boat ||
                !d.Motor.OnDeck && !CanVisit(d) || d.Motor.VisitingDeck || d.Profile.OverLimit)return false;
            var at=d.Body.position;
            if(op==103)
            {
                if(!d.Motor.OnDeck || d.Profile.Boat.AnchorDown<1)return false;
                var ship=d.Profile.Boat;
                at=ship.RescuePoint(-1)-ship.transform.right*3.7f;
                at.y=d.Profile.SeaLevel;
                if(!HasSoundingRoom(at))return false;
            }
            if(op==104 && (d.Profile.SeaLevel-at.y)>4.35f)return false;
            if(!book.Survey.Act(op,n,Wreck.seed,at,FulmarLine.Clock))return false;
            book.revision++;return true;
        }
        void ShowTransect()
        {
            if(server || !local.Profile.Boat)return;
            var foreman=Foreman;
            RailsAtSea(local.Profile.Boat,Race?null:foreman?.book?.rails);
            var route=OwnBerth?.book?.rails?.survey;
            bool live=!Race && route!=null && route.testing && Wreck!=null && route.seed==Wreck.seed &&
                !local.Profile.AtHarbor && SeaRange(local.Body.position,route.origin)<122;
            if(!live)
            {
                if(driftRoom)driftRoom.gameObject.SetActive(false);
                return;
            }
            if(!driftRoom)
            {
                driftRoom=NewPart("Current survey",transform,Vector3.zero);
                for(int i=0;i<3;i++)
                {
                    floats[i]=FoundryPart("StormbirdFloat",driftRoom,Vector3.zero);
                    floats[i].localScale=Vector3.one*(1.31f-.17f*i);
                }
                sled=FoundryPart("GuillemotSled",driftRoom,Vector3.zero);
                package=FoundryPart("GuillemotJar",driftRoom,Vector3.zero);
                markerStick=FoundryPart("VellumFloat",driftRoom,Vector3.zero);
                benchmark=FoundryPart("PloverPost",driftRoom,Vector3.zero);
                measured=FoundryPart("StormbirdFloat",driftRoom,Vector3.zero);
            }
            driftRoom.gameObject.SetActive(true);
            long ms=FulmarLine.Clock;
            float elapsed=Mathf.Clamp((ms-route.released)*.001f,0,60);
            void Bob(Transform item,bool on,Vector3 position,float offset=0)
            {
                item.gameObject.SetActive(on);
                if(!on)return;
                var wave=WaterHeightSampler.Sample(position);
                if(position.y>=route.origin.y-.19f)position.y=wave.height+offset;
                item.SetPositionAndRotation(position,Quaternion.Euler(4*Mathf.Sin(TideClock),TideClock*8,4*Mathf.Cos(TideClock*.83f)));
            }
            for(int j=0;j<3;j++)Bob(floats[j],(route.known&(1<<j))==0,route.Path(j,elapsed));
            Bob(markerStick,true,route.origin);
            Bob(benchmark,route.revealed,route.destination);
            Bob(measured,route.revealed,route.mark);
            Bob(sled,route.known==7 && !route.intercepted,route.Drift(ms));
            Bob(package,route.inTransit!=0,route.Sample(ms),-.391f);
        }
        string FloatsHint(bool press)
        {
            var log=OwnBerth?.book?.rails;
            if(Race || !CanVisit(local) || !driftRoom || !driftRoom.gameObject.activeSelf ||
                log?.survey is not {testing:true} r || r.seed!=Wreck?.seed)return null;
            var eye=local.Motor.View;
            long ms=FulmarLine.Clock;
            string Grab(int op,int n,string text)
            {
                if(press)Order(op,n,0,log.revision);
                return "["+local.Interaction.InteractKey+"] "+text;
            }
            for(int i=0;i<3;i++)
                if((r.known&(1<<i))==0 && ms-r.released>=18000 && Aimed(eye,floats[i].position,3.13f,.92f))
                    return Grab(105,i,"Read probe   ·   "+CurrentStudy.Soundings[i]+" m");
            if(r.known==7 && !r.intercepted && Aimed(eye,sled.position,3.16f,.927f))return Grab(106,0,"Recover sealed instrument");
            if(r.inTransit>0 && ms-r.inTransit>=18000 && Aimed(eye,package.position,3.1f,.926f))return Grab(108,0,"Recover returned capsule");
            return null;
        }
        void SeeFix(CurrentStudy route)
        {
            if(!ledgerOpen || !route.revealed && route.known==0)return;
            StopViewing();
            inspection=new SurveyDrawing().Transect(route);
            observing=9;
            ledger.Q("observatory").style.display=DisplayStyle.Flex;
            ledger.Q("house-shop").style.display=DisplayStyle.None;
            ledger.Q<Label>("inhabitant").text=route.revealed?$"Red aim   ·   Blue target   ·   Error {route.error:0.0} m":"Current traces   ·   North up";
            ledger.Q<Button>("leave-pool").text="Back to survey";
            var pane=ledger.Q<Image>("basin");
            pane.scaleMode=ScaleMode.ScaleToFit;pane.image=inspection;
        }
    }
}
