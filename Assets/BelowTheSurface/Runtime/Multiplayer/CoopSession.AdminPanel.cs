using System;
using System.Collections.Generic;
using BelowTheSurface.Ocean;
using BelowTheSurface.Inventory;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        static Label AdminTip(VisualElement page, string text)
        {
            var tip = new Label(text) { enableRichText = false };
            tip.AddToClassList("dev-tip");
            page.Add(tip);
            return tip;
        }

        // Read-only diagnostics for the voyage systems, plus their normal player controls.
        // This page never changes the save, bypasses certifications, or issues movement commands.
        Action BuildGrantTools(VisualElement page)
        {
            var choices=new List<(int tier,string text)>();
            foreach(var suit in local.Profile.Catalog.suits)
                if(suit!=null)choices.Add((suit.tier,$"Suit {suit.tier} · {suit.displayName}"));
            var suits=new List<string>();foreach(var s in choices)suits.Add(s.text);
            var suitChoice=new DropdownField(suits,Mathf.Clamp(local.Profile.SuitIndex+1,0,suits.Count-1)){name="grant-suit"};
            var houseTiers=new List<int>();var houses=new List<string>();
            for(int tier=1;tier<=4;tier++)
                if(HousePlan.Get(tier) is HousePlan plan){houseTiers.Add(tier);houses.Add($"House {tier} · {plan.name}");}
            var houseChoice=new DropdownField(houses,Mathf.Clamp(local.Profile.Harbor.Tier,0,houses.Count-1)){name="grant-house"};
            var titles=new List<string>();
            for(int i=1;i<HarborLog.titles.Length;i++)titles.Add(HarborLog.titles[i]);
            var titleChoice=new DropdownField(titles,0){name="grant-title"};
            var relics=new List<string>();foreach(var h in LegendHunt.All)relics.Add(h.relic);
            var relicChoice=new DropdownField(relics,0){name="grant-relic"};
            var quantity=new DropdownField(new List<string>{"1","2","3","4","5"},0){name="grant-quantity"};
            bool canGrant=!Race && devOpen && SignedInAdmin;
            Action pending=null;
            var hint=new Label(){name="grant-hint",enableRichText=false};
            hint.style.fontSize=13;hint.style.height=28;hint.style.whiteSpace=WhiteSpace.Normal;
            hint.style.color=new Color(.76f,.86f,.90f);
            var accept=new Button(){name="grant-confirm",text="Confirm grant"};
            var cancel=new Button(){name="grant-cancel",text="Cancel"};
            void Reset()
            {
                pending=null;
                hint.text=canGrant?"Personal saved grants · select and confirm":"Targeted grants require an authorized noncompetitive admin session.";
                accept.SetEnabled(false);
                cancel.SetEnabled(false);
            }
            void Review(string text,Action action)
            {
                if(!canGrant)return;
                hint.text=text;
                pending=action;accept.SetEnabled(true);cancel.SetEnabled(true);
            }
            void Row(DropdownField choice,string text,Action review,DropdownField count=null)
            {
                var row=DevRow(page);
                choice.style.flexBasis=0;choice.style.flexGrow=1;choice.style.minWidth=0;
                row.Add(choice);
                if(count!=null){count.style.width=65;count.style.minWidth=65;count.style.flexGrow=0;row.Add(count);}
                var button=new Button(review){text=text};
                button.style.flexGrow=0;button.style.flexBasis=StyleKeyword.Auto;button.style.width=118;
                row.Add(button);
                choice.RegisterValueChangedCallback(_=>Reset());
                if(count!=null)count.RegisterValueChangedCallback(_=>Reset());
                row.SetEnabled(canGrant);
            }
            Row(suitChoice,"Review suit",()=>{
                if((uint)suitChoice.index>=choices.Count)return;
                int tier=choices[suitChoice.index].tier;
                Review($"Grant suit tier {tier}? Higher tiers only.",()=>RequestDev("suitTier",tier));
            });
            Row(houseChoice,"Review house",()=>{
                if((uint)houseChoice.index>=houseTiers.Count)return;
                int tier=houseTiers[houseChoice.index];
                Review($"Grant house tier {tier}? Be inside your own home.",()=>RequestDev("houseTier",tier));
            });
            Row(relicChoice,"Review relic",()=>{
                if((uint)relicChoice.index>=LegendHunt.All.Length || quantity.index<0 || quantity.index>4)return;
                int hunt=relicChoice.index,amount=quantity.index+1;
                Review($"Grant up to {amount} {LegendHunt.All[hunt].relic}?",()=>RequestDev("relicGrant",hunt,amount.ToString()));
            },quantity);
            Row(titleChoice,"Review title",()=>{
                if((uint)titleChoice.index>=titles.Count)return;
                int index=titleChoice.index+1;
                Review($"Grant {HarborLog.titles[index]} as an admin award?",()=>RequestDev("titleGrant",index));
            });
            page.Add(hint);
            var confirmation=DevRow(page);
            confirmation.Add(accept);confirmation.Add(cancel);
            accept.clicked+=()=>{var action=pending;Reset();action?.Invoke();};
            cancel.clicked+=Reset;
            Reset();
            return Reset;
        }
        Action BuildVoyageTools(VisualElement page)
        {
            var heading=DevRow(page);
            heading.style.height=27;heading.style.justifyContent=Justify.SpaceBetween;heading.style.marginBottom=4;
            var headingText=new Label("Voyage"){enableRichText=false};
            headingText.style.fontSize=20;headingText.style.unityFontStyleAndWeight=FontStyle.Bold;
            var countLabel=new Label(){enableRichText=false};
            countLabel.style.color=new Color(.51f,.85f,1);countLabel.style.fontSize=13;
            heading.Add(headingText);heading.Add(countLabel);
            var strip=DevRow(page);
            strip.style.height=51;strip.style.paddingTop=3;strip.style.paddingBottom=3;strip.style.borderTopWidth=1;strip.style.borderBottomWidth=1;
            strip.style.borderTopColor=strip.style.borderBottomColor=new Color(.65f,.87f,.92f,.17f);
            var metrics=new Label[5];
            for(int i=0;i<metrics.Length;i++)
            {
                var field=new Label();field.style.flexGrow=1;field.style.flexBasis=0;
                field.style.unityTextAlign=TextAnchor.MiddleLeft;field.style.fontSize=13;
                strip.Add(field);metrics[i]=field;
            }
            var snapshot=AdminTip(page,"");
            snapshot.name="voyage-status";
            snapshot.style.height=51;
            snapshot.style.marginBottom=5;
            snapshot.style.marginTop=5;
            snapshot.style.fontSize=14;

            var destinations=new List<string>();
            for(int i=0;i<Soundings.Count;i++)destinations.Add(SoundingLabel(i));
            var chart=new DropdownField("Dive chart",destinations,Mathf.Clamp(
                TrackedSounding>=0?TrackedSounding:SelectedSounding,0,Mathf.Max(0,destinations.Count-1)));
            chart.name="voyage-destination";chart.style.marginBottom=5;
            page.Add(chart);
            var route=DevRow(page);route.style.marginBottom=4;
            var track=new Button(){name="voyage-track",text="Track destination"};
            var clear=new Button(){name="voyage-clear",text="Clear route"};
            route.Add(track); route.Add(clear);
            track.style.backgroundColor=new Color(.51f,.85f,1);track.style.color=new Color(.035f,.13f,.21f);
            clear.style.backgroundColor=Color.clear;clear.style.borderBottomWidth=1;clear.style.borderTopWidth=1;clear.style.borderLeftWidth=1;clear.style.borderRightWidth=1;
            clear.style.borderTopColor=clear.style.borderBottomColor=clear.style.borderLeftColor=clear.style.borderRightColor=new Color(.65f,.87f,.92f,.24f);
            var shortcuts=DevRow(page);
            var harbor=new Button(){name="voyage-harbor",text="Harbor menu"};
            var openChart=new Button(){name="voyage-chart",text="Open chart"};
            var refresh=new Button(){name="voyage-refresh",text="Refresh"};
            shortcuts.Add(harbor);shortcuts.Add(openChart);shortcuts.Add(refresh);
            foreach(var button in new[]{harbor,openChart,refresh})button.style.backgroundColor=Color.clear;

            bool Ready()=>devOpen && panel && SignedInAdmin && !leaving && local!=null &&
                local.Motor && local.Motor.enabled && !local.Health.IsDead && stage==null &&
                !ledgerOpen && !piloting && !local.Motor.Carried && !local.Motor.InGuardianAttack &&
                !local.Inventory.IsOpen;
            bool ChartReady()=>Ready() && !Race && OceanRenderer.Active && OceanRenderer.Active.HasFloor &&
                local.Profile && local.Profile.Boat && local.Profile.Catalog;
            void Refresh()
            {
                if(local==null || !local.Profile)return;
                var profile=local.Profile;
                var home=profile.Harbor;
                var vessel=profile.Boat;
                string location=TrackedSounding>=0 && TrackedSounding<Soundings.Count?SoundingLabel(TrackedSounding):"Not tracked";
                string submarine=capsule!=null?$"Pelican {capsule.depth:0} m / {capsule.battery:0}% charge":
                    Certified(home)?"Pelican certified":"Pelican certification pending";
                string weatherEvent=tide.serial!=0?(tides?.Find(tide.id)?.title??tide.id):
                    !string.IsNullOrEmpty(migration.id)?(migrations?migrations.Find(migration.id)?.title??migration.id:migration.id):"No active ocean event";
                int connected=myId==0?peers.Count:world?.divers?.Length??0;
                countLabel.text=$"{(Race?"Competitive":"Voyage")}  |  {connected}/{SessionLimit} crew";
                metrics[0].text=$"<b><size=17>{local.Vitals.DepthMeters:0.0} m</size></b>\nDepth";
                metrics[1].text=$"<b><size=17>{profile.SuitIndex+1}</size></b>\nSuit";
                metrics[2].text=$"<b><size=17>{local.Inventory.FoodCount}/{local.Inventory.FoodCapacity}</size></b>\nBait";
                metrics[3].text=$"<b><size=17>{(vessel?vessel.HullTier:0)}</size></b>\nHull";
                metrics[4].text=$"<b><size=17>{home?.Tier??0}</size></b>\nHarbor";
                snapshot.text=$"Pelican: {submarine.Replace("Pelican ","")}\nEvent: {weatherEvent}\nRoute: {location}";
                bool chartReady=ChartReady();
                chart.SetEnabled(chartReady);
                track.SetEnabled(chartReady && chart.index>=0 && chart.index<Soundings.Count);
                clear.SetEnabled(chartReady && TrackedSounding>=0);
                openChart.SetEnabled(chartReady);
                harbor.SetEnabled(Ready() && OwnBerth!=null);
            }
            chart.RegisterValueChangedCallback(_=>Refresh());
            track.clicked+=()=>{
                if(!ChartReady() || chart.index<0 || chart.index>=Soundings.Count)return;
                TrackSounding(chart.index);
                sessionInfo.text="Dive chart route tracked.";
                Refresh();
            };
            clear.clicked+=()=>{
                if(!ChartReady())return;
                TrackSounding(-1);
                sessionInfo.text="Dive chart route cleared.";
                Refresh();
            };
            openChart.clicked+=()=>{
                if(!ChartReady())return;
                ClosePanel();
                if(local.Motor.HelmBoat){ToggleHelmChart();return;}
                OpenSoundingsChart();
            };
            harbor.clicked+=()=>{
                var berth=OwnBerth;
                if(!Ready() || berth==null)return;
                ClosePanel();
                // Same entry point and prerequisites as the K shortcut.
                if(!local.Inventory.IsOpen && !local.Motor.MenuOpen && !local.Inventory.MenuOpen)
                    OpenHarborMenu(berth);
            };
            refresh.clicked+=()=>{ RequestDev("open"); Refresh(); };
            Refresh();
            return Refresh;
        }
        void OceanTools(VisualElement environment, VisualElement crew, VisualElement spawn, VisualElement fleet)
        {
            var weather = DevRow(environment);
            var forecast = new DropdownField(new List<string>(WeatherChoices), (int)WeatherOrder.Thunderstorm);
            forecast.AddToClassList("wide-choice");
            weather.Add(forecast);
            weather.Add(new Button(() => RequestDev("weather",forecast.index)) { text = "Apply" });
            var moon = DevRow(environment);
            moon.Add(new Button(() => RequestDev("weather",(int)WeatherOrder.BloodMoon)) { text = "Blood Moon" });
            moon.Add(new Button(() => RequestDev("weather",(int)WeatherOrder.NormalMoon)) { text = "End moon" });
            moon.Add(new Button(() => RequestDev("weather",(int)WeatherOrder.Natural)) { text = "Natural cycles" });
            var strength = new SliderInt(10,100) { value = OceanRenderer.Active ?
                Mathf.RoundToInt(OceanRenderer.Active.StormStrength*100) : 100 };
            strength.label = $"Storm   {strength.value}%";
            strength.RegisterValueChangedCallback(evt=>strength.label = $"Storm   {evt.newValue}%");
            environment.Add(strength);
            environment.Add(new Button(() => RequestDev("intensity",strength.value)) { text = "Apply storm strength" });

            var ids = new List<int>();
            var names = new List<string>();
            var owners = new string[Capacity];
            void Add(int id, string nickname, int boatIndex)
            {
                string name = (nickname??"Diver").Replace('<','(').Replace('>',')').Replace('/','-');
                ids.Add(id);
                names.Add($"{id}  ·  {name}");
                if ((uint)boatIndex<owners.Length)
                    owners[boatIndex]+=string.IsNullOrEmpty(owners[boatIndex]) ? name : ", "+name;
            }
            if (myId==0)
                foreach (var pair in peers) Add(pair.Key,pair.Value.Diver.Nickname,pair.Value.Seat/Seats);
            else if (world?.divers!=null)
                foreach (var pose in world.divers) Add(pose.id,pose.nickname,pose.crew);
            if (!ids.Contains(devTarget)) Add(devTarget,local.Nickname,myCrew);

            var recipient = new DropdownField("Recipient",names,Mathf.Max(0,ids.FindIndex(id=>id!=devTarget)));
            crew.Add(recipient);
            var money = new TextField("Money ($)") { value="1000", maxLength=7 };
            var levels = new TextField("Levels") { value="1", maxLength=4 };
            void Grant(bool rank)
            {
                if (recipient.index<0 || !int.TryParse(rank?levels.value:money.value,out int amount) ||
                    amount<1 || amount>(rank?9998:1000000))
                {
                    sessionInfo.text = rank ? "Enter 1 to 9,998 levels." : "Enter $1 to $1,000,000.";
                    return;
                }
                RequestDev(rank?"grantLevel":"grantCash",amount,recipient:ids[recipient.index]);
            }
            crew.Add(money);
            crew.Add(new Button(()=>Grant(false)) { text="Give money" });
            crew.Add(levels);
            crew.Add(new Button(()=>Grant(true)) { text="Add levels" });
            AdminTip(crew,"Gifts add to the selected player's balance or level.");

            var near = new DropdownField("Spawn near",names,ids.IndexOf(devTarget));
            spawn.Add(near);
            BuildSpawnPicker(spawn,()=>near.index>=0 ? ids[near.index] : -1);
            var boats = new DropdownField("Boat");
            var targets = new List<(int id,string trip)>();
            void RefreshBoats()
            {
                var labels = new List<string>();
                targets.Clear();
                for (int i=0;i<=LastBoat;i++)
                {
                    labels.Add($"Boat {i+1}  ·  {owners[i]??"Unoccupied"}");
                    targets.Add((i,null));
                }
                var ocean=OceanRenderer.Active;
                if (ocean && local.Motor.View.position.y>ocean.Settings.waterLevel-11)
                    foreach (var npc in ocean.Traffic)
                    {
                        labels.Add("NPC  ·  "+npc.label);
                        targets.Add((npc.lane,npc.trip.ToString()));
                    }
                boats.choices=labels;
                boats.index=Mathf.Clamp(myId==0 && peers.TryGetValue(1,out var host) ? host.Seat/Seats : myCrew,0,labels.Count-1);
            }
            RefreshBoats();
            fleet.Add(boats);
            fleet.Add(new Button(RefreshBoats) { text="Refresh nearby boats" });
            void Breach(int kind)
            {
                if (boats.index<0 || boats.index>=targets.Count) return;
                var boatTarget=targets[boats.index];
                RequestDev("breach",kind,boatTarget.trip,boatTarget.id);
            }
            var attack=DevRow(fleet);
            attack.Add(new Button(()=>Breach(0)) { text="Megalodon breach" });
            attack.Add(new Button(()=>Breach(1)) { text="Kraken breach" });
            void Patrol(int kind)
            {
                if(boats.index<0 || boats.index>=targets.Count || targets[boats.index].trip!=null)return;
                RequestDev("patrol",kind,recipient:targets[boats.index].id);
            }
            var patrol=DevRow(fleet);
            void CanPatrol() => patrol.SetEnabled(boats.index>=0 && boats.index<targets.Count && targets[boats.index].trip==null);
            boats.RegisterValueChangedCallback(_=>CanPatrol());
            patrol.Add(new Button(()=>Patrol(0)) { text="Megalodon patrol" });
            patrol.Add(new Button(()=>Patrol(1)) { text="Kraken patrol" });
            CanPatrol();
            AdminTip(fleet,"Breaches leave hulls intact. Patrols hunt divers for 75 seconds at a player boat's location.");
        }

        void BuildSpawnPicker(VisualElement page,Func<int> selectedDiver)
        {
            var groups = new List<string>{"Hunters","Guardians","Fish","Colossi","Ocean events","Supplies","All spawns"};
            var category = new DropdownField("Category",groups,groups.Count-1);
            var filter = new TextField("Search") { maxLength=48 };
            filter.textEdition.placeholder="Name or species ID";
            var choice = new DropdownField("Selection");
            page.Add(category);
            page.Add(filter);
            page.Add(choice);
            var paging = DevRow(page);
            var actionsRow = DevRow(page);
            var entries = new List<(string title,string action,int index,string key)>();
            string[] actionsByGroup={"hunter","guardian","fish","colossus","event","supply"};
            entries.Add(("Siren · Mermaid","hunter",(int)Hunter.Siren,null));
            foreach(var h in LegendHunt.All) entries.Add((h.name,"guardian",(int)h.kind,null));
            foreach(Hunter hunter in Enum.GetValues(typeof(Hunter)))
            {
                if(hunter==Hunter.Siren)continue;
                string name=hunter switch {
                    Hunter.Mimic=>"Mimic · False Diver",Hunter.Blacktip=>"Blacktip Shark",
                    Hunter.Angler=>"Anglerfish",Hunter.Lure=>"Lure · Belljaw",_=>hunter.ToString()
                };
                entries.Add((name,"hunter",(int)hunter,null));
            }
            var catalog=ColossusCatalog.Load();
            if(catalog)foreach(var s in catalog.Journal)entries.Add((s.title,"colossus",0,s.id));
            foreach(var e in OceanEvents.Load().All)entries.Add((e.title,"event",0,e.id));
            foreach(var item in items.Values)
            {
                if(!item || !item.HasModel || (!item.IsFish && !item.Consumable))continue;
                string label=item.DisplayName.Replace('/','-');
                if(item.SpeciesNumber>0) label+=$"  ·  {item.SpeciesNumber}";
                entries.Add((label,item.IsFish?"fish":"supply",0,item.ItemId));
            }
            // Keep the dynamically loaded catalog easy to browse across new species and events.
            entries.Sort((a,b)=>{ int byName=StringComparer.OrdinalIgnoreCase.Compare(a.title,b.title); return byName!=0?byName:StringComparer.Ordinal.Compare(a.key,b.key); });
            var result = new List<int>();
            const int pageSize = 12;
            int offset = 0;
            var count = new Label();
            count.style.unityTextAlign=TextAnchor.MiddleCenter;
            count.style.width=128;
            var prev = new Button() { text="Previous" };
            var next = new Button() { text="Next" };
            paging.Add(prev);
            paging.Add(count);
            paging.Add(next);
            var trigger = new Button(()=>
            {
                if (choice.index<0 || offset+choice.index>=result.Count) return;
                var entry=entries[result[offset+choice.index]];
                RequestDev(entry.action,entry.index,entry.key,selectedDiver());
            }) { text="Spawn" };
            prev.clicked+=()=>{ offset-=pageSize; ShowPage(); };
            next.clicked+=()=>{ offset+=pageSize; ShowPage(); };
            actionsRow.Add(trigger);
            actionsRow.Add(new Button(()=>RequestDev("endHunt")) { text="Recall hunters" });

            void ShowPage()
            {
                offset=Mathf.Clamp(offset,0,Mathf.Max(0,result.Count-1));
                int end=Mathf.Min(offset+pageSize,result.Count);
                var labels=new List<string>();
                for (int i=offset;i<end;i++) labels.Add(entries[result[i]].title);
                bool any=labels.Count>0;
                if (!any) labels.Add("No matches");
                choice.choices=labels;
                choice.index=0;
                choice.SetEnabled(any);
                trigger.SetEnabled(any);
                count.text=any ? $"{offset+1}–{end} of {result.Count}" : "0 results";
                prev.SetEnabled(offset>0);
                next.SetEnabled(end<result.Count);
            }
            void Search()
            {
                result.Clear();
                string query=filter.value?.Trim()??"";
                int group=category.index;
                for(int i=0;i<entries.Count;i++)
                {
                    var entry=entries[i];
                    if((uint)group<actionsByGroup.Length && entry.action!=actionsByGroup[group])continue;
                    if(entry.title.Contains(query,StringComparison.OrdinalIgnoreCase) ||
                        entry.key?.Contains(query,StringComparison.OrdinalIgnoreCase)==true) result.Add(i);
                }
                offset=0;
                ShowPage();
            }
            filter.RegisterValueChangedCallback(_=>Search());
            category.RegisterValueChangedCallback(_=>{ filter.SetValueWithoutNotify(""); Search(); });
            Search();
        }
    }
}
