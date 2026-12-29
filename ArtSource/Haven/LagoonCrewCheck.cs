#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Boats;

public partial class HousingCheck
{
    IEnumerator LagoonRun()
    {
        var z=book.Plan.floor;
        Move(new Vector3(0,z,-1.4f));
        p.SetAdminBalance(90000);
        var cash=p.Balance;
        void Order(int style,int tank,int rev)
        {
            Set(m,"orderAt",0f);
            Call(session,"HarborOrder",1,peer,new CoopInput{slot=124,specimen=style,aquarium=tank,revision=rev});
        }
        void Rebuild()
        {
            Call(session,"BuildHome",b);
            Call(session,"ShowPlots",true);
            Physics.SyncTransforms();
        }
        Order(1,0,0);Order(2,2,0);Order(-1,1,0);Order(31,1,0);
        Check(p.Balance==cash && book.reefRevision==0,"reject forged prices, tanks and unknown styles");
        p.SetAdminBalance(5);
        Order(1,1,0);
        Check(p.Balance==5 && book.reefOwned==0,"unaffordable reef stays in the shop");
        p.SetAdminBalance(90000);
        Order(1,1,0);Order(1,1,0);Order(2,1,0);
        cash-=HarborLog.ReefPrices[1];
        Check(book.ReefAt(1)==1 && book.reefRevision==1 && p.Balance==cash,"replayed order charges once, stale style blocked");
        var save=JsonUtility.FromJson(PlayerPrefs.GetString(Get(p,"saveKey").ToString()),Get(p,"data").GetType());
        var kept=(HarborLog)Get(save,"harbor");
        Check(kept.ReefAt(1)==1 && kept.reefRevision==1 && kept.UnlockedReef(1),"reef and receipt in saved voyage");
        Order(0,1,1);
        Check(book.ReefAt(1)==0 && book.UnlockedReef(1),"clearing the sandy bed keeps ownership");
        Order(1,1,book.reefRevision);
        Check(p.Balance==cash && book.ReefAt(1)==1,"install owned reef free");
        var big=Catch(0);big.length=5.4f;
        var small=Catch(1);small.length=1.2f;
        var middle=Catch(2);middle.length=1.21f;
        bag.ApplyNetworkSlots(new[]{new InventorySlot(species[0],1,big)},0);
        Act(2,0,1);
        Check(bag.FishCount==1 && book.tank.Count==0,"giant stays in hand at starter lodge");
        Call(p,"Record",species[0],big);
        book.kept.Add(new Exhibit(species[2].ItemId,middle));
        book.kept.Add(new Exhibit(species[1].ItemId,small));
        book.Arrange();
        Act(17,book.kept[0].fish.exhibitId,1);
        Check(book.tank.Count==0 && book.kept.Count==2,"oversized kept fish stays protected");
        Act(19);
        Check(book.tank.Count==1 && book.tank.Single().fish.length==1.2f && book.kept.Count==1,"bulk display skips giants in both lists and accepts exact limit");
        var legacy=JsonUtility.FromJson<HarborLog>(JsonUtility.ToJson(book));
        legacy.tank.Add(new Exhibit(species[0].ItemId,big){aquarium=1});
        legacy.Arrange();
        int id=legacy.tank.Last().fish.exhibitId;
        Check(legacy.tank.Last().aquarium==0 && legacy.Room(1)==5,"giant held off display without consuming a slot");
        legacy=JsonUtility.FromJson<HarborLog>(JsonUtility.ToJson(legacy));
        legacy.Arrange();
        Check(legacy.tank.Last().fish.exhibitId==id && legacy.tank.Last().fish.length==5.4f && legacy.tank.Last().aquarium==0,
            "legacy specimen survives migration and second load");
        for(int t=1;t<=4;t++)
        {
            legacy.house=t;legacy.Arrange();
            var max=new[]{0f,1.2f,2.3f,3.6f,5.4f}[t];
            var empty=new HarborLog{house=t};
            Check(empty.TankLimit(0)==max && empty.Fitting(1,max)==1 && empty.Fitting(0,max+.001f)==0 &&
                empty.Fitting(0,float.PositiveInfinity)==0 && empty.Fitting(0,float.NaN)==0 && empty.Fitting(-1,.8f)==0,
                "limits, malformed sizes and selected tank "+t);
        }
        Check(legacy.tank.Last().aquarium==1 && legacy.tank.Last().fish.exhibitId==id && legacy.Room(1)==15 &&
            legacy.Fitting(2,big.length)==0 && legacy.Fitting(1,big.length)==0,
            "upgraded panorama returns the giant and refuses to squeeze a second into fifteen spaces");
        var school=new HarborLog{house=4};
        for(int n=0;n<2;n++)school.tank.Add(new Exhibit(species[0].ItemId,big){aquarium=1});
        school.Arrange();
        Check(school.Room(1)==0 && school.Fitting(0,5.4f)==0 && school.Fitting(0,.55f)==2,"two trophy fish fill panorama, auto chooses west reef for small fish");
        // Empty the diver's hand before photographing the glass.
        bag.ApplyNetworkSlots(Array.Empty<InventorySlot>(),0);
        book.pet=1;
        Rebuild();
        var plot=((IDictionary)Get(session,"homesArt"))[1];
        var bed=(Transform)Get(Get(plot,"shelter"),"bed");
        var sand=b.Local(bed.position);
        Check(sand.x>5 && sand.y>1 && Mathf.Abs(sand.z+1.65f)<.9f,"crab cabinet off the central path");
        Frame("Window",new Vector3(2.09f,z+1.58f,-.13f),sand-Vector3.up*.253f,48);
        Frame("HermitCabinet",sand+new Vector3(-1.43f,.53f,.49f),sand-Vector3.up*.17f,49);
        Move(sand+new Vector3(-1.29f,-.902f,0));
        motor.View.LookAt(b.World(sand+Vector3.up*.095f));
        Check((int)Call(session,"HarborPoint",b,motor.transform.position)==-5,"cabinet can be used from aisle");
        Move(new Vector3(0,z,1.48f));
        for(int k=1;k<=4;k++)
        {
            Order(k,1,book.reefRevision);
            Check(book.ReefAt(1)==k && book.ForNetwork(false).ReefAt(1)==k,"host and visitor reef "+k);
            Rebuild();
            var reef=((Transform)Get(plot,"props")).GetComponentsInChildren<Transform>().Single(t=>
                t.name.StartsWith("Lagoon",StringComparison.Ordinal) && t.name.EndsWith("(Clone)",StringComparison.Ordinal));
            Check(reef.GetComponentsInChildren<MeshRenderer>().All(r=>{
                var mesh=r.GetComponent<MeshFilter>().sharedMesh;
                return mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal) &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent) &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord2);
            }) && !reef.GetComponentInChildren<Collider>(),"lit, tangent-mapped diorama without collision "+k);
            Frame("Reef"+k,new Vector3(-.97f,1.69f,1.24f),new Vector3(0,1.07f,4.49f),39);
            var swimmers=((Transform)Get(plot,"exhibits")).gameObject;
            swimmers.SetActive(false);
            Frame("ReefCard"+k,new Vector3(-.425f,1.485f,2.567f),new Vector3(0,1.012f,4.465f),48,480,384);
            swimmers.SetActive(true);
        }
        Call(session,"OpenChapter",1,1);
        Set(session,"collectionPage",6);
        Set(session,"noticeUntil",0f);
        Call(session,"FillLedger");
        var ledger=(VisualElement)Get(session,"ledger");
        BeginUI(ledger);
        for(int i=0;i<10;i++)yield return null;
        EndUI("DecorShop");
        Check(ledger.Query<Button>().ToList().Any(x=>x.text=="Place" && x.enabledSelf),"owned decor can be equipped in the ledger");
        Call(session,"CloseLedger");
        p.SetAdminBalance(190000);
        for(int tier=2;tier<=4;tier++)
        {
            Move(new Vector3(0,book.Plan.floor,-1.77f));
            Act(16,tier);
            Rebuild();
            var plan=book.Plan;
            Check(book.Tier==tier && book.ReefAt(1)==4,"reef carried to house "+tier);
            if(book.Tier!=tier)yield break;
            var money=p.Balance;
            Order(3,2,book.reefRevision);
            Check(book.ReefAt(1)==4 && book.ReefAt(2)==3 && p.Balance==money,"independent side tank uses the same unlock "+tier);
            Rebuild();
            var house=((IDictionary)Get(session,"homesArt"))[1];
            var at=b.Local(((Transform)Get(Get(house,"shelter"),"bed")).position);
            Frame("Window",at+new Vector3(-2.21f,.81f,-.83f),at-Vector3.up*.17f,53);
            var side=plan.tanks[1];
            var focus=side.Centre+new Vector3(-side.Size.x*.27f,-side.Size.y*.344f,0);
            Frame("SideReef",focus+new Vector3(-2.37f,.59f,.16f),focus,49);
        }
        book.tank.Clear();
        book.tank.AddRange(school.tank);
        book.Arrange();b.tankRevision++;
        Rebuild();
        var estate=((IDictionary)Get(session,"homesArt"))[1];
        var giants=(IList)Get(estate,"fish");
        var swim=typeof(CoopSession).GetMethod("SwimTank",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
        var panorama=book.Plan.tanks[0];
        bool apart=giants.Count==2;
        for(int i=0;i<96 && apart;i++)
        {
            swim.Invoke(null,new object[]{estate,i*.5f});
            Vector3 Point(int j)=>((Transform)Get(giants[j],"Item1")).localPosition;
            apart&=Mathf.Abs(Point(0).y-Point(1).y)>2.1f && panorama.Bounds.Contains(Point(0)) &&
                panorama.Bounds.Contains(Point(1)) && (float)Get(giants[0],"Item3")==5.4f;
        }
        Check(apart,"two full-scale trophy fish keep separate courses for 48 seconds");
        Frame("PanoramaPair",panorama.Centre-new Vector3(0,-.14f,10.94f),panorama.Centre,53);
        var hull=p.Boat;
        var tform=hull.transform;
        for(int tier=1;tier<=BoatPrefab.HullCount;tier++)
        {
            if(tier>1)Check(hull.TryUpgradeHull(tier),"refit for clear winch "+tier);
            Call(session,"SizePier",b,hull);
            Call(session,"HarborArt");
            Physics.SyncTransforms();
            Call(BelowTheSurface.Ocean.OceanRenderer.Active,"ApplySettings");
            Call(session,"CountHands",hull,2,null,0f);
            var dial=(Transform)Get(session,"tallyBase");
            var stand=(Transform)Get(session,"tallyMount");
            Check(dial.parent==tform && Vector3.Distance(dial.position,hull.Bow(false))>2.7f &&
                Vector3.Distance(dial.position,hull.Bow(true))>1.35f && !stand.GetComponentInChildren<Collider>() &&
                Vector3.Distance(stand.localPosition+Vector3.up*.592f,dial.localPosition)<.001f,"counter stays on its bracket away from both winches "+tier);
            if(tier>3 && tier!=9 && tier!=17)continue;
            Frame("Winch"+tier,b.Local(tform.TransformPoint(new Vector3(0,1.61f,.65f))),b.Local(hull.Bow(false)),65);
            var view=dial.localPosition+new Vector3(1.17f,.85f,tier>2?-.035f:.35f);
            Frame("Counter"+tier,b.Local(tform.TransformPoint(view)),b.Local(dial.position),58);
        }
    }
}
#endif
