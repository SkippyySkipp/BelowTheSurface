using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using BelowTheSurface.Multiplayer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Beat=BelowTheSurface.Multiplayer.MeridianRecording.Beat;
using Reel=BelowTheSurface.Multiplayer.MeridianRecording.Reel;

namespace BelowTheSurface.Editor
{
    // The screenplay supplies the clock and words, even for missing or stale takes.
    // This tool never writes a file, changes approval or uses an active session.
    public sealed class MeridianBooth : EditorWindow
    {
        [Serializable] internal sealed class Note
        {
            public string id="",location="",source="",selected="",digest="",qa="";
        }
        [Serializable] sealed class Sheet {public Note[] entries=Array.Empty<Note>();}

        internal sealed class Line
        {
            public Reel reel;
            public Beat cue;
            public Note note;
            public MeridianTake take;
            public AudioClip clip;
            public string issue,warning;
            public string Actor=>cue.role=="Son"?"Son":"Dad";
            public string Kind=>reel.Film?"Scene":cue.id.StartsWith("MER_log_",StringComparison.Ordinal)?"Log":"Radio";
            public string Status=>issue??(warning!=null?"Review levels":"Ready");
            public string Words=>cue.id+" "+cue.role+" "+cue.text+" "+take?.direction+" "+note?.location;
            public float[] peaks;
            public float peak,signal;
            public bool Fits(int filter)=>filter==0 || (filter==1?issue!=null:filter==2?issue!=null || warning!=null:clip);
            public bool Heard(int who)=>who==0 || who==1 && Actor=="Dad" || who==2 && Actor=="Son";
            public int Sample(float edit)
            {
                if(!clip || issue!=null)return -1;
                float elapsed=edit-(cue.start+take.offset);
                if(edit>=cue.end || elapsed<0 || elapsed>=take.duration)return -1;
                int frame=Mathf.FloorToInt(elapsed*clip.frequency);
                return frame<clip.samples?frame:-1;
            }
            public float Mouth(float edit)=>Sample(edit)<0?0:take.Pose(edit-cue.start-take.offset);

            internal static string Hash(byte[] bytes)
            {
                using var sha=SHA256.Create();
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
            }
            internal string Validate()
            {
                if(take==null)return "Missing manifest entry";
                var t=take;
                if(t.chapter!=reel.chapter || t.id!=cue.id || t.role!=cue.role || t.actor!=Actor ||
                    (Actor=="Son")!=cue.id.Contains("_SON_"))return "Wrong chapter or actor";
                if(t.text!=cue.text || t.revision!=Hash(Encoding.UTF8.GetBytes(Actor+"\n"+cue.text)).Substring(0,16))
                    return "Script revision changed";
                if(!Mathf.Approximately(t.start,cue.start) || !Mathf.Approximately(t.end,cue.end) ||
                    !float.IsFinite(t.offset+t.duration) || t.offset<0 || t.duration<0 ||
                    t.duration+t.offset>cue.end-cue.start+.001f)return "Timing outside edit";
                if(t.stem!=cue.id+"_en" || t.stem.Any(c=>!char.IsLetterOrDigit(c) && c!='_'))return "Check file stem";
                string mix=!reel.Film || reel.chapter=="signal"?"radio":cue.role=="Recorder"?"recorder":"room";
                if(t.mix!=mix)return "Wrong perspective";
                if(!t.cleared && !t.imported)return "Awaiting performance";
                if(!t.Approved(cue.text))return "Unavailable in game";
                return null;
            }
            internal void Resolve()
            {
                issue=Validate();
                if(issue!=null)return;
                string path="Assets/BelowTheSurface/Resources/LastSignal/Performances/"+take.stem+".wav";
                if(!File.Exists(path)){issue="File missing";return;}
                if(!string.IsNullOrEmpty(note?.digest) && !string.Equals(note.digest,Hash(File.ReadAllBytes(path)),StringComparison.OrdinalIgnoreCase))
                {issue="File changed since import";return;}
                var a=AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if(!a || a.samples<=0 || Mathf.Abs(a.length-take.duration)>.025f || a.length+take.offset>cue.end-cue.start+.001f)
                {issue="Check imported duration";return;}
                if(a.frequency!=48000 || a.channels!=1){issue="Expected 48 kHz mono";return;}
                clip=a;
                if(clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
                Measure();
            }
            internal void Measure()
            {
                if(!clip || peaks!=null)return;
                if(clip.loadState==AudioDataLoadState.Failed){issue="Audio failed to load";return;}
                if(clip.loadState!=AudioDataLoadState.Loaded)return;
                var pcm=new float[clip.samples];
                if(!clip.GetData(pcm,0)){warning="PCM unavailable";peaks=Array.Empty<float>();return;}
                peaks=new float[256];
                double energy=0;
                int hot=0;
                for(int n=0;n<pcm.Length;n++)
                {
                    float a=Mathf.Abs(pcm[n]);
                    int k=(int)((long)n*peaks.Length/pcm.Length);
                    peaks[k]=Mathf.Max(a,peaks[k]);peak=Mathf.Max(a,peak);
                    energy+=a*a;
                    if(a>=.999f)hot++;
                }
                signal=Mathf.Sqrt((float)(energy/pcm.Length));
                if(hot>0)warning=$"{hot} samples at full scale";
                else if(peak<.025f)warning="Very low signal";
                else if(peak>.94f)warning="Little peak headroom";
                else if(Mathf.Abs(pcm[0])>.018f || Mathf.Abs(pcm[pcm.Length-1])>.018f)warning="Check edge clicks";
                else if(Actor=="Dad" && (take.jaw==null || take.jaw.Length<2 || !take.jaw.Any(v=>v>.02f)))
                    warning="Check mouth curve";
            }
        }

        internal readonly List<Line> rows=new();
        readonly Dictionary<Beat,Line> lookup=new();
        readonly List<string> errors=new();
        string[] chapters={"All chapters"};
        string query="",pictureError;
        int chapter,filter,actor,listening;
        float volume=.85f,lead=.75f,cursor,first,last,nextPicture,audibleStart;
        bool dry,play,loop,picture;
        double anchor;
        Vector2 scroll,details;
        Line pick,sounding;
        MeridianRecording film;
        RenderTexture frame;
        AudioSource channel;
        Scene audioScene;
        static readonly string[] Filters={"All takes","Unavailable","Needs review","Playable"};
        static readonly string[] Roles={"Any actor","Dad","Son"};
        static readonly string[] Listen={"Both actors","Dad only","Son only","Captions only"};
        [MenuItem("Below The Surface/Meridian recording booth")]
        static void Open()=>GetWindow<MeridianBooth>("Meridian");
        void OnEnable()
        {
            minSize=new Vector2(740,480);
            EditorApplication.playModeStateChanged+=Transition;
            AssemblyReloadEvents.beforeAssemblyReload+=Release;
            Refresh();
        }
        void Transition(PlayModeStateChange change)
        {
            Release();
            if(change==PlayModeStateChange.EnteredEditMode)Refresh();
        }
        void OnDisable()
        {
            AssemblyReloadEvents.beforeAssemblyReload-=Release;
            EditorApplication.playModeStateChanged-=Transition;
            Release();
        }
        void Release()
        {
            Stop();
            if(channel)DestroyImmediate(channel.gameObject);
            if(audioScene.IsValid())EditorSceneManager.ClosePreviewScene(audioScene);
            audioScene=default;channel=null;
            DropFilm();
        }
        void DropFilm()
        {
            film?.Dispose();film=null;frame=null;pictureError=null;
        }
        internal void Refresh()
        {
            Release();
            var selected=pick?.cue.id;
            rows.Clear();errors.Clear();lookup.Clear();pick=null;
            try
            {
                var entries=MeridianCast.Read()?.entries??Array.Empty<MeridianTake>();
                var sheet=Resources.Load<TextAsset>("LastSignal/Dialogue");
                var notes=sheet?JsonUtility.FromJson<Sheet>(sheet.text).entries:Array.Empty<Note>();
                var ids=new HashSet<string>();
                var repeats=new HashSet<string>();
                foreach(var reel in MeridianRecording.Read())
                {
                    float prior=0;
                    foreach(var cue in reel.beats)
                    {
                        if(cue.start<prior || cue.start>=cue.end || cue.end>reel.length)errors.Add("Check edit in "+reel.chapter);
                        prior=cue.end;
                        if(cue.role=="Expedition" || string.IsNullOrEmpty(cue.role))
                        {
                            if(!string.IsNullOrEmpty(cue.id))errors.Add("Unexpected voice on a silent card");
                            continue;
                        }
                        if(string.IsNullOrEmpty(cue.id)){errors.Add("Unbound line in "+reel.chapter);continue;}
                        if(!ids.Add(cue.id))repeats.Add(cue.id);
                        var row=new Line{reel=reel,cue=cue,take=entries.FirstOrDefault(t=>t?.id==cue.id),
                            note=notes?.FirstOrDefault(t=>t?.id==cue.id)};
                        rows.Add(row);lookup.Add(cue,row);
                    }
                }
                foreach(var group in entries.Where(t=>t!=null).GroupBy(t=>t.id))
                {
                    if(!ids.Contains(group.Key))errors.Add("Unknown cue "+group.Key);
                    if(group.Count()>1)repeats.Add(group.Key);
                }
                foreach(var r in rows)
                {
                    if(repeats.Contains(r.cue.id)){r.issue="Duplicate ID";continue;}
                    try{r.Resolve();}catch(Exception ex){r.issue="Import error";errors.Add(r.cue.id+" "+ex.Message);}
                }
                chapters=new[]{"All chapters"}.Concat(rows.Select(r=>r.reel.chapter).Distinct()).ToArray();
                chapter=Mathf.Min(chapter,chapters.Length-1);
                Pick(rows.FirstOrDefault(r=>r.cue.id==selected)??rows.FirstOrDefault());
            }
            catch(Exception ex){errors.Add("Script unavailable. "+ex.Message);}
            Repaint();
        }
        internal void Pick(Line row)
        {
            Stop();
            if(row?.reel!=pick?.reel)DropFilm();
            pick=row;
            if(row==null)return;
            Range(false,false);cursor=row.cue.start;nextPicture=-1;
            details=default;
        }
        internal void Range(bool exchange,bool entire)
        {
            var beats=pick.reel.beats;
            int a=beats.IndexOf(pick.cue),z=a;
            if(exchange){a=Math.Max(0,a-1);z=Math.Min(beats.Count-1,z+1);}
            audibleStart=entire?0:beats[a].start;
            first=audibleStart-lead;
            last=entire?pick.reel.length:beats[z].end;
        }
        internal Beat Current()=>cursor>=last?null:pick?.reel.beats.FirstOrDefault(c=>cursor>=c.start && cursor<c.end);
        Line Active()=>Current() is Beat b && lookup.TryGetValue(b,out var l)?l:null;
        internal float Cursor=>cursor;
        internal void Seek(float edit)
        {
            cursor=Mathf.Clamp(edit,first,last);
            anchor=EditorApplication.timeSinceStartup-cursor;
            nextPicture=-1;Quiet();
        }
        void StartRange(bool exchange,bool entire)
        {
            Range(exchange,entire);
            Seek(first);play=true;
        }
        void Quiet()
        {
            if(channel){channel.Stop();channel.clip=null;}
            sounding=null;
        }
        void Stop(){play=false;Quiet();}
        void Voice(Line line)
        {
            int sample=line!=null && line.Heard(listening)?line.Sample(cursor):-1;
            if(sample<0 || volume<=0 || line.clip.loadState!=AudioDataLoadState.Loaded)
            {if(sounding!=null)Quiet();return;}
            if(!channel)
            {
                audioScene=EditorSceneManager.NewPreviewScene();
                var go=new GameObject("Meridian voice monitor"){hideFlags=HideFlags.HideAndDontSave};
                SceneManager.MoveGameObjectToScene(go,audioScene);
                channel=go.AddComponent<AudioSource>();
                channel.playOnAwake=false;channel.spatialBlend=0;
                go.AddComponent<AudioLowPassFilter>();go.AddComponent<AudioHighPassFilter>();
            }
            channel.volume=volume;
            if(line!=sounding)
            {
                Quiet();sounding=line;
                var low=channel.GetComponent<AudioLowPassFilter>();
                var high=channel.GetComponent<AudioHighPassFilter>();
                string mix=line.take.mix;
                low.enabled=high.enabled=!dry && mix!="room";
                low.cutoffFrequency=mix=="radio"?4700:7400;
                high.cutoffFrequency=mix=="radio"?190:100;
                channel.clip=line.clip;
                channel.timeSamples=sample;channel.Play();
            }
            else if(channel.isPlaying && Math.Abs(channel.timeSamples-sample)>.115f*line.clip.frequency)
                channel.timeSamples=sample;
        }
        void Update()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            foreach(var r in rows)
                if(r.clip && r.peaks==null && r.issue==null && r.clip.loadState!=AudioDataLoadState.Loading){r.Measure();Repaint();}
            if(!play || pick==null)return;
            cursor=(float)(EditorApplication.timeSinceStartup-anchor);
            if(cursor>=last)
            {
                if(loop)Seek(first);
                else{cursor=last;Stop();}
            }
            if(play && cursor>=audibleStart)Voice(Active());
            Repaint();
        }

        static readonly Color amber=new(.98f,.68f,.25f),teal=new(.24f,.79f,.73f);
        static string Clock(float t)=>(t<0?"−":"")+TimeSpan.FromSeconds(Math.Abs(t)).ToString(@"mm\:ss\.ff");
        static string Db(float level)=>level<=0?"−∞":(20*Mathf.Log10(level)).ToString("0.0");
        void Timeline()
        {
            float duration=pick.reel.length;
            var area=GUILayoutUtility.GetRect(10,34,GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(area,new Color(.11f,.13f,.15f));
            foreach(var cue in pick.reel.beats)
            {
                bool dad=cue.role!="Son";
                var r=new Rect(area.x+cue.start*area.width/duration,area.y+(dad?4:18),
                    Math.Max(1,(cue.end-cue.start)*area.width/duration-1),11);
                EditorGUI.DrawRect(r,lookup.ContainsKey(cue)?dad?amber:teal:Color.gray);
                if(pick.cue==cue)EditorGUI.DrawRect(new Rect(r.x,r.yMax,r.width,2),Color.white);
            }
            EditorGUI.DrawRect(new Rect(area.x+Mathf.Clamp01(cursor/duration)*area.width,area.y,2,area.height),Color.white);
            var e=Event.current;
            if(e.button==0 && (e.type==EventType.MouseDown || e.type==EventType.MouseDrag) && area.Contains(e.mousePosition))
            {
                Range(false,true);
                Seek((e.mousePosition.x-area.x)*duration/area.width);
                e.Use();Repaint();
            }
            var current=Current();
            var audible=Active();
            string code=$"Edit   {Clock(cursor)}    /    {Clock(duration)}";
            if(pick.reel.Film)code+="      Animation   "+Clock(pick.reel.Source(Mathf.Max(0,cursor)));
            EditorGUILayout.LabelField(code,EditorStyles.boldLabel);
            if(picture && pick.reel.Film)
            {
                var bounds=GUILayoutUtility.GetRect(50,Mathf.Clamp(position.height*.34f,132,360),GUILayout.ExpandWidth(true));
                if(Event.current.type==EventType.Repaint && pictureError==null)
                {
                    try
                    {
                        if(film==null)
                        {
                            film=new MeridianRecording(pick.reel);
                            if(play)anchor=EditorApplication.timeSinceStartup-cursor;
                        }
                        if(nextPicture<0 || play && cursor>=nextPicture || !frame || !play && nextPicture!=cursor)
                        {
                            frame=film.Frame(Mathf.Max(0,cursor),audible?.Mouth(cursor)??0);
                            nextPicture=play?cursor+.05f:cursor;
                        }
                    }
                    catch(Exception ex){DropFilm();pictureError=ex.Message;Repaint();}
                }
                if(frame)GUI.DrawTexture(bounds,frame,ScaleMode.ScaleToFit,false);
                if(pictureError!=null)GUI.Label(bounds,"Picture unavailable. "+pictureError,EditorStyles.wordWrappedLabel);
            }
            string caption=cursor<audibleStart?$"Lead-in   {audibleStart-cursor:0.0}s    "+(current?.text??""):
                current==null?cursor>=last?"End of selection":play?"Listening pause":"Paused":current.role+"    "+current.text;
            EditorGUILayout.HelpBox(caption,MessageType.None);
        }
        void Monitor()
        {
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Cue"))StartRange(false,false);
            using(new EditorGUI.DisabledScope(!pick.reel.Film))
            {
                if(GUILayout.Button("Exchange"))StartRange(true,false);
                if(GUILayout.Button("Scene"))StartRange(false,true);
            }
            if(GUILayout.Button(play?"Pause":"Resume"))
            {
                if(play)Stop();else{Seek(cursor>=last?first:cursor);play=true;}
            }
            if(GUILayout.Button("Replay")){Seek(first);play=true;}
            if(GUILayout.Button("Stop")){Stop();Seek(first);}
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();
            listening=EditorGUILayout.Popup(listening,Listen,GUILayout.Width(112));
            dry=GUILayout.Toggle(dry,"Dry",GUILayout.Width(46));
            if(EditorGUI.EndChangeCheck())Quiet();
            loop=GUILayout.Toggle(loop,"Loop",GUILayout.Width(55));
            GUILayout.Label("Level",GUILayout.Width(36));
            volume=GUILayout.HorizontalSlider(volume,0,1);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            using(new EditorGUI.DisabledScope(!pick.reel.Film))
                if(GUILayout.Toggle(picture,"Picture",GUILayout.Width(77))!=picture)
                {
                    picture=!picture;
                    if(!picture)DropFilm();
                }
            GUILayout.Label($"Lead-in   {lead:0.0}s",GUILayout.Width(83));
            lead=GUILayout.HorizontalSlider(lead,0,4);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            using(new EditorGUI.DisabledScope(play || cursor<=first))
                if(GUILayout.Button("− 40 ms",GUILayout.Width(68)))Seek(cursor-.04f);
            using(new EditorGUI.DisabledScope(play || cursor>=last))
                if(GUILayout.Button("+ 40 ms",GUILayout.Width(68)))Seek(cursor+.04f);
            GUILayout.Label(dry?"Dry monitor":"Story voice filters",EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
            Timeline();
        }
        void TakePanel(Line r)
        {
            var t=r.take;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(r.cue.id,EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"{r.Kind}   ·   {Clock(r.cue.start)} – {Clock(r.cue.end)}   ·   {r.Status}",EditorStyles.wordWrappedLabel);
            if(!string.IsNullOrEmpty(t?.previous))EditorGUILayout.LabelField("After    "+t.previous,EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField(r.cue.role+"    "+r.cue.text,EditorStyles.wordWrappedLabel);
            if(!string.IsNullOrEmpty(r.note?.location))EditorGUILayout.LabelField(r.note.location,EditorStyles.wordWrappedMiniLabel);
            if(!string.IsNullOrEmpty(t?.direction))EditorGUILayout.LabelField(t.direction,EditorStyles.wordWrappedLabel);
            if(t!=null)
            {
                EditorGUILayout.LabelField($"{t.mix}   ·   {r.cue.end-r.cue.start:0.00} s window   ·   {t.offset:0.000} s offset   ·   {t.duration:0.000} s take",EditorStyles.miniLabel);
                EditorGUILayout.SelectableLabel(t.stem+".wav",EditorStyles.miniTextField,GUILayout.Height(18));
                if(r.clip)
                {
                    var bounds=GUILayoutUtility.GetRect(10,54,GUILayout.ExpandWidth(true));
                    EditorGUI.DrawRect(bounds,new Color(.08f,.13f,.15f));
                    float units=bounds.width/(r.cue.end-r.cue.start);
                    if(r.peaks is {Length:>0})
                    {
                        for(int i=0;i<r.peaks.Length;i++)
                        {
                            float h=Mathf.Max(.5f,r.peaks[i]*bounds.height);
                            float w=units*t.duration/r.peaks.Length;
                            EditorGUI.DrawRect(new Rect(bounds.x+units*t.offset+w*i,bounds.center.y-h/2,w+.25f,h),
                                r.peaks[i]>.94f?amber:teal);
                        }
                    }
                    if(cursor>=r.cue.start && cursor<=r.cue.end)
                        EditorGUI.DrawRect(new Rect(bounds.x+(cursor-r.cue.start)*units,bounds.y,2,bounds.height),Color.white);
                    if(Event.current.type==EventType.MouseDown && bounds.Contains(Event.current.mousePosition))
                    {
                        Range(false,false);Seek(r.cue.start+(Event.current.mousePosition.x-bounds.x)/units);
                        Event.current.Use();Repaint();
                    }
                    float room=r.cue.end-r.cue.start-t.offset-r.clip.length;
                    EditorGUILayout.LabelField($"Peak {Db(r.peak)} dBFS   ·   RMS {Db(r.signal)} dBFS   ·   Tail {room:0.000} s",EditorStyles.miniLabel);
                    if(r.warning!=null)EditorGUILayout.HelpBox(r.warning,MessageType.Warning);
                    EditorGUILayout.BeginHorizontal();
                    GUILayout.Label((r.note?.source??"")+"   "+r.note?.selected+"   "+r.note?.qa,EditorStyles.wordWrappedMiniLabel);
                    if(GUILayout.Button("Locate",GUILayout.Width(62)))EditorGUIUtility.PingObject(r.clip);
                    EditorGUILayout.EndHorizontal();
                }
            }
            EditorGUILayout.EndVertical();
        }
        bool Visible(Line r)=>(chapter==0 || r.reel.chapter==chapters[chapter]) &&
            (actor==0 || r.Actor==Roles[actor]) && r.Fits(filter) &&
            (query.Length==0 || r.Words.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0);
        void OnGUI()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
            {EditorGUILayout.HelpBox("Return to Edit mode to rehearse.",MessageType.Info);return;}
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            EditorGUI.BeginChangeCheck();
            chapter=EditorGUILayout.Popup(chapter,chapters,EditorStyles.toolbarPopup,GUILayout.Width(126));
            actor=EditorGUILayout.Popup(actor,Roles,EditorStyles.toolbarPopup,GUILayout.Width(88));
            filter=EditorGUILayout.Popup(filter,Filters,EditorStyles.toolbarPopup,GUILayout.Width(112));
            query=EditorGUILayout.TextField(query,EditorStyles.toolbarSearchField,GUILayout.MinWidth(96));
            bool changed=EditorGUI.EndChangeCheck();
            if(GUILayout.Button("Stop and refresh",EditorStyles.toolbarButton)){Refresh();changed=true;}
            EditorGUILayout.EndHorizontal();
            if(changed)
            {
                scroll=default;
                if(pick==null || !Visible(pick))Pick(rows.FirstOrDefault(Visible));
            }
            if(errors.Count!=0)EditorGUILayout.HelpBox(string.Join("\n",errors.Take(3)),MessageType.Warning);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.BeginVertical(GUILayout.Width(Mathf.Clamp(position.width*.31f,235,350)));
            int available=rows.Count(r=>r.clip && r.issue==null);
            GUILayout.Label($"{available} playable    ·    {rows.Count-available} unavailable",EditorStyles.boldLabel);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var r in rows)
            {
                if(!Visible(r))continue;
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                var old=GUI.contentColor;
                GUI.contentColor=r.Actor=="Dad"?amber:teal;
                GUILayout.Label($"{r.Actor}    {r.Kind}    {Clock(r.cue.start)}    {(r==pick?"●":"")}",EditorStyles.boldLabel);
                GUI.contentColor=old;
                GUILayout.Label(r.cue.text,EditorStyles.wordWrappedLabel);
                GUILayout.Label(r.Status,EditorStyles.miniLabel);
                EditorGUILayout.EndVertical();
                var e=Event.current;
                if(e.type==EventType.MouseDown && GUILayoutUtility.GetLastRect().Contains(e.mousePosition))
                {
                    Pick(r);if(e.clickCount==2)StartRange(false,false);
                    e.Use();Repaint();
                }
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            details=EditorGUILayout.BeginScrollView(details);
            if(pick!=null)
            {
                Monitor();
                TakePanel(pick);
                EditorGUILayout.LabelField("Gold   Dad      Teal   Son      Gray   Card      Click the timeline to seek.",EditorStyles.wordWrappedMiniLabel);
            }
            else EditorGUILayout.HelpBox("No matching lines. Check the filters or refresh the script.",MessageType.Info);
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndHorizontal();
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
