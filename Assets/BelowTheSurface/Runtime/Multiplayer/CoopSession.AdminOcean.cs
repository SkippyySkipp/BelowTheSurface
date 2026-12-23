using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        enum WeatherOrder
        {
            GreenGale, ArcticSurge, Thunderstorm, CrimsonTempest, AbyssalEclipse,
            Calm, Fog, ClearFog, Spring, Summer, Autumn, Winter, BloodMoon, NormalMoon, Natural
        }
        static readonly string[] WeatherChoices = {
            "Green Gale", "Arctic Surge", "Thunderstorm", "Crimson Tempest", "Abyssal Eclipse",
            "Calm seas", "Dense fog", "Clear fog", "Spring", "Summer", "Autumn", "Winter · Snow & ice",
            "Blood Moon · Midnight", "End Blood Moon", "Restore natural cycles"
        };

        string ApplyWeather(int selection)
        {
            var ocean = OceanRenderer.Active;
            if (!ocean || (uint)selection >= WeatherChoices.Length) return "Choose an available forecast.";
            int flags = ocean.ClimateOverrides;
            var order = (WeatherOrder)selection;
            switch (order)
            {
                case WeatherOrder.Calm:
                    ocean.SetGale(false);
                    stormSelected = false;
                    break;
                case WeatherOrder.Fog:
                case WeatherOrder.ClearFog:
                    flags = (flags & ~24) | (order == WeatherOrder.Fog ? 8 : 16);
                    break;
                case WeatherOrder.Spring:
                case WeatherOrder.Summer:
                case WeatherOrder.Autumn:
                case WeatherOrder.Winter:
                    flags = (flags & ~7) | (selection - (int)WeatherOrder.Spring + 1);
                    break;
                case WeatherOrder.BloodMoon:
                    // Advance to the next midnight without resetting the voyage clock.
                    float hour = ocean.solarStart/24 + ocean.SolarSeconds/ocean.solarPeriod;
                    ocean.SolarOffset += Mathf.Repeat(-hour,1)*ocean.solarPeriod;
                    flags = (flags & ~96) | 32;
                    break;
                case WeatherOrder.NormalMoon:
                    flags = (flags & ~96) | 64;
                    break;
                case WeatherOrder.Natural:
                    ocean.SetGale(false);
                    stormSelected = false;
                    flags = 0;
                    break;
                default:
                    ocean.SetGale(true);
                    ocean.Front = (byte)selection;
                    stormSelected = true;
                    nextBolt = Time.time + 8;
                    break;
            }
            ocean.ClimateOverrides = (byte)flags;
            return order == WeatherOrder.Natural ? "Weather cycles restored" : WeatherChoices[selection] + " applied";
        }

        string GrantDiver(int recipient, int amount, bool levels)
        {
            if (!peers.TryGetValue(recipient, out var peer)) return "Player left. Reopen the panel.";
            var profile = peer.Diver.Profile;
            string reward;
            if (levels)
            {
                if (amount < 1 || amount > 9999 - profile.Level) return "Enter positive levels up to level 9,999.";
                profile.SetDevLevel(profile.Level + amount);
                reward = $"+{amount:N0} levels  ·  Lv {profile.Level}";
            }
            else
            {
                if (amount < 1 || amount > 1000000 || !profile.AdjustDevCash(amount))
                    return "Enter $1 to $1,000,000.";
                reward = $"+${amount:N0}";
            }
            Tell(recipient, "Admin gift  ·  " + reward);
            return $"Player #{recipient}  ·  {reward}";
        }

        string BreachBoat(int species, int target, string voyage)
        {
            var ocean = OceanRenderer.Active;
            if (!ocean || (uint)species > 1) return "Choose a Megalodon or Kraken.";
            var order = new BreachOrder { target = target, species = (byte)species, traffic = !string.IsNullOrEmpty(voyage) };
            if (order.traffic)
            {
                if (!int.TryParse(voyage,out order.trip)) return "Invalid voyage.";
            }
            else if (target < 0 || target > LastBoat || !CrewFor(target).boat) return "Choose an active boat.";
            if (!ocean.OrderBreach(order)) return "Boat busy or out of range. Refresh the list.";
            return LegendHunt.All[species].name + " approaching " + (order.traffic ? "passing ship" : $"boat {target+1}");
        }

        string PatrolBoat(int species, int boatIndex)
        {
            if ((uint)species>1 || boatIndex<0 || boatIndex>LastBoat || !CrewFor(boatIndex).boat)
                return "Choose a player boat.";
            var target=CrewFor(boatIndex).boat;
            return Visit(species, target.transform.position+target.transform.forward*10);
        }

        string Visit(int species, Vector3 center)
        {
            var sea=OceanRenderer.Active;
            if (!sea || !sea.HasFloor || (uint)species>=LegendHunt.All.Length) return "Guardian unavailable.";
            // Check a full circuit before replacing any active visitor. The normal pilot
            // continues to avoid terrain, spires and bells as it pursues a diver.
            var shape=GuardianPatrol.Shapes[species];
            float bed=DeepWater.Surface(center);
            for(int i=0;i<16;i++)
                bed=Mathf.Max(bed,Seafloor.Height(center+LegendGrounds.Radial(i*Mathf.PI/8)*(shape.radius+shape.span)));
            float bottom=bed+shape.below+1;
            float top=sea.Settings.waterLevel-shape.above;
            if(!float.IsFinite(bottom) || bottom>top)
                return species<2 ? "Too shallow for a patrol. Try a boat breach." : "Choose deeper water for this guardian.";
            center.y=Mathf.Clamp(center.y,bottom,top);
            SetVisitor((byte)(species+1),center);
            visitEnd=Time.time+75;
            return LegendHunt.All[species].name+" on patrol for 75 seconds";
        }

        string SpawnAt(int id, string command, int index, string key)
        {
            if (!peers.TryGetValue(id, out var peer)) return "Player left. Reopen the panel.";
            var d = peer.Diver;
            var ocean = OceanRenderer.Active;
            if (!ocean || !ocean.HasFloor || !school || d.Health.IsDead) return "Wait for the dive to be ready.";
            var eye = d.Motor.View;
            if (Boats.DivingBell.Sheltered(eye.position)) return "Choose a player outside the cabin.";
            switch (command)
            {
                case "dev.fish":
                    return school.Summon(Resolve(key), eye) ? "Fish spawned" : "Face open water or wait for a free fish slot.";
                case "dev.supply":
                    return school.PlaceSupply(Resolve(key),eye) ? "Supplies placed" : "Choose a clear area.";
                case "dev.hunter":
                    if ((uint)index > (int)Hunter.Lure) return "Unknown hunter.";
                    return CallHunter(id,d,(Hunter)index);
                case "dev.guardian":
                    return Visit(index,eye.position+Quaternion.Euler(0,eye.eulerAngles.y,0)*Vector3.forward*12);
                case "dev.event":
                case "dev.colossus":
                    if (tide.serial!=0 || !string.IsNullOrEmpty(migration.id)) return "An event or migration is already active.";
                    if (command=="dev.event")
                    {
                        if (!Diving(d)) return "Select a submerged diver for an event.";
                        var def = tides?.Find(key);
                        return def!=null && PlaceTide(def,d,Time.time,true) ? def.title + " started" : "Try open water near the seabed.";
                    }
                    if (!migrations) migrations=ColossusCatalog.Load();
                    var species = migrations ? migrations.Find(key) : null;
                    return species!=null && RouteMigration(species,eye,Time.time,true) ?
                        species.title + " approaching" : "No clear swimming route. Try deeper water.";
                default: return "Unknown spawn type.";
            }
        }

        bool forcedHunt;
        float waitingUntil;
        Vector3 waitingPoint;

        string CallHunter(int id, Diver d, Hunter kind)
        {
            if (dive.phase != Hunt.Away && dive.phase != Hunt.Retreat) return "A hunter is active. Recall it first.";
            if (kind == Hunter.Ray)
            {
                if (!Diving(d) || Protected(d) || d.Vitals.DepthMeters < 3 || !BeginAscent(id,d))
                    return "Choose a rising diver with 12 m of water below.";
                return "Ray released below diver";
            }
            var eye = d.Motor.View;
            var axis = Quaternion.Euler(0,eye.eulerAngles.y,0)*Vector3.forward;
            float sea = OceanRenderer.Active.Settings.waterLevel;
            float distance = kind==Hunter.Mimic ? 7.2f : 11;
            Vector3 spot = eye.position + axis*distance;
            spot.y = Mathf.Min(sea-1.55f,spot.y);
            spot = DeepWater.FreeWater(spot,PredatorReach(kind));
            spot.y = Mathf.Max(spot.y,Seafloor.Height(spot)+1.4f);
            if (spot.y>sea-.65f || (spot-eye.position).sqrMagnitude<16 ||
                (spot-eye.position).sqrMagnitude>22*22 || (Diving(d) && school.Obstructed(eye,spot-eye.position)))
                return "Face open water to spawn a hunter.";
            forcedHunt = true;
            waitingPoint = spot;
            waitingUntil = CanEngage(d) ? 0 : Time.time+25;
            dive.target=id;
            passedMeals.Clear();
            if (StormActor(kind))
            {
                dive.mimicId=id;
                foreach(var p in peers)if(p.Key!=id) { dive.mimicId=p.Key; break; }
                wounds=0;
                finishedMimic=true;
                dive.anglerHit=deepSong=atGlass=false;
                dive.hunter=kind;
                dive.shark=spot;
                dive.direction=(eye.position-spot).normalized;
                dive.phase=Hunt.Circle;
                phaseStart=Time.time;
                phaseUntil=Time.time+(kind==Hunter.Mimic?13:5.4f);
            }
            else if (SoundHunter(kind)) StartSoundHunter(id,d,kind,spot);
            else
            {
                flank=axis;
                turn=1;
                StartPredator(kind,eye,spot);
            }
            return waitingUntil>0 ? "Hunter nearby · Dive within 25 s to engage" : "Hunter released";
        }

        static bool CanEngage(Diver d) => Diving(d) && !Protected(d) && !SafeWater(d) && !d.Motor.Carried;

        // Show a summoned hunter off the bow while the target is on deck.
        // Begin the normal tell and attack timers only after they enter open water.
        bool StageHunter()
        {
            if (!peers.TryGetValue(dive.target,out var p) || p.Diver.Health.IsDead)
            { Retreat(-dive.direction); return true; }
            if (!CanEngage(p.Diver))
            {
                if (Time.time>=waitingUntil) Retreat(-dive.direction);
                else
                {
                    float age=Time.time+25-waitingUntil;
                    var drift=new Vector3(1.8f*Mathf.Sin(age*.52f),.22f*Mathf.Sin(age*1.65f),Mathf.Sin(age*.8f));
                    dive.shark=Vector3.MoveTowards(dive.shark,waitingPoint+drift,Time.deltaTime);
                    dive.direction=Vector3.RotateTowards(dive.direction,
                        (p.Diver.Motor.View.position-dive.shark).normalized,Time.deltaTime,0);
                }
                return true;
            }
            if (waitingUntil>0)
            {
                float wait = Mathf.Clamp(25-(waitingUntil-Time.time),0,25);
                phaseStart+=wait;
                phaseUntil+=wait;
                approachAt+=wait;
                nextSightCheck=Time.time+.25f;
                pursuitStart=heardPoint=p.Diver.Motor.View.position;
                waitingUntil=0;
            }
            return false;
        }
    }
}
