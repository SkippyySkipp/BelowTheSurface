#if UNITY_EDITOR
using UnityEngine;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;

public partial class HousingCheck
{
    void VerifyRafters()
    {
        p.GuideRequest(FishingProfile.Lesson.Skip);
        for(int tier=1;tier<=4;tier++)
        {
            book.house=tier;
            book.Arrange();
            Call(session,"BuildHome",b);
            Call(session,"HarborArt");
            var plan=book.Plan;
            var sea=OceanRenderer.Active;
            var island=(Transform)Get(((System.Collections.IDictionary)Get(session,"homesArt"))[b.id],"root");
            var bank=island.Find("Tide piles/Intertidal reef");
            Check(bank && !bank.GetComponent<Collider>() && bank.GetComponent<MeshRenderer>().sharedMaterial==Seafloor.BedMaterial
                && bank.GetComponent<MeshFilter>().sharedMesh.bounds.min.y<-4 &&
                bank.GetComponent<MeshFilter>().sharedMesh.bounds.max.y<-.85f,"seabed joins the shore without blocking swimmers at tier "+tier);
            float expected=b.coast.y+(tier switch { 4 => 19.76f, 3 => 16.7f, 2 => 12.51f, _ => 8f });
            Check(sea.BirdClearance(b.coast,sea.WaveTime)>expected,"flock clears visible roof at tier "+tier);
            float heading=b.heading;
            b.heading=127;
            sea.ClearLodges();
            sea.RegisterLodge(b);
            bool safe=true;
            foreach(float x in new[]{-plan.width,0,plan.width})
            foreach(float z in new[]{-8f,0f,plan.back})
                safe&=sea.BirdClearance(b.World(new Vector3(x,0,z)),sea.WaveTime,4)>expected;
            Check(safe,"diving birds clear both wings and the entry at tier "+tier);
            b.heading=heading;
            Call(session,"HarborArt");
            float eye=plan.floor+1.66f;
            Frame("Aisle",new Vector3(0,eye,-4.2f),new Vector3(0,eye+2,plan.face),73);
            float wing=tier switch { 4=>7.91f, 3=>6.48f, 2=>5.36f, _=>5f };
            Frame("Lanterns",new Vector3(-wing+3f,eye,plan.face-4.7f),new Vector3(-wing+.52f,eye+1.32f,plan.face-1.89f),68);
            if(tier>1)
            {
                float distance=tier==4?32.9f:tier==3?28.8f:25.6f;
                var aim=new Vector3(.232f,plan.floor+(tier==4?3.82f:2.63f),-5.84f);
                Frame("RafterCard",new Vector3(-7.26f,4.27f,-distance),aim,54,840,420);
                Frame("RafterFront",new Vector3(-4.46f,2.36f,-distance),aim,54,840,420);
                Frame("RafterPeak",new Vector3(1,eye+1.37f,6.61f),new Vector3(0,eye+6,-.37f),83);
            }
            if(tier!=4)continue;
            float raised=eye+plan.upper;
            Frame("West",new Vector3(9.3f,raised,13.2f),new Vector3(-1f,raised-.45f,0),74);
            Frame("Gallery",new Vector3(-9f,raised,5.1f),new Vector3(2f,raised+.3f,plan.face+1),70);
            Frame("Exterior",new Vector3(-24f,15f,-26f),new Vector3(0,7,6),62);
        }
    }
}
#endif
