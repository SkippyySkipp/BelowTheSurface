using System.Collections.Generic;
using System.Linq;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        NacreView nacreView;
        sealed class NacreView
        {
            internal readonly int mode,revision,tankRevision;
            internal int focus,layout,trip;
            internal bool moon;
            readonly Transform space,shelter,wall;
            readonly Camera eye;
            readonly Material silk;
            readonly MaterialPropertyBlock block=new();
            readonly List<MeshRenderer> terrain=new();
            readonly List<Exhibit>[] pools=new List<Exhibit>[5];
            readonly int[] pick=new int[5],samples=new int[3];
            readonly ItemDefinition[] target=new ItemDefinition[5];
            readonly Transform[] body=new Transform[5],tail=new Transform[5];
            readonly MeshRenderer[][] skins=new MeshRenderer[5][];
            readonly List<Exhibit> inside=new();
            readonly List<int> patterns=new();
            readonly CoopSession owner;
            readonly NacreLog archive;
            readonly Label title,help;
            int lightMode=-1;
            bool full;
            string typing,tip;
            float tipUntil;
            internal NacreView(CoopSession host,int page)
            {
                owner=host;mode=page;
                var b=host.OwnBerth;
                var h=b.book;
                archive=h.Nacre;
                revision=archive.revision;tankRevision=b.tankRevision;
                layout=Mathf.Clamp(archive.layout,0,5);
                space=host.researchRoom;eye=host.researchLens;
                title=host.ledger.Q<Label>("inhabitant");help=host.benchHelp;
                eye.transform.localPosition=new Vector3(0,1.943f,-6.54f);
                eye.transform.LookAt(space.position+Vector3.up*1.677f);
                var background=GameObject.CreatePrimitive(PrimitiveType.Quad);
                background.GetComponent<Collider>().enabled=false;
                wall=background.transform;
                wall.SetParent(space,false);
                wall.localScale=new Vector3(14.1f,5.76f,1);
                wall.localPosition=new Vector3(0,1.65f,2.519f);
                silk=new Material(Resources.Load<Shader>("Haven/NacreWeave"));
                background.GetComponent<MeshRenderer>().sharedMaterial=silk;
                foreach(var entry in h.tank)
                {
                    if(!NacreLog.Indoor(h,entry))continue;
                    var kind=owner.Resolve(entry.species);
                    if(kind && kind.HasModel)inside.Add(entry);
                }
                if(mode==4)
                {
                    foreach(var item in owner.local.Profile.Journal)
                    {
                        if(item.caught>0 && owner.Resolve(item.speciesId) is {SpeciesNumber:>0} kind)
                            patterns.Add(kind.SpeciesNumber);
                    }
                    patterns.Sort();
                    for(int i=0;i<3;i++)samples[i]=patterns.Count==0?0:patterns[i%patterns.Count];
                    if(!ApplyCode(archive.cloth))Cloth();
                    return;
                }
                if(!string.IsNullOrEmpty(archive.cloth))ApplyCode(archive.cloth);
                else wall.gameObject.SetActive(false);
                void Ground(string name,Vector3 pos,int tint,float scale)
                {
                    var t=FoundryPart("Nacre"+name,space,pos);
                    t.localScale=Vector3.one*scale;
                    TintStudy(t,tint);
                    terrain.AddRange(t.GetComponentsInChildren<MeshRenderer>());
                }
                Ground("Bank",Vector3.zero,32,1);
                for(int i=0;i<4;i++)
                    Ground("Fan",new Vector3((i-1.5f)*2.84f,.031f,1.403f),33,i is 1 or 2?.72f:1.328f);
                shelter=NewPart("Shell arch",space,Vector3.zero);
                FoundryPart("NacreTunnel",shelter,Vector3.zero);
                TintStudy(shelter,31);
                terrain.AddRange(shelter.GetComponentsInChildren<MeshRenderer>());
                if(mode==3)
                {
                    moon=true;
                    for(int j=0;j<5;j++)Refresh(j);
                    return;
                }
                var previous=archive.Last(mode);
                full=true;
                for(int i=0;i<5;i++)
                {
                    pools[i]=inside.Where(e=>NacreLog.Group(mode,owner.Resolve(e.species))==i).ToList();
                    if(previous?.Length==5)pick[i]=Mathf.Max(0,pools[i].FindIndex(e=>e.fish.exhibitId==previous[i]));
                    if(pools[i].Count==0)
                    {
                        full=false;
                        target[i]=PelagicCatalog.All.First(kind=>NacreLog.Group(mode,kind)==i);
                    }
                    Refresh(i);
                }
            }
            internal void Dispose(){if(silk)Destroy(silk);}
            string Code=>string.Concat(samples.Select(x=>x.ToString("D4")));
            bool ApplyCode(string text)
            {
                if(!NacreLog.ValidCloth(owner.local.Profile,text))return false;
                for(int i=0;i<3;i++)samples[i]=int.Parse(text.Substring(i*4,4));
                Cloth();
                return true;
            }
            void Cloth()
            {
                wall.gameObject.SetActive(samples[0]>0);
                if(samples[0]<=0)return;
                for(int i=0;i<3;i++)
                {
                    var color=Color.HSVToRGB(PelagicBody.MainHue(samples[i]),.857f,.971f).linear;
                    color.a=1+(samples[i]-1)%9;
                    silk.SetVector(i==0?"_SilkA":i==1?"_SilkB":"_SilkC",color);
                }
                silk.SetFloat("_Scale",mode==4?1:1.45f);
                silk.SetFloat("_Moon",mode==4?0:.82f);
            }
            void ChangeCloth(Keyboard k)
            {
                if(typing!=null)
                {
                    if(k.escapeKey.wasPressedThisFrame || k.xKey.wasPressedThisFrame){typing=null;return;}
                    if(k.backspaceKey.wasPressedThisFrame && typing.Length>0)typing=typing.Substring(0,typing.Length-1);
                    for(int i=0;i<10 && typing.Length<12;i++)
                    {
                        var key=i==0?Key.Digit0:Key.Digit1+i-1;
                        if(k[key].wasPressedThisFrame)typing+=i.ToString();
                    }
                    if(typing.Length==12)
                    {
                        if(!ApplyCode(typing))Hint("Catch all three species before using that repeat.");
                        typing=null;
                    }
                    return;
                }
                if(k.rKey.wasPressedThisFrame){typing="";return;}
                if(k.xKey.wasPressedThisFrame)owner.Order(89,4,0,revision,"");
                if(patterns.Count==0)return;
                if(k.qKey.wasPressedThisFrame)focus=(focus+1)%3;
                int step=k.aKey.wasPressedThisFrame?-1:k.dKey.wasPressedThisFrame?1:0;
                if(step!=0)
                {
                    int n=patterns.IndexOf(samples[focus]);
                    if(k.shiftKey.isPressed)step*=10;
                    samples[focus]=patterns[((n+step)%patterns.Count+patterns.Count)%patterns.Count];
                    Cloth();
                }
                if(k.eKey.wasPressedThisFrame)owner.Order(89,4,0,revision,Code);
            }
            Exhibit Fish(int index)
            {
                if(mode==3)return trip*5+index<inside.Count?inside[trip*5+index]:null;
                return pools[index].Count==0?null:pools[index][pick[index]];
            }
            void Refresh(int i)
            {
                if(body[i]){body[i].gameObject.SetActive(false);Destroy(body[i].gameObject);}
                var e=Fish(i);
                var kind=e==null?target[i]:owner.Resolve(e.species);
                if(!kind){body[i]=null;return;}
                var model=body[i]=kind.SpawnModel(space).transform;
                model.localPosition=new Vector3((i-2)*1.72f,1.97f,.051f);
                foreach(var c in model.GetComponentsInChildren<Collider>())c.enabled=false;
                if(e!=null)CatchAppearance.Apply(model,e.fish.Appearance);
                tail[i]=model.Find("Tail");
                model.localScale=Vector3.one*FishSchool.ModelScale(mode==3?.813f:1.219f);
                skins[i]=model.GetComponentsInChildren<MeshRenderer>();
                lightMode=-1;
            }
            void Hint(string message){tip=message;tipUntil=Time.unscaledTime+2.6f;}
            void Keys(Keyboard k)
            {
                if(mode==4){ChangeCloth(k);return;}
                if(mode==3)
                {
                    if(k.spaceKey.wasPressedThisFrame)moon=!moon;
                    if(k.aKey.wasPressedThisFrame)layout=layout/3*3+(layout+2)%3;
                    if(k.dKey.wasPressedThisFrame)layout=layout/3*3+(layout+1)%3;
                    if(k.fKey.wasPressedThisFrame)layout=(layout+3)%6;
                    if(k.qKey.wasPressedThisFrame)
                    {
                        trip=(trip+1)%Mathf.Max(1,(inside.Count+4)/5);
                        for(int j=0;j<5;j++)Refresh(j);
                    }
                    if(k.eKey.wasPressedThisFrame)
                    {
                        if(layout==archive.layout)Hint("This arrangement is already saved.");
                        else owner.Order(89,3,layout,revision);
                    }
                    return;
                }
                if(k.aKey.wasPressedThisFrame)focus=(focus+4)%5;
                if(k.dKey.wasPressedThisFrame)focus=(focus+1)%5;
                if(k.qKey.wasPressedThisFrame && pools[focus].Count>1)
                {
                    pick[focus]=(pick[focus]+1)%pools[focus].Count;
                    Refresh(focus);
                }
                if(k.eKey.wasPressedThisFrame)
                {
                    if(full)owner.Order(89,mode,0,revision,string.Join(",",Enumerable.Range(0,5).Select(i=>Fish(i).fish.exhibitId)));
                    else Hint("Move a real catch into an indoor tank for every silhouette.");
                }
            }
            void Paint()
            {
                int next=focus+(moon?10:0);
                if(lightMode==next)return;
                lightMode=next;
                eye.backgroundColor=moon?new Color(.011f,.025f,.086f):new Color(.017f,.153f,.19f);
                silk.SetFloat("_Moon",moon?1:.46f);
                foreach(var r in terrain)
                {
                    r.GetPropertyBlock(block);
                    Vector4 tint=block.GetVector("_Petrel");
                    tint.y=moon?1:0;
                    block.SetVector("_Petrel",tint);r.SetPropertyBlock(block);
                }
                for(int i=0;i<5;i++)if(body[i])
                {
                    var setting=new Vector4(1,Fish(i)==null?1:0,moon?1:0,i==focus && mode!=3?1:0);
                    foreach(var skin in skins[i])
                    {
                        skin.GetPropertyBlock(block);
                        block.SetVector("_NacreView",setting);skin.SetPropertyBlock(block);
                    }
                }
            }
            internal void Tick(Keyboard keys)
            {
                if(keys!=null)Keys(keys);
                if(mode==4)
                {
                    title.text=typing!=null?"Repeat   /   "+typing.PadRight(12,'·'):patterns.Count==0?"Catch a named pelagic variant to sample its skin":
                        "Layer "+(focus+1)+"   /   "+PelagicCatalog.All[samples[focus]-1].DisplayName+"   ·   "+Code;
                    help.text=typing!=null?"Enter twelve digits   ·   X   Cancel":"Q   Layer   ·   A / D   Fish   ·   E   Hang   ·   R   Recipe   ·   X   Remove";
                    if(Time.unscaledTime<tipUntil)help.text=tip;
                    return;
                }
                Paint();
                float t=Time.unscaledTime;
                float x=(layout%3-1)*2.52f;
                float size=mode!=3?.845f:layout>=3?1.37f:.931f;
                shelter.localScale=Vector3.one*size;
                shelter.localPosition=Vector3.MoveTowards(shelter.localPosition,new Vector3(x,.036f,mode==3?.027f:.693f),Time.unscaledDeltaTime*6);
                int asleep=0;
                string first="",second="";
                for(int j=0;j<5;j++)
                {
                    if(!body[j])continue;
                    float beat=t*.88f+j*2.57f;
                    float sway=Mathf.Sin(beat);
                    float height=2.318f+.113f*sway;
                    Vector3 pos=new((j-2)*1.724f,height,-.089f+.109f*Mathf.Cos(beat));
                    Vector3 forward=new(j<3?1:-1,.047f*Mathf.Cos(beat),.147f*sway);
                    if(mode==3)
                    {
                        var item=owner.Resolve(Fish(j).species);
                        bool rest=NacreLog.Night(item)!=moon;
                        int slot=(j+layout%3*2)%5;
                        float phase=.512f*t+slot*1.257f;
                        if(!rest)
                        {
                            pos=new Vector3(3.421f*Mathf.Sin(phase),1.98f+.31f*(j%3)+.136f*sway,.713f*Mathf.Cos(phase));
                            forward=new Vector3(3.421f*Mathf.Cos(phase),.161f*Mathf.Cos(beat),-.713f*Mathf.Sin(phase));
                        }
                        else if(asleep<(layout>=3?2:1) && Mathf.Abs(slot-2)<=1)
                        {
                            if(asleep==0)first=item.DisplayName;else second=item.DisplayName;
                            pos=new Vector3(shelter.localPosition.x+(asleep==0?-.161f:.161f),.348f+.294f*asleep+.039f*sway,-.787f+.22f*asleep);
                            asleep++;
                        }
                        else pos=new Vector3((slot-2)*1.734f,1.303f+.21f*(slot%2)+.058f*sway,-1.281f);
                    }
                    body[j].localPosition=Vector3.Lerp(body[j].localPosition,pos,1-Mathf.Exp(-Time.unscaledDeltaTime*3.73f));
                    body[j].localRotation=Quaternion.Slerp(body[j].localRotation,Quaternion.LookRotation(forward)*Quaternion.Euler(0,4*Mathf.Sin(beat*5),0),1-Mathf.Exp(-Time.unscaledDeltaTime*9));
                    if(tail[j])tail[j].localRotation=Quaternion.Euler(0,18*Mathf.Sin(beat*5),0);
                }
                if(mode==3)
                {
                    title.text=(moon?"Moon":"Sun")+"   /   "+(layout>=3?"Double":"Single")+"   ·   "+(inside.Count==0?"No indoor catches":asleep==0?"Empty arch":first+(asleep>1?" + "+second:""));
                    help.text="Space   Light   ·   A / D   Move   ·   F   Size   ·   Q   Residents   ·   E   Save";
                }
                else
                {
                    var e=Fish(focus);
                    title.text=NacreLog.Hints[mode][focus]+"   /   "+(e==null?"Find a "+target[focus].DisplayName:owner.Resolve(e.species).DisplayName+"   ·   "+(pick[focus]+1)+" of "+pools[focus].Count);
                    help.text="A / D   Select   ·   Q   Swap catch   ·   "+(full?"E   Frame set":"Fill each silhouette with an indoor catch");
                }
                if(Time.unscaledTime<tipUntil)help.text=tip;
            }
        }
        void OpenNacre(int mode)
        {
            if(!ledgerOpen || Race || mode is <0 or >4 || OwnBerth?.book==null)return;
            OpenStudy(13,"The pearl gallery","Back to studies",new Color(.014f,.091f,.158f),21);
            nacreView=new NacreView(this,mode);
            StudyFish();
        }
        void StudyFish()
        {
            var v=nacreView;
            if(!ledgerOpen || v==null || OwnBerth?.book?.Nacre.revision!=v.revision ||
                OwnBerth.tankRevision!=v.tankRevision || OwnBerth.dock!=observedPlot){CloseStudy();return;}
            v.Tick(Application.isFocused?Keyboard.current:null);
        }
    }
}
