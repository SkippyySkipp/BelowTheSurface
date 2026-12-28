#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using BelowTheSurface.Inventory;
using BelowTheSurface.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BelowTheSurface.Multiplayer
{
    // Editor bridge to the actual cut map, suit rig and stage. Only the
    // picture is rendered. No session, player, save, listener or score.
    public sealed class MeridianRecording : IDisposable
    {
        public sealed class Beat
        {
            public readonly string id,role,text;
            public readonly float start,end;
            public Beat(string id,string role,string words,float start,float end)
            {this.id=id;this.role=role;text=words;this.start=start;this.end=end;}
        }
        public sealed class Reel
        {
            readonly CoopSession.Chapter cut;
            public readonly string chapter;
            public readonly int index;
            public readonly float length;
            public readonly List<Beat> beats=new();
            public bool Film=>cut!=null;
            public float Source(float edit)=>cut?.SourceTime(edit)??edit;
            internal Reel(CoopSession.Chapter scene,int number)
            {
                cut=scene;chapter=scene.id;index=number;length=scene.duration;
                foreach(var c in scene.cues)beats.Add(new Beat(c.voice,c.speaker,c.text,c.at,c.until));
            }
            internal Reel(string scene,string id,string words,float duration)
            {
                chapter=scene;index=-1;length=duration;
                beats.Add(new Beat(id,"Father",words,0,duration));
            }
        }
        public static List<Reel> Read()
        {
            var script=Resources.Load<TextAsset>("LastSignal/Script");
            if(!script)throw new InvalidOperationException("Missing LastSignal/Script");
            var result=new List<Reel>();
            var story=JsonUtility.FromJson<CoopSession.SignalScript>(script.text);
            for(int i=0;i<story.scenes.Length;i++)
            {
                var scene=story.scenes[i];
                if(!string.IsNullOrEmpty(scene.transmission))
                    result.Add(new Reel(scene.id,"MER_radio_"+scene.id,scene.transmission,9.6f));
                result.Add(new Reel(scene,i));
                if(scene.id==CoopSession.RegattaId)continue;
                int next=int.MaxValue;
                foreach(var following in story.scenes)
                    if(following.tier>scene.tier){next=following.tier;break;}
                foreach(var f in story.fragments)
                    if(f.tier>scene.tier && f.tier<next)result.Add(new Reel(scene.id,$"MER_log_T{f.tier:00}",f.text,8));
            }
            return result;
        }
        readonly Reel reel;
        Scene scene;
        MeridianStage stage;
        public MeridianRecording(Reel film)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || !film.Film)
                throw new InvalidOperationException("Picture preview requires a cutscene in Edit mode.");
            reel=film;
            scene=EditorSceneManager.NewPreviewScene();
            try
            {
                stage=new MeridianStage();
                stage.PrepareRecording(scene,film.index);
            }
            catch{Dispose();throw;}
        }
        public RenderTexture Frame(float edit,float jaw)=>stage.RecordingFrame(reel.index,reel.Source(edit),jaw);
        public void Dispose()
        {
            try{stage?.Dispose();}
            finally
            {
                stage=null;
                if(scene.IsValid())EditorSceneManager.ClosePreviewScene(scene);
                scene=default;
            }
        }
    }
    internal sealed partial class MeridianStage
    {
        internal void PrepareRecording(Scene scene,int chapter)
        {
            SceneManager.MoveGameObjectToScene(root,scene);
            lens.scene=scene;
            var body=root.AddComponent<FirstPersonBodyVisuals>();
            body.enabled=false;
            using(var view=new SerializedObject(body))
            {
                var model=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BelowTheSurface/Models/Player/Brassfin/Brassfin.fbx");
                if(!model)throw new InvalidOperationException("Missing Brassfin rig");
                view.FindProperty("diverModel").objectReferenceValue=model;
                view.ApplyModifiedPropertiesWithoutUndo();
            }
            var movie=Resources.Load<TextAsset>("LastSignal/Meridian");
            if(!movie)throw new InvalidOperationException("Missing LastSignal/Meridian");
            Load(movie.bytes,chapter,body,Resources.Load<SuitCatalog>("Pressure/Suits"));
            lens.enabled=false;
        }
        internal RenderTexture RecordingFrame(int chapter,float source,float jaw)
        {
            Speech=jaw;
            Draw(chapter,source,true,0);
            var prior=RenderTexture.active;
            try{lens.Render();}
            finally{RenderTexture.active=prior;}
            return Frame;
        }
    }
}
#endif
