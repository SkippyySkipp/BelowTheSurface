using BelowTheSurface.Player;
using UnityEngine;
using static UnityEngine.Mathf;
using static BelowTheSurface.Player.VoyageOverlay;

namespace BelowTheSurface.Multiplayer
{
    // This layer follows the visible film rectangle, including when the game is letterboxed.
    internal sealed class MeridianOverlay
    {
        internal enum Input { Keyboard, Gamepad, Touch }
        internal const float SkipDuration = 1.25f;
        readonly VoyageOverlay ui = new();
        static readonly Color TitleGold = new Color32(255,195,117,255);
        static readonly Color TitleIvory = new Color32(255,241,217,255);
        Texture2D shade;
        GUIStyle mast;
        readonly GUIContent titleText = new();

        internal static Rect FilmBounds(Rect screen, Rect safe)
        {
            float fit = Min(screen.width / 16f, screen.height / 9f);
            var centre = screen.center;
            return Rect.MinMaxRect(Max(safe.xMin, centre.x - 8 * fit), Max(safe.yMin, centre.y - 4.5f * fit),
                Min(safe.xMax, centre.x + 8 * fit), Min(safe.yMax, centre.y + 4.5f * fit));
        }

        internal void Draw(Rect screen, Rect safe, Texture frame, float brightness, int chapter,
            float time, bool paused, float held, float hints, Input input, string speaker, string line, bool host=true,
            string revealed=null, bool canStep=false)
        {
            int depth = GUI.depth;
            var oldMatrix = GUI.matrix;
            var oldColor = GUI.color;
            var oldContent = GUI.contentColor;
            try
            {
                GUI.depth = -30000;
                GUI.matrix = Matrix4x4.identity;
                GUI.contentColor = Color.white;
                GUI.color = Color.black;
                GUI.DrawTexture(screen, Texture2D.whiteTexture);
                GUI.color = new Color(1,1,1,Clamp01(brightness));
                GUI.DrawTexture(screen, frame, ScaleMode.ScaleToFit);
                var film = FilmBounds(screen, safe);
                float scale = Min(film.width / 1440f, film.height / 810f);
                if (scale <= 0) return;
                float w = film.width / scale, h = film.height / scale;
                if (paused)
                {
                    GUI.color = new Color(0,0,0,.24f);
                    GUI.DrawTexture(screen, Texture2D.whiteTexture);
                }
                GUI.matrix = Matrix4x4.TRS(film.position, Quaternion.identity, new Vector3(scale,scale,1));
                GUI.color = Color.white;
                if ((chapter == 0 && time >= 135) || (chapter == 5 && time >= 175))
                {
                    bool end = chapter == 5 && time >= 185;
                    float start = end ? 185 : chapter == 5 ? 175 : 135;
                    float fade = SmoothStep(0,1,Clamp01((time-start)/.85f));
                    if (chapter == 5 && !end) fade *= Clamp01((185-time)/.48f);
                    Wordmark(w,h,end,fade);
                }
                GUI.color = Color.white;
                if (!string.IsNullOrWhiteSpace(line)) Caption(w,h,speaker,line,revealed);
                if (paused)
                {
                    Glass(new Rect(w/2-78,30,156,44),.55f);
                    Fill(new Rect(w/2-56,43,5,18),Amber,1);
                    Fill(new Rect(w/2-47,43,5,18),Amber,1);
                    ui.Text(new Rect(w/2-31,30,96,44),"Paused",23,Cream,TextAnchor.MiddleLeft);
                }
                if (!host && (hints>0 || paused))
                    ui.Text(new Rect(w-330,h-62,300,32),"Crew screening   /   Host controls",18,Cream,TextAnchor.MiddleRight);
                else if (hints > 0 || held > 0 || paused)
                    Controls(w,h,input,paused,held,paused || held>0 ? 1 : hints,canStep);
            }
            finally
            {
                GUI.matrix = oldMatrix;
                GUI.color = oldColor;
                GUI.contentColor = oldContent;
                GUI.depth = depth;
            }
        }

        void Wordmark(float width, float height, bool end, float fade)
        {
            if (!shade)
            {
                shade = new Texture2D(96,1,TextureFormat.RGBA32,false) { wrapMode=TextureWrapMode.Clamp };
                for (int i=0;i<96;i++)
                    shade.SetPixel(i,0,new Color(.019f,.064f,.09f,.65f*SmoothStep(1,0,i/95f)));
                shade.Apply(false,true);
                mast = new GUIStyle { font=GUI.skin.label.font,fontSize=76,fontStyle=FontStyle.Bold,
                    alignment=TextAnchor.MiddleLeft,richText=false };
            }
            GUI.color = new Color(1,1,1,fade);
            GUI.DrawTexture(new Rect(0,0,width*.68f,height),shade);
            float x=width*.065f, y=height*.28f+14*(1-fade);
            void Row(string text,float top,Color colour)
            {
                titleText.text=text;
                mast.normal.textColor = new Color(.015f,.046f,.06f,.48f);
                GUI.Label(new Rect(x+1,top+3,765,86),titleText,mast);
                mast.normal.textColor = colour;
                GUI.Label(new Rect(x,top,765,86),titleText,mast);
            }
            Row(end?"STORY":"BELOW THE",y,TitleIvory);
            Row(end?"COMPLETE":"SURFACE",y+79,TitleGold);
            Fill(new Rect(x+4,y+178,69*fade,4),TitleIvory,1);
        }

        void Caption(float w,float h,string speaker,string line,string revealed)
        {
            const int size=26;
            float measure=Min(w*.76f,890);
            float lineWidth=ui.Width(line,size);
            // Balance longer sentences over two lines instead of leaving a single word at the bottom.
            float inner=Min(measure,Max(280,lineWidth+8));
            if(lineWidth>measure && lineWidth<measure*1.76f)
            {
                float limit=ui.Height(line,size,measure);
                float trial=Ceil(lineWidth*.54f);
                if(ui.Height(line,size,trial)<=limit)inner=trial;
            }
            bool named=!string.IsNullOrEmpty(speaker);
            float heading=named?31:0;
            float body=ui.Height(line,size,inner);
            var box=new Rect((w-inner)/2-23,h-87-body-heading-28,inner+46,body+heading+28);
            Glass(box,.48f,14);
            if(named)
            {
                float y=box.y+26;
                float gap=ui.Width(speaker,19)/2+14;
                float span=Min(61,inner/2-gap-8);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    float edge=w/2+sign*gap;
                    Fill(new Rect(sign<0?edge-span:edge,y,span,1.5f),Rim);
                    Fill(new Rect(edge-2.5f,y-2,5,5),Amber,2.5f);
                }
                ui.Text(new Rect(box.x,box.y+11,box.width,29),speaker,19,Amber);
            }
            ui.Text(new Rect((w-inner)/2,box.y+14+heading,inner,body+2),revealed??line,size,Cream,TextAnchor.MiddleCenter,true,true);
        }

        void Controls(float w,float h,Input input,bool paused,float held,float alpha,bool canStep)
        {
            GUI.color=new Color(1,1,1,Clamp01(alpha));
            float x=w-32, y=h-59;
            if(held>0 && (!canStep || held>=.4f))
            {
                var pill=new Rect(x-198,y-10,198,52);
                Glass(pill,.55f,11);
                ui.Text(new Rect(pill.x+12,pill.y+4,174,29),"Hold to skip",18,Cream);
                Fill(new Rect(pill.x+15,pill.y+36,168,5),new Color(1,1,1,.29f),2);
                Fill(new Rect(pill.x+15,pill.y+36,168*Clamp01(held/SkipDuration),5),Amber,2);
                return;
            }
            void Action(string binding,string text)
            {
                float len=ui.Width(text,18)+3;
                x-=len;
                ui.Text(new Rect(x,y,len,32),text,18,Cream);
                if(binding!=null)
                {
                    float keyWidth=Max(33,ui.Width(binding,17)+19);
                    x-=keyWidth+8;
                    ui.Key(new Rect(x,y,keyWidth,32),binding);
                }
                x-=24;
            }
            if(input==Input.Touch && !paused)Action(null,canStep?"Tap for next line   /   Hold to skip":"Touch and hold to skip");
            else
            {
                Action(input==Input.Gamepad?"A":"Space",canStep?"Tap for next line   /   Hold to skip":"Hold to skip");
                Action(input==Input.Gamepad?"Start":"Esc",paused?"Resume":"Pause");
            }
        }

        internal void Release()
        {
            if(!shade)return;
            if(Application.isPlaying)Object.Destroy(shade);
            else Object.DestroyImmediate(shade);
        }
    }
}
