using BelowTheSurface.Inventory;
using UnityEngine;
using System.Collections.Generic;

namespace BelowTheSurface.Player
{
    public sealed partial class FirstPersonBodyVisuals
    {
        internal Transform Costume=>body;
        internal Transform CarriedModel=>field==0 ? held : field<3 ? weapon : null;
        internal Transform MissingHand=>left.glove;
        byte field,lastCut,previousTool;
        Transform projectile;
        float cutAt=-10;
        Vector3 point;
        Transform weapon;
        MeshFilter weaponMesh;
        Mesh blade,harpoon,thornBlade,leafHarpoon;
        MeshFilter projectileMesh;
        MeshRenderer weaponRenderer,projectileRenderer;
        Material thornWrap,leafWrap;
        Material[] thornFinish,leafFinish;
        byte forgeMask;
        Material[] steel;
        ParticleSystem arcs;

        internal void SetField(byte state,byte swing,Vector3 tip,Vector3 axis,bool knifeOut=false,byte forge=0)
        {
            forgeMask=forge;
            if(swing!=lastCut)
            {
                lastCut=swing;
                cutAt=Time.time;
                DiveAudio.Play("Edge",.56f,transform.position);
            }
            if(state==5 && previousTool!=5) DiveAudio.Play("ReelSteel",.63f,transform.position);
            point=previousTool>=3 && state>=3 ? Vector3.Lerp(point,tip,1-Mathf.Exp(-34*Time.deltaTime)) : tip;
            previousTool=state;
            field=state<3 ? state : knifeOut ? (byte)1 : (byte)0;
            if(weapon && field==0 && weapon.gameObject.activeSelf) weapon.gameObject.SetActive(false);
            if (state>=3 && axis.sqrMagnitude>.1f)
            {
                EnsureWeapon();
                if (!projectile)
                {
                    projectile=new GameObject("Thrown spear").transform;
                    projectile.SetParent(transform,false);
                    projectileMesh=projectile.gameObject.AddComponent<MeshFilter>();
                    projectileRenderer=projectile.gameObject.AddComponent<MeshRenderer>();
                }
                FitWeapon(projectileMesh,projectileRenderer,false);
                projectile.gameObject.SetActive(true);
                projectile.SetPositionAndRotation(point-axis*1.04f,Quaternion.LookRotation(axis));
            }
            else if (projectile && projectile.gameObject.activeSelf) projectile.gameObject.SetActive(false);
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) ChargeEffect();
        }

        void ChargeEffect()
        {
            bool spark=field==0 && held && held.gameObject.activeInHierarchy && (heldAppearance & FishCatch.ElectricFlag)!=0;
            if(!spark)
            {
                if(arcs && arcs.isPlaying) arcs.Stop();
                return;
            }
            if(!arcs)
            {
                arcs=new GameObject("Static discharge").AddComponent<ParticleSystem>();
                arcs.transform.SetParent(body,false);
                var m=arcs.main;
                m.startColor=new Color(.32f,.85f,1);
                m.startSize=.013f; m.startLifetime=.16f; m.maxParticles=12; m.startSpeed=.44f;
                var shape=arcs.shape; shape.shapeType=ParticleSystemShapeType.Sphere; shape.radius=.075f;
                var emit=arcs.emission; emit.rateOverTime=21;
                var draw=arcs.GetComponent<ParticleSystemRenderer>();
                draw.renderMode=ParticleSystemRenderMode.Stretch;
                draw.lengthScale=3;
                draw.sharedMaterial=new Material(Resources.Load<Shader>("DiveBubbles"));
            }
            arcs.transform.position=held.position;
            if(!arcs.isPlaying) arcs.Play();
        }

        // Seamless detail maps for the dark shaft, hammered bronze, satin
        // steel and woven grip. Alpha controls the polish of each surface.
        static Texture2D FinishMap(int material)
        {
            const int n=128;
            var map=new Texture2D(n,n,TextureFormat.RGBA32,true){name="Marine finish "+material,anisoLevel=4};
            var pixels=new Color32[n*n];
            var dice=new System.Random(733+material);
            for(int y=0;y<n;y++)
            for(int x=0;x<n;x++)
            {
                float u=x*(2*Mathf.PI/n),v=y*(2*Mathf.PI/n);
                float streak=Mathf.Sin(19*u+Mathf.Sin(v*2)+.6f*Mathf.Sin(3*u+v));
                float grain=(float)dice.NextDouble();
                float weave=Mathf.Sin(8*u+6*v)*Mathf.Sin(8*u-6*v);
                float tarnish=Mathf.Sin(4*u+Mathf.Sin(3*v))*Mathf.Cos(2*v-u);
                float tone=material switch {
                    0=>.8f+.13f*streak+.07f*Mathf.Sin(6*u+Mathf.Sin(v)),
                    1=>.85f+.1f*tarnish+.05f*streak,
                    2=>.91f+.05f*streak+.04f*Mathf.Sin(u*47+Mathf.Sin(v)),
                    _=>.74f+.21f*weave+.07f*streak };
                tone+=(grain-.5f)*.095f;
                if(material==2)
                {
                    // Reserve one side of the atlas for the bright honing bevel.
                    float bevel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.66f,.78f,x/(float)n));
                    tone=tone*(.74f+.24f*bevel)+.12f*bevel;
                }
                float salt=material==1 ? Mathf.SmoothStep(0,.46f,Mathf.InverseLerp(.73f,1,tarnish+grain*.16f)) : 0;
                pixels[y*n+x]=new Color(tone-salt,tone,tone+salt,.69f+.29f*grain-salt);
            }
            map.SetPixels32(pixels);
            map.Apply(true,true);
            return map;
        }

        void EnsureWeapon()
        {
            if(!weapon)
            {
                weapon=new GameObject("Tide cutter").transform;
                weapon.SetParent(transform,false);
                weaponMesh=weapon.gameObject.AddComponent<MeshFilter>();
                steel=new Material[4];
                Color[] tones={new Color32(33,65,78,255),new Color32(221,143,52,255),
                    new Color32(181,222,233,255),new Color32(37,181,172,255)};
                for(int i=0;i<4;i++)
                {
                    steel[i]=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=tones[i]};
                    steel[i].mainTexture=FinishMap(i);
                    steel[i].EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
                    steel[i].SetFloat("_SmoothnessTextureChannel",1);
                    steel[i].SetFloat("_Smoothness",i==3?.24f:i==2?.68f:.51f);
                    steel[i].SetFloat("_Metallic",i==2?.32f:.14f);
                    // Painted bounce keeps the bevel and grip legible on the shaded side.
                    steel[i].EnableKeyword("_EMISSION");
                    steel[i].SetTexture("_EmissionMap",steel[i].mainTexture);
                    steel[i].SetVector("_EmissionColor",(Vector4)tones[i].linear*(i==2?.29f:i==3?.31f:.21f));
                }
                weaponRenderer=weapon.gameObject.AddComponent<MeshRenderer>();
                if(!ThirdPerson) ShadeGear(weapon);
            }
        }

        void FitWeapon(MeshFilter holder, MeshRenderer surface, bool knife)
        {
            bool made=(forgeMask & (knife?1:2))!=0;
            ref Mesh model=ref (knife ? ref (made ? ref thornBlade : ref blade) : ref (made ? ref leafHarpoon : ref harpoon));
            if(!model) model=Forge(!knife,made);
            if(holder.sharedMesh==model)return;
            holder.sharedMesh=model;
            if(!made) { surface.sharedMaterials=steel; return; }
            ref Material[] finish=ref (knife ? ref thornFinish : ref leafFinish);
            if(finish==null)
            {
                var dye=knife ? new Color32(223,106,255,255) : new Color32(65,249,180,255);
                // Polished plant resin follows the satin bevel grain, even on the long tines.
                var wrap=new Material(steel[2]) {color=dye};
                wrap.SetColor("_EmissionColor",((Color)dye).linear*.64f);
                if(knife)thornWrap=wrap; else leafWrap=wrap;
                finish=new[]{steel[0],steel[1],steel[2],wrap};
            }
            surface.sharedMaterials=finish;
        }

        void FieldPose(Vector3 eye,Quaternion sight,bool hide)
        {
            EnsureWeapon();
            bool knife=field==1;
            FitWeapon(weaponMesh,weaponRenderer,knife);
            weapon.gameObject.SetActive(!hide);
            float cut=Mathf.Sin(Mathf.PI*Mathf.Clamp01((Time.time-cutAt)/.43f));
            Vector3 grip=eye+sight*Framed(new Vector3(.274f-cut*(knife?.34f:.15f),-.245f+.086f*cut,.39f+.28f*cut));
            Reach(right,grip,sight*Quaternion.Euler(-84,-12,-35),1,.9f);
            if(!knife) Reach(left,grip+sight*new Vector3(-.15f,-.012f,.29f),sight*Quaternion.Euler(-84,12,55),.93f,.8f);
            var rot=sight*(knife?Quaternion.Euler(-56+46*cut,-18-32*cut,-22):Quaternion.Euler(-9,-19+11*cut,12));
            weapon.SetPositionAndRotation(right.glove.TransformPoint(Palm(1)),rot);
        }

        // Swept steel bevels, diamond-section fuller, guard, cord wraps and brass ferrules.
        static Mesh Forge(bool longShaft,bool crafted)
        {
            var v=new List<Vector3>();
            var uv=new List<Vector2>();
            var tris=new[]{new List<int>(),new List<int>(),new List<int>(),new List<int>()};
            void Shape(int surface,int n,params (float z,float x,float y,float shift)[] rings)
            {
                int first=v.Count;
                for(int j=0;j<rings.Length;j++)
                {
                    var r=rings[j];
                    for(int i=0;i<=n;i++)
                    {
                        float a=i*Mathf.PI*2/n;
                        uv.Add(new Vector2((float)i/n,r.z*9));
                        v.Add(new Vector3(r.shift+r.x*Mathf.Cos(a),r.y*Mathf.Sin(a),r.z));
                        if(j==0 || i==n) continue;
                        int l=first+(j-1)*(n+1)+i,h=l+1;
                        tris[surface].AddRange(new[]{l,h,h+n+1,l,h+n+1,l+n+1});
                    }
                }
            }
            void Band(int m,float z,float w,float radius)
            {
                Shape(m,14,(z,0,0,0),(z+.002f,radius,radius,0),(z+w-.002f,radius,radius,0),(z+w,0,0,0));
            }
            float back=longShaft?-.57f:-.112f, guard=longShaft?.71f:.114f;
            Band(0,back,guard-back+.035f,.018f);
            Band(1,back-.009f,.033f,.023f);
            for(int j=0;j<13;j++) Band(j%4==0?1:3,-.086f+.014f*j,.0138f,.021f);
            if(longShaft) { Band(3,.238f,.17f,.02f); Band(1,.232f,.014f,.023f); Band(1,.407f,.016f,.023f); }
            float g=guard;
            // Double ferrules, relief bands and a flared weighted pommel.
            Shape(1,20,(back-.029f,0,0,0),(back-.025f,.019f,.019f,0),(back-.014f,.026f,.026f,0),(back+.012f,.021f,.021f,0));
            Band(0,back-.011f,.008f,.026f);
            Band(3,back+.012f,.007f,.024f);
            for(int j=0;j<2;j++)
            {
                float baseZ=j==0?-.093f:.093f;
                Band(1,baseZ,.016f,.024f);
                Band(0,baseZ+.004f,.007f,.025f);
            }
            if(longShaft)
            {
                for(int k=0;k<4;k++)
                {
                    float offset=k*Mathf.PI*.5f;
                    // Long raised splines run down the lacquered shaft.
                    for(int s=0;s<2;s++)
                    {
                        float z=s==0?.434f:-.51f;
                        int baseIndex=v.Count;
                        Shape(k%2==0?1:3,6,(z,0,0,.017f),(z+.024f,.003f,.003f,.018f),
                            (z+(s==0?.205f:.34f),.003f,.003f,.018f),(z+(s==0?.226f:.37f),0,0,.017f));
                        for(int i=baseIndex;i<v.Count;i++) v[i]=Quaternion.AngleAxis(offset*Mathf.Rad2Deg,Vector3.forward)*v[i];
                    }
                }
                Shape(1,18,(g-.064f,.019f,.019f,0),(g-.048f,.028f,.028f,0),(g+.018f,.035f,.032f,0),(g+.042f,.023f,.018f,0));
                Band(3,g-.031f,.024f,.032f);
                Band(0,g+.004f,.014f,.036f);
            }
            else
            {
                Shape(1,18,(g-.016f,.024f,.022f,0),(g,.072f,.026f,-.008f),(g+.013f,.069f,.024f,-.008f),(g+.023f,.034f,.016f,0));
                Shape(0,18,(g+.002f,.074f,.027f,-.008f),(g+.009f,.073f,.027f,-.008f));
                Shape(1,10,(g,0,0,-.068f),(g+.012f,.012f,.011f,-.069f),(g+.037f,.008f,.009f,-.074f),(g+.045f,0,0,-.071f));
            }
            // Separate grind faces keep the cutting edges crisp. The knife has
            // a swept clip point, the lance a symmetrical leaf and recurved barbs.
            var profile=longShaft
                ? new[]{(0f,.021f,0f),(.06f,.045f,0f),(.119f,.052f,0f),(.224f,.029f,0f),(.33f,0f,0f)}
                : new[]{(.012f,.029f,0f),(.051f,.039f,0f),(.167f,.037f,.003f),(.239f,.031f,.009f),(.285f,.018f,.013f),(.33f,0f,.029f)};
            float[] cuts={-1,-.69f,-.24f,-.13f,.13f,.24f,.69f,1};
            float[] relief={0,.58f,1,.82f,.82f,1,.58f,0};
            foreach(int face in new[]{-1,1})
            for(int i=0;i<7;i++)
            {
                int section=i==3 ? 3 : i==2 || i==4 ? 0 : 2;
                int first=v.Count;
                for(int j=0;j<profile.Length;j++)
                {
                    var (z,w,c)=profile[j];
                    for(int k=i;k<=i+1;k++)
                    {
                        float x=cuts[k]*w+c;
                        v.Add(new Vector3(x,face*relief[k]*Mathf.Min(.014f,w*.46f),g+z));
                        float across=i==0 || i==6 ? .82f+.12f*(k-i) : .31f+x*5;
                        uv.Add(new Vector2(across,z*3));
                    }
                    if(j==0)continue;
                    int a=first+(j-1)*2;
                    tris[section].AddRange(face>0 ? new[]{a,a+2,a+1,a+1,a+2,a+3} : new[]{a,a+1,a+2,a+1,a+3,a+2});
                }
            }
            foreach(int sign in new[]{-1,1})
            {
                if(longShaft)
                {
                    Shape(2,6,(g+.017f,0,0,sign*.091f),(g+.085f,.011f,.009f,sign*.076f),
                        (g+.14f,.016f,.013f,sign*.051f),(g+.196f,0,0,sign*.024f));
                    Shape(1,6,(g+.049f,0,0,sign*.084f),(g+.106f,.006f,.012f,sign*.067f),(g+.159f,0,0,sign*.042f));
                }
                else if(sign==1)
                    for(int k=0;k<6;k++)
                    {
                        float t=g+.056f+k*.014f;
                        Shape(2,4,(t,0,0,.037f),(t+.004f,.006f,.003f,.039f),(t+.013f,0,0,.037f));
                    }
            }
            if(crafted)
            {
                // Recurved leaves grow from the ferrule. Their raised ribs sit proud
                // of the folded faces so the inlay reads from either side.
                foreach(int s in new[]{-1,1})
                {
                    if(longShaft)
                    {
                        Shape(3,10,(g-.025f,0,0,.018f*s),(g+.012f,.016f,.012f,.043f*s),
                            (g+.068f,.019f,.014f,.079f*s),(g+.127f,.013f,.009f,.103f*s),
                            (g+.167f,.006f,.005f,.106f*s),(g+.201f,0,0,.095f*s));
                        Shape(1,8,(g+.002f,0,0,.029f*s),(g+.058f,.006f,.019f,.075f*s),
                            (g+.121f,.005f,.015f,.101f*s),(g+.168f,0,0,.107f*s));
                        Shape(2,8,(g+.093f,0,0,.096f*s),(g+.13f,.004f,.006f,.111f*s),
                            (g+.168f,.002f,.003f,.11f*s),(g+.201f,0,0,.095f*s));
                    }
                    else
                    {
                        Shape(3,10,(g-.003f,0,0,.035f*s),(g+.017f,.019f,.012f,.06f*s),
                            (g+.046f,.014f,.01f,.079f*s),(g+.079f,.006f,.007f,.091f*s),
                            (g+.117f,0,0,.082f*s));
                        Shape(1,8,(g+.013f,0,0,.054f*s),(g+.031f,.006f,.018f,.071f*s),
                            (g+.065f,.003f,.011f,.088f*s),(g+.089f,0,0,.09f*s));
                    }
                }
                for(int i=0;i<3;i++)
                {
                    float t=g+.104f+i*.038f;
                    float x=longShaft?0:.003f+i*.001f;
                    Shape(3,8,(t,0,.012f,x),(t+.014f,.009f,.016f,x),(t+.034f,0,.011f,x));
                }
            }
            // Gold maker's lozenge inlaid into the central channel.
            Shape(1,4,(g+.044f,0,.011f,0),(g+.067f,.011f,.019f,0),(g+.102f,0,.011f,0));
            var mesh=new Mesh{name=crafted?(longShaft?"Airleaf spear":"Shadethorn knife"):longShaft?"Tide lance":"Reef knife"};
            mesh.SetVertices(v);
            mesh.SetUVs(0,uv);
            mesh.subMeshCount=4;
            for(int i=0;i<4;i++) mesh.SetTriangles(tris[i],i);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
