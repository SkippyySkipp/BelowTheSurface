using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using BelowTheSurface.Inventory;
using BelowTheSurface.Player;
using Object = UnityEngine.Object;

namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class MeridianStage : IDisposable
    {
        readonly GameObject root = new("Last signal • soundstage");
        readonly Dictionary<string,Transform> props = new();
        readonly Dictionary<string,Material> paints = new();
        readonly List<Mesh> meshes = new();
        readonly Shader shader = Resources.Load<Shader>("LastSignal/Signal");
        readonly Camera lens;
        readonly AudioSource bed, fx;
        public readonly RenderTexture Frame;
        const int Layer = 30;
        static Vector3 V(float x,float y,float z) => new(x,y,z);

        public MeridianStage(bool field=false)
        {
            if(field)return;
            root.transform.position = Vector3.up * 4000;
            lens = Child("Lens",root.transform).AddComponent<Camera>();
            lens.cullingMask = 1 << Layer;
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.nearClipPlane = .012f;
            lens.farClipPlane = 150;
            lens.allowHDR = false;
            Frame = new RenderTexture(1920,1080,24) { antiAliasing=2 };
            lens.targetTexture = Frame;
            lens.enabled = false;
            bed = root.AddComponent<AudioSource>();
            fx = root.AddComponent<AudioSource>();
            bed.loop = true;
        }

        static GameObject Child(string name,Transform parent)
        {
            var go = new GameObject(name) { layer=Layer };
            go.transform.SetParent(parent,false);
            return go;
        }

        Material Paint(string id)
        {
            if(paints.TryGetValue(id,out var mat)) return mat;
            string tile=id switch {
                "Oak" or "Teak"=>"Oak", "Pine" or "Grass" or "Spruce" or "Sand" or "Lime" or "Brick"=>"Paper",
                "Suit" or "Ink" or "Scarf" or "Leather"=>"Canvas",
                "Portrait" or "Chart" or "Letter" or "Dial" or "Hull"=>id,
                "Skin" or "Rose" or "Hair" or "Grey" or "Wax" or "Cloud"=>"Paper", _=>"Alloy"
            };
            string rgb=id switch {
                "Pine"=>"195449","Spruce"=>"4C8263","Grass"=>"8DAD58","Sand"=>"D6B97A",
                "Coral"=>"E7644E","Brick"=>"A9432C","Slate"=>"435463","Kelp"=>"187B67","Lime"=>"FFE7BA",
                "Oak"=>"CC8043","Teak"=>"814727","Gold"=>"FFBA59","Ink"=>"1A3244",
                "Sea"=>"27929A","Red"=>"D95332","Skin"=>"E69D69","Hair"=>"50372F",
                "Grey"=>"AD988A","Lamp"=>"FF9730","Ice"=>"50FDF4","Stone"=>"436078",
                "Leather"=>"743F27","Rose"=>"A44E3E","Glass"=>"143A49","Scarf"=>"217C83","Suit"=>"F19430","Cloud"=>"FFDB93","Wax"=>"FFE7BC",_=>"FFFFFF"
            };
            ColorUtility.TryParseHtmlString("#"+rgb,out Color tint);
            mat=new Material(shader){ name=id };
            paints.Add(id,mat);
            mat.mainTexture=Resources.Load<Texture2D>("LastSignal/"+tile+"Color");
            mat.SetTexture("_Detail",Resources.Load<Texture2D>("LastSignal/"+tile+"Detail"));
            if(!mat.mainTexture || !mat.GetTexture("_Detail")) throw new InvalidDataException(tile);
            mat.SetColor("_Tint",tint);
            mat.SetFloat("_Star",id=="Cloud"?1:0);
            mat.SetFloat("_Skin",id=="Skin"?1:0); mat.SetFloat("_Metal",id=="Gold"?.87f:tile=="Alloy"?.39f:0);
            mat.SetFloat("_Glow",id switch {"Lamp" or "Ice" or "Cloud"=>1.8f,"Dial"=>.8f,_=>0});
            return mat;
        }

        // Blender exports one interleaved vertex stream per prop and surface.
        public void Load(byte[] data,int chapter,FirstPersonBodyVisuals wardrobe,SuitCatalog suits)
        {
            if(chapter==CoopSession.RegattaChapter){BuildPond();return;}
            ReadProps(data,chapter,false);
            Rig();
            DressDiver(chapter,wardrobe,suits);
            if(chapter is 0 or 2 or 3 or 5)BuildDrift(chapter);
            foreach(var mesh in meshes)mesh.UploadMeshData(true);
            if(chapter is 0 or 1 or 4 or 5)BuildCoast();
            bed.clip=Resources.Load<AudioClip>("DiveSounds/"+(chapter is 2 or 3 or 5?"Bubbles":"Swell"));
            lens.enabled=true;
        }

        void ReadProps(byte[] data,int chapter,bool field)
        {
            if(!shader || !shader.isSupported) throw new InvalidDataException("Signal shader unavailable");
            using var stream=new MemoryStream(data);
            using var reader=new BinaryReader(stream);
            while(stream.Position<stream.Length)
            {
                int start=(int)stream.Position;
                while(reader.ReadByte()!=10){}
                var pair=System.Text.Encoding.ASCII.GetString(data,start,(int)stream.Position-start-1).Split('|');
                int count=reader.ReadInt32(), indices=reader.ReadInt32();
                int offset=(int)stream.Position;
                stream.Seek(count*32+indices*4,SeekOrigin.Current);
                string id=pair[0];
                bool needed=field ? SiteProp(id,chapter) : id switch {
                    "Desk" or "Radio" or "Kit" or "Photo" or "Tuner" or "Knob"=>chapter is 0 or 1 or 4,
                    "Dock" or "Harbor" or "Practice" or "Case" or "Lid"=>chapter==0,
                    "Wheel" or "Binnacle"=>chapter is 0 or 5,
                    "Father" or "Sleeve" or "BootL" or "BootR" or "Head" or "Eyes" or "Lip" or "Mouth"=>chapter is 0 or 5,
                    "Wreck" or "Salvage"=>chapter==2,
                    "Beacon" or "Instrument" or "Supply" or "Takeup"=>chapter is 2 or 3,
                    "Gate" or "Vault" or "Iris"=>chapter is 3 or 5,
                    "Atlas"=>chapter==3,"Vista" or "Reef"=>chapter is 0 or 3 or 5,
                    "Ray"=>chapter is 0 or 2 or 3 or 5,
                    // The archived diver batches are superseded by the player's Skiff rig.
                    _=>false
                };
                if(!needed)continue;
                if(!props.TryGetValue(id,out var parent))props[id]=parent=Child(id,root.transform).transform;
                var go=Child(pair[1],parent);
                if(field)go.layer=0;
                var mesh=new Mesh { name=id+" "+pair[1],indexFormat=IndexFormat.UInt32 };
                meshes.Add(mesh);
                mesh.SetVertexBufferParams(count,new VertexAttributeDescriptor(VertexAttribute.Position),
                    new VertexAttributeDescriptor(VertexAttribute.Normal),
                    new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2));
                mesh.SetVertexBufferData(data,offset,0,count*32);
                int[] triangles=new int[indices];
                Buffer.BlockCopy(data,offset+count*32,triangles,0,indices*4);
                mesh.triangles=triangles;
                mesh.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.sharedMaterial=Paint(pair[1]);
                if(id=="Ray")
                {
                    var block=new MaterialPropertyBlock();
                    block.SetFloat("_Wing",1);
                    renderer.SetPropertyBlock(block);
                    mesh.bounds=new Bounds(Vector3.zero,new Vector3(12,6,14));
                }
            }
        }

        static readonly string[] Cues={"","GaleRadio","HullStress","Below","Regulator","Timber","Splash","EchoBlip","PressureVent"};
        int lastSound=-1;
        internal float Speech;
        public void Draw(int chapter,float t,bool paused,float volume)
        {
            bed.volume=volume*.32f;fx.volume=volume*.61f;
            foreach(var source in sources ??= (engine?new[]{bed,fx,engine}:new[]{bed,fx}))
            {
                if(paused)source.Pause();
                else if(!source.isPlaying) { source.UnPause(); if(source!=fx && !source.isPlaying)source.Play(); }
            }
            if(chapter==CoopSession.RegattaChapter)
            {
                Afterword(t);
                int tap=t<9.78f?0:t<10.16f?1:t<10.61f?2:t<17.88f?3:4;
                if(!paused && lastSound!=tap)
                {
                    lastSound=tap;
                    if(tap>0){fx.clip=Resources.Load<AudioClip>("LastSignal/Frequency/KeyTap");if(fx.clip)fx.Play();}
                }
                return;
            }
            int sound=chapter switch {
                0 when t>=127=>6,0 when t>=115=>0,0 when t>=85=>1,0 when t<4=>5,
                1 when t>=17=>1,2 when t>=105=>7,2 when t>=7=>2,3 when t>=25=>3,
                4 when t>=3=>1,5 when t<35=>4,5 when t<38=>8,5 when t>=183=>6,
                5 when t>=125 && t<155=>3,_=>0};
            if(lastSound!=sound && !paused)
            {
                lastSound=sound;
                fx.Stop();
                if(sound>0)
                {
                    fx.clip=Resources.Load<AudioClip>(sound switch {
                        1=>"LastSignal/Frequency/Squelch",
                        _=>"DiveSounds/"+Cues[sound] });
                    if(fx.clip){fx.time=0;fx.Play();}
                }
            }
            Direct(chapter,t);
            if(engine)engine.volume=.24f*power*volume;
            if(chapter==5)bed.volume=volume*.32f*(1-Window(t,34,36,155,157));
            if(chapter==0)bed.volume=volume*.36f*(1-Ease(t,126,128));
        }
        AudioSource[] sources;
        static void Release(Object temporary)
        {
            if(Application.isPlaying)Object.Destroy(temporary);
            else Object.DestroyImmediate(temporary);
        }

        public void Dispose()
        {
            if(root)root.SetActive(false);
            if(lens){lens.enabled=false;lens.targetTexture=null;}
            if(Frame){Frame.Release();Release(Frame);}
            if(scatter)Release(scatter);
            if(clouds)Release(clouds);
            if(islands)Release(islands);
            foreach(var mesh in meshes)Release(mesh);
            foreach(var mat in paints.Values)Release(mat);
            if(root)Release(root);
        }
    }
}
