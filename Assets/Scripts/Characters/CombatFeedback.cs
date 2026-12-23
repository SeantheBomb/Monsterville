using System.Collections.Generic;
using UnityEngine;

//Makes fights readable before any art exists: impact sparks, a slash where a punch swings, floating damage numbers,
//health bars over the enemies and a party health panel. Everything is drawn from code (in the look set by SuStyle), so
//it works with the placeholder sprites and keeps working when the real animations arrive.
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
            //it is made once when the game starts, so it has to outlive scene reloads (replaying after a game over)
            DontDestroyOnLoad(go);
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

    //a hit that hurt: a pop of stars flying away from the attacker and the damage number
    public static void Hit(Vector2 point, Vector2 above, int damage, int awayDirection, bool killed)
    {
        Instance().Burst(point, awayDirection, killed ? 10 : 7, SuStyle.StarYellow, SuStyle.Rose, 4.5f);
        Instance().Number(above, killed ? "-" + damage + "!" : "-" + damage, SuStyle.Coral, killed ? 36 : 30);
    }

    //a hit that was blocked: a pink bubble pops up (Steven's shield) with a few blue stars and BLOCK
    public static void Block(Vector2 point, Vector2 above, int awayDirection)
    {
        Instance().Bubble(point);
        Instance().Burst(point, awayDirection, 4, Color.white, SuStyle.Sky, 3f, false);
        Instance().Number(above, "BLOCK!", SuStyle.Sky, 26);
    }

    //the swing of a punch (a faint slash over the hitbox). Only needed while there's no Punch animation to show it
    public static void Swing(Vector2 center, Vector2 size, int direction, float duration)
    {
        Instance().Slash(center, size, direction, duration);
    }

    //acid hitting something: a green splash
    public static void Splat(Vector2 point)
    {
        Instance().Splash(point);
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

    void Burst(Vector2 point, int direction, int count, Color a, Color b, float speed, bool flash = true)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 velocity = new Vector2(direction * Random.Range(0.3f, 1f), Random.Range(-0.3f, 1f)).normalized * Random.Range(speed * 0.4f, speed);
            Spawn(point, velocity, Color.Lerp(a, b, Random.value), Random.Range(0.55f, 1.0f), Random.Range(0.35f, 0.7f), 9f, SuStyle.StarSprite, 0.2f, Random.Range(-360f, 360f));
        }
        //a big star pops at the point of impact
        if (flash)
            Spawn(point, Vector2.zero, Color.white, 3f, 0.16f, 0f, SuStyle.StarSprite, 1.2f, 90f);
    }

    void Splash(Vector2 point)
    {
        for (int i = 0; i < 6; i++)
        {
            Vector2 velocity = new Vector2(Random.Range(-2.5f, 2.5f), Random.Range(0.5f, 3f));
            Color c = Color.Lerp(new Color(0.55f, 1f, 0.3f), new Color(0.85f, 1f, 0.5f), Random.value);
            Spawn(point, velocity, c, Random.Range(0.8f, 1.6f), Random.Range(0.25f, 0.45f), 9f, SuStyle.CircleSprite, 0.3f, 0f);
        }
    }

    //Steven's bubble: a round pink shield that swells and pops
    void Bubble(Vector2 point)
    {
        Spawn(point, Vector2.zero, new Color(SuStyle.Rose.r, SuStyle.Rose.g, SuStyle.Rose.b, 0.55f), 3.2f, 0.28f, 0f, SuStyle.CircleSprite, 6f, 0f);
        Spawn(point, Vector2.zero, new Color(1f, 1f, 1f, 0.8f), 1.2f, 0.2f, 0f, SuStyle.StarSprite, 2.4f, 0f);
    }

    //a poof of soft cream clouds
    void Smoke(Vector2 center)
    {
        for (int i = 0; i < 9; i++)
        {
            Vector2 velocity = new Vector2(Random.Range(-1.6f, 1.6f), Random.Range(0.2f, 1.8f));
            Color c = Color.Lerp(SuStyle.Cream, new Color(0.85f, 0.8f, 1f), Random.value);
            Spawn(center + Random.insideUnitCircle * 0.2f, velocity, c, Random.Range(1.8f, 3f), Random.Range(0.4f, 0.7f), -1.5f, SuStyle.CircleSprite, 0.4f, 0f);
        }
        Spawn(center, new Vector2(0f, 0.6f), SuStyle.StarYellow, 1.2f, 0.5f, 0f, SuStyle.StarSprite, 0.3f, 120f);
    }

    void Spawn(Vector2 position, Vector2 velocity, Color color, float scale, float life, float gravity, Sprite sprite = null, float endScale = 0.3f, float spin = 0f)
    {
        GameObject go = new GameObject("fx");
        go.transform.position = position;
        go.transform.localScale = Vector3.one * scale;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite != null ? sprite : White();
        sr.color = color;
        sr.sortingOrder = 50;
        FxParticle p = go.AddComponent<FxParticle>();
        p.velocity = velocity;
        p.gravity = gravity;
        p.life = life;
        p.startScale = scale;
        p.endScale = endScale;
        p.spin = spin;
        p.color = color;
    }

    void Slash(Vector2 center, Vector2 size, int direction, float duration)
    {
        GameObject go = new GameObject("swing");
        go.transform.position = center;
        go.transform.localScale = new Vector3(size.x * 4f, size.y * 0.35f, 1f);
        go.transform.rotation = Quaternion.Euler(0, 0, -direction * 20f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = SuStyle.DiamondSprite;
        sr.color = new Color(SuStyle.Cream.r, SuStyle.Cream.g, SuStyle.Cream.b, 0.7f);
        sr.sortingOrder = 49;
        FxParticle p = go.AddComponent<FxParticle>();
        p.life = Mathf.Max(duration, 0.1f);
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
        //draw once per frame, after everything has moved
        if (Event.current.type != EventType.Repaint)
            return;
        Camera cam = Camera.main;
        if (cam == null || CutscenePlayer.FullScreen)
            return;

        SuStyle.Begin();
        DrawBars(cam);
        DrawNumbers(cam);
        DrawParty();
        SuStyle.End();
    }

    Vector2 ToScreen(Camera cam, Vector2 world)
    {
        Vector3 p = cam.WorldToScreenPoint(world);
        //in the scaled layout space used by the UI
        return new Vector2(p.x, Screen.height - p.y) / SuStyle.Scale;
    }

    //health colours: coral when low, sunny in the middle, mint when full
    static Color BarColor(float fraction)
    {
        return fraction > 0.5f ? Color.Lerp(SuStyle.StarYellow, SuStyle.Mint, (fraction - 0.5f) * 2f)
                               : Color.Lerp(SuStyle.Coral, SuStyle.StarYellow, fraction * 2f);
    }

    //a small health bar over the fighters that ask for one (the enemies)
    void DrawBars(Camera cam)
    {
        foreach (Fighter f in Fighter.All)
        {
            if (!f.showFloatingBar || !f.IsAlive || f.Motor == null || f.Motor.Body == null)
                continue;
            Vector2 screen = ToScreen(cam, f.DrawnAbove(0.2f));
            float fraction = (float)f.Health / f.maxHealth;
            float width = Mathf.Clamp(f.maxHealth * 10f, 34f, 74f);
            //whole pixels, otherwise the bar shimmers as it moves
            float px = SuStyle.Scale;   //snap to real pixels or the bar shimmers
            Rect rect = new Rect(Mathf.Round((screen.x - width * 0.5f) * px) / px, Mathf.Round((screen.y - 5f) * px) / px, width, 9f);
            SuStyle.Bar(rect, fraction, BarColor(fraction), 2f);
        }
    }

    void DrawNumbers(Camera cam)
    {
        for (int i = texts.Count - 1; i >= 0; i--)
        {
            FloatingText t = texts[i];
            float age = Time.time - t.start;
            if (age > 0.95f)
            {
                texts.RemoveAt(i);
                continue;
            }
            //a little bounce: pops up fast, overshoots, settles, then drifts up and fades
            Vector2 screen = ToScreen(cam, t.position + Vector2.up * (0.2f + age * 1.1f));
            float pop = age < 0.12f ? Mathf.Lerp(0.4f, 1.35f, age / 0.12f) : Mathf.Lerp(1.35f, 1f, Mathf.Clamp01((age - 0.12f) / 0.15f));
            Color c = t.color;
            c.a = 1f - Mathf.Clamp01((age - 0.6f) / 0.35f);
            Rect rect = new Rect(screen.x - 90, screen.y - 25, 180, 50);
            SuStyle.Text(rect, t.text, Mathf.RoundToInt(t.size * pop), c, TextAnchor.MiddleCenter, 3f);
        }
    }

    //top-left: a card for Steven and each Gem. Their own sprite as a portrait in a frame of their gem colour,
    //their name, a health bar and the numbers. A Gem who has been knocked out is "Poofed" until they return
    void DrawParty()
    {
        float y = 14f;
        foreach (Fighter f in Fighter.All)
        {
            if (f.team != Team.Gems)
                continue;
            Color gem = SuStyle.GemColor(f.DisplayName);
            bool alive = f.IsAlive;
            float fraction = (float)f.Health / f.maxHealth;
            if (!alive)
                gem = Color.Lerp(gem, new Color(0.6f, 0.6f, 0.65f), 0.75f);

            Rect card = new Rect(16f, y, 286f, 52f);
            SuStyle.OutlinedPill(card, SuStyle.PlumSoft, gem, 3f, 16f);

            //portrait: the top of the character's current sprite, so it animates with them
            Rect frame = new Rect(card.x + 5f, card.y + 5f, 42f, 42f);
            SuStyle.Pill(frame, gem, 13f);
            SpriteRenderer view = f.GetComponentInChildren<SpriteRenderer>();
            if (view != null && view.sprite != null)
            {
                Sprite sprite = view.sprite;
                Rect r = sprite.textureRect;
                float crop = r.height > 40f ? 0.42f : 0.7f;
                float aspect = r.width / (r.height * crop);
                float h = 34f, w = Mathf.Min(34f, h * aspect);
                h = w / aspect;
                Texture2D tex = sprite.texture;
                Rect uv = new Rect(r.x / tex.width, (r.y + r.height * (1f - crop)) / tex.height, r.width / tex.width, r.height * crop / tex.height);
                GUI.color = alive ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                GUI.DrawTextureWithTexCoords(new Rect(frame.center.x - w * 0.5f, frame.y + 4f + (34f - h) * 0.5f, w, h), tex, uv);
                GUI.color = Color.white;
            }

            SuStyle.Text(new Rect(card.x + 56f, card.y + 3f, 150f, 22f), f.DisplayName, 20, alive ? SuStyle.Cream : new Color(1, 1, 1, 0.55f), TextAnchor.MiddleLeft, 2f);
            //low health: the bar pulses coral
            Color fill = fraction <= 0.3f ? Color.Lerp(SuStyle.Coral, SuStyle.RoseDeep, Mathf.PingPong(Time.time * 3f, 1f)) : gem;
            SuStyle.Bar(new Rect(card.x + 58f, card.y + 29f, 146f, 13f), alive ? fraction : 0f, fill, 2f);
            string numbers = alive ? f.Health + "/" + f.maxHealth : "Poofed!";
            SuStyle.Text(new Rect(card.x + 212f, card.y + 22f, 70f, 26f), numbers, 17, alive ? SuStyle.Cream : new Color(1, 1, 1, 0.6f), TextAnchor.MiddleLeft, 2f);
            //the player's own card gets a star
            if (f.GetComponent<PlayerBrain>() != null && f.GetComponent<PlayerBrain>().enabled)
                SuStyle.Star(new Rect(card.xMax - 24f, card.y - 4f, 22f, 22f), SuStyle.StarYellow, 12f);
            y += 62f;
        }
    }

}

//one little piece of an effect (a star, a puff): drifts, spins, shrinks or swells and fades, then removes itself
public class FxParticle : MonoBehaviour
{

    public Vector2 velocity;
    public float gravity;
    public float life = 0.4f;
    public float startScale = 1f;
    public bool keepScale;
    //how small (or large) it ends up, as a fraction of its start size
    public float endScale = 0.3f;
    //spins this many degrees per second
    public float spin;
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
            transform.localScale = Vector3.one * Mathf.Lerp(startScale, startScale * endScale, t);
        if (spin != 0f)
            transform.Rotate(0f, 0f, spin * Time.deltaTime);
        Color c = color;
        c.a = color.a * (1f - t * t);
        if (view != null)
            view.color = c;
    }

}
