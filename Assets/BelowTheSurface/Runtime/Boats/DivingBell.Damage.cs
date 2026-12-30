using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Boats
{
    [System.Serializable]
    internal sealed class PressureHull
    {
        // Zero loss is intact, including saves predating the habitat.
        public int[] loss = new int[4], stock = new int[4];
        public int stage, breach;
        public float depth;
        public bool Flooded => stage > 0;
        public void Normalize()
        {
            if (loss?.Length != 4) loss = new int[4];
            if (stock?.Length != 4) stock = new int[4];
            breach = Mathf.Clamp(breach,0,3);
            stage = Mathf.Clamp(stage,0,5);
            for (int i=0;i<4;i++)
            {
                loss[i]=Mathf.Clamp(loss[i],0,100);
                stock[i]=Mathf.Clamp(stock[i],0,99);
            }
        }
        public int Worst => Mathf.Max(Mathf.Max(loss[0],loss[1]),Mathf.Max(loss[2],loss[3]));
        public int Required(int window) => stage switch
        {
            1 => 2, 2 => 1, 3 => 3, 4 or 5 => -1, _ => loss[window] <= 49 ? 0 : 1
        };
        public string Job => stage switch
        {
            1 => "Fit replacement panel", 2 => "Seal window", 3 => "Repair compressor",
            4 => "Restore power", 5 => "Start pumps", _ => "Seal cracks"
        };
    }

    internal sealed partial class DivingBell
    {
        internal Transform PanelGlass(Transform body)
        {
            if (!model) return null;
            var proxy = Object.Instantiate(ports[0],body,false);
            proxy.name="Replacement glass";
            proxy.ResetLocalBounds();
            proxy.SetPropertyBlock(null);
            proxy.enabled=true;
            return proxy.transform;
        }
        internal bool Wreck;
        internal float Ingress;
        internal int Repairer, RepairWindow = -1;
        internal float Progress;
        internal bool Pumping, OccupiedSeal;
        static readonly int[] Port = {3,6,10,13};
        static readonly string[] Parts = {"Waterproof tape","Industrial sealant","Window panel","Mechanical kit"};
        internal static string SupplyName(int i) => Parts[i];

        internal Vector3 Window(BoatPrefab boat,int i)
        {
            float a = Port[i]*Mathf.PI/8;
            return Point(boat,new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*4.49f);
        }

        internal int RepairSite(BoatPrefab boat,BoatTestPlayer motor)
        {
            if (!boat.HasBell || Direction!=0) return -1;
            var hull=boat.Condition;
            if (hull.Flooded && !Out) return AtPanel(boat,motor) ? hull.breach : -1;
            if (Depth<Deployed) return -1;
            var p=Local(boat,motor.transform.position);
            if (hull.Flooded && p.sqrMagnitude<4.5f*4.5f) return -1;
            for(int i=0;i<4;i++)
            {
                if (hull.Flooded ? i!=hull.breach : hull.loss[i]<=0) continue;
                Vector3 d=Window(boat,i)-motor.StationEye;
                if (d.sqrMagnitude < 4 && Vector3.Dot(d.normalized,motor.View.forward)>.78f) return i;
            }
            return -1;
        }

        internal string ServiceHint(BoatPrefab boat,BoatTestPlayer motor)
        {
            var hull=boat.Condition;
            int i=RepairSite(boat,motor);
            if (Pumping && (i>=0 || Near(boat,motor.transform.position)))
                return OccupiedSeal ? "Clear airlock to repressurize" : $"Repressurizing   {1-Ingress:P0}";
            if (i<0) return null;
            if (Repairer!=0) return Repairer==motor.CabinSeat ? $"[Hold E] {hull.Job}   {Progress:P0}" : "Repair in progress";
            int part=hull.Required(i);
            if (part==2 && !motor.HasPanel)
                return hull.stock[2]>0 ? "Collect panel at deck controls" : "[Hold E] Emergency patch   ·   Slow";
            string supply=part<0 ? "" : hull.stock[part]>0 ? Parts[part] : "Emergency tools   ·   Slow";
            return $"Glass {i+1}   {100-hull.loss[i]}%   {supply}\n[Hold E] {hull.Job}";
        }

        internal void Resume(BoatPrefab boat)
        {
            var shell=boat.Condition;
            shell.Normalize();
            Wreck=shell.Flooded;
            Ingress=Wreck ? 1 : 0;
            if (!boat.HasBell || !Wreck || !float.IsFinite(shell.depth)) return;
            // Only restore a submerged wreck when the new spawn has clearance.
            // Otherwise the cradle can be serviced without trapping the anchor.
            float safe=Clearance(boat);
            if (safe<Deployed || shell.depth<Deployed) return;
            Depth=Target=Mathf.Min(shell.depth,safe);
            Lock=new CabinLock { outer=1,water=1 };
            if(BoatPrefab.AnchorsEnabled)boat.AnchorDown=1;
            else boat.Underway=false;
            Blocked=true;
        }

        internal bool Impact(BoatPrefab boat,int i)
        {
            if (!Ready || !boat.HasBell || i<0 || i>3) return false;
            var shell=boat.Condition;
            shell.loss[i]=Mathf.Min(100,shell.loss[i]+Mathf.Clamp(boat.impactDamage,1,100));
            if (shell.loss[i]>=100)
            {
                shell.stage=1;
                shell.depth=Depth;
                shell.breach=i;
                Wreck=Blocked=true;
                Lock=new CabinLock { outer=1,water=1 };
                Lights.under=false;
                System.Array.Clear(Lights.beam,0,4);
            }
            boat.SaveHold();
            return Wreck;
        }

        internal void Service(BoatPrefab boat,int id,int window,BoatTestPlayer worker,float seconds)
        {
            var shell=boat.Condition;
            if (Wreck)
            {
                Ingress=Mathf.MoveTowards(Ingress,Pumping ? 0 : 1,seconds/(Pumping ? 8 : 2.2f));
                if (Pumping && Ingress<=0 && !OccupiedSeal)
                {
                    Wreck=Pumping=false;
                    shell.stage=0;
                    shell.depth=0;
                    shell.loss[shell.breach]=0;
                    Lock=CabinLock.Standby;
                    boat.SaveHold();
                }
            }
            if (Pumping || id==0 || window<0 || !worker || worker.Carrying || worker.Carried ||
                (Wreck ? window!=shell.breach : shell.loss[window]<=0))
            {
                Progress=0;
                Repairer=0;
                RepairWindow=-1;
                return;
            }
            if (Repairer!=id || RepairWindow!=window) Progress=0;
            Repairer=id;
            RepairWindow=window;
            int part=shell.Required(window);
            bool supplied=part<0 || (part==2 ? worker.HasPanel : shell.stock[part]>0);
            if (part==2 && !supplied && shell.stock[2]>0 && Out)
            {
                Repairer=0;
                Progress=0;
                return;
            }
            float duration=Mathf.Max(1,boat.repairSeconds)*(supplied ? 1 : 3);
            Progress=Mathf.MoveTowards(Progress,1,seconds/duration);
            if (Progress<1) return;
            if (part==2 && worker.HasPanel) worker.HasPanel=false;
            else if (part>=0 && shell.stock[part]>0) shell.stock[part]--;
            if (!Wreck) shell.loss[window]=0;
            else if (shell.stage==5) Pumping=true;
            else
            {
                if (shell.stage==1) shell.loss[window]=48;
                shell.stage++;
            }
            Progress=0;
            Repairer=0;
            boat.SaveHold();
        }
    }
}
