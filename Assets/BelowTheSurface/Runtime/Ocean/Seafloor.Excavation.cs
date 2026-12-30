using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    public sealed partial class Seafloor
    {
        // Use the streamed bed's brush, world-space sediment and rock strata.
        // No new scene materials, texture copies or edits to the terrain sampler.
        internal static Material BedMaterial
        {
            get
            {
                var water=OceanRenderer.Active;
                return water && water.TryGetComponent<Seafloor>(out var floor)?floor.sand:null;
            }
        }

        internal static bool UseBedMaterial(MeshRenderer surface)
        {
            var bed=BedMaterial;
            if(!surface || !bed)return false;
            surface.sharedMaterial=bed;
            surface.shadowCastingMode=ShadowCastingMode.Off;
            var block=new MaterialPropertyBlock();
            block.SetTexture("_Footprint",Texture2D.blackTexture);
            surface.SetPropertyBlock(block);
            return true;
        }

        // Raised silt is split exactly at the streamed grid. Reuse the tile's
        // own contact shadows, plankton glow and heat without copying textures.
        // A slot may be reassigned while a distant ledge is still visible.
        readonly List<(Vector2Int key,MeshRenderer surface,int slot)> banks=new();
        internal static Vector2Int BedCell(float x,float z)=>
            new(FloorToInt(x/Width),FloorToInt(z/Width));

        static int BedSlot(Vector2Int key)=>
            (key.x%Side+Side)%Side+Side*((key.y%Side+Side)%Side);

        internal void FollowBed(Vector2Int cell,MeshRenderer surface,int slot)
        {
            banks.Add((cell,surface,slot));
            SetBankLight(cell,pool[BedSlot(cell)],surface,slot);
        }

        internal void LeaveBed(MeshRenderer surface)
        {
            for(int i=banks.Count-1;i>=0;i--)
                if(banks[i].surface==surface)banks.RemoveAt(i);
        }

        void SetBankLight(Vector2Int cell,Tile tile,MeshRenderer surface,int slot)
        {
            bool here=tile!=null && tile.key==cell && tile.layer==0 && ocean && tile.seed==ocean.FloorSeed;
            surface.SetPropertyBlock(here?tile.lighting:null,slot);
        }

        void RefreshBankLight(Tile tile)
        {
            int index=BedSlot(tile.key);
            foreach(var bank in banks)
                if(BedSlot(bank.key)==index && bank.surface)
                    SetBankLight(bank.key,tile,bank.surface,bank.slot);
        }

        internal static Color BedColor(Vector3 world,float sandFraction=1f)
        {
            var water=OceanRenderer.Active;
            if(!water || !water.Biomes)return new Color(.46f,.39f,.31f,sandFraction);
            float t=water.Biomes.Blend(water.Settings.waterLevel-world.y,out var a,out var b);
            var color=Color.Lerp(a.sediment,b.sediment,t).linear;
            int seed=water.FloorSeed;
            int stage=ShelfIndex(seed,(Floor(world.x/Width)+.5f)*Width,(Floor(world.z/Width)+.5f)*Width);
            if(stage>0)
            {
                var noise=new Stream{state=unchecked((uint)(stage*19349663 ^ seed))};
                float shift=stage>=9?noise.Roll():.5f;
                color*=new Color(.64f+.72f*shift,1,1.36f-.72f*shift);
                float lane=world.x/144f;
                int left=FloorToInt(lane);
                color*=Color.Lerp(Sediment(Province(seed,stage,left*144f)),Sediment(Province(seed,stage,(left+1)*144f)),
                    SmoothStep(0,1,InverseLerp(.34f,.66f,lane-left)));
            }
            color.a=Clamp01(sandFraction);
            return color;
        }

        // An overburden mesh surrounds the original hollow sets. The two lips,
        // the approaches and the high roof are separate parts of one surface:
        // no triangles close off the mouth from lintel to floor.
        internal static Mesh CutBank(Transform parent,bool mine)
        {
            Mesh bank=null;
            foreach(var step in BuildBank(parent,mine,mesh=>bank=mesh)) { }
            return bank;
        }

        // Same samples and traversal order for direct entry and an approach.
        // Yield between rows so the visible world can continue to update.
        internal static IEnumerable<int> BuildBank(Transform parent,bool mine,System.Action<Mesh> built)
        {
            var water=OceanRenderer.Active;
            if(!water || !water.HasFloor)yield break;
            Vector3 origin=parent.position;
            int min=mine?-23:-16,max=mine?25:16;
            const int back=16;
            int stride=(max-min)*2+1,rows=(back-min)*2+1;
            var vertices=new List<Vector3>(stride*rows+4900);
            var tint=new List<Color>(vertices.Capacity);
            var indices=new List<int>(stride*rows*4);
            var exposed=new bool[stride*rows];
            var close=new List<Site>();
            Nearby(water,origin,39,close,32);
            var clear=new List<Vector3>();
            foreach(var site in close)
                clear.Add(new Vector3(site.position.x-origin.x,site.Radius+1,site.position.z-origin.z));
            var vault=water.vault;
            if(vault!=null)
            {
                void Protect(Vector3 at,float radius)=>clear.Add(new Vector3(at.x-origin.x,radius,at.z-origin.z));
                Protect(vault.origin,12);
                if(vault.reef is {revision:>0} reef)Protect(reef.origin,9);
                if(mine && vault.morrow is {revision:>0} cut)Protect(cut.center,9);
                if(!mine && vault.gannet is {revision:>0} g)
                {
                    Protect(g.crossing,8);
                    Protect(g.crossing+GannetCut.Mouth,5);
                    Protect(g.crossing+GannetCut.Out,5);
                }
            }

            // Read each native two-metre vertex just once. Reconstruct the
            // exact diagonal of Height() under the denser half-metre bank.
            float gridX=Floor((origin.x+min)/Step)*Step,gridZ=Floor((origin.z+min)/Step)*Step;
            int span=(max-min)/Step+3;
            var bed=new float[span*span];
            var colors=new Color[bed.Length];
            for(int i=0;i<bed.Length;i++)
            {
                float x=gridX+i%span*Step,z=gridZ+i/span*Step;
                float y=water.Discoveries.VertexHeight(water,x,z);
                if(!float.IsFinite(y))yield break;
                bed[i]=y-origin.y;
                colors[i]=BedColor(new Vector3(x,y,z));
                if(i%span==span-1)yield return 0;
            }
            float lip=mine?12.5f:5;
            const float half=2.5f;
            float sea=water.Settings.waterLevel-origin.y;
            float phase=(water.FloorSeed&255)*.141f;
            static float Fade(float a,float b,float v)=>SmoothStep(0,1,InverseLerp(a,b,v));
            float NativeFloor(float x,float z,out int a,out float u,out float v)
            {
                u=(origin.x+x-gridX)/Step;v=(origin.z+z-gridZ)/Step;
                int col=(int)u,row=(int)v;
                u-=col;v-=row;
                a=row*span+col;
                int b=a+1,c=a+span,d=c+1;
                return u+v<=1?bed[a]*(1-u-v)+bed[b]*u+bed[c]*v:
                    bed[d]*(u+v-1)+bed[b]*(1-v)+bed[c]*(1-u);
            }
            void Point(float x,float z)
            {
                float floor=NativeFloor(x,z,out int a,out float u,out float v);
                int b=a+1,c=a+span,d=c+1;
                Color paint=Color.Lerp(Color.Lerp(colors[a],colors[b],u),Color.Lerp(colors[c],colors[d],u),v);
                // Distance from the excavated galleries, with wider shoulders
                // around the abandoned cart and the lee side of the salt arch.
                float dx=Abs(x),dz=Abs(z);
                float axial=z-Clamp(z,mine?-11:-4,mine?1:4);
                float radius=Sqrt(x*x+axial*axial);
                if(mine)
                {
                    float along=x-Clamp(x,-11,12.7f);
                    radius=Min(radius,Sqrt(along*along+z*z));
                }
                float fold=Sin(.59f*x+.39f*z+phase)+.63f*Cos(.72f*z-.16f*x);
                float grain=PerlinNoise(80+x*.39f,phase+60+z*.39f)-.5f;
                float spur=mine?Cos(x*.16f+z*.24f-.54f):Sin(.24f*x-.7f);
                float eroded=radius+.46f*fold+.39f*grain+.65f*spur;
                float reach=(mine?12.9f:13.1f)-spur;
                float weight=1-Fade(3.65f,reach,eroded);
                float inner=1-Fade(4.45f,9.8f,radius);
                weight=Max(weight,inner*.975f);
                float shoulder=Min(sea-.82f,6.49f+.48f*fold+.39f*grain-.51f*spur);
                shoulder=Max(shoulder,6.16f-.27f*radius/4);
                float cliff=Lerp(floor-.24f,shoulder,weight);
                // Break the slope into offset eroded ledges, rather than
                // mirroring the straight runs of the support frames below.
                float layer=cliff*1.18f+.24f*x+.097f*z+.09f*fold;
                float flake=Sin(6.28318f*layer)+.36f*Sin(12.56637f*layer);
                cliff+=weight*(1-weight)*(.57f*Sin(2.87f*cliff+fold)+.95f*grain+.39f*flake);
                // An old save can put another site in the toe of this slope.
                // Taper only the talus, never the ceiling over a swim lane.
                if(radius>3.4f)foreach(var reserve in clear)
                {
                    float xx=x-reserve.x,zz=z-reserve.z;
                    if(xx*xx+zz*zz<(reserve.y+4)*(reserve.y+4))
                    {
                        float keep=Fade(reserve.y,reserve.y+4,Sqrt(xx*xx+zz*zz));
                        cliff=Lerp(cliff,floor-.24f,(1-keep)*Fade(3.4f,4.9f,radius));
                    }
                }
                // Ease portal shoulders down to a broad gully. The rock lip
                // remains above both lanes. Never bury the three suit rests.
                float lateral=mine && x<z?z:x;
                float across=Abs(lateral);
                float run=mine?Max(-x,-z):dz;
                if(run>=lip+.5f)
                {
                    float distance=run-lip;
                    float splay=Fade(.5f,4.8f,distance);
                    float drift=Sin(.78f*run+.38f*lateral+phase)+.53f*Cos(z*.68f-x*.57f);
                    float width=Max(1.98f,2.32f+.21f*distance+splay*(.7f*drift-.18f));
                    float bank=2.83f+2.56f*splay+.48f*fold;
                    float slope=Fade(width,width+bank,across);
                    float reveal=Fade(half,half+2.5f,across)*(1-Fade(.5f,2.26f,distance));
                    slope=Lerp(slope,1,reveal*.42f);
                    // Let sand wash up in unequal fans around the toe, instead
                    // of meeting the steeper shale along a straight border.
                    float shoal=Fade(1.82f,3.84f,across)*(1-Fade(5.2f,8.8f,across));
                    float apron=mine?Lerp(.04f,floor-.15f,Fade(1.5f,7.2f,distance)):floor-.14f;
                    apron+=shoal*(.38f+.17f*drift+.21f*grain)*(1-Fade(6,10,distance));
                    cliff=Lerp(apron,cliff,slope);
                }
                else if(run>=lip-2.5f)
                {
                    float edge=Fade(lip-2.5f,lip,run)*(1-Fade(half,half+3,across));
                    cliff=Lerp(cliff,4.89f+.17f*fold+.31f*grain,edge);
                }
                float edgeDistance=Min(Min(x-min,max-x),Min(z-min,back-z));
                cliff=Lerp(floor-.29f,cliff,Fade(.5f,3,edgeDistance));
                float lift=cliff-floor;
                exposed[vertices.Count]=lift>-.12f;
                paint.a=1-Fade(.02f,2.1f,lift+.19f*fold);
                // Cool shadow at the toe, pale seams of weathered shell on
                // the lip. Tint follows the incline through the whole face.
                float lichen=Fade(.07f,.49f,grain+.24f*fold)*Fade(.17f,1.46f,lift);
                float shade=Lerp(1,.76f,Fade(.12f,.61f,lift)*(1-Fade(.74f,2.12f,lift)));
                paint.r*=shade*(1-.43f*lichen);
                paint.g*=shade*(1-.11f*lichen);
                paint.b*=shade*(1-.34f*lichen);
                if(mine && run>=lip+.5f && across<half)paint.a=1;
                vertices.Add(new Vector3(x,cliff,z));
                tint.Add(paint);
            }
            void Quad(int a,int b,int c,int d)
            {
                indices.Add(a);indices.Add(b);indices.Add(c);
                indices.Add(c);indices.Add(b);indices.Add(d);
            }
            for(int k=0;k<rows;k++)
            for(int j=0;j<stride;j++)
            {
                if(j==0 && k%4==0)yield return 0;
                float x=min+j*.5f,z=min+k*.5f;
                Point(x,z);
                if(k==0 || j==0)continue;
                float cx=x-.25f,cz=z-.25f;
                bool mouth=(mine?cz== -lip-.25f:Abs(cz)==lip+.25f) && Abs(cx)<half;
                if(mouth || mine && cx== -lip-.25f && Abs(cz)<half)continue;
                int p=vertices.Count-1;
                if(!exposed[p] && !exposed[p-1] && !exposed[p-stride] && !exposed[p-stride-1])continue;
                if(Abs(vertices[p-stride-1].y-vertices[p].y)<Abs(vertices[p-1].y-vertices[p-stride].y))
                    Quad(p-1,p,p-stride-1,p-stride);
                else Quad(p-stride-1,p-1,p-stride,p);
            }
            // Rough vertical return above each clear opening. Both ends meet
            // the side cheeks, with a short apron extending under the rails.
            void Portal(int axis,int sign)
            {
                int i=(int)((sign*lip-min)*2),j=(int)((-half-min)*2);
                int roof=axis==0?i*stride+j:j*stride+i;
                int advance=axis==0?1:stride,outward=sign*(axis==0?stride:1);
                bool flip=axis==0?sign>0:sign<0;
                int prior=-1;
                for(int k=0;k<=10;k++,roof+=advance)
                {
                    var at=vertices[roof];
                    at.y=(mine?3.81f:3.55f)+.21f*Sin(k*1.9f)+.09f*Cos(k+phase);
                    at[axis==0?2:0]+=sign*(.19f+.15f*Sin(k*2.23f));
                    int tip=vertices.Count;
                    vertices.Add(at);tint.Add(tint[roof]);
                    if(k>0)
                    {
                        if(flip)Quad(roof-advance,prior,roof,tip);
                        else Quad(roof-advance,roof,prior,tip);
                    }
                    prior=tip;
                }
                if(!mine)return;
                int baseIndex=vertices.Count;
                j=(int)((-half-min)*2);
                int rim=(axis==0?i*stride+j:j*stride+i)+outward;
                for(int k=0;k<=10;k++,rim+=advance)
                {
                    Vector3 at=vertices[rim];
                    at[axis==0?2:0]-=sign*.56f;
                    at.y=-.036f;
                    vertices.Add(at);
                    tint.Add(tint[rim]);
                    if(k==0)continue;
                    int inner=baseIndex+k;
                    if(flip)Quad(inner-1,rim-advance,inner,rim);
                    else Quad(inner-1,inner,rim-advance,rim);
                }
            }
            Portal(0,-1);
            if(mine)Portal(1,-1);else Portal(0,1);

            // Follow the exposed bedding planes down each gully. The large
            // slabs extend into the slope, with a trail of displaced chips on
            // their lower side. Their vertices share the bank's single draw.
            var stream=new Stream{state=unchecked((uint)water.FloorSeed+(mine?9173u:4783u))};
            water.TryGetComponent<Seafloor>(out var host);
            void Outcrops(bool west,int direction,int hand)
            {
                Vector3 Anchor(float side,float run)
                {
                    float x=west?direction*(lip+run):side,z=west?side:direction*(lip+run);
                    float u=(x-min)*2,v=(z-min)*2;
                    int cell=(int)u+stride*(int)v;
                    u-=(int)u;v-=(int)v;
                    float a=vertices[cell].y,b=vertices[cell+1].y;
                    float c=vertices[cell+stride].y,d=vertices[cell+stride+1].y;
                    // Match the diagonal selected for this particular quad.
                    float y=Abs(a-d)<Abs(b-c)
                        ? u>=v?a*(1-u)+b*(u-v)+d*v:a*(1-v)+c*(v-u)+d*u
                        : u+v<=1?a*(1-u-v)+b*u+c*v:d*(u+v-1)+b*(1-v)+c*(1-u);
                    Vector3 p=new(x,y,z);
                    p.y=Max(p.y,NativeFloor(x,z,out _,out _,out _));
                    return p;
                }
                void Brush(float side,float run,float size)
                {
                    if(!host || !water.Biomes)return;
                    var p=Anchor(side,run);
                    // Seat the entire crown in a ledge, including the downhill roots.
                    p.y=Min(p.y,Min(Anchor(side-.1f,run).y,Anchor(side+.1f,run).y));
                    p.y=Min(p.y,Min(Anchor(side,run-.1f).y,Anchor(side,run+.1f).y));
                    var weeds=water.Biomes.At(sea-p.y).vegetation;
                    for(int i=0;i<weeds.Length;i++)
                    {
                        var plant=weeds[(i+RoundToInt(Abs(side*13+run*7)))%weeds.Length];
                        if(!plant.mesh || !plant.sways || !host.finishes.TryGetValue(plant,out var skin))continue;
                        var clump=new GameObject("Current garden");
                        clump.transform.SetParent(parent,false);
                        clump.transform.localPosition=p-Vector3.up*.07f;
                        clump.transform.localRotation=Quaternion.Euler(0,137*run+side*23,0);
                        clump.transform.localScale=Vector3.one*Clamp(size/Max(.1f,plant.mesh.bounds.size.y),.15f,1.2f);
                        clump.AddComponent<MeshFilter>().sharedMesh=plant.mesh;
                        var fronds=clump.AddComponent<MeshRenderer>();
                        fronds.sharedMaterial=skin;
                        fronds.shadowCastingMode=ShadowCastingMode.Off;
                        break;
                    }
                }
                void Stone(Vector3 p,float width,float depth,float height,float turn,float lift=0)
                {
                    foreach(var site in clear)
                    {
                        float x=p.x-site.x,z=p.z-site.z;
                        if(x*x+z*z<(site.y+width)*(site.y+width))return;
                    }
                    float wind=stream.Roll()*6.28f;
                    float ca=Cos(turn),sa=Sin(turn);
                    // Find the supporting ledge before sculpting the cap. A
                    // flat slab anchored at the high end of a steep drop would
                    // stretch down the wall like a freestanding pillar.
                    float BedUnder(Vector3 q)
                    {
                        float lateral=west?q.z:q.x;
                        float run=(west?q.x:q.z)*direction-lip;
                        return Anchor(lateral,Max(.505f,run)).y;
                    }
                    float contact=p.y;
                    for(int j=0;j<8;j++)
                    {
                        float a=width*Cos(j*.785398f)*.68f,b=depth*Sin(j*.785398f)*.68f;
                        contact=Min(contact,BedUnder(p+new Vector3(ca*a+sa*b,0,ca*b-sa*a)));
                    }
                    p.y=Min(p.y,contact+height*.48f)+lift;
                    Color paint=BedColor(origin+p,0);
                    int slices=height>.41f?24:12;
                    int start=vertices.Count;
                    for(int ring=0;ring<4;ring++)
                    {
                        float scale=ring switch{0=>1.06f,1=>1f,2=>.89f,_=>.61f};
                        float y=ring switch{0=>-1.36f,1=>.19f,2=>.64f,_=>.88f};
                        for(int j=0;j<slices;j++)
                        {
                            float angle=6.283185f*j/slices;
                            float erosion=scale*(1+.177f*Sin(3*angle+wind)+.088f*Cos(5*angle+wind*.37f)+
                                .064f*Sin(wind*2+7*angle+ring*.49f));
                            float along=erosion*Cos(angle)+.053f*ring;
                            float away=erosion*Sin(angle)+.033f*Cos(wind+ring);
                            float a=along*width,b=away*depth;
                            float dx=ca*a+sa*b,dz=ca*b-sa*a;
                            float dy=height*(y+.151f*Sin(2*angle+wind)+.23f*along+.043f*Cos(5*angle+wind));
                            // An anchor under the pivot is insufficient on a
                            // cliff. Bury the whole lower rim in the actual
                            // triangle and bevel the exposed shoulder down to it.
                            var q=p+new Vector3(dx,dy,dz);
                            float bedY=BedUnder(q);
                            float fall=Max(0,p.y-bedY-lift);
                            float shoulder=ring switch{0=>1f,1=>.89f,2=>.71f,_=>.55f};
                            q.y-=Max(fall*shoulder,fall-height*.29f);
                            if(ring==0)q.y=Min(q.y,bedY-.113f);
                            vertices.Add(q);
                            Color shale=paint*(ring switch{0=>.41f,1=>.67f,2=>.85f,_=>1f});
                            shale.a=ring==3?.29f+.13f*Sin(angle+wind):.06f;
                            tint.Add(shale);
                        }
                        if(ring==0)continue;
                        int band=start+ring*slices;
                        for(int j=0;j<slices;j++)
                        {
                            int a=band+j,b=band+(j+1)%slices;
                            Quad(a-slices,a,b-slices,b);
                        }
                    }
                    int cap=vertices.Count;
                    vertices.Add(p+Vector3.up*height);
                    paint.a=.41f;tint.Add(paint);
                    vertices.Add(p-Vector3.up*(height*1.52f));
                    paint.a=0;tint.Add(paint);
                    for(int j=0;j<slices;j++)
                    {
                        indices.Add(cap-slices+j);indices.Add(cap);indices.Add(cap-slices+(j+1)%slices);
                        indices.Add(start+j);indices.Add(start+(j+1)%slices);indices.Add(cap+1);
                    }
                }
                void Seam(float side,float run,float span,float height,float rake,int chips)
                {
                    float turn=(west?0:1.57f)+rake;
                    Vector3 p=Anchor(side,run);
                    Stone(p,span,.62f*span,height,turn);
                    if(height>.68f)
                    {
                        var shelf=p;
                        shelf[west?2:0]+=(side>0?1:-1)*.16f;
                        Stone(shelf,span*.81f,span*.59f,height*.69f,turn+.11f,height*.39f);
                    }
                    for(int k=0;k<chips;k++)
                    {
                        float length=(.16f+.3f*stream.Roll())*Min(1,span);
                        float lane=Max(2.4f,Abs(side)-.44f-stream.Roll()*.82f);
                        var q=Anchor(side<0?-lane:lane,run+.55f+stream.Roll()*1.6f);
                        Stone(q,length,length*(.51f+.4f*stream.Roll()),length*.64f,turn+stream.Roll()*2.9f);
                    }
                }
                bool remote=west || direction>0;
                Seam(-hand*3.5f,remote?2.31f:1.5f,1.25f,.91f,-hand*.32f,5);
                if(!remote)Seam(-hand*4.52f,2.92f,1.53f,.61f,hand*.28f,3);
                Seam(hand*3.6f,1.09f,.83f,remote?.91f:.63f,hand*.12f,2);
                Seam(hand*4.32f,remote?3.2f:mine?4.31f:4.94f,1.37f,.79f,-hand*.47f,5);
                Seam(-hand*3.54f,5.18f,.58f,.27f,hand*.54f,4);
                Brush(-hand*3.06f,3.14f,.74f);
                Brush(-hand*3.46f,3.73f,.44f);
                Brush(hand*3.42f,5.17f,.63f);
                Brush(hand*4.02f,5.93f,.35f);
                Brush(hand*2.89f,2.33f,.57f);
                Brush(-hand*3.34f,5.61f,.39f);
                Brush(-hand*4.13f,4.12f,.52f);
                // Break up the roofline on just one side. Step down through
                // a series of thinner ledges to plants rooted in their cracks.
                Seam(hand*5.84f,1.55f,1.07f,.38f,-hand*.68f,3);
                Seam(hand*5.66f,2.14f,.75f,.31f,hand*.41f,3);
                Seam(-hand*5.53f,1.12f,1.14f,.44f,-hand*.48f,2);
                Seam(-hand*4.53f,1.75f,.81f,.54f,hand*.6f,3);
                Brush(hand*5.31f,1.86f,.71f);
                Brush(hand*5.66f,2.32f,1.09f);
                Brush(hand*5.81f,2.51f,.69f);
                Brush(-hand*5.07f,1.41f,.85f);
                Brush(-hand*5.36f,1.61f,.47f);
                Brush(-hand*3.24f,2.91f,.68f);
            }
            yield return 0;
            Outcrops(false,-1,mine?1:-1);
            yield return 0;
            Outcrops(mine,mine?-1:1,mine?-1:1);
            yield return 0;
            var mesh=new Mesh{name=mine?"Gannet shale bank":"Morrow karst bank"};
            mesh.SetVertices(vertices);mesh.SetColors(tint);mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            built(mesh);
            yield return 0;
            var slope=new GameObject(mesh.name);
            slope.transform.SetParent(parent,false);
            slope.AddComponent<MeshFilter>().sharedMesh=mesh;
            slope.AddComponent<MeshCollider>().sharedMesh=mesh;
            var renderer=slope.AddComponent<MeshRenderer>();
            renderer.enabled=UseBedMaterial(renderer);
        }
    }
}
