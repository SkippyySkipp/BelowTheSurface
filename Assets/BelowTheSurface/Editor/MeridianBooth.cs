using System;
using System.Linq;
using BelowTheSurface.Multiplayer;
using UnityEditor;
using UnityEngine;

namespace BelowTheSurface.Editor
{
    // Independent of the voyage and network. No production save or microphone is opened.
    public sealed class MeridianBooth : EditorWindow
    {
        MeridianTake[] rows;
        string[] chapters;
        int chapter;
        string query="";
        bool missingOnly, dry;
        float lead=.75f;
        Vector2 scroll;
        double start;
        MeridianTake cue;
        GameObject booth;
        AudioSource channel;
        bool played;

        [MenuItem("Below The Surface/Meridian recording booth")]
        static void Open()=>GetWindow<MeridianBooth>("Meridian");
        void OnEnable()
        {
            Stop();
            rows=MeridianCast.Read()?.entries??Array.Empty<MeridianTake>();
            chapters=new[]{"All chapters"}.Concat(rows.Select(x=>x.chapter).Distinct()).ToArray();
            chapter=0;
        }
        void Stop()
        {
            if(booth)DestroyImmediate(booth);
            cue=null;
        }
        void OnDisable()=>Stop();
        void Begin(MeridianTake take)
        {
            Stop();
            cue=take;
            start=EditorApplication.timeSinceStartup+lead;
            played=false;
            if(!take.Approved(take.text))return;
            booth=new GameObject("Meridian audition"){hideFlags=HideFlags.HideAndDontSave};
            channel=booth.AddComponent<AudioSource>();
            channel.playOnAwake=false;
            channel.clip=Resources.Load<AudioClip>("LastSignal/Performances/"+take.stem);
            if(!dry && take.mix!="room")
            {
                booth.AddComponent<AudioLowPassFilter>().cutoffFrequency=take.mix=="radio"?4700:7400;
                booth.AddComponent<AudioHighPassFilter>().cutoffFrequency=take.mix=="radio"?190:100;
            }
        }
        void Update()
        {
            if(cue==null)return;
            var t=EditorApplication.timeSinceStartup-start;
            if(t>=cue.end-cue.start){Stop();Repaint();return;}
            if(!played && channel && channel.clip && t>=cue.offset)
            {
                played=true;
                channel.Play();
            }
            Repaint();
        }
        void OnGUI()
        {
            chapter=EditorGUILayout.Popup("Chapter",chapter,chapters);
            query=EditorGUILayout.TextField("Cue or words",query);
            missingOnly=EditorGUILayout.Toggle("Missing only",missingOnly);
            dry=EditorGUILayout.Toggle("Dry on next replay",dry);
            lead=EditorGUILayout.Slider("Lead-in",lead,0,4);
            if(GUILayout.Button("Stop and refresh"))OnEnable();
            if(cue!=null)
            {
                double at=EditorApplication.timeSinceStartup-start;
                EditorGUILayout.LabelField($"{cue.chapter}    {cue.start+at:000.00} s    /    {cue.end:000.00} s");
                EditorGUILayout.HelpBox(at<0?cue.previous:cue.role+"    "+cue.text,MessageType.Info);
                if(GUILayout.Button("Replay"))Begin(cue);
            }
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var r in rows)
            {
                if(chapter>0 && r.chapter!=chapters[chapter] || missingOnly && r.cleared ||
                    (r.id+" "+r.text).IndexOf(query,StringComparison.OrdinalIgnoreCase)<0)continue;
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField(r.id+"    "+(r.cleared?"Approved":"Awaiting human performance"),EditorStyles.boldLabel);
                EditorGUILayout.LabelField(r.text,EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(r.direction,EditorStyles.wordWrappedMiniLabel);
                if(GUILayout.Button($"{r.start:0.0}–{r.end:0.0}    {r.mix}    Play cue"))Begin(r);
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndScrollView();
        }
    }

    sealed class MeridianImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if(!assetPath.StartsWith("Assets/BelowTheSurface/Resources/LastSignal/Performances/",StringComparison.Ordinal))return;
            var importer=(AudioImporter)assetImporter;
            var settings=importer.defaultSampleSettings;
            settings.loadType=AudioClipLoadType.DecompressOnLoad;
            settings.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
            settings.compressionFormat=AudioCompressionFormat.PCM;
            importer.defaultSampleSettings=settings;
            importer.loadInBackground=true;
        }
    }
}
