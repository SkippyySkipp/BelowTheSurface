using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    // Keep the host's ordering, team totals and winner. The same text format is
    // stored for completed races and sent to clients, including older saves.
    internal sealed class RaceStandings
    {
        readonly VisualElement board;
        readonly Label hint, title, clock, teams, other, goal;
        readonly Row[] rows = new Row[CoopSession.Capacity];
        string last;

        internal RaceStandings(VisualElement hud)
        {
            board = hud.Q("standings");
            hint = hud.Q<Label>("race-hint");
            title = board.Q<Label>("race-title");
            clock = board.Q<Label>("race-clock");
            teams = board.Q<Label>("race-teams");
            other = board.Q<Label>("race-other");
            goal = board.Q<Label>("race-goal");
            for (int i = 0; i < rows.Length; i++) rows[i] = new Row(board,i+1);
            hud.RegisterCallback<GeometryChangedEvent>(Fit);
            board.RegisterCallback<GeometryChangedEvent>(Fit);
        }

        // The panel scales with screen width. Ultrawide displays have fewer
        // vertical UI units between navigation and the two hotbar prompts.
        void Fit(GeometryChangedEvent evt)
        {
            float height = board.parent.layout.height;
            float full = board.layout.height;
            if (!(height > 0 && full > 0)) return;
            const float top = 76f, bottom = 160f;
            float scale = Mathf.Clamp01((height - top - bottom) / full);
            float shift = Mathf.Min(0, (height - full * scale) * .5f - bottom);
            board.style.scale = new Scale(new Vector3(scale,scale,1));
            board.style.translate = new Translate(0,shift);
        }

        internal void Show(string text, bool visible, bool held)
        {
            hint.EnableInClassList("hidden", !visible || held);
            hint.text=text.StartsWith("Crew stats",StringComparison.Ordinal)?"[Tab] Crew stats":"[Tab] Scores";
            board.EnableInClassList("hidden", !visible || !held);
            if (!visible || !held || last == text) return;
            last = text;
            var lines = text.Split('\n');
            var header = lines[0].Split(new[] { "    /    " }, StringSplitOptions.None);
            int win = Array.IndexOf(RaceRules.Titles,header[0]);
            bool record = win == 3 || win == 4;
            title.text = win < 0 ? "Crew stats" : header.Length > 2 ? header[2] : win == 2 ? header[0] : "Scores";
            clock.text = header.Length > 1 ? header[1] : "";
            goal.text = win switch { 1 or 2 => "WEALTH", 3 => "BEST CATCH", 4 => "DEPTH", _ => "EARNINGS" };
            other.text = record ? "WALLET" : "RECORDS";
            bool teamRace = lines.Length > 1 && lines[1].StartsWith("Coral   ",StringComparison.Ordinal)
                && !lines[1].Contains('·');
            teams.EnableInClassList("hidden", !teamRace);
            if (teamRace)
            {
                string units = win == 4 ? "m" : "";
                string currency = win == 4 ? "" : "$";
                teams.text = lines[1].Replace("Coral   ", "Coral  " + currency)
                    .Replace("        Tide   ", units + "    /    Tide  " + currency) + units;
            }
            int first = teamRace ? 2 : 1;
            for (int i = 0; i < rows.Length; i++)
                rows[i].Update(first+i < lines.Length ? lines[first+i] : null,win,teamRace);
        }

        static Label Text(VisualElement parent, string style)
        {
            var label = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
            label.AddToClassList(style);
            parent.Add(label);
            return label;
        }

        sealed class Cell
        {
            readonly Label main, detail;
            internal Cell(VisualElement parent, string style)
            {
                var column = new VisualElement { pickingMode = PickingMode.Ignore };
                column.AddToClassList(style);
                parent.Add(column);
                main = Text(column,"score-value");
                detail = Text(column,"score-detail");
            }
            internal void Set(string value, string note)
            {
                main.text = value;
                detail.text = note;
            }
        }

        sealed class Row
        {
            readonly VisualElement root;
            readonly Cell diver, fish, records, score;
            readonly bool first;
            bool leader;

            internal Row(VisualElement board, int place)
            {
                root = new VisualElement { pickingMode = PickingMode.Ignore };
                root.AddToClassList("score-row");
                first=place==1;
                if (first) root.generateVisualContent+=DrawLeader;
                board.Add(root);
                Text(root,"place").text = place.ToString();
                diver = new Cell(root,"racer");
                fish = new Cell(root,"catch-count");
                records = new Cell(root,"records");
                score = new Cell(root,"score");
            }

            // Mesh vertex alpha brings the winner highlight smoothly to zero at the right edge.
            void DrawLeader(MeshGenerationContext ctx)
            {
                if(!leader)return;
                float w=root.contentRect.width,h=root.contentRect.height;
                if(w<=0 || h<=0)return;
                var mesh=ctx.Allocate(6,12);
                var gold=new Color32(255,165,72,31);
                var fade=new Color32(255,165,72,0);
                void Point(float x,float y,Color32 tint)=>mesh.SetNextVertex(new Vertex{position=new Vector3(x,y,Vertex.nearZ),tint=tint});
                Point(0,0,gold);Point(w*.65f,0,gold);Point(w,0,fade);
                Point(0,h,gold);Point(w*.65f,h,gold);Point(w,h,fade);
                mesh.SetAllIndices(new ushort[]{0,1,4,4,3,0,1,2,5,5,4,1});
            }
            internal void Update(string line, int win, bool teamRace)
            {
                var data = line?.Split('·');
                bool valid = data != null && data.Length == 9;
                root.EnableInClassList("hidden", !valid);
                bool highlight=valid && first && win>=0;
                if(leader!=highlight){leader=highlight;root.EnableInClassList("leader",leader);root.MarkDirtyRepaint();}
                if (!valid) return;
                for (int i = 0; i < data.Length; i++) data[i] = data[i].Trim();
                string name = data[0], team = "";
                int gap = name.IndexOf(' ');
                if (teamRace && gap > 0)
                {
                    team = name.Substring(0,gap) + " · ";
                    name = name.Substring(gap+1).TrimStart();
                }
                diver.Set(name,team+data[8]+" · "+data[7]);
                fish.Set(data[3].Replace(" fish",""),data[4]=="—" ? "" : data[4]);
                string wallet = data[1], earned = data[2], best = data[5].Replace(" best",""), depth = data[6];
                if (win == 3 || win == 4)
                {
                    records.Set(wallet,earned);
                    if (win == 3) score.Set(best,depth+" deep");
                    else score.Set(depth,best+" best");
                }
                else
                {
                    records.Set(best,depth+" deep");
                    if (win == 1 || win == 2) score.Set(wallet,earned+" earned");
                    else score.Set(earned.TrimStart('+'),wallet+" wallet");
                }
            }
        }
    }
}
