#if UNITY_EDITOR
using UnityEngine;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using System.Linq;

public partial class HousingCheck
{
    void VerifySnow()
    {
        p.GuideRequest(FishingProfile.Lesson.Skip);
        var sea=OceanRenderer.Active;
        var env=FindAnyObjectByType<UnderwaterEnvironment>();
        sea.SetGale(false);
        sea.ClimateOverrides=84; // winter, clear air, ordinary sky
        env.SetHour(sea,11);
        var centre=b.World(new Vector3(48,0,-23));
        centre.y=sea.Settings.waterLevel;
        var eye=centre+new Vector3(1.7f,4.4f,-4.2f);
        Call(session,"HarborArt");
        void Position(Vector3 at)
        {
            cam.transform.position=at;
            cam.transform.LookAt(centre);
            Call(env,"LateUpdate");
            Call(sea,"LateUpdate");
        }
        Position(eye);
        Check(sea.HasSnowSurface && sea.Climate.winter>.95f,"winter initializes surface atlas");
        var wake=(IceWake)Get(sea,"iceWake");
        var atlas=wake.imprints;
        float start=sea.WaveTime;
        var props=(MaterialPropertyBlock)Get(sea,"properties");
        var renderer=sea.GetComponent<MeshRenderer>();
        void Stamp(float dt)
        {
            atlas.Bind(props,eye,start+dt);
            renderer.SetPropertyBlock(props);
        }
        Vector3 Wave(int index)
        {
            Vector3 spot=centre+Vector3.right*((index-2)*1.46f);
            spot.y=WaterHeightSampler.Sample(spot).height;
            return spot;
        }
        Frame("SnowRest",b.Local(eye),b.Local(centre),50);
        sea.TouchSnow(new object(),Wave(0)+Vector3.up,.6f,.44f);
        sea.TouchSnow(new object(),Wave(1)-Vector3.up*5,.6f,.83f);
        Stamp(0);
        Check(props.GetVector("_SnowArea").w==0,"dry and submerged bodies leave no surface marks");
        object swimmer=new();
        sea.TouchSnow(new object(),Wave(0),.22f,.14f);
        sea.TouchSnow(new object(),Wave(1),.34f,.19f);
        sea.TouchSnow(swimmer,Wave(2),.66f,.89f);
        sea.TouchSnow(new object(),Wave(3),.39f,.29f);
        sea.TouchSnow(new object(),Wave(4),.24f,.18f);
        Stamp(.09f);
        var tex=props.GetTexture("_SnowContacts") as Texture2D;
        Color At(Vector3 spot)
        {
            var area=props.GetVector("_SnowArea");
            return tex.GetPixelBilinear((spot.x-area.x)*area.z,(spot.z-area.y)*area.z);
        }
        Check(tex && tex.GetPixels().Any(c=>c.g>.15f),"pooled waterline ripple reaches the shader");
        Check(At(Wave(0)).r>.55f && At(Wave(0)+Vector3.forward*.43f).r<.08f &&
            At(Wave(2)+Vector3.forward*.43f).r>.72f,"small drops clear less snow than divers");
        for(int i=1;i<=9;i++)
        {
            float clock=start+.081f*i;
            if(atlas.Due(swimmer,clock,out int index))
                atlas.Touch(index,swimmer,new Vector2(centre.x,centre.z+.29f*i),.66f,clock);
        }
        Stamp(.77f);
        Frame("SnowTrack",b.Local(eye),b.Local(centre),50);
        Check(At(centre+Vector3.forward).r>.8f && At(centre+Vector3.forward*2.4f).r>.8f,
            "continuous short trail follows the swimmer");
        Stamp(2.05f);
        Frame("SnowHealing",b.Local(eye),b.Local(centre),50);
        Check(At(Wave(0)).r<.03f && At(centre).r<.64f,"smaller marks fill first");
        Stamp(6);
        Check(props.GetVector("_SnowArea").w==0,"surface recovers completely");
        Frame("SnowRecovered",b.Local(eye),b.Local(centre),50);
        byte[] Image(string label)=>System.IO.File.ReadAllBytes("House"+book.Tier+"Snow"+label+".png");
        var rest=Image("Rest");
        Check(!rest.SequenceEqual(Image("Track")) && rest.SequenceEqual(Image("Recovered")),
            "rendered trail changes the surface, then returns to the same pixels");
        // Actual presentation hooks, including a loose fish with its own mesh.
        var school=FindAnyObjectByType<FishSchool>();
        var catchSlot=new InventorySlot(species[0],1,new FishCatch(species[0],.59f,1));
        Call(school,"SpawnDrop",catchSlot,Wave(1),Quaternion.identity,school.transform);
        Position(eye);
        Move(b.Local(Wave(3))-Vector3.up*1.05f);
        Position(eye);
        Call(session,"Present",Get(session,"local"));
        Call(school,"LateUpdate");
        Stamp(.11f);
        Check(At(Wave(1)).r>.46f && At(Wave(3)).r>.66f,"real loose catches and avatar drive the snow field");
        Frame("SnowCatch",b.Local(eye),b.Local(centre),50);
        float wave=WaterHeightSampler.Sample(centre).height;
        Vector3 Surface(float depth)=>new(centre.x,wave-depth,centre.z);
        Position(Surface(.078f));
        Position(Surface(-.009f));
        Check(Shader.GetGlobalFloat("_BTS_Underwater")==1,"centimetre-scale bob does not flash the dry sky");
        var below=centre+new Vector3(-1.34f,-3.2f,-2.5f);
        Position(below);
        Frame("IceBelow",b.Local(below),b.Local(centre),68);
        Position(Surface(-.17f));
        Check(Shader.GetGlobalFloat("_BTS_Underwater")==0,"sky returns after surfacing");
        sea.ClimateOverrides=82;
        Position(below);
        Frame("SeaBelow",b.Local(below),b.Local(centre),68);
        Check(!sea.HasSnowSurface,"spring thaw releases the pooled atlas");
        var pier=b.World(new Vector3(7,0,-13));
        pier.y=sea.Settings.waterLevel-2.47f;
        Position(pier);
        Frame("PierBelow",b.Local(pier),new Vector3(.5f,b.Local(pier).y+.94f,-7.5f),74);
        var bank=b.World(new Vector3(9,-4.28f,-17.86f));
        Position(bank);
        Frame("ShoreBelow",b.Local(bank),new Vector3(8,-3.24f,-9.4f),74);
        var braces=b.World(new Vector3(-.36f,-3.49f,-15.6f));
        Position(braces);
        Frame("PierSeat",b.Local(braces),new Vector3(2.08f,-2.44f,-11.73f),76);
        using var crossing=new IceWake();
        var craft=new object();
        var settings=new MaterialPropertyBlock();
        void Track(float x,float z,float seconds,Vector2 forward)=>crossing.Track(0,craft,new Vector4(x,1.26f,z-3,z+3),seconds,forward,3);
        Track(0,0,120,Vector2.up);
        Track(0,8,121,Vector2.up);
        Track(0,8,122,Vector2.right);
        Track(6,8,123,Vector2.right);
        Track(-1,8,124,Vector2.right);
        Track(-200,8,124.1f,Vector2.right);
        crossing.Bind(settings,32);
        var marks=(Texture2D)settings.GetTexture("_IceCrossings");
        Check(marks.GetPixel(IceWake.Samples-6,0).b==-6 && marks.GetPixel(9,0).a==121 &&
            marks.GetPixel(3,IceWake.Seats).r==8 && marks.GetPixel(16,IceWake.Seats).a>123 &&
            marks.GetPixel(900,IceWake.Seats).g==0,"north and east travel, reversing and teleport rejection");
    }
}
#endif
