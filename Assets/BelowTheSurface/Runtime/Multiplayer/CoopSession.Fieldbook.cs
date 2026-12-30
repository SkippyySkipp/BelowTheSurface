using System;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        bool readingBook,fieldSaveFailed;
        int fieldSection,fieldLeaf,fieldRoute;
        string fieldSlot;
        const int Topics=6;
        void OpenFieldbook()
        {
            if(!ledgerOpen || Race || passagePrompt || observing>=0 || OwnBerth?.book==null)return;
            var book=Fieldbook.Current;
            if(!book.valid){HarborNotice("Field guide unavailable.");return;}
            // A visitor's plan lasts for the visit. It never writes into
            // the local captain's world, even if both happen to use slot 1.
            string key=school.Replica?null:Fieldbook.Key(DiveDisplay.SaveSlot);
            if(key!=fieldSlot)
            {
                fieldSlot=key;
                fieldSaveFailed=false;
                fieldRoute=key==null?0:book.Read(PlayerPrefs.GetInt(key,0));
                fieldSection=fieldLeaf=0;
                if(book.Find(Fieldbook.Stop(fieldRoute,0)) is {} stop)
                {fieldSection=stop.section;fieldLeaf=stop.page;}
            }
            CloseShipwright();
            readingBook=true;
            ledger.Q("house-shop").style.display=DisplayStyle.None;
            ledger.Q("fieldbook").style.display=DisplayStyle.Flex;
            DrawFieldbook("topic-"+fieldSection);
        }
        void PutBookAway()
        {
            if(!readingBook)return;
            readingBook=false;
            var sheet=ledger.Q("fieldbook");
            sheet.style.display=DisplayStyle.None;
            sheet.Clear();
        }
        void BackFromBook()
        {
            PutBookAway();
            FillLedger();
            ledger.Q<Button>("field-open").Focus();
        }
        void FieldDestination(int id)
        {
            var entry=Fieldbook.Current.Find(id);
            if(!readingBook || entry==null || Race || OwnBerth?.book==null)return;
            int top=entry.destination/10,tab=entry.destination%10;
            PutBookAway();
            OpenChapter(top);
            if(top==1)collectionPage=tab;
            else listingGroup=tab;
            FirstListing();
            if(harborMore)ledger.Q("harbor-tabs")[chapter-3].Focus();
            else ledger.Q<Button>("field-open").Focus();
        }
        void FieldChange(int route,string focus)
        {
            var book=Fieldbook.Current;
            if(!readingBook || book.Read(route)!=route)return;
            fieldRoute=route;
            if(fieldSlot!=null && !school.Replica && fieldSlot==Fieldbook.Key(DiveDisplay.SaveSlot))
            {
                try
                {
                    if(route==0)PlayerPrefs.DeleteKey(fieldSlot);else PlayerPrefs.SetInt(fieldSlot,route);
                    PlayerPrefs.Save();
                    fieldSaveFailed=false;
                }
                catch(PlayerPrefsException){fieldSaveFailed=true;}
            }
            DrawFieldbook(focus);
        }
        void FieldTurn(int section,int page,string focus)
        {
            var book=Fieldbook.Current;
            if(!readingBook || (uint)section>=book.sections.Count || (uint)page>=(book.sections[section].rows.Count+Fieldbook.PerPage-1)/Fieldbook.PerPage)return;
            fieldSection=section;fieldLeaf=page;
            DrawFieldbook(focus);
        }
        void FieldLocate(int id)
        {
            if(Fieldbook.Current.Find(id) is {} entry)FieldTurn(entry.section,entry.page,"visit-"+id);
        }
        static Button FieldKey(VisualElement row,string id,string text,string style,Action action,bool enabled=true)
        {
            var b=new Button(action){name=id,text=text};
            b.AddToClassList("chart-key");
            b.AddToClassList(style);
            b.SetEnabled(enabled);
            row.Add(b);
            return b;
        }
        void DrawFieldbook(string focus)
        {
            var book=Fieldbook.Current;
            var area=book.sections[fieldSection];
            var sheet=ledger.Q("fieldbook");
            sheet.Clear();
            var head=PaintBox(sheet,"chart-head");
            PaintCopy(head,"Field guide","chart-title");
            int part=fieldSection/Topics;
            for(int i=0;i<3;i++)
            {
                int start=i*Topics;
                string title=i==0?"First outings":i==1?"Far waters":"Beyond the chart";
                var tab=FieldKey(head,"part-"+i,title,"chart-tab",()=>FieldTurn(start,0,"topic-"+start));
                tab.EnableInClassList("chosen",i==part);
            }
            FieldKey(head,"field-exit","Back","chart-back",BackFromBook);
            var body=PaintBox(sheet,"chart-body");
            var subjects=PaintBox(body,"chart-index");
            var photo=new Image{image=Resources.Load<Texture2D>("Haven/"+area.photo),scaleMode=ScaleMode.ScaleAndCrop};
            photo.AddToClassList("chart-photo");
            subjects.Add(photo);
            for(int i=0;i<Topics;i++)
            {
                int k=part*Topics+i;
                var key=FieldKey(subjects,"topic-"+k,book.sections[k].name,"chart-topic",()=>FieldTurn(k,0,"topic-"+k));
                key.EnableInClassList("chosen",fieldSection==k);
            }

            var articles=PaintBox(body,"chart-articles");
            int first=fieldLeaf*Fieldbook.PerPage;
            bool full=Fieldbook.Stop(fieldRoute,Fieldbook.Capacity-1)!=0;
            for(int i=first;i<Mathf.Min(first+Fieldbook.PerPage,area.rows.Count);i++)
            {
                var entry=area.rows[i];
                int id=entry.id;
                var block=PaintBox(articles,"chart-row");
                var line=PaintBox(block,"chart-line");
                PaintCopy(line,entry.title,"chart-name");
                FieldKey(line,"visit-"+id,entry.link+"  ›","chart-jump",()=>FieldDestination(id));
                int pinned=Fieldbook.Index(fieldRoute,id);
                FieldKey(line,"pin-"+id,pinned<0?"+ Add":"Stop "+(pinned+1),"chart-pin",()=>
                    FieldChange(book.Add(fieldRoute,id),"visit-"+id),pinned<0 && !full);
                var detail=PaintCopy(block,entry.detail.Replace("{use}","["+local.Interaction.InteractKey+"]"),"chart-bodycopy");
                detail.name="tip-"+id;
            }
            var right=PaintBox(body,"chart-plan");
            PaintCopy(right,"My route","chart-heading");
            PaintCopy(right,fieldSaveFailed?"Couldn’t save on this device":fieldSlot==null?"For this visit":"Saved with this voyage","chart-note");
            for(int i=0;i<Fieldbook.Capacity;i++)
            {
                int id=Fieldbook.Stop(fieldRoute,i);
                var stop=book.Find(id);
                var box=PaintBox(right,"chart-stop");
                if(stop==null){PaintCopy(box,(i+1)+"    Open stop","chart-empty");continue;}
                FieldKey(box,"find-"+id,(i+1)+"   "+stop.title,"chart-find",()=>FieldLocate(id));
                var edits=PaintBox(box,"chart-line");
                FieldKey(edits,"move-"+id,i==0?"Open":"Go first","chart-move",()=>
                {
                    if(Fieldbook.Stop(fieldRoute,0)==id)FieldDestination(id);
                    else FieldChange(book.First(fieldRoute,id),"find-"+id);
                });
                FieldKey(edits,"remove-"+id,"Remove","chart-remove",()=>FieldChange(book.Without(fieldRoute,id),"topic-"+fieldSection));
            }
            if(fieldRoute==0)FieldKey(right,"suggest","Plan a trip","chart-suggest",()=>
                FieldChange(book.Suggested(fieldSection),"find-"+area.trip[0]));
            else PaintCopy(right,"Select a stop to read its entry.","chart-note");
            var foot=PaintBox(sheet,"chart-foot");
            PaintCopy(foot,area.name+"   /   "+area.rows.Count+" entries","chart-note");
            int pages=(area.rows.Count+Fieldbook.PerPage-1)/Fieldbook.PerPage;
            FieldKey(foot,"field-prev","Previous","chart-page",()=>FieldTurn(fieldSection,fieldLeaf-1,"field-prev"),fieldLeaf>0);
            PaintCopy(foot,(fieldLeaf+1)+"   /   "+pages,"chart-number");
            FieldKey(foot,"field-next","Next","chart-page",()=>FieldTurn(fieldSection,fieldLeaf+1,"field-next"),fieldLeaf+1<pages);
            PaintCopy(foot,"Esc   Back to harbor menu","chart-note");
            var keyFocus=sheet.Q<Button>(focus);
            (keyFocus!=null && keyFocus.enabledSelf?keyFocus:sheet.Q<Button>("topic-"+fieldSection)).Focus();
        }
    }
}
