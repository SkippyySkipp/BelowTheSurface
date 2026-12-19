using UnityEngine;
using BelowTheSurface.Multiplayer;

namespace BelowTheSurface.Player
{
    internal sealed partial class DiveDisplay
    {
        private bool front;
        private string screen = "Home";
        private Texture2D background;
        private int selected;
        internal static DiveStream GuestConnection;
        internal static string SessionCode, SessionError;
        private string joinCode="";
        private string betaCode="";
        internal static string PendingBetaCode;
        private bool finding;
        private async void FindHost()
        {
            finding=true;
            SessionError=null;
            try {
                var connection=await LocalDiveNetwork.Find(joinCode);
                if(!this || !front) {connection.Dispose(); return;}
                GuestConnection=connection;
                SessionCode=joinCode;
                SaveSlot=0;
                LoadDive();
            } catch(System.Exception ex) {SessionError=ex.Message;}
            finally {finding=false;}
        }
        internal static int SaveSlot { get; private set; }
        internal static string SlotKey(int n) => "BelowTheSurface.Expedition.v1." + n;

        internal static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        internal static void Caption(Rect rect, string value, int size, Color color, bool bold = false)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = TextAnchor.MiddleLeft,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, clipping = TextClipping.Clip };
            style.normal.textColor = color;
            GUI.Label(rect, value, style);
        }

        internal static readonly Color Ink = new Color32(9, 30, 43, 255);
        internal static readonly Color Mint = new Color32(126, 234, 206, 255);
        internal static bool ActionButton(Rect rect, string label, bool primary = false)
        {
            bool hover = GUI.enabled && rect.Contains(Event.current.mousePosition);
            Fill(rect, primary ? Mint : hover ? new Color32(49, 94, 103, 255) : new Color32(30, 62, 74, 255));
            Caption(new Rect(rect.x + 14, rect.y, rect.width - 20, rect.height), label, 16, primary ? Ink : Color.white, true);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private void DrawFront()
        {
            var bounds = new Rect(0, 0, Screen.width, Screen.height);
            Fill(bounds, new Color32(13, 46, 60, 255));
            if (background) GUI.DrawTexture(bounds, background, ScaleMode.ScaleAndCrop);
            var old = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 960f, Screen.height / 600f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 960*scale)/2, (Screen.height - 600*scale)/2), Quaternion.identity, Vector3.one*scale);
            bool slots = screen == "Slots";
            int left = slots ? 160 : 76;
            float width = slots ? 640 : 430;
            Fill(new Rect(left, 64, width, 472), Ink);
            Fill(new Rect(left, 64, width, 4), Mint);
            int x = left + 32;
            Caption(new Rect(x, 95, 360, 25), "B E L O W   T H E   S U R F A C E", 14, Mint, true);
            string heading = screen == "Home" ? "Dive expeditions" : slots ? "Select a save" : screen;
            Caption(new Rect(x, 128, width-55, 65), heading, 40, Color.white, true);
            if (screen == "Home")
            {
                int y = 217;
                foreach (var name in new[] { "Host a game", "Join a game", "Settings", "Leave" })
                {
                    if (ActionButton(new Rect(x,y, 366,48),name,name=="Host a game"))
                    {
                        if (name=="Leave") {
#if UNITY_EDITOR
                            UnityEditor.EditorApplication.isPlaying = false;
#else
                            Application.Quit();
#endif
                        } else screen = name;
                    }
                    y += 58;
                }
            }
            else
            {
                if (screen == "Host a game" || screen == "Join a game")
                {
                    bool host = screen == "Host a game";
                    Caption(new Rect(x,190,370,42),"Private beta   /   Enter the shared access code",16,Color.white);
                    betaCode=GUI.PasswordField(new Rect(x,238,366,34),betaCode,'•',96);
                    if(ActionButton(new Rect(x,286,366,46),host?"Open beta expedition":"Join beta expedition",true)) {
                        string value=betaCode.Trim();
                        if(!System.Text.RegularExpressions.Regex.IsMatch(value,@"\A[A-Za-z0-9_-]{12,96}\z"))
                            SessionError="Enter the 12–96 character beta code.";
                        else {
                            SessionError=null;
                            PendingBetaCode=value;
                            betaCode="";
                            SaveSlot=0;
                            LoadDive();
                        }
                    }
                    if(ActionButton(new Rect(x,342,366,40),host?"Host on local network":"Join on local network")) {
                        screen=host?"Slots":"Join on LAN";
                        SessionError=null;
                    }
                }
                if (slots)
                {
                    for (int i=1;i<=3;i++) {
                        var rect=new Rect(x+(i-1)*194,235,185,88);
                        if (ActionButton(rect,$"0{i}   {(PlayerPrefs.HasKey(SlotKey(i)) ? "Saved" : "Empty")}",selected==i)) selected=i;
                    }
                    if(selected>0 && ActionButton(new Rect(x,350,280,48),"Host expedition",true))
                    {
                        SaveSlot=selected;
                        PlayerPrefs.SetInt(SlotKey(selected),1);
                        PlayerPrefs.Save();
                        LoadDive();
                    }
                }
                if(screen=="Join on LAN") {
                    Caption(new Rect(x,195,370,40),"Enter the host’s six-character LAN code",16,Color.white);
                    joinCode=GUI.TextField(new Rect(x,244,225,38),joinCode,6).ToUpperInvariant();
                    if(!finding && joinCode.Length==6 && ActionButton(new Rect(x,302,225,46),"Join expedition",true)) FindHost();
                    if(finding) Caption(new Rect(x,302,340,46),"Finding host…",18,Mint);
                }
                if(screen=="Settings") {
                    GUILayout.BeginArea(new Rect(x,218,366,150));
                    SettingsControls();
                    GUILayout.EndArea();
                }
                if(!finding && ActionButton(new Rect(x,450,155,42),"‹   Back")) screen=slots?"Host a game":"Home";
            }
            if(!string.IsNullOrEmpty(SessionError)) GUI.Label(new Rect(x,385,width-64,64),SessionError);
            GUI.matrix=old;
        }
    }
}
