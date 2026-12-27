using System;
using System.Linq;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    // Built alongside each model. Positions in metres in the island's coordinate system.
    [Serializable] internal sealed class HousePlan
    {
        [Serializable] internal sealed class Volume
        {
            public float[] at, size;
            public float pitch;
            public Vector3 Centre=>Point(at);
            public Vector3 Size=>Point(size);
        }
        [Serializable] internal sealed class Room { public string name; public float[] at; }
        [Serializable] internal sealed class Tank
        {
            public string name;
            public float[] at,size;
            public int slots;
            public Vector3 Centre=>Point(at);
            public Vector3 Size=>Point(size);
            public Bounds Bounds=>new(Centre,Size);
            public float Fit=>Mathf.Min(Size.x,Size.y,Size.z)*.82f;
        }
        public int tier,price;
        public string name,asset;
        public float floor,back,width,upper,face;
        public float[] desk;
        public Volume[] blocks;
        public Room[] rooms;
        public Tank[] tanks;
        public Vector3 Desk=>Point(desk);
        public int Capacity=>tanks.Sum(t=>t.slots);
        public string Preview=>"Haven/"+asset+"View";
        public static Vector3 Point(float[] pos)=>new(pos[0],pos[1],pos[2]);
        static readonly Tank lagoon=new(){name="Lagoon",slots=6,at=new[]{0f,2.15f,5.38f},size=new[]{9.37f,3.22f,3.13f}};
        static Tank Annex(int side)=>new(){name=side<0?"West annex":"East annex",slots=6,
            at=new[]{side*4.91f,1.795f,.21f},size=new[]{2.31f,2.46f,5.4266f}};
        static HousePlan Starter(params Tank[] list)=>new(){name="Dock Lodge",asset="Gallery",tier=1,
            floor=.185f,width=7,back=7.6f,desk=new[]{-3.82f,1.125f,-4.04f},tanks=list};
        static readonly HousePlan basic=Starter(lagoon), expanded=Starter(lagoon,Annex(-1),Annex(1));
        static readonly HousePlan[] plans=new HousePlan[5];
        static readonly string[] names={null,null,"Pavilion","Manor","Estate"};
        public static HousePlan Get(int id,bool annex=false)
        {
            if(id<=1)return annex?expanded:basic;
            if(id>4)return null;
            if(plans[id]!=null)return plans[id];
            var file=Resources.Load<TextAsset>("Haven/"+names[id]+"Plan");
            if(!file)return null;
            try
            {
                var p=JsonUtility.FromJson<HousePlan>(file.text);
                if(p.tier!=id || p.asset!=names[id] || p.price<=0 || p.blocks==null || p.blocks.Length==0 || p.desk?.Length!=3 ||
                    p.tanks==null || p.tanks.Length<2 || p.tanks.Any(t=>t==null || t.slots<1 || t.at?.Length!=3 ||
                        t.size?.Length!=3 || t.Fit<=0) || p.Capacity<=(Get(id-1,true)?.Capacity??int.MaxValue))return null;
                return plans[id]=p;
            }
            catch(Exception e){Debug.LogWarning("House plan unavailable "+e.Message);return null;}
        }
    }
}
