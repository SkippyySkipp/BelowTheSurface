using UnityEngine;

namespace BelowTheSurface.Ocean
{
    public sealed partial class OceanRenderer
    {
        // Local visual only. No world searches, spawning, colliders or packets.
        internal bool HasSnowSurface => iceWake != null;
        internal void TouchSnow(object owner, Vector3 centre, float radius, float contactHalfHeight)
        {
            if (iceWake == null || !followTarget || Mathf.Abs(centre.y-settings.waterLevel)>5+contactHalfHeight) return;
            Vector3 delta = centre - followTarget.position;
            if (delta.sqrMagnitude > SurfaceImprints.Range*SurfaceImprints.Range) return;
            float now = WaveTime;
            var field = iceWake.imprints;
            if (!field.Due(owner, now, out int slot)) return;
            float level = OceanWaveMath.Sample(settings, centre, now).height;
            if (Mathf.Abs(centre.y-level) > contactHalfHeight) return;
            field.Touch(slot, owner, new Vector2(centre.x,centre.z), radius, now);
        }
    }

    // R opens a hole in the slush, G traces a low expanding ripple. This
    // moving atlas is snapped to whole texels, with marks kept in world space.
    // Objects retain their identity across frames to avoid a splash every tick.
    internal sealed class SurfaceImprints : System.IDisposable
    {
        // Give a small 38 cm drop almost four samples across. The longer
        // boat wakes use their own crossing history beyond this local field.
        const int Size = 512, Scale = 10;
        internal const float Range = Size/(Scale*2f);
        const float Period = 1f/18;
        struct Mark
        {
            public Vector2 centre;
            public float radius, start, life, pulse;
        }
        struct Contact
        {
            public object owner;
            public Vector2 last;
            public float sample, stamp, pulse;
        }
        readonly Mark[] marks = new Mark[512];
        readonly Contact[] contacts = new Contact[96];
        readonly byte[] pixels = new byte[Size*Size*2];
        readonly Texture2D map = new(Size, Size, TextureFormat.RG16, false, true)
        {
            name="Slush openings and ripple crests", wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear
        };
        int cursor, next;
        float updated = float.NegativeInfinity, activeUntil = float.NegativeInfinity;
        Vector4 area;

        internal bool Due(object who, float now, out int slot)
        {
            slot=-1;
            if (who == null) return false;
            for (int i=0; i<contacts.Length; ++i)
            {
                if (!ReferenceEquals(who, contacts[i].owner)) continue;
                float age=now-contacts[i].sample;
                if (age>=0 && age<Period) return false;
                slot=i;
                return true;
            }
            return true;
        }
        internal void Touch(int slot, object who, Vector2 point, float size, float now)
        {
            if (slot<0) { slot=next; next=(next+1)%contacts.Length; contacts[slot]=default; }
            ref var actor=ref contacts[slot];
            float age=now-actor.stamp;
            float distance=Vector2.Distance(point,actor.last);
            float radius=Mathf.Clamp(size,.19f,1.65f);
            float life=1.3f+1.91f*radius;
            bool first=actor.owner==null || age<0 || now-actor.sample>.42f || distance>4;
            actor.owner=who;
            actor.sample=now;
            bool moved=distance>radius*.39f;
            if(!first && !moved && age<life*.36f)return;
            // The slush tears continuously but only the entry and occasional
            // strokes send a distinct ripple. Uniform per-tick rings form bars.
            float pulse=first?1:(moved && now-actor.pulse>.49f?.54f:0);
            if(pulse>0)actor.pulse=now;
            int count=first?1:Mathf.Clamp(Mathf.CeilToInt(distance/(radius*.79f)),1,6);
            for(int i=1; i<=count; ++i)
            {
                marks[cursor]=new Mark
                {
                    centre=Vector2.Lerp(actor.last,point,(float)i/count),
                    start=now, radius=radius, life=life,
                    pulse=i==count?pulse:0
                };
                cursor=(cursor+1)%marks.Length;
            }
            actor.last=point;
            actor.stamp=now;
            activeUntil=Mathf.Max(activeUntil,now+life);
        }

        internal void Bind(MaterialPropertyBlock props, Vector3 eye, float now)
        {
            if (now<updated)
            {
                System.Array.Clear(marks,0,marks.Length);
                System.Array.Clear(contacts,0,contacts.Length);
                activeUntil=updated=float.NegativeInfinity;
            }
            if (now>=activeUntil)
            {
                props.SetVector("_SnowArea",Vector4.zero);
                return;
            }
            if (now-updated>=Period)
            {
                updated=now;
                for(int i=0;i<contacts.Length;i++)
                    if(now-contacts[i].sample>1)contacts[i]=default;
                var origin=new Vector2(Mathf.Round(eye.x*Scale)-Size/2, Mathf.Round(eye.z*Scale)-Size/2);
                area=new Vector4(origin.x/Scale,origin.y/Scale,(float)Scale/Size,1);
                System.Array.Clear(pixels,0,pixels.Length);
                foreach (var mark in marks)
                {
                    float elapsed=now-mark.start;
                    if(elapsed<0 || elapsed>=mark.life) continue;
                    float t=elapsed/mark.life;
                    float radius=mark.radius*Scale;
                    float opening=radius*(1-t*t*.91f);
                    float pulse=mark.pulse*Mathf.Max(0,1-1.6f*t);
                    float wave=radius*(.73f+1.62f*t);
                    float reach=Mathf.Max(opening,pulse>0?wave:0)+1.2f;
                    Vector2 centre=mark.centre*Scale-origin-Vector2.one*.5f;
                    int x0=Mathf.Max(0,Mathf.CeilToInt(centre.x-reach)), x1=Mathf.Min(Size-1,Mathf.FloorToInt(centre.x+reach));
                    int y0=Mathf.Max(0,Mathf.CeilToInt(centre.y-reach)), y1=Mathf.Min(Size-1,Mathf.FloorToInt(centre.y+reach));
                    for (int y=y0; y<=y1; ++y)
                    for (int x=x0; x<=x1; ++x)
                    {
                        float dx=x-centre.x, dy=y-centre.y;
                        float d=Mathf.Sqrt(dx*dx+dy*dy);
                        int index=(y*Size+x)*2;
                        float open=Mathf.Clamp01(.5f+(opening-d)*.78f)*(1-t*t);
                        float crest=pulse*Mathf.Max(0,1-Mathf.Abs(wave-d));
                        if (open*255>pixels[index]) pixels[index]=(byte)(255*open);
                        if (crest*255>pixels[index+1]) pixels[index+1]=(byte)(255*crest);
                    }
                }
                map.SetPixelData(pixels,0);
                map.Apply(false,false);
            }
            props.SetTexture("_SnowContacts",map);
            props.SetVector("_SnowArea",area);
        }
        public void Dispose()=>Object.Destroy(map);
    }
}
