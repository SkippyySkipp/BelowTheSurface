using System;
using System.Collections.Generic;
using BelowTheSurface.Ocean;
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
            foreach(var e in OceanEvents.Load().entries)entries.Add((e.title,"event",0,e.id));
            foreach(var item in items.Values)
            {
                if(!item || !item.HasModel || (!item.IsFish && !item.Consumable))continue;
                string label=item.DisplayName.Replace('/','-');
                if(item.SpeciesNumber>0) label+=$"  ·  {item.SpeciesNumber}";
                entries.Add((label,item.IsFish?"fish":"supply",0,item.ItemId));
            }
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
