using System;
using UnityEngine;
using BelowTheSurface.Ocean;

namespace BelowTheSurface.Inventory
{
    [Serializable] internal sealed class Matchbook
    {
        internal static readonly string[] Objects={"Tooth","Lens","Bell"};
        internal static readonly int[] Orders={123,132,213,231,312,321};
        internal static readonly string[] Outings={
            "Study the hunter, take its portrait and ring the bell.",
            "Study a hunting pass, ring the bell and photograph the turn.",
            "Photograph the undisturbed hunter, identify its turn and ring.",
            "Photograph the first pass. Ring, then observe its response.",
            "Carry the bell quietly. Study the shark before its portrait.",
            "Carry the bell quietly. Shoot first, then identify the turn."
        };
        public int recipe,step,revision,completed,visits;
        public bool underway;
        internal int Item(int slot)=>Orders[recipe]/(slot==0?100:slot==1?10:1)%10;
        internal string List=>Objects[Item(0)-1]+"   ·   "+Objects[Item(1)-1]+"   ·   "+Objects[Item(2)-1];
        internal bool Shift(int index)
        {
            if(underway || index is <0 or >1)return false;
            int a=Item(0),b=Item(1),c=Item(2);
            recipe=Array.IndexOf(Orders,index==0?100*b+10*a+c:100*a+10*c+b);
            return true;
        }
        internal bool Carry=>Item(0)==3;
        internal bool Loaded=>Carry && step==1;
        internal int Task=>Loaded?4:Item(step-(Carry && step>=2?1:0));
        internal string Hint=>Task switch{1=>"Observe from the side",2=>"Photograph the blacktip",3=>Carry?"Lift the bell":"Ring the watch bell",_=>"Set the bell at the far flag"};
        internal bool Rang=>!Carry && step>=2 && Item(1)==3;
        internal static Vector3 Trial(TideVault v,float sea)
        {
            var p=v.origin+new Vector3(0,0,-10.74f);
            p.y=Mathf.Max(sea-3.23f,Seafloor.Height(p)+1.274f);
            return p;
        }
        internal Vector3 Swim(TideVault v,float sea,float time)
        {
            float a=time*.582f;
            return new Vector3(2.423f*Mathf.Cos(a),.261f*Mathf.Sin(2*a),1.248f*Mathf.Sin(a)*(Rang?-1:1));
        }
        internal Vector3 Tangent(float time)
        {
            float a=time*.582f;
            return new Vector3(-2.423f*Mathf.Sin(a),.522f*Mathf.Cos(2*a),1.248f*Mathf.Cos(a)*(Rang?-1:1)).normalized;
        }
        internal Vector3 Aim(TideVault v,float sea,float time)
        {
            var p=Trial(v,sea);
            var dest=p+(Task switch{4=>Vector3.right*4.37f,3=>Vector3.left*4.37f,_=>Swim(v,sea,time)});
            dest.y=Mathf.Clamp(Mathf.Max(dest.y,Seafloor.Height(dest)+.83f),sea-4.1f,sea-.62f);
            return dest;
        }
        internal bool Count(int task)
        {
            if(!underway || Task!=task)return false;
            if(++step==(Carry?4:3))
            {
                completed|=1<<recipe;
                if(visits<int.MaxValue)visits++;
                step=0;underway=false;
            }
            return true;
        }
    }

    internal sealed partial class HarborLog
    {
        public Matchbook matchbook;
        internal Matchbook Keepsakes=>matchbook??=new Matchbook();
    }
}
