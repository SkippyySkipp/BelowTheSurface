using System;
using System.Collections.Generic;
using System.Linq;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    // References only. Taking a fish back immediately frees its place in a study.
    [Serializable] internal sealed class NacreLog
    {
        public int revision,seals,target,layout;
        public int[] palette,profiles,spots;
        public string cloth;
        internal int[] Last(int set)=>set switch {0=>palette,1=>profiles,2=>spots,_=>null};
        internal static string Title(int set)=>set switch {0=>"First light",1=>"Fin shapes",2=>"Markings",_=>"Night shift"};
        internal static readonly string[][] Hints={
            new[]{"Indigo","Azure","Jade","Saffron","Coral"},
            new[]{"Fan tail","Sail","Spines","Wings","Streamers"},
            new[]{"Bars","Bands","Spots","Chevrons","Waves"}
        };
        internal static int Group(int set,ItemDefinition kind)
        {
            int index=kind.SpeciesNumber-1;
            if(index<0)return -1;
            if(set==0)
            {
                // Dark deep-water variants have luminous counter-colour lines
                // which can visually dominate the base pigment in a display.
                if(PelagicCatalog.Families[index/PelagicCatalog.Variants].Horror)return -1;
                float hue=PelagicBody.MainHue(index+1);
                return hue>.925f || hue<.062f?4:hue<.223f?3:hue<.502f?2:hue<.645f?1:0;
            }
            if(set==1)
            {
                var fin=PelagicCatalog.Families[index/PelagicCatalog.Variants];
                return fin.Has('R')?3:fin.Has('P')?2:fin.Has('S')?1:fin.Has('T')?4:fin.Has('F')?0:-1;
            }
            return (index%9) switch {0=>0,1=>1,2=>2,3=>3,8=>4,_=>-1};
        }
        // Legacy overflow remains retrievable in the collection, but does
        // not occupy an actual indoor aquarium until an opening is available.
        internal static bool Indoor(HarborLog h,Exhibit e)=>e!=null && !e.replica && !e.outdoors &&
            e.aquarium>0 && e.aquarium<=h.Plan.tanks.Length &&
            e.fish.exhibitId>0 && !string.IsNullOrEmpty(e.fish.specimenId) && !h.Lab.Nursing(e.fish.exhibitId);
        internal static bool Night(ItemDefinition kind)
        {
            int index=kind.SpeciesNumber-1;
            return index>=0 && (PelagicCatalog.Families[index/PelagicCatalog.Variants].Horror ||
                PelagicCatalog.Band(index)>=3 || PelagicBody.MainHue(index+1) is >=.605f and <.84f);
        }
        internal static bool ValidCloth(FishingProfile p,string code)
        {
            if(code==null || code.Length!=12 || code.Any(c=>c<'0'||c>'9'))return false;
            for(int i=0;i<3;i++)
            {
                int n=int.Parse(code.Substring(i*4,4));
                if(n<1 || n>PelagicCatalog.All.Count || p.Find(PelagicCatalog.All[n-1]) is not {caught:>0})return false;
            }
            return true;
        }
        internal bool Apply(FishingProfile p,Func<string,ItemDefinition> resolve,int set,int position,string data)
        {
            if(set is <0 or >4)return false;
            if(set==4)
            {
                if(position!=0 || (data!="" && !ValidCloth(p,data)) || cloth==data)return false;
                cloth=data;
            }
            else if(set==3)
            {
                if(position is <0 or >5 || position==layout)return false;
                layout=position;
            }
            else
            {
                if(position!=0 || data==null || data.Length>54)return false;
                var fields=data.Split(',');
                if(fields.Length!=5)return false;
                int[] chosen=new int[5];
                var book=p.Harbor;
                var ids=new HashSet<string>();
                for(int j=0;j<5;j++)
                {
                    if(!int.TryParse(fields[j],out int key) || key<=0)return false;
                    var e=book.tank.Find(x=>x.fish.exhibitId==key);
                    if(!Indoor(book,e) || !ids.Add(e.fish.specimenId) || resolve(e.species) is not ItemDefinition kind ||
                        Group(set,kind)!=j)return false;
                    chosen[j]=key;
                }
                if(set==0)palette=chosen;
                if(set==1)profiles=chosen;
                if(set==2)spots=chosen;
                seals|=1<<set;
                target=set;
            }
            revision++;
            return true;
        }
    }
    internal sealed partial class HarborLog
    {
        public NacreLog nacre;
        internal NacreLog Nacre=>nacre??=new();
    }
}
