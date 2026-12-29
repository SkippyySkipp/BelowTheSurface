#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using BelowTheSurface.Player;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Multiplayer;
using Station = BelowTheSurface.Inventory.FishingProfile.Station;

// Real Play Mode objects in the isolated housing fixture. Never use a player's profile or Steam receipt.
public partial class HousingCheck
{
    IEnumerator CompassRun()
    {
        var life = motor.GetComponent<PlayerHealth>();
        life.ApplyNetworkState(57);
        p.SurfaceRecovery(.4f);
        p.SurfaceRecovery(.6f);
        Check(life.CurrentHealth==62,"five health in a second at home");
        motor.SetNetworkState(true,false,0);
        p.SurfaceRecovery(8);
        Check(life.CurrentHealth==62,"no recovery while swimming");
        motor.SetNetworkState(false,true,0);
        life.enabled=false;
        p.SurfaceRecovery(8);
        life.enabled=true;
        Check(life.CurrentHealth==62,"no recovery on disabled replica");
        p.SurfaceRecovery(30);
        Check(life.CurrentHealth==life.MaximumHealth,"recovery clamps to full");

        int filterWarnings=0;
        void DetectFilter(string message,string where,LogType kind)
        {
            if(message.Contains("Only custom filters can be played"))filterWarnings++;
        }
        Application.logMessageReceived+=DetectFilter;
        var mix=FindAnyObjectByType<DiveAudio>();
        // The silent batch runner has no display mixer. Exercise the same component explicitly.
        if (!mix) mix=new GameObject("Dive display").AddComponent<DiveAudio>();
        var sources=mix.GetComponentsInChildren<AudioSource>(true).Length;
        Check(Call(mix,"Loop","Compass_missing_clip")==null && mix.GetComponentsInChildren<AudioSource>(true).Length==sources,
            "missing wind never creates an empty channel");
        var sound=(AudioSource)Get(mix,"rigWind");
        for(int i=0;i<120 && sound && sound.clip.loadState==AudioDataLoadState.Loading;i++)yield return null;
        Check(sound && sound.clip && sound.clip.loadState==AudioDataLoadState.Loaded &&
            !sound.playOnAwake && !sound.isPlaying && sound.volume==0,"wind loaded, stopped until an audible mix");
        Check(mix.GetComponentsInChildren<AudioSource>(true).Count(a=>a.clip && a.clip.name=="KestrelWind")==1,
            "exactly one wind channel reused across frames");

        Application.logMessageReceived-=DetectFilter;
        Check(filterWarnings==0,"no playback attempted while creating an unconfigured source");
        var at=b.World(new Vector3(-300,-45,170));
        foreach(bool dedicated in new[]{true,false})
        {
            var wreck=Activator.CreateInstance(typeof(CoopSession).GetNestedType("HalcyonView",flags),flags,null,
                new object[]{at,session.transform,dedicated},null);
            var mail=(Transform)Get(wreck,"root");
            Physics.SyncTransforms();
            int count=0;
            try
            {
                foreach(Transform wing in mail)
                {
                    if(wing.name!="Wing")continue;
                    foreach(var box in wing.GetComponentsInChildren<BoxCollider>())
                    {
                        var mid=box.transform.TransformPoint(box.center);
                        var up=box.transform.up;
                        Check(box.transform.lossyScale==Vector3.one && Mathf.Sign(box.center.x)==Mathf.Sign(wing.localPosition.x)
                            && box.Raycast(new Ray(mid+up*2,-up),out _,3) && box.Raycast(new Ray(mid-up*2,up),out _,3),
                            $"both faces of wing {count} dedicated {dedicated}");
                        count++;
                    }
                }
                Check(count==12,"two wings of six boxes");
            }
            finally {Call(wreck,"Remove");}
        }

        var sea=OceanRenderer.Active;
        var bells=new LegendGrounds(sea,LegendHunt.ForTier(7));
        float depth=sea.Settings.waterLevel-bells.center.y;
        Check(depth>120 && depth<172 && bells.prizes.All(x=>x.y>Seafloor.Height(x)),
            $"drowned bells at {depth:F1} m, all relics above bed");
        int low=species.Max(s=>s.Price(.45f,4));
        Check(low>0 && low<=12,"regular Sunlit guide price "+low);
        var anchor=b.World(new Vector3(0,1.62f,-10));
        var sample=Instantiate(DiscoveryCatalog.Current.cache,anchor,b.Rotation);
        var cast=typeof(CoopSession).GetNestedType("Landmark",flags);
        var landmark=Activator.CreateInstance(cast,true);
        Set(landmark,"caches",new[]{sample});
        var rock=new Seafloor.Site{
            entry=DiscoveryCatalog.Current.entries.First(x=>x.id=="skiff"),
            position=motor.transform.position, rotation=Quaternion.identity,seed=DiveDisplay.SaveSlot,
            tier=1,depth=4,catchValue=sea.Biomes.At(4).catchValue,cell=new Vector3Int(-70,0,10)
        };
        foreach(float draw in new[]{.91f,.995f,.4f})
        {
            rock.loot=draw;
            Set(landmark,"site",rock);
            Call(landmark,"FitCaches",true);
            Check((int)Get(landmark,"grade")==rock.TreasureGrade && rock.CacheOffset(0).y<0,
                "burial and pooled clasp grade "+rock.TreasureGrade);
            sample.transform.position=anchor;
            Frame("Coffer"+rock.TreasureGrade,b.Local(anchor+b.Rotation*new Vector3(1.27f,1.23f,-1.89f)),
                b.Local(anchor+Vector3.up*.41f),38);
        }
        Destroy(sample);
        rock.loot=.995f;
        long cash=p.Balance;
        Check(p.SurveySite(rock,null,p)!=null && p.Balance-cash>=4*rock.catchValue,
            "rare chest pays once at the crown rate");
        cash=p.Balance;
        Check(p.SurveySite(rock,null,p)==null && p.Balance==cash,"duplicate survey rejected");
        var boat=p.Boat;
        Call(session,"SetWayfinder",boat,true);
        Call(session,"SetWayfinder",boat,true);
        var jack=boat.GetComponentsInChildren<Transform>().Where(t=>t.name=="WayfinderJack(Clone)").ToArray();
        Check(jack.Length==1 && jack[0].GetComponentsInChildren<Collider>().Length==0,
            "one cosmetic pennant without collisions");
        if(jack.Length>0)
        {
            var flag=jack[0];
            Frame("Wayfinder",b.Local(flag.position+boat.transform.rotation*new Vector3(2.94f,.85f,1.2f)),
                b.Local(flag.position+Vector3.up*.1f),40);
        }
        Call(session,"SetWayfinder",boat,false);
        Call(session,"LeavePier",Call(session,"CrewFor",0));
        Call(session,"SetSail",peer);
        Physics.SyncTransforms();
        yield return null;
        var point=p.StationPoint(Station.Gear);
        Move(b.Local(new Vector3(boat.transform.position.x,boat.transform.position.y,point.z)));
        motor.View.LookAt(point);
        Check(p.Near(Station.Gear),"beside the gear crate");
        p.SetAdminBalance(30000);
        Check(!p.CargoAction("buyFood",5) && !p.CargoAction("buyFood",6) && !p.CargoAction("buyFood",-1),
            "late bait, invalid tiers and negative slots rejected");
        for(int tier=0;tier<3;tier++)
        {
            long before=p.Balance;
            int cost=p.FoodPackCost;
            Check(p.CargoAction("foodPack",tier) && !p.CargoAction("foodPack",tier) &&
                bag.FoodCapacity==6+3*tier && p.Balance==before-cost,"one payment for satchel "+tier);
        }
        Check(!p.CargoAction("foodPack",3),"no fourth satchel");
        Check(ItemDefinition.FeedRadius(5)==2 && Mathf.Approximately(ItemDefinition.FeedDuration(5),1.8f),
            "advanced bait is bounded in time and space");
        for(int t=0;t<ItemDefinition.FoodTypes;t++)
            Check(ItemDefinition.Food(t).FoodTier==t && ItemDefinition.Food(t).Icon && ItemDefinition.Food(t).ItemId=="fish_food_"+t,
                "stable bait item "+t);
        p.GuideRequest(FishingProfile.Lesson.Skip);
        var hud=FindAnyObjectByType<FishingHUD>();
        hud.Show(true);
        var uiView=(VisualElement)Get(hud,"view");
        var section=hud.GetType().GetNestedType("Section",flags);
        Set(hud,"station",Station.Gear);
        Set(hud,"market",true);
        for (int i=0;i<8;i++) yield return null;
        BeginUI(FindObjectsByType<UIDocument>().First(d=>d.rootVisualElement.Contains(uiView) || uiView==d.rootVisualElement).rootVisualElement);
        foreach(var tab in new[]{"Food","Suits"})
        {
            Set(hud,"section",Enum.Parse(section,tab));
            Set(hud,"page",tab=="Food"?1:p.Catalog.suits.Length-1);
            Call(hud,"Refresh");
            for (int i=0;i<7;i++) yield return null;
            EndUI("Compass"+tab);
            Check((int)Get(hud,"page")== (tab=="Food"?1:p.Catalog.suits.Length-1),"browse "+tab);
        }
        Check(p.SuitIndex==0,"preview did not equip or purchase");
        p.EquipSuit(p.Catalog.suits[7].id);
        Check(p.CargoAction("buyFood",5),"expedition bait purchase");
        Check(bag.AddItem(ItemDefinition.Food(4),13)==2 && bag.FoodCount==12 &&
            !p.CargoAction("buyFood",0),"food limit enforced across tiers");
    }
}
#endif
