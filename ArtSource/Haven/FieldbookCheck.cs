#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UIElements;

public partial class HousingCheck
{
    IEnumerator FieldbookTrial(VisualElement panel)
    {
        var book=Fieldbook.Current;
        Check(book.valid && !new Fieldbook("#incomplete").valid && book.Find(61)==null &&
            book.Find(0)==null && book.Find(181)==null,"guide has all active subjects only");
        if(!book.valid)yield break;
        int slot=DiveDisplay.SaveSlot;
        if(slot>-1000000)throw new System.InvalidOperationException("Guide exercise requires an isolated voyage.");
        string key=Fieldbook.Key(slot);
        var seen=new HashSet<int>();
        var tabs=new HashSet<int>();
        Call(session,"OpenFieldbook");
        var guide=panel.Q("fieldbook");
        for(int i=0;i<6;i++)yield return null;
        Check((bool)Get(session,"readingBook") && guide.resolvedStyle.display==DisplayStyle.Flex &&
            guide.worldBound.xMin>=0 && guide.worldBound.xMax<=panel.worldBound.xMax+.1f,"open the field guide within the safe frame");
        if(!(bool)Get(session,"readingBook"))yield break;
        EndUI("FieldGuide");
        Call(session,"FieldDestination",61);
        Check((bool)Get(session,"readingBook"),"invalid link stays in the book");
        int sample=book.Suggested(0),alt=book.First(sample,38);
        Check(Fieldbook.Stop(alt,0)==38 && Fieldbook.Stop(alt,1)==1 && Fieldbook.Stop(alt,2)==5 &&
            book.Add(alt,90)==alt && book.Add(0,61)==0 && book.Read(-1)==0 && book.Read(0x0101)==0 &&
            book.Read(0x010001)==0 && book.Read(0x01013D)==0 && book.Read(0x1000001)==0,"reorder, bound, sanitise itinerary");
        Call(session,"FieldChange",alt,"find-38");
        Call(session,"FillLedger");
        Check(PlayerPrefs.GetInt(key)==alt && (bool)Get(session,"readingBook"),"route and open leaf survive a harbor refresh");
        Call(session,"BackFromBook");
        Set(session,"fieldSlot",null);
        Set(session,"fieldRoute",0);
        Call(session,"OpenFieldbook");
        Check((int)Get(session,"fieldRoute")==alt && (int)Get(session,"fieldLeaf")==0,"reload all three stops for this voyage");
        Call(session,"FieldChange",book.Without(alt,1),"find-38");
        Check(Fieldbook.Stop(PlayerPrefs.GetInt(key),1)==5 && Fieldbook.Stop(PlayerPrefs.GetInt(key),2)==0,"removing a stop closes the gap");
        int plan=book.Add(book.Without(alt,1),178);
        Call(session,"FieldChange",plan,"find-178");
        Call(session,"FieldLocate",178);
        for(int i=0;i<4;i++)yield return null;
        Check((int)Get(session,"fieldSection")==17 && (int)Get(session,"fieldLeaf")==1 &&
            guide.Q<Button>("visit-178")!=null && !guide.Q<Button>("pin-178").enabledSelf,"find a later stop across the book");
        EndUI("FieldRoute");
        for(int section=0;section<book.sections.Count;section++)
        {
            var area=book.sections[section];
            int proposed=book.Suggested(section);
            Check(Fieldbook.Stop(proposed,2)!=0 && book.Read(proposed)==proposed && Resources.Load<Texture2D>("Haven/"+area.photo),
                "guide photograph and itinerary "+area.name);
            for(int first=0;first<area.rows.Count;first+=Fieldbook.PerPage)
            {
                Call(session,"FieldTurn",section,first/Fieldbook.PerPage,"topic-"+section);
                yield return null;yield return null;
                for(int i=first;i<Mathf.Min(first+Fieldbook.PerPage,area.rows.Count);i++)
                {
                    var entry=area.rows[i];
                    var copy=guide.Q<Label>("tip-"+entry.id);
                    var visit=guide.Q<Button>("visit-"+entry.id);
                    var add=guide.Q<Button>("pin-"+entry.id);
                    Check(copy!=null && visit!=null && add!=null && visit.worldBound.width>0 && !copy.text.Contains("{") &&
                        copy.worldBound.yMax<=copy.parent.worldBound.yMax+.5f && visit.worldBound.xMax<=add.worldBound.xMin+.5f &&
                        visit.parent[0].worldBound.xMax<=visit.worldBound.xMin+.5f && seen.Add(entry.id),
                        "guide leaf, key and control fit "+entry.id);
                }
            }
        }
        Check(seen.Count==179,"every active guide entry rendered");
        // Only the destination changes. No contract, purchase or test session starts.
        foreach(var area in book.sections)foreach(var entry in area.rows)
        {
            if(!tabs.Add(entry.destination))continue;
            Call(session,"FieldDestination",entry.id);
            Check(!(bool)Get(session,"readingBook") && (int)Get(session,"chapter")==entry.destination/10 &&
                (int)Get(session,entry.destination/10==1?"collectionPage":"listingGroup")==entry.destination%10,
                "open actual harbor destination "+entry.link);
            Call(session,"OpenFieldbook");
        }
        Call(session,"FieldChange",0,"topic-0");
        Call(session,"BackFromBook");
        Check(!PlayerPrefs.HasKey(key) && !(bool)Get(session,"readingBook"),"clear route and return to the ledger");
        Fieldbook.Clear(slot);
        Call(session,"OpenChapter",3,0);
    }
}
#endif
