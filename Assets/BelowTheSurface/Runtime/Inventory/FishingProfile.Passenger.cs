using System;

namespace BelowTheSurface.Inventory
{
    [Serializable] internal sealed class PassengerLog
    {
        public int revision,kind,level,angle,inspected,reunited;
        internal bool Riding=>kind is >=1 and <=4;
        internal static string Name(int k)=>k switch
        {
            1=>"Paprika ribbon",2=>"Peacock ribbon",3=>"Glass ribbon",4=>"Orchid ribbon",_=>"Empty mesh"
        };
        internal bool Find(int net,bool folded,int sample)
        {
            if(Riding || net<0 || sample<0 || sample>=840 || !folded && sample%7!=0)return false;
            level=net;
            int family=Math.Min(3,net);
            kind=1+(family+(sample/7%5==4?1:0))%4;
            angle=2+sample/35%9;
            revision++;
            return true;
        }
        internal bool Accept(int face,int choice)
        {
            if(!Riding || choice is <0 or >1 || face!=angle || angle is <2 or >10)return false;
            int bit=1<<(kind-1);
            inspected|=bit;
            if(choice==1)reunited|=bit;
            kind=0;revision++;
            return true;
        }
    }
    internal sealed partial class HarborLog
    {
        public PassengerLog passenger;
        internal PassengerLog Passenger=>passenger??=new();
    }
}
