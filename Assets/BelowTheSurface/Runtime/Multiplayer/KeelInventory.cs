using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using BelowTheSurface.Multiplayer;
using Steamworks;
using UnityEngine;

// Opt in only with the published App ID for ArtSource/Fleet/keel_inventory.py.
// SteamDiveLobby owns initialization, callbacks and shutdown. This adapter never
// writes an expedition save, grants local currency or retries a paid operation.
internal static class KeelInventory
{
    static readonly uint PartnerAppId = 0;
    const int Mark=710000, Pack=710010, Chest=710020, Paint=711000, Spare=713000;
    const string Disabled="Steam purchases are disabled in this build.";
    static readonly int[] Counts={2,5,8,11,40,60,125};
    static readonly ulong[] Cents={400,1000,1500,2000,7000,10000,20000};
    static readonly string[] quotes=new string[Counts.Length];
    static readonly int[] copies=new int[1001]; // zero is the Steam currency
    static SteamItemDetails_t[] inventory=Array.Empty<SteamItemDetails_t>();
    static SteamInventoryResult_t pending=SteamInventoryResult_t.Invalid;
    static Callback<SteamInventoryResultReady_t> results;
    static Callback<SteamInventoryDefinitionUpdate_t> definitions;
    static Callback<MicroTxnAuthorizationResponse_t> authorization;
    static CallResult<SteamInventoryRequestPricesResult_t> prices;
    static CallResult<SteamInventoryStartPurchaseResult_t> purchase;
    enum Action { Idle, Sync, Checkout, Open, Recycle }
    static Action action;
    static ulong owner,order;
    static bool loaded,catalog,refresh;
    static int opening,reveal,returning,verify,expectedMarks,lastReward;
    static int identityFrame=-1;
    static bool identityMatches;
    static float deadline,checkCatalog,checkPrices,checkInventory;
    static string notice,priceNotice,afterSync;

    // The shipwright polls more slowly than the collection can be opened.
    // Check the current identity once per visible frame, including the gap
    // between account switches and the next Tick. Mutations always recheck.
    internal static bool Configured
    {
        get
        {
            if(owner==0)return false;
            int frame=Time.frameCount;
            if(identityFrame!=frame)
            {
                identityMatches=Matches(owner);
                identityFrame=frame;
            }
            return identityMatches;
        }
    }
    internal static bool Ready=>Configured && catalog && loaded;
    internal static bool Busy=>Configured && (action!=Action.Idle || refresh || verify>0);
    internal static int Revision {get;private set;}
    internal static int LastReward=>Configured?lastReward:0;
    internal static int Balance=>Ready?copies[0]:0;
    internal static bool Has(int id)=>Ready && id is >=1 and <=1000 && copies[id]>0;
    internal static bool CanRecycle(int id)=>Has(id) && !Busy && copies[id]>=2;
    internal static string Price(int pack)=>Ready && (uint)pack<quotes.Length && Time.realtimeSinceStartup<checkPrices
        ? quotes[pack]:null;
    internal static string Status=>!Configured
        ? (PartnerAppId is 0 or 480?Disabled:"Sign in to Steam with the matching game to use the store.")
        : notice??priceNotice??"Steam inventory connected.";

    static bool Matches(ulong id)
    {
        if(PartnerAppId is 0 or 480 || id==0)return false;
        var lobby=SteamDiveLobby.Active;
        return lobby && lobby.Ready && SteamUtils.GetAppID().m_AppId==PartnerAppId &&
            SteamUser.GetSteamID().m_SteamID==id;
    }

    internal static void Tick(ulong user)
    {
        if(!Matches(user)){Close();return;}
        float now=Time.realtimeSinceStartup;
        if(owner!=user)
        {
            Close();
            owner=user;
            results=Callback<SteamInventoryResultReady_t>.Create(Receive);
            definitions=Callback<SteamInventoryDefinitionUpdate_t>.Create(_=>InvalidateCatalog());
            authorization=Callback<MicroTxnAuthorizationResponse_t>.Create(Authorize);
            prices=CallResult<SteamInventoryRequestPricesResult_t>.Create(Priced);
            purchase=CallResult<SteamInventoryStartPurchaseResult_t>.Create(Started);
            notice="Checking the Steam item definitions…";
            SteamInventory.LoadItemDefinitions();
            Revision++;
        }
        identityFrame=Time.frameCount;
        identityMatches=true;
        if(action!=Action.Idle && now>deadline)
        {
            if(action==Action.Checkout)purchase.Cancel();
            Release();
            if(action==Action.Sync)FailedSync();
            else Recheck("Steam confirmation timed out. Check your inventory and purchase history.");
        }
        if(!catalog && now>=checkCatalog)
        {
            checkCatalog=now+10;
            if(!CompleteCatalog())
            {
                notice="The Steam inventory definitions are unavailable.";
                Revision++;
                return;
            }
            catalog=true;
            checkPrices=0;
            refresh=true;
            notice=null;
            Revision++;
        }
        if(!catalog || action!=Action.Idle)return;
        if(now>=checkPrices)
        {
            Array.Clear(quotes,0,quotes.Length);
            checkPrices=now+60;
            priceNotice="Checking Steam prices…";
            var call=SteamInventory.RequestPrices();
            if(call!=SteamAPICall_t.Invalid)prices.Set(call);
            else priceNotice="Steam prices are unavailable.";
            Revision++;
        }
        if(refresh || now>=checkInventory)
        {
            refresh=false;
            if(!SteamInventory.GetAllItems(out pending) || pending==SteamInventoryResult_t.Invalid)
            {
                Release();
                FailedSync();
                return;
            }
            Begin(Action.Sync,30);
        }
    }

    internal static void Close()
    {
        if(owner==0)return;
        owner=order=0;
        identityFrame=-1;
        identityMatches=false;
        results?.Dispose(); definitions?.Dispose(); authorization?.Dispose();
        prices?.Dispose(); purchase?.Dispose();
        Release();
        inventory=Array.Empty<SteamItemDetails_t>();
        Array.Clear(copies,0,copies.Length);
        Array.Clear(quotes,0,quotes.Length);
        loaded=catalog=refresh=false;
        action=Action.Idle;
        notice=priceNotice=afterSync=null;
        expectedMarks=verify=reveal=returning=lastReward=opening=0;
        checkCatalog=checkPrices=checkInventory=0;
        Revision++;
    }

    static void Release()
    {
        var handle=pending;
        pending=SteamInventoryResult_t.Invalid;
        if(handle!=SteamInventoryResult_t.Invalid && SteamDiveLobby.Active)SteamInventory.DestroyResult(handle);
    }
    static void Begin(Action next,float seconds)
    {
        action=next;
        deadline=Time.realtimeSinceStartup+seconds;
        if(next!=Action.Sync)lastReward=0;
        Revision++;
    }
    static void Recheck(string message,bool keepNotice=true)
    {
        action=Action.Idle;
        order=0;
        notice=message;
        afterSync=keepNotice?message:null;
        refresh=true;
        Revision++;
    }
    static void FailedSync()
    {
        loaded=false;
        action=Action.Idle;
        checkInventory=Time.realtimeSinceStartup+15;
        notice="Steam could not verify the inventory. Reconnecting…";
        Revision++;
    }

    static void InvalidateCatalog()
    {
        catalog=false;
        checkCatalog=0;
        Array.Clear(quotes,0,quotes.Length);
        prices.Cancel();
        Revision++;
    }
    static bool Property(int id,string key,string expected)
    {
        uint size=2048;
        return SteamInventory.GetItemDefinitionProperty(new SteamItemDef_t(id),key,out string value,ref size) &&
            value==expected;
    }
    static bool Definition(int id,string type)=>Property(id,"keel_schema","fleet-v1") && Property(id,"type",type);
    static bool CompleteCatalog()
    {
        // A partial publication must not leave a player buying unusable marks.
        uint count=0;
        if(!Definition(Mark,"item") || !SteamInventory.GetItemDefinitionIDs(null,ref count) ||
            count<2018 || count>1_000_000)return false;
        var defs=new SteamItemDef_t[count];
        if(!SteamInventory.GetItemDefinitionIDs(defs,ref count))return false;
        var ids=new HashSet<int>();
        foreach(var def in defs)ids.Add(def.m_SteamItemDef);
        if(!ids.Contains(Mark))return false;
        for(int i=0;i<Counts.Length;i++)if(!ids.Contains(Pack+i))return false;
        for(int i=1;i<=1000;i++)if(!ids.Contains(Paint+i) || !ids.Contains(Spare+i))return false;
        for(int i=0;i<10;i++)if(!ids.Contains(Chest+i) || !PoolMatches(i))return false;
        return true;
    }
    static bool PackMatches(int index)=>Definition(Pack+index,"bundle") &&
        Property(Pack+index,"bundle",$"{Mark}x{Counts[index]}") &&
        SteamInventory.GetItemPrice(new SteamItemDef_t(Pack+index),out var current,out _) &&
        current==Cents[index];

    static void Priced(SteamInventoryRequestPricesResult_t result,bool failed)
    {
        if(!catalog || !Matches(owner))return;
        Array.Clear(quotes,0,quotes.Length);
        priceNotice="Steam prices are unavailable.";
        if(!failed && result.m_result==EResult.k_EResultOK)
        {
            if(result.m_rgchCurrency!="USD")priceNotice="This build supports Steam checkout in USD only.";
            else
            {
                priceNotice=null;
                for(int i=0;i<quotes.Length;i++)
                    if(PackMatches(i))quotes[i]="USD $"+(Cents[i]/100m).ToString("F2",CultureInfo.InvariantCulture);
                    else priceNotice="Some pack prices could not be confirmed by Steam.";
            }
        }
        checkPrices=Time.realtimeSinceStartup+300;
        Revision++;
    }
    internal static bool Buy(int pack)
    {
        if(Busy || Price(pack)==null || !Matches(owner))return false;
        if(!SteamUtils.IsOverlayEnabled())return Decline("Enable the Steam overlay to check out.");
        if(!PackMatches(pack))
        {
            InvalidateCatalog();
            return Decline("Steam pricing changed. Review the new quote first.");
        }
        var call=SteamInventory.StartPurchase(new[]{new SteamItemDef_t(Pack+pack)},new uint[]{1},1);
        if(call==SteamAPICall_t.Invalid)return Decline("Steam checkout could not start.");
        purchase.Set(call);
        expectedMarks=Counts[pack];
        notice="Review the purchase in the Steam overlay.";
        Begin(Action.Checkout,180);
        return true;
    }
    static void Started(SteamInventoryStartPurchaseResult_t result,bool failed)
    {
        if(action!=Action.Checkout || !Matches(owner))return;
        if(failed || result.m_result!=EResult.k_EResultOK || result.m_ulOrderID==0)
            Recheck("Steam did not confirm checkout. Check your purchase history.");
        else order=result.m_ulOrderID;
    }
    static void Authorize(MicroTxnAuthorizationResponse_t result)
    {
        if(action!=Action.Checkout || order==0 || result.m_unAppID!=PartnerAppId ||
           result.m_ulOrderID!=order || !Matches(owner))return;
        if(result.m_bAuthorized==0)Recheck("Steam checkout cancelled.");
        else {notice="Waiting for delivery from Steam…";Revision++;}
    }

    static bool PoolMatches(int chest)
    {
        var drops=new StringBuilder();
        for(int i=0;i<100;i++)
        {
            if(i>0)drops.Append(';');
            drops.Append(Paint+100*chest+i+1).Append('x').Append(i<40?56:i<68?40:i<88?24:i<96?15:10);
        }
        return Definition(Chest+chest,"generator") && Property(Chest+chest,"exchange",Mark.ToString()) &&
            Property(Chest+chest,"bundle",drops.ToString());
    }
    internal static bool Open(int chest)
    {
        if((uint)chest>=10 || Balance<1 || Busy || !Matches(owner))return false;
        if(!PoolMatches(chest))return Decline("Steam could not verify this chest and its odds.");
        opening=chest;
        return Exchange(Chest+chest,Mark,1,Action.Open);
    }
    internal static bool Recycle(int id)
    {
        if(!CanRecycle(id) || !Matches(owner))return false;
        // A two-for-one exchange enforces the retained copy on Steam as well.
        if(!Definition(Spare+id,"bundle") || !Property(Spare+id,"exchange",$"{Paint+id}x2") ||
           !Property(Spare+id,"bundle",$"{Paint+id};{Mark}"))
            return Decline("Steam could not verify the spare exchange.");
        returning=id;
        return Exchange(Spare+id,Paint+id,2,Action.Recycle);
    }
    static bool Exchange(int output,int material,int count,Action next)
    {
        var ids=new List<SteamItemInstanceID_t>(2);
        var quantities=new List<uint>(2);
        foreach(var row in inventory)
        {
            if(row.m_iDefinition.m_SteamItemDef!=material || !Live(row))continue;
            int take=Math.Min(count,(int)row.m_unQuantity);
            ids.Add(row.m_itemId);
            quantities.Add((uint)take);
            count-=take;
            if(count==0)break;
        }
        if(count!=0)return false;
        if(!SteamInventory.ExchangeItems(out pending,new[]{new SteamItemDef_t(output)},new uint[]{1},1,
            ids.ToArray(),quantities.ToArray(),(uint)ids.Count) || pending==SteamInventoryResult_t.Invalid)
        {
            Release();
            Recheck("The exchange could not start. Checking Steam inventory…");
            return false;
        }
        notice="Waiting for Steam to complete the exchange…";
        Begin(next,30);
        return true;
    }
    static bool Decline(string message){notice=message;Revision++;return false;}

    static bool Live(SteamItemDetails_t row)=>row.m_unQuantity>0 && row.m_itemId!=SteamItemInstanceID_t.Invalid &&
        (row.m_unFlags & (int)ESteamItemFlags.k_ESteamItemRemoved)==0;
    static SteamItemDetails_t[] Items(SteamInventoryResultReady_t result)
    {
        uint count=0;
        if(result.m_result!=EResult.k_EResultOK || !SteamInventory.CheckResultSteamID(result.m_handle,new CSteamID(owner)) ||
            !SteamInventory.GetResultItems(result.m_handle,null,ref count) || count>65536)return null;
        var rows=new SteamItemDetails_t[count];
        return count==0 || SteamInventory.GetResultItems(result.m_handle,rows,ref count) && count==rows.Length?rows:null;
    }

    static void Receive(SteamInventoryResultReady_t result)
    {
        if(!Matches(owner) || result.m_handle==SteamInventoryResult_t.Invalid)return;
        if(result.m_handle!=pending)
        {
            // StartPurchase supplies no inventory handle. Only claim a successful
            // delivery of our currency. Leave other systems' handles alone.
            var delivery=Items(result);
            if(delivery==null || delivery.Length==0 ||
                !Array.TrueForAll(delivery,r=>Live(r) && r.m_iDefinition.m_SteamItemDef==Mark))return;
            SteamInventory.DestroyResult(result.m_handle);
            if(action==Action.Checkout)
            {
                verify=3;
                Recheck("Checking your new Steam balance…",false);
            }
            else refresh=true;
            return;
        }
        SteamItemDetails_t[] rows;
        try{rows=Items(result);}
        finally{Release();}
        if(action==Action.Sync)
        {
            if(rows==null){FailedSync();return;}
            var totals=new int[copies.Length];
            var found=new HashSet<SteamItemInstanceID_t>();
            foreach(var row in rows)
            {
                if(!Live(row))continue;
                int id=row.m_iDefinition.m_SteamItemDef;
                if(id!=Mark && (id<=Paint || id>Paint+1000))continue;
                int index=id==Mark?0:id-Paint;
                if(!found.Add(row.m_itemId) || totals[index]>int.MaxValue-row.m_unQuantity){FailedSync();return;}
                totals[index]+=row.m_unQuantity;
            }
            // GetAllItems may be cached. Allow time for an acknowledged grant
            // to appear, without ever resubmitting the purchase or exchange.
            // Currency callbacks have no order ID. A smaller delivery from
            // another purchase is insufficient evidence of the selected pack.
            bool unchanged=verify>0 && (reveal>0 ? totals[reveal]<=copies[reveal] :
                returning>0 ? totals[0]<=copies[0] || totals[returning]>=copies[returning] :
                (long)totals[0]-copies[0]<expectedMarks);
            if(unchanged && --verify>0)
            {
                loaded=false;
                action=Action.Idle;
                checkInventory=Time.realtimeSinceStartup+5;
                notice="Waiting for the updated Steam inventory…";
                Revision++;
                return;
            }
            inventory=rows;
            totals.CopyTo(copies,0);
            loaded=true;
            action=Action.Idle;
            checkInventory=Time.realtimeSinceStartup+300;
            notice=unchanged?"Steam delivery could not be verified. Check Steam before trying again.":afterSync;
            afterSync=null;
            if(!unchanged && reveal>0 && copies[reveal]>0)lastReward=reveal;
            expectedMarks=reveal=returning=verify=0;
            Revision++;
            return;
        }
        if(rows!=null && action==Action.Open)
        {
            foreach(var row in rows)
            {
                int id=row.m_iDefinition.m_SteamItemDef-Paint;
                if(Live(row) && id>opening*100 && id<=opening*100+100)
                {
                    reveal=id;
                    break;
                }
            }
        }
        if(rows!=null && (reveal>0 || action==Action.Recycle))verify=3;
        Recheck(rows!=null?"Checking your Steam inventory…":"Steam could not confirm the exchange.",rows==null);
    }
}
