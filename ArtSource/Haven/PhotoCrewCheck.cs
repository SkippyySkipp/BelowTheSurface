#if UNITY_EDITOR
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Player;
using UnityEngine;

public partial class HousingCheck
{
    // Run with the existing "Print" fixture, while the first photo is on the desk.
    void VerifyPhotoCrew(CoopSession.Berth card)
    {
        int original=DiveDisplay.SaveSlot;
        var first=(Transform)Get(session,"pictureStand");
        if(original>=0 || !first || FieldAlbum.Framed!=0)
        {Check(false,"photo regression requires the isolated world with plate zero");return;}
        string copy=PlayerPrefs.GetString(DiveDisplay.SlotKey(original)+".plates.0");
        int blank=-1100000000-UnityEngine.Random.Range(0,1000000);
        string path=DiveDisplay.SlotKey(blank)+".plates.";
        if(PlayerPrefs.HasKey(path+"framed") || PlayerPrefs.HasKey(path+"0"))
        {Check(false,"expected an unused QA plate");return;}
        void Refresh()=>Call(session,"DisplayPlate",card);
        bool Empty()=>Get(session,"pictureStand")==null && Get(session,"mountedPrint")==null;
        Refresh();
        Check(ReferenceEquals(Get(session,"pictureStand"),first),"unchanged desk reuses the same print");
        try
        {
            DiveDisplay.SaveSlot=blank;
            Refresh();
            Check(Empty() && !first.gameObject.activeSelf,"empty slot removes the prior world's photo");
            PlayerPrefs.SetString(path+"0","damaged!");
            FieldAlbum.Framed=0;
            Refresh();
            Check(Empty(),"damaged plate leaves the desk clear");
            // Restore the bytes without a write notification. A per-frame retry
            // would now mount them even though the cache key has not changed.
            PlayerPrefs.SetString(path+"0",copy);
            for(int frame=0;frame<120;frame++)Refresh();
            Check(Empty(),"a failed plate is tried once per desk and album revision");
            FieldAlbum.Framed=0;
            Refresh();
            Check(!Empty(),"selecting a repaired plate retries it");
            Call(session,"DisplayPlate",new CoopSession.Berth());
            Check(Empty() && Get(session,"printDesk")==null,"leaving shore releases the print and desk");
        }
        finally
        {
            DiveDisplay.SaveSlot=original;
            PlayerPrefs.DeleteKey(path+"0");
            PlayerPrefs.DeleteKey(path+"framed");
            PlayerPrefs.Save();
            Refresh();
        }
        Check(!Empty() && FieldAlbum.Framed==0,"the original album returns intact");
    }
}
#endif
