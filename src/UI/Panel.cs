using UnityEngine;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        static readonly Color Blue = new Color32(90,150,188,255);
        static readonly Color Deep = new Color32(55,111,145,255);
        static readonly Color Orange = new Color32(255,156,62,255);
        GUIStyle text;

        static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        bool Cell(Rect rect, string value, Color color, int size = 27, bool left = false)
        {
            Fill(rect, color);
            text.fontSize = size;
            if (!string.IsNullOrEmpty(value) && value.Length > 4 && Event.current.type == EventType.Repaint)
            {
                float width = text.CalcSize(new GUIContent(value)).x;
                if (width > rect.width) text.fontSize = Mathf.Max(11,(int)(size*rect.width/width));
            }
            text.alignment = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            GUI.Label(rect, value, text);
            return !watching && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        void OnGUI()
        {
            if (selecting && Time.unscaledTime < deniedUntil)
                GUI.Box(new Rect(Screen.width/2-150,40,300,38),Words.Get(4)+" · "+Words.Get(2));
            if (!visible || !root || panel != null) return;
            var matrix = GUI.matrix;
            var color = GUI.color;
            int depth = GUI.depth;
            try
            {
                if (text == null)
                {
                    text = new GUIStyle(GUI.skin.label) { clipping = TextClipping.Clip, richText = false };
                    text.normal.textColor = Color.white;
                    var font = root.GetComponentInChildren<T17Text>(true);
                    if (font && font.font) text.font = font.font;
                }
                GUI.depth = -1000;
                float scale = Mathf.Min(Screen.width / 1762f, Screen.height / 962f);
                GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width-1762*scale)/2,
                    (Screen.height-962*scale)/2), Quaternion.identity, Vector3.one*scale);
                Draw();
            }
            finally { GUI.matrix = matrix; GUI.color = color; GUI.depth = depth; }
        }

        void Draw()
        {
            Fill(new Rect(-2000,-1000,5800,3000), new Color(0.04f,0.08f,0.1f,0.93f));
            Fill(new Rect(0,144,1762,642), Color.white);
            Fill(new Rect(0,160,1762,608), new Color32(165,211,237,255));
            Fill(new Rect(0,126,1044,104), Deep);
            Cell(new Rect(0,113,1036,102), Words.Get(0), new Color32(65,174,204,255), 58);
            var ev = Event.current;
            if (!watching && ev.type == EventType.ScrollWheel)
            {
                int change = ev.delta.y > 0 ? 1 : -1;
                if (ev.mousePosition.x < 340) groupTop = Mathf.Clamp(groupTop+change,0,Mathf.Max(0,packs.Count-7));
                else top = Mathf.Clamp(top+change,0,Mathf.Max(0,rows.Count-8));
                ev.Use();
            }
            for (int i = groupTop; i < Mathf.Min(groupTop+7,packs.Count); i++)
            {
                var tint = groups && cursor == i ? Orange : i == group ? Deep : Blue;
                if (Cell(new Rect(63,253+61*(i-groupTop),265,51),packs[i].Name,tint,24)) SelectGroup(i);
            }
            for (int i = top; i < Mathf.Min(top+8,rows.Count); i++)
            {
                var tint = i == index ? (groups ? Deep : Orange) : Blue;
                int y = 253+61*(i-top);
                bool locked = watching ? hostLocks.Contains(rows[i].Key) : !GetSlots(rows[i].Pack).Allowed(rows[i]);
                var row = rows[i];
                var title = (group == 0 ? row.Pack.Name + "   " : "") + row.Name;
                if (Cell(new Rect(965+355,y,55,51),ActivePins.Contains(row.Key) ? "★" : "☆",tint))
                {
                    Pin(row);
                    return;
                }
                if (Cell(new Rect(355,y,965,51),"   "+title+(locked ? "    ["+Words.Get(2)+"]" : ""),tint,29,true))
                {
                    bool again = !groups && index == i;
                    index = i;
                    groups = false;
                    if (again) Accept();
                }
            }
            var track = new Rect(1384,253,28,477);
            if (!watching && track.Contains(ev.mousePosition) && (ev.type == EventType.MouseDown || ev.type == EventType.MouseDrag))
            {
                top = Mathf.Clamp((int)((ev.mousePosition.y-253)*rows.Count/477)-4,0,Mathf.Max(0,rows.Count-8));
                ev.Use();
            }
            Fill(track,Color.white);
            float unit = 477f/Mathf.Max(8,rows.Count);
            Fill(new Rect(1384,253+unit*top,28,unit*8),Deep);
            Fill(new Rect(1434,247,275,229),new Color32(140,177,198,255));
            if (Cell(new Rect(63,727,265,36),"Y   " + Words.Get(10+(int)mode),Deep,22)) CycleMode();
            if (Current != null) Scores(Current);
            var image = Current?.Preview(Players);
            if (image && image.texture)
            {
                var r = image.packed && image.packingMode == SpritePackingMode.Tight ? image.rect : image.textureRect;
                float w = image.texture.width, h = image.texture.height;
                GUI.DrawTextureWithTexCoords(new Rect(1443,286,257,151),image.texture,
                    new Rect(r.x/w,r.y/h,r.width/w,r.height/h));
            }
            if (Cell(new Rect(480,872,330,80),"X  "+Words.Get(9),Deep)) Pin(Current);
            if (Cell(new Rect(0,872,240,80),"A  "+Words.Get(7),Deep)) Accept();
            if (Cell(new Rect(240,872,240,80),"B  "+Words.Get(8),Deep)) Back();
        }
    }
}
