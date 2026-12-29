using System;
using BelowTheSurface.Inventory;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        int voyageSource,discardTicket=-1,replaceTicket=-1;
        void LongVoyageLines(Berth b,bool onShore,Action<string,string,string,Action,bool> line)
        {
            var home=b.book;
            var book=home.Offing;
            int ticket=book.revision;
            bool here=onShore && b.id==MyBerth;
            void SendOrder(int command)
            {
                if(!here || OwnBerth is not Berth current || current.id!=b.id ||
                    !AtHomePier(current,local.Body.position) || current.book.offing?.revision!=ticket)return;
                discardTicket=replaceTicket=-1;
                Order(120,8,command,ticket);
            }
            if(book.ActivePassage is LongVoyage route)
            {
                if(route.Valid && route.stage<4)
                {
                    line($"Long voyage   ·   {route.stage+1}/4   ·   "+SidePass.Names[route.Mode],
                        route.Ocean+"   ·   "+route.Aid,"Sail",()=>OpenLongVoyage(ticket),here);
                    line(LongVoyage.Places[route.stage]+"   ·   "+(route.Branch+1)+" / 3",
                        route.Conditions+". Change only this crossing.","Change",()=>SendOrder(10),here);
                    if(route is {stage:0,bearings:>0})
                        line(LongVoyage.Origins[route.source],"First three gates   ·   "+route.Trace,null,null,false);
                    line(route.hold?"Hold Space to sail":"Tap Space to start or pause",
                        "Land with E to save this crossing. Leaving spends nothing.",
                        route.hold?"Use tap":"Use hold",()=>SendOrder(11),here);
                }
                bool confirm=discardTicket==ticket;
                line(confirm?"End the current passage?":"Leave this voyage",
                    "Removes the unfinished route. Your last crossing series and favorite stay safe.",
                    confirm?"Confirm":"End",()=>{
                        if(confirm)SendOrder(12);
                        else {discardTicket=ticket;FillLedger();}
                    },here);
                return;
            }
            if(!book.Origin(home,voyageSource,out _))voyageSource=0;
            int origin=voyageSource;
            int Next()
            {
                for(int j=1;j<LongVoyage.Origins.Length;j++)
                {
                    int index=(origin+j)%LongVoyage.Origins.Length;
                    if(book.Origin(home,index,out _))return index;
                }
                return origin;
            }
            int next=Next();
            line("Long voyage   ·   "+LongVoyage.Origins[origin],
                "Salvage, draft, charter, reef. Choices carry over. Save after each crossing.",
                "Chart",()=>SendOrder(origin),here);
            if(next!=origin)line("Starting waters   ·   "+book.SeaName,
                "Next source   ·   "+LongVoyage.Origins[next]+". Only the water changes.",
                "Source",()=>{voyageSource=next;FillLedger();},here);
            if(book.lastPassage is {Valid:true,stage:4} last)
            {
                line("Last voyage   ·   "+last.score+"   ·   Best "+book.passageBest,
                    last.Route,"Replay",()=>SendOrder(7),here);
                if(!book.Pinned)
                {
                    bool replace=book.keptPassage is {Valid:true,stage:4} && replaceTicket!=ticket;
                    line(replace?"Replace favorite":"Keep all four crossings",
                        replace?"Select once more to replace it.":"Keep the weather, starting gear, law and each route.",
                        replace?"Replace":"Keep",()=>{
                            if(replace){replaceTicket=ticket;FillLedger();}
                            else SendOrder(8);
                        },here);
                }
            }
            if(book.keptPassage is {Valid:true,stage:4} kept)
                line("Favorite   ·   "+kept.Ocean,kept.Route,"Replay",()=>SendOrder(9),here);
        }

        bool LongVoyageOrder(Peer peer,Berth b,CoopInput input,out string result)
        {
            result=null;
            var profile=peer.Diver.Profile;
            if(!peer.Harbor.arrived || b!=peer.Harbor.card || b.book!=profile.Harbor)return false;
            // A storage failure has a retry message, a rejected command has none.
            return profile.FileVoyage(b.routeSeed,input.aquarium,input.revision,input.identity,out result) || result!=null;
        }
        void OpenLongVoyage(int ticket)
        {
            if(!ledgerOpen || Race || OwnBerth is not Berth b || !AtHomePier(b,local.Body.position) ||
                b.book.Offing.revision!=ticket || b.book.offing.ActivePassage is not {Valid:true,stage:<4} route)return;
            discardTicket=-1;
            OpenStudy(19,"Long voyage","Return to voyages",new Color(.098f,.316f,.393f),28);
            sideView=new Offshore(this,researchRoom,researchLens,b.book.offing,route.Mode,b.routeSeed,0,route.Snapshot());
            SideTick();
        }

        sealed partial class Offshore
        {
            internal readonly LongVoyage passage;
            internal bool releaseSpace;
            internal void RouteHelp(Label title,Label help)
            {
                var r=passage;
                if(r==null)return;
                var a=run;
                string prefix=(r.stage+1)+" / 4   ·   ";
                if(a.home)
                {
                    title.text=prefix+"Landfall   ·   Stage complete   ·   "+(a.Score+r.score)+" points";
                    var next=r.Snapshot();
                    next.Finish(a,beach?.run);
                    help.text="E   Save progress   ·   R   Retry stage   ·   "+next.Aid;
                    return;
                }
                if(a.lost)return;
                string action=r.hold?"Hold Space":"Space";
                if(!playing && a.ticks==0)
                {
                    title.text=prefix+LongVoyage.Weather[r.Front]+"   ·   "+r.Aid;
                    help.text=mode switch
                    {
                        2=>"1   Keel   ·   2   Brake   ·   3   Paddle   ·   "+action+"   Sail with "+SidePass.Loan[nextLoan],
                        6=>"1   Quiet   ·   2   Live   ·   3   Glide   ·   "+action+"   "+a.Description(),
                        5=>"Steady the boat, hold F at each gate   ·   "+action+"   Sail",
                        _=>action+"   Sail   ·   A / D   Steer   ·   B   Shore"
                    };
                }
                else if(mode==5)
                {
                    title.text=prefix+LongVoyage.Weather[r.Front]+"   ·   "+a.shots+" / 3 photos   ·   "+
                        a.DriftReadout+"   ·   "+a.ApproachCue;
                    help.text="A / D   Steer   ·   F   Frame   ·   "+action+"   Sail   ·   R   Retry";
                }
            }
        }
    }
}
