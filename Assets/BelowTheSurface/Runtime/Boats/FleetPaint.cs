using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using BelowTheSurface.Multiplayer;
using UnityEngine;

// Local earned marks and Steam Inventory have disjoint ledgers. World saves and
// visitors may display a design ID, but they can never add one to a collection.
internal static class FleetPaint
{
    internal const int Count=1000, PerCase=100, TotalWeight=4000;
    internal static readonly string[] Cases={"Salt & Brass","Reef Runner","Signal Red","Night Watch","Drift Ice",
        "Kingfisher","Sunken Jade","Blood Moon","Ghost Light","Solar Flare"};
    static readonly string[] Pattern={"Bootstripe","Waterline","Sounding","Swell","Pennant","Regatta","Rigging","Tideway","Portholes","Telltale",
        "Hawser","Rivets","Fishscale","Tidal Lace","Kelp Forest","Diamond Cut","Netmaker","Bathymetry","Undertow","Coral Bloom",
        "Star Compass","Jellyfish","Frost Veins","Liquid Gold","Aurora"};
    static readonly string[] Seal={"Rose","Ray","Beacon","Nautilus"};
    static readonly string[] Schemes={
        "25334B E7D8BA F0B961","146666 D0DF9D F3B664","9B3529 EAD8AD DEDBC9","2D2B4B 746BD2 E8AC6F","CFDBD9 326585 D19B4F",
        "15507A 38BABB EF8A40","204846 5DB190 F2CE83","392337 D04454 FFA774","1B3D50 5EDBC8 E6E7FF","77352B E7812E FFE399"};
    internal static readonly string[] Grades={"Deck","Coastal","Deep","Abyssal","Legendary"};
    internal static readonly int[] Marks={2,5,8,11,40,60,125}, Dollars={4,10,15,20,70,100,200};
    static readonly int[] Weights={56,40,24,15,10};
    static readonly int[] Limits={40,68,88,96,100};
    static readonly Color[,] Inks=ReadInks();
    static Color[,] ReadInks()
    {
        var table=new Color[10,3];
        for(int i=0;i<10;i++)
        {
            var hex=Schemes[i].Split(' ');
            for(int k=0;k<3;k++)if(!ColorUtility.TryParseHtmlString("#"+hex[k],out table[i,k]))
                throw new FormatException(hex[k]);
        }
        return table;
    }
    internal static bool Valid(int id)=>id>=1 && id<=Count;
    internal static int Chest(int id)=>(id-1)/PerCase;
    internal static int Plate(int id)=>(id-1)%PerCase;
    internal static int Grade(int id)
    {
        int pos=Plate(id);
        for(int i=0;i<Limits.Length;i++)if(pos<Limits[i])return i;
        return 0;
    }
    internal static string Label(int id)=>Valid(id)?Pattern[Plate(id)/4]+"  ·  "+Seal[Plate(id)%4]:"Shipyard finish";
    internal static string Odds(int id)=>(Weights[Grade(id)]*100m/TotalWeight).ToString("0.###",CultureInfo.InvariantCulture)+"%";
    internal static Color Ink(int id,int k)=>Inks[Chest(id),k];
    internal static int Draw(int chest,int ticket)
    {
        if((uint)chest>=10 || (uint)ticket>=TotalWeight)return 0;
        int start=0;
        for(int i=0;i<Weights.Length;i++)
        {
            int run=(Limits[i]-start)*Weights[i];
            if(ticket<run)return chest*PerCase+start+ticket/Weights[i]+1;
            ticket-=run;
            start=Limits[i];
        }
        return 0;
    }
    [Serializable] internal sealed class Record
    {
        public int version=1,marks=1,selected,opens;
        public string owner,receipt="One welcome Keelmark. Open your first case at the Shipwright.";
        public List<int> designs=new();
        public List<string> jobs=new();
        public List<int> high=new();
        public bool Sane(string key)
        {
            if(version!=1 || owner!=key || marks<0 || opens<0 || selected<0 || selected>Count ||
                jobs==null || high==null || jobs.Count!=high.Count || designs==null ||
                designs.Count>Count || designs.Exists(i=>!Valid(i)) || new HashSet<int>(designs).Count!=designs.Count ||
                new HashSet<string>(jobs).Count!=jobs.Count || string.IsNullOrEmpty(receipt) || receipt.Length>256)return false;
            return true;
        }
        // A monotonic high water mark per world and activity also records misses.
        public bool Award(string source,string key,int chance,int amount,int ticket)
        {
            if(string.IsNullOrEmpty(key) || string.IsNullOrEmpty(source) || key.Length+source.Length>150 ||
                chance<1 || chance>100 || amount!=1 || (uint)ticket>=100 || marks==int.MaxValue)return false;
            int last=key.LastIndexOf('.');
            if(last<=0 || !int.TryParse(key.Substring(last+1),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out var ordinal) || ordinal<0)return false;
            var job=key.Substring(0,last);
            int index=jobs.IndexOf(job);
            if(index<0){jobs.Add(job);high.Add(ordinal);}
            else if(high[index]<ordinal)high[index]=ordinal;
            else return false;
            if(ticket<chance)
            {
                marks+=amount;
                receipt=source+"  ·  +1 Keelmark";
            }
            return true;
        }
        public int Open(int chest,int ticket,out bool spare)
        {
            spare=false;
            int id=Draw(chest,ticket);
            if(id==0 || marks<1 || opens==int.MaxValue)return 0;
            opens++;
            spare=designs.Contains(id);
            if(!spare){marks--;designs.Add(id);}
            receipt=Cases[chest]+"  ·  "+Label(id)+(spare?"  ·  Duplicate. Mark returned.":"  ·  Unlocked");
            return id;
        }
    }

    static Record book;
    static string file;
    static ulong bound;
    static bool loaded,recoveredBackup;
    static readonly System.Random rolls=new();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        loaded=recoveredBackup=false;bound=0;file=null;book=null;Notice=null;Revision=0;Collected=0;
    }
    internal static ulong Account=>SteamDiveLobby.Active?((IHarborPass)SteamDiveLobby.Active).Observer:0;
    internal static int Revision {get;private set;}
    internal static string Notice {get;private set;}
    internal static int Collected {get;private set;}
    internal static int TakeNotification(){int n=Collected;Collected=0;return n;}
    internal static int Balance=>book?.marks??0;
    internal static string Receipt=>Notice??book?.receipt??"Collection unavailable";
    internal static bool Available=>book!=null;
    internal static bool Own(int id)=>Valid(id) && (book?.designs.Contains(id)==true || KeelInventory.Has(id));
    internal static int Equipped=>book!=null && Own(book.selected)?book.selected:0;
    internal static int InCase(int chest)
    {
        int n=0;
        for(int i=1;i<=PerCase;i++)if(Own(chest*PerCase+i))n++;
        return n;
    }
    internal static void Refresh()
    {
        ulong account=Account;
        if(loaded && bound==account)return;
        string owner=account==0?"local":account.ToString(CultureInfo.InvariantCulture);
        Load(owner,Path.Combine(Application.persistentDataPath,"Keelmarks",owner+".json"));
        bound=account;loaded=true;
    }
    internal static void Load(string owner,string path)
    {
        Notice=null;file=path;book=null;recoveredBackup=false;Collected=0;Revision++;
        try
        {
            if(!File.Exists(path) && !File.Exists(path+".bak")){book=new Record{owner=owner};return;}
            foreach(string candidate in new[]{path,path+".bak"})
            {
                if(!File.Exists(candidate))continue;
                try
                {
                    var data=JsonUtility.FromJson<Record>(File.ReadAllText(candidate));
                    if(data==null || !data.Sane(owner))continue;
                    book=data;
                    recoveredBackup=candidate!=path;
                    if(recoveredBackup)Notice="Previous collection recovered.";
                    return;
                }
                catch(Exception){ }
            }
        }
        catch(Exception){ }
        Notice="Cannot read this collection. Existing files left intact.";
    }
    internal static bool Save(Record next)
    {
        if(next==null || book==null || !next.Sane(book.owner))return false;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var json=JsonUtility.ToJson(next);
            File.WriteAllText(file+".tmp",json);
            // After recovery the primary is damaged. Keep the valid backup
            // through the first successful replacement, including any retries.
            if(File.Exists(file))File.Replace(file+".tmp",file,recoveredBackup?null:file+".bak");
            else File.Move(file+".tmp",file);
            recoveredBackup=false;book=next;Notice=null;Revision++;return true;
        }
        catch(Exception)
        {
            Notice="Collection could not be saved. No marks spent.";Revision++;return false;
        }
    }
    static Record Copy()=>JsonUtility.FromJson<Record>(JsonUtility.ToJson(book));
    public static void Earn(string source,string uniqueKey,int chancePercent,int amount)
    {
        try
        {
            Refresh();
            if(book==null)return;
            var next=Copy();
            if(next.Award(source,uniqueKey,chancePercent,amount,rolls.Next(100)))
            {
                bool success=next.marks>Balance;
                if(Save(next) && success)Collected++;
            }
        }
        catch(Exception){Notice="Unable to record a Keelmark attempt.";Revision++;}
    }
    internal static int Open(int chest,out bool spare)
    {
        spare=false;Refresh();
        if(book==null || (uint)chest>=10 || Balance<1 || InCase(chest)==PerCase)return 0;
        var next=Copy();
        int id=next.Open(chest,rolls.Next(TotalWeight),out spare);
        // An earned draw matching a Steam finish cannot mint a paid item.
        if(id>0 && !spare && KeelInventory.Has(id))
        {
            next.designs.Remove(id);next.marks++;spare=true;
            next.receipt=Cases[chest]+"  ·  "+Label(id)+"  ·  Duplicate. Mark returned.";
        }
        return id>0 && Save(next)?id:0;
    }
    internal static bool Equip(int id)
    {
        Refresh();
        if(book==null || (id!=0 && !Own(id)))return false;
        var next=Copy();next.selected=id;
        return Save(next);
    }
}
