using System;
using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Player
{
    // Content IDs are stable across editions. Only three one-byte IDs are
    // persisted. A reading list grants no progress, gear or authority.
    internal sealed class Fieldbook
    {
        internal sealed class Section
        {
            internal string name,photo;
            internal int[] trip;
            internal readonly List<Entry> rows=new();
        }
        internal sealed class Entry
        {
            internal string title,detail,link;
            internal int id,section,page,destination;
        }
        const int Limit=180;
        internal const int Capacity=3, PerPage=4;
        internal readonly List<Section> sections=new();
        readonly Entry[] entries=new Entry[Limit+1];
        internal Entry Find(int id)=>id is >0 and <=Limit?entries[id]:null;
        internal static string Key(int slot)=>DiveDisplay.SlotKey(slot)+".fieldbook";
        internal static void Clear(int slot)=>PlayerPrefs.DeleteKey(Key(slot));
        static Fieldbook book;
        internal static Fieldbook Current=>book??=new Fieldbook(Resources.Load<TextAsset>("Haven/Fieldbook")?.text);
        internal readonly bool valid;
        static string Destination(int target)=>target switch
        {
            2=>"Museum",3=>"Galley",4=>"Orders",5=>"Restore",6=>"Pets",7=>"Locker",8=>"Loft",
            12=>"In tanks",14=>"Net",15=>"Studies",
            23=>"Dry dock",24=>"Tackle",25=>"Deck",26=>"Survey",27=>"Courses",28=>"Voyages",
            30=>"Petrel shelf",31=>"Offshore",32=>"Societies",33=>"HQ",34=>"Coves",35=>"Bottles",36=>"Atlas",37=>"Matchbox",
            50=>"Calls",51=>"Weather",52=>"Almanac",
            80=>"Dive buddies",81=>"Duties",82=>"Crew games",83=>"Routes",84=>"Camera",85=>"Rescue",
            86=>"Pelican",87=>"Signal room",88=>"Expansions",93=>"Predators",95=>"Nursery",_=>null
        };
        internal Fieldbook(string source)
        {
            if(string.IsNullOrWhiteSpace(source))return;
            Section area=null;
            foreach(string line in source.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries))
            {
                var cells=line.Split('|');
                if(line[0]=='#')
                {
                    if(cells.Length!=3 || cells[0].Length==1)return;
                    var route=cells[1].Split(',');
                    if(route.Length!=Capacity)return;
                    area=new Section{name=cells[0].Substring(1),photo=cells[2],trip=new int[Capacity]};
                    for(int i=0;i<Capacity;i++)
                        if(!int.TryParse(route[i],out area.trip[i]))return;
                    sections.Add(area);
                    continue;
                }
                if(area==null || cells.Length!=4 || !int.TryParse(cells[0],out int id) || id is <=0 or 61 or >Limit ||
                    entries[id]!=null || !int.TryParse(cells[1],out int target) || Destination(target)==null ||
                    string.IsNullOrWhiteSpace(cells[2]) || string.IsNullOrWhiteSpace(cells[3]))return;
                var entry=new Entry{id=id,title=cells[2],detail=cells[3],section=sections.Count-1,page=area.rows.Count/PerPage,
                    destination=target,link=Destination(target)};
                area.rows.Add(entry);
                entries[id]=entry;
            }
            for(int id=1;id<=Limit;id++)if(id!=61 && entries[id]==null)return;
            if(sections.Count!=18)return;
            foreach(var section in sections)
            {
                int test=0;
                foreach(int stop in section.trip)
                {
                    if(!CanAdd(test,stop))return;
                    test=Add(test,stop);
                }
                if(section.rows.Count==0)return;
            }
            valid=true;
        }

        internal static int Stop(int route,int index)=>index is >=0 and <Capacity?(route>>(8*index))&255:0;
        internal static int Index(int route,int id)
        {
            if(id>0)for(int i=0;i<Capacity;i++)if(Stop(route,i)==id)return i;
            return -1;
        }
        bool CanAdd(int route,int id)=>Find(id)!=null && Stop(route,Capacity-1)==0 && Index(route,id)<0;
        internal int Add(int route,int id)
        {
            if(CanAdd(route,id))
                for(int i=0;i<Capacity;i++)if(Stop(route,i)==0)return route|(id<<(8*i));
            return route;
        }
        internal int Without(int route,int id)
        {
            int result=0;
            for(int i=0;i<Capacity;i++)
            {
                int next=Stop(route,i);
                if(next!=id)result=Add(result,next);
            }
            return result;
        }
        internal int Read(int route)
        {
            if((uint)route>0xffffffu)return 0;
            int result=Without(route,0);
            return result==route?result:0;
        }
        internal int First(int route,int id)=>Index(route,id)<0?route:id|(Without(route,id)<<8);
        internal int Suggested(int section)
        {
            int route=0;
            foreach(int id in sections[section].trip)route=Add(route,id);
            return route;
        }
    }
}
