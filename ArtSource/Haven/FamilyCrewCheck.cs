#if UNITY_EDITOR
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyFamilyCrew()
    {
        var run=new SilverRun{founder="test-fry",skin=4,markings=513,launched=8};
        Check(!FamilySheet.Unlocked(run,0) && !FamilySheet.Unlocked(run,-1) &&
            !FamilySheet.Unlocked(run,4) && !FamilySheet.Unlocked(null,3),"family pages start closed");
        run.Grow(10);
        run.notes=1;
        Check(FamilySheet.Unlocked(run,0) && !FamilySheet.Unlocked(run,1) &&
            !FamilySheet.Unlocked(run,3),"a first sighting opens a single profile");
        run.notes=7;
        Check(FamilySheet.Sightings(run)==1,"an unreturned generation cannot be previewed");
        run.Grow(12);run.notes=5;
        Check(FamilySheet.Unlocked(run,2) && !FamilySheet.Unlocked(run,1) &&
            !FamilySheet.Unlocked(run,3),"sightings can be recorded in any order");
        run.notes=7;
        var saved=JsonUtility.FromJson<SilverRun>(JsonUtility.ToJson(run));
        Check(FamilySheet.Unlocked(saved,3) && saved.markings==513 &&
            FamilySheet.LengthCm(0)==42 && FamilySheet.LengthCm(1)==50 && FamilySheet.LengthCm(2)==57,
            "old observation fields restore the comparison at the swimming models' scale");
        var art=new FamilySheet();
        var sample=new Color32[FamilySheet.SourceW*FamilySheet.SourceH];
        Check(art.Draw(sample,saved,13,0)==null,"an empty studio cannot replace a recorded drawing");
        for(int y=160;y<288;y++)for(int x=180;x<588;x++)
            sample[y*FamilySheet.SourceW+x]=new Color32(19,183,167,255);
        var plate=art.Draw(sample,saved,13,0);
        Check(plate?.Length==FamilySheet.W*FamilySheet.H && plate[280*FamilySheet.W+410].g>plate[280*FamilySheet.W+410].r,
            "the field plate carries the specimen pigment");
        var comparison=art.Draw(sample,saved,13,3);
        for(int i=0;i<3;i++)
        {
            var p=comparison[298*FamilySheet.W+212+i*364];
            Check(p.a==255 && p.g>p.r,"all three silhouettes are visible at comparison scale");
        }
        Check(JsonUtility.ToJson(saved)==JsonUtility.ToJson(run),"turning the pages leaves family history untouched");
    }
}
#endif
