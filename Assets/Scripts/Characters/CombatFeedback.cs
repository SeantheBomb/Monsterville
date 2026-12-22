using System.Collections.Generic;
using UnityEngine;

//Makes fights readable before any art exists: impact sparks, a slash where a punch swings, floating damage numbers,
//health bars over everyone's head and a party health panel. Everything is drawn from code, so it works with the
//placeholder sprites and keeps working when the real animations arrive.
//Fighters just call the static methods (Hit, Block, Swing, Puff). The one instance of this creates itself.
public class CombatFeedback : MonoBehaviour
{

    static CombatFeedback instance;
    static Sprite whiteSprite;

    struct FloatingText
    {
        public Vector2 position;
        public string text;
        public Color color;
        public float start;
        public int size;
    }

    readonly List<FloatingText> texts = new List<FloatingText>();
    GUIStyle style;
    Texture2D pixel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        Instance();
    }

    static CombatFeedback Instance()
    {
        if (instance == null)
        {
            GameObject go = new GameObject("Combat Feedback");
            instance = go.AddComponent<CombatFeedback>();
        }
        return instance;
    }

    private void Awake()
    {
        pixel = new Texture2D(1, 1);
        pixel.SetPixel(0, 0, Color.white);
        pixel.Apply();
    }

    static Sprite White()
    {
        if (whiteSprite == null)
        {
            Texture2D t = new Texture2D(4, 4);
            Color[] c = new Color[16];
            for (int i = 0; i < c.Length; i++) c[i] = Color.white;
            t.SetPixels(c);
            t.filterMode = FilterMode.Point;
            t.Apply();
            //4 pixels at 16 per unit = 0.25 units across
            whiteSprite = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 16f);
        }
        return whiteSprite;
    }

    //----- what fighters call -----

    //a hit that hurt: red-orange sparks flying away from the attacker and the damage number
    public static void Hit(Vector2 point, Vector2 above, int damage, int awayDirection, bool killed)
    {
        Instance().Burst(point, awayDirection, 9, new Color(1f, 0.85f, 0.2f), new Color(1f, 0.3f, 0.2f), 4.5f);
        Instance().Number(above, killed ? "-" + damage + "!" : "-" + damage, new Color(1f, 0.35f, 0.3f), killed ? 34 : 28);
    }

    //a hit that was blocked: blue sparks and BLOCK
    public static void Block(Vector2 point, Vector2 above, int awayDirection)
    {
        Instance().Burst(point, awayDirection, 7, new Color(0.7f, 0.9f, 1f), new Color(0.3f, 0.6f, 1f), 3.5f);
        Instance().Number(above, "BLOCK", new Color(0.55f, 0.8f, 1f), 24);
    }

    //the swing of a punch (a faint slash over the hitbox). Only needed while there's no Punch animation to show it
    public static void Swing(Vector2 center, Vector2 size, int direction, float duration)
    {
        Instance().Slash(center, size, direction, duration);
    }

    //a puff of smoke. Stand-in for the poof animation until its art exists
    public static void Puff(Vector2 center)
    {
        Instance().Smoke(center);
    }

    public static void Text(Vector2 position, string text, Color color, int size = 26)
    {
        Instance().Number(position, text, color, size);
    }

    //----- sparks -----

    void Burst(Vector2 point, int direction, int count, Color a, Color b, float speed)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 velocity = new Vector2(direction * Random.Range(0.3f, 1f), Random.Range(-0.3f, 1f)).normalized * Random.Range(speed * 0.4f, speed);
            Spawn(point, velocity, Color.Lerp(a, b, Random.value), Random.Range(0.35f, 0.7f), Random.Range(0.3f, 0.6f), 9f);
        }
        //a bright flash at the point of impact
        Spawn(point, Vector2.zero, Color.white, 1.6f, 0.12f, 0f);
    }

    void Smoke(Vector2 center)
    {
        for (int i = 0; i < 10; i++)
        {
            float shade = Random.Range(0.75f, 1f);
            Vector2 velocity = new Vector2(Random.Range(-1.6f, 1.6f), Random.Range(0.2f, 1.8f));
            Spawn(center + Random.insideUnitCircle * 0.2f, velocity, new Color(shade, shade, shade), Random.Range(1.3f, 2.4f), Random.Range(0.4f, 0.7f), -1.5f);
        }
    }

    void Spawn(Vector2 position, Vector2 velocity, Color color, float scale, float life, float gravity)
    {
        GameObject go = new GameObject("fx");
        go.transform.position = position;
        go.transform.localScale = Vector3.one * scale;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = White();
        sr.color = color;
        sr.sortingOrder = 50;
        FxParticle p = go.AddComponent<FxParticle>();
        p.velocity = velocity;
        p.gravity = gravity;
        p.life = life;
        p.startScale = scale;
        p.color = color;
    }

    void Slash(Vector2 center, Vector2 size, int direction, float duration)
    {
        GameObject go = new GameObject("swing");
        go.transform.position = center;
        go.transform.localScale = new Vector3(size.x * 4f, size.y * 0.35f, 1f);
        go.transform.rotation = Quaternion.Euler(0, 0, -direction * 20f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = White();
        sr.color = new Color(1f, 1f, 1f, 0.55f);
        sr.sortingOrder = 49;
        FxParticle p = go.AddComponent<FxParticle>();
        p.life = Mathf.Max(duration, 0.1f);
        p.startScale = 0f;
        p.keepScale = true;
        p.color = sr.color;
    }

    void Number(Vector2 position, string text, Color color, int size)
    {
        texts.Add(new FloatingText { position = position, text = text, color = color, start = Time.time, size = size });
    }

    //----- the numbers, health bars and party panel (drawn on screen) -----

    private void OnGUI()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return;
        if (style == null)
            style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };

        DrawBars(cam);
        DrawNumbers(cam);
        DrawParty();
    }

    Vector2 ToScreen(Camera cam, Vector2 world)
    {
        Vector3 p = cam.WorldToScreenPoint(world);
        return new Vector2(p.x, Screen.height - p.y);
    }

    void Fill(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, pixel);
        GUI.color = Color.white;
    }

    void Bar(Rect rect, float fraction, Color fill)
    {
        Fill(new Rect(rect.x - 1, rect.y - 1, rect.width + 2, rect.height + 2), new Color(0, 0, 0, 0.85f));
        Fill(rect, new Color(0.25f, 0.05f, 0.05f, 0.9f));
        Fill(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(fraction), rect.height), fill);
    }

    static Color BarColor(float fraction)
    {
        return fraction > 0.5f ? Color.Lerp(new Color(1f, 0.85f, 0.2f), new Color(0.3f, 0.9f, 0.3f), (fraction - 0.5f) * 2f)
                               : Color.Lerp(new Color(0.95f, 0.2f, 0.2f), new Color(1f, 0.85f, 0.2f), fraction * 2f);
    }

    //a small health bar over everyone's head
    void DrawBars(Camera cam)
    {
        foreach (Fighter f in Fighter.All)
        {
            if (!f.IsAlive || f.Motor == null || f.Motor.Body == null)
                continue;
            Bounds b = f.Motor.Body.bounds;
            Vector2 screen = ToScreen(cam, new Vector2(b.center.x, b.max.y + 0.18f));
            float fraction = (float)f.Health / f.maxHealth;
            float width = Mathf.Clamp(f.maxHealth * 7f, 36f, 80f);
            Rect rect = new Rect(screen.x - width * 0.5f, screen.y - 3f, width, 6f);
            Bar(rect, fraction, f.team == Team.Gems ? Color.Lerp(BarColor(fraction), new Color(0.4f, 0.8f, 1f), 0.35f) : BarColor(fraction));
        }
    }

    void DrawNumbers(Camera cam)
    {
        for (int i = texts.Count - 1; i >= 0; i--)
        {
            FloatingText t = texts[i];
            float age = Time.time - t.start;
            if (age > 0.9f)
            {
                texts.RemoveAt(i);
                continue;
            }
            Vector2 screen = ToScreen(cam, t.position + Vector2.up * (age * 1.3f));
            //pops up big then settles
            style.fontSize = Mathf.RoundToInt(t.size * (1f + Mathf.Max(0f, 0.35f - age) * 1.2f));
            Color c = t.color;
            c.a = 1f - Mathf.Clamp01((age - 0.5f) / 0.4f);
            Rect rect = new Rect(screen.x - 80, screen.y - 20, 160, 40);
            style.normal.textColor = new Color(0, 0, 0, c.a);
            GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), t.text, style);
            style.normal.textColor = c;
            GUI.Label(rect, t.text, style);
        }
    }

    //top-left: name, bar and numbers for every Gem (and Steven) in the area
    void DrawParty()
    {
        float y = 14f;
        GUIStyle left = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        foreach (Fighter f in Fighter.All)
        {
            if (f.team != Team.Gems)
                continue;
            float fraction = (float)f.Health / f.maxHealth;
            left.normal.textColor = f.IsAlive ? Color.white : new Color(1, 1, 1, 0.45f);
            GUI.color = Color.black;
            GUI.Label(new Rect(15, y + 1, 110, 22), f.DisplayName, left);
            GUI.color = Color.white;
            GUI.Label(new Rect(14, y, 110, 22), f.DisplayName, left);
            Bar(new Rect(122, y + 5, 120, 12), fraction, BarColor(fraction));
            GUI.Label(new Rect(250, y, 70, 22), f.Health + "/" + f.maxHealth, left);
            y += 26f;
        }
    }

}

//one little square of an effect: drifts, shrinks and fades, then removes itself
public class FxParticle : MonoBehaviour
{

    public Vector2 velocity;
    public float gravity;
    public float life = 0.4f;
    public float startScale = 1f;
    public bool keepScale;
    public Color color = Color.white;

    float age;
    SpriteRenderer view;

    private void Awake()
    {
        view = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= life)
        {
            Destroy(gameObject);
            return;
        }
        float t = age / life;
        velocity.y -= gravity * Time.deltaTime;
        transform.position += (Vector3)(velocity * Time.deltaTime);
        if (!keepScale)
            transform.localScale = Vector3.one * Mathf.Lerp(startScale, startScale * 0.3f, t);
        Color c = color;
        c.a = color.a * (1f - t * t);
        if (view != null)
            view.color = c;
    }

}
