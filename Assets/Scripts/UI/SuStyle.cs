using System.Collections.Generic;
using UnityEngine;

//The look of everything the game draws from code (UI, numbers, sparks), so it all feels like one cartoon:
//thick dark-plum outlines, soft pastel fills, stars and gem shapes, and a hand-lettered font.
//The look is inspired by the show's general style, nothing here is copied art: the shapes are made from code.
//Anything that has real art (portraits, icons) should use that instead and only borrow the frames and fonts from here.
public static class SuStyle
{

    //----- palette -----
    public static readonly Color Plum = new Color(0.19f, 0.10f, 0.26f);          //the dark outline colour
    public static readonly Color PlumSoft = new Color(0.19f, 0.10f, 0.26f, 0.82f);
    public static readonly Color Cream = new Color(1f, 0.96f, 0.86f);
    public static readonly Color Rose = new Color(0.97f, 0.52f, 0.68f);          //the star on Steven's shirt, the heart of the whole palette
    public static readonly Color RoseDeep = new Color(0.87f, 0.30f, 0.50f);
    public static readonly Color StarYellow = new Color(1f, 0.85f, 0.28f);
    public static readonly Color Sky = new Color(0.50f, 0.82f, 0.92f);
    public static readonly Color Mint = new Color(0.55f, 0.92f, 0.70f);
    public static readonly Color Coral = new Color(1f, 0.48f, 0.40f);

    //each character's gem colour, used for their panel and portrait frame
    static readonly Dictionary<string, Color> gemColors = new Dictionary<string, Color>
    {
        { "Steven", new Color(0.97f, 0.52f, 0.68f) },
        { "Pearl", new Color(0.55f, 0.85f, 0.95f) },
        { "Garnet", new Color(0.88f, 0.28f, 0.45f) },
        { "Amethyst", new Color(0.72f, 0.50f, 0.92f) },
    };

    public static Color GemColor(string characterName)
    {
        Color c;
        return gemColors.TryGetValue(characterName, out c) ? c : Rose;
    }

    //----- screen scaling -----
    //Everything is laid out on a virtual screen at least 1000 x 720 and scaled to fit the real one, so the HUD keeps the
    //same arrangement (and never overlaps itself) from a small editor preview up to a big monitor.
    //Call Begin() at the top of an OnGUI and End() at the bottom, then lay out with W and H instead of Screen.width/height.
    public const float RefWidth = 1000f, RefHeight = 720f;
    public static float Scale = 1f, W = RefWidth, H = RefHeight;
    static Matrix4x4 savedMatrix;

    public static void Begin()
    {
        Scale = Mathf.Clamp(Mathf.Min(Screen.height / RefHeight, Screen.width / RefWidth), 0.3f, 4f);
        W = Screen.width / Scale;
        H = Screen.height / Scale;
        savedMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
    }

    public static void End()
    {
        GUI.matrix = savedMatrix;
    }

    //the big ribbon announcement ("MORE CENTIPEDES INCOMING!"). sinceStart is how long it has been up, so it can pop in
    //and fade out. It sits under the top-centre bar, between the party panel and the right margin, so it can't cover them.
    public static void Banner(string text, Color color, float sinceStart, float total, float centerY = 122f)
    {
        float remaining = total - sinceStart;
        float pop = sinceStart < 0.25f ? Mathf.Lerp(0.5f, 1.12f, sinceStart / 0.25f) : Mathf.Lerp(1.12f, 1f, Mathf.Clamp01((sinceStart - 0.25f) / 0.15f));
        float fade = Mathf.Clamp01(remaining * 2f);
        float room = Mathf.Clamp(W - 2f * 330f, 300f, 640f);
        float width = room * pop, height = 64f * pop;
        Rect ribbon = new Rect((W - width) * 0.5f, centerY - height * 0.5f, width, height);
        Color body = Color.Lerp(color, Plum, 0.6f); body.a = 0.92f * fade;
        Color edge = color; edge.a = fade;
        OutlinedPill(ribbon, body, edge, 4f, height * 0.5f);
        Color textColor = Color.Lerp(color, Color.white, 0.55f); textColor.a = fade;
        FitText(ribbon, text, Mathf.RoundToInt(34f * pop), 16, textColor, TextAnchor.MiddleCenter, 3f, 42f);
        float spin = Time.time * 90f;
        Color starColor = StarYellow; starColor.a = fade;
        Star(new Rect(ribbon.x - 8f, ribbon.center.y - 22f, 44f, 44f), starColor, spin);
        Star(new Rect(ribbon.xMax - 36f, ribbon.center.y - 22f, 44f, 44f), starColor, -spin);
    }

    //----- font -----
    static Font font;
    static bool fontSearched;
    static GUIStyle label;

    //a hand-lettered marker font if the computer has one, otherwise the default
    static Font Lettering()
    {
        if (!fontSearched)
        {
            fontSearched = true;
            string[] wanted = { "Ink Free", "Segoe Print", "Comic Sans MS", "Chalkboard SE", "Marker Felt" };
            List<string> installed = new List<string>(Font.GetOSInstalledFontNames());
            foreach (string name in wanted)
                if (installed.Contains(name))
                {
                    font = Font.CreateDynamicFontFromOSFont(name, 24);
                    break;
                }
        }
        return font;
    }

    static GUIStyle Label()
    {
        if (label == null)
        {
            label = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            label.padding = new RectOffset(0, 0, 0, 0);
            Font f = Lettering();
            if (f != null)
                label.font = f;
        }
        return label;
    }

    //a label under the mouse is drawn in its hover colour, which was a pale grey: every state gets the same colour
    static void Tint(GUIStyle s, Color c)
    {
        s.normal.textColor = s.hover.textColor = s.active.textColor = s.focused.textColor = c;
        s.onNormal.textColor = s.onHover.textColor = s.onActive.textColor = s.onFocused.textColor = c;
    }

    //make sure the lettering font has every character of this text ready at this size, so it never shows half-built
    public static void Warm(string text, int size)
    {
        Font f = Lettering();
        if (f != null && !string.IsNullOrEmpty(text))
            f.RequestCharactersInTexture(text, size, FontStyle.Bold);
    }

    //plain text in one colour with no outline (for dialogue on a light bubble)
    public static void PlainText(Rect rect, string text, int size, Color fill, TextAnchor anchor = TextAnchor.MiddleLeft)
    {
        GUIStyle s = Label();
        s.fontSize = size;
        s.alignment = anchor;
        Tint(s, fill);
        GUI.Label(rect, text, s);
    }

    //text with a thick dark outline, the way the show letters its titles
    public static void Text(Rect rect, string text, int size, Color fill, TextAnchor anchor = TextAnchor.MiddleCenter, float outline = 2f)
    {
        GUIStyle s = Label();
        s.fontSize = size;
        s.alignment = anchor;
        Color edge = new Color(Plum.r, Plum.g, Plum.b, fill.a);
        Tint(s, edge);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f;
            GUI.Label(new Rect(rect.x + Mathf.Round(Mathf.Cos(a) * outline), rect.y + Mathf.Round(Mathf.Sin(a) * outline), rect.width, rect.height), text, s);
        }
        Tint(s, fill);
        GUI.Label(rect, text, s);
    }

    //the widest this text gets at that size
    public static float TextWidth(string text, int size)
    {
        GUIStyle s = Label();
        s.fontSize = size;
        return s.CalcSize(new GUIContent(text)).x;
    }

    //text that shrinks (down to minSize) until it fits the rectangle's width, so it never spills out of its ribbon
    public static void FitText(Rect rect, string text, int maxSize, int minSize, Color fill, TextAnchor anchor = TextAnchor.MiddleCenter, float outline = 2f, float padding = 0f)
    {
        int size = maxSize;
        while (size > minSize && TextWidth(text, size) + padding * 2f > rect.width)
            size--;
        Text(rect, text, size, fill, anchor, outline);
    }

    //----- shapes -----

    //a rounded blob: radius up to half the height makes a pill
    public static void Pill(Rect rect, Color fill, float radius)
    {
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, fill, Vector4.zero, new Vector4(radius, radius, radius, radius));
    }

    //a pill with a thick outline
    public static void OutlinedPill(Rect rect, Color fill, Color outline, float thickness, float radius)
    {
        Pill(new Rect(rect.x - thickness, rect.y - thickness, rect.width + thickness * 2f, rect.height + thickness * 2f), outline, radius + thickness);
        Pill(rect, fill, radius);
    }

    //a health bar: dark outline, empty part, then the filled part with a lighter top edge so it looks glossy
    public static void Bar(Rect rect, float fraction, Color fill, float outline = 2f)
    {
        float r = rect.height * 0.5f;
        OutlinedPill(rect, new Color(0.35f, 0.22f, 0.40f), Plum, outline, r);
        fraction = Mathf.Clamp01(fraction);
        if (fraction <= 0f)
            return;
        //keep the filled part at least as wide as it is tall so it stays a rounded cap
        float w = Mathf.Max(rect.height, rect.width * fraction);
        Rect filled = new Rect(rect.x, rect.y, w, rect.height);
        Pill(filled, fill, r);
        Pill(new Rect(filled.x + r * 0.5f, filled.y + rect.height * 0.14f, Mathf.Max(0f, filled.width - r), rect.height * 0.28f), new Color(1f, 1f, 1f, 0.38f), rect.height * 0.14f);
    }

    //a star or gem drawn from a generated texture, optionally spinning
    public static void Shape(Texture2D texture, Rect rect, Color color, float degrees = 0f)
    {
        Matrix4x4 saved = GUI.matrix;
        if (degrees != 0f)
            GUIUtility.RotateAroundPivot(degrees, rect.center);
        GUI.color = color;
        GUI.DrawTexture(rect, texture);
        GUI.color = Color.white;
        GUI.matrix = saved;
    }

    //a star with a dark outline
    public static void Star(Rect rect, Color fill, float degrees = 0f)
    {
        float o = Mathf.Max(2f, rect.width * 0.12f);
        Shape(StarOutline, new Rect(rect.x - o, rect.y - o, rect.width + o * 2f, rect.height + o * 2f), Plum, degrees);
        Shape(StarTexture, rect, fill, degrees);
    }

    //----- generated pictures -----
    static Texture2D starTex, starOutlineTex, circleTex, diamondTex;
    static Sprite starSprite, circleSprite, diamondSprite;

    public static Texture2D StarTexture { get { if (starTex == null) starTex = Make(Star5(0.5f, 0.26f)); return starTex; } }
    //slightly fatter than the star, for the outline behind it
    static Texture2D StarOutline { get { if (starOutlineTex == null) starOutlineTex = Make(Star5(0.5f, 0.26f)); return starOutlineTex; } }
    public static Texture2D CircleTexture { get { if (circleTex == null) circleTex = Make(Circle()); return circleTex; } }
    public static Texture2D DiamondTexture { get { if (diamondTex == null) diamondTex = Make(Diamond()); return diamondTex; } }

    //sprites for particles. Each is 0.25 units across at scale 1, the same as the plain square they replace
    public static Sprite StarSprite { get { if (starSprite == null) starSprite = ToSprite(StarTexture); return starSprite; } }
    public static Sprite CircleSprite { get { if (circleSprite == null) circleSprite = ToSprite(CircleTexture); return circleSprite; } }
    public static Sprite DiamondSprite { get { if (diamondSprite == null) diamondSprite = ToSprite(DiamondTexture); return diamondSprite; } }

    static Sprite ToSprite(Texture2D t)
    {
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.width * 4f);
    }

    const int Size = 64;

    delegate bool Inside(float x, float y);   //x and y from -0.5 to 0.5

    //draws a shape into a texture. Each pixel is sampled several times so the edges are smooth
    static Texture2D Make(Inside inside)
    {
        Texture2D t = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Bilinear;
        t.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[Size * Size];
        const int N = 4;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int hits = 0;
                for (int sy = 0; sy < N; sy++)
                    for (int sx = 0; sx < N; sx++)
                        if (inside(((x + (sx + 0.5f) / N) / Size) - 0.5f, ((y + (sy + 0.5f) / N) / Size) - 0.5f))
                            hits++;
                pixels[y * Size + x] = new Color(1f, 1f, 1f, hits / (float)(N * N));
            }
        t.SetPixels(pixels);
        t.Apply();
        return t;
    }

    static Inside Circle()
    {
        return (x, y) => x * x + y * y <= 0.24f * 0.24f * 4f * 0.25f * 4f;
    }

    static Inside Diamond()
    {
        return (x, y) => Mathf.Abs(x) * 1.15f + Mathf.Abs(y) <= 0.5f;
    }

    //a chunky five pointed star, one point up
    static Inside Star5(float outer, float inner)
    {
        Vector2[] pts = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
            float r = (i % 2 == 0 ? outer : inner) * 0.98f;
            pts[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
        }
        return (x, y) =>
        {
            bool inside = false;
            for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
                if ((pts[i].y > y) != (pts[j].y > y) && x < (pts[j].x - pts[i].x) * (y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x)
                    inside = !inside;
            return inside;
        };
    }

}
