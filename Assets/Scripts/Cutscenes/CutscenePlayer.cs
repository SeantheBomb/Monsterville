using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

//Plays a CutsceneAsset. Two ways to play one:
//  Full:    its own stage and camera cover the whole screen (the cutscene areas between levels)
//  Overlay: nothing but speech bubbles over the game that is still running (a contextual reminder like Lars yelling)
public class CutscenePlayer : MonoBehaviour
{

    public static CutscenePlayer Current { get; private set; }
    public static bool Playing => Current != null;
    //a full cutscene covers the game, and a mini one can freeze the player too
    public static bool Blocking => Current != null && (Current.full || Current.asset.pausePlayer);
    public static bool FullScreen => Current != null && Current.full;

    public static CutscenePlayer PlayFull(CutsceneAsset asset, Vector3 stageOrigin, Action done = null)
    {
        return Begin(asset, true, stageOrigin, done);
    }

    public static CutscenePlayer PlayOverlay(CutsceneAsset asset, Action done = null)
    {
        return Begin(asset, false, Vector3.zero, done);
    }

    static CutscenePlayer Begin(CutsceneAsset asset, bool full, Vector3 origin, Action done)
    {
        if (asset == null || Current != null)
            return null;
        GameObject go = new GameObject("Cutscene: " + asset.title);
        CutscenePlayer player = go.AddComponent<CutscenePlayer>();
        player.asset = asset;
        player.full = full;
        player.origin = origin;
        player.done = done;
        Current = player;
        player.StartCoroutine(player.Run());
        return player;
    }

    //stop at once, without running the finish callback
    public void Cancel()
    {
        Finish(false);
    }

    //---------------------------------------------------------------------------------------------------------------

    class Puppet
    {
        public CutsceneActor def;
        public Transform body;
        public SpriteRenderer view;
        public CharacterAnimator animator;
        public Fighter bound;      //an overlay cutscene speaks through a fighter that is already in the game
        public Vector2 pos;
        public int facing = 1;
        public bool visible = true;
    }

    class Bubble
    {
        public Puppet speaker;
        public CutsceneActor def;
        public string text;
        public List<string> lines;
        public int shown;
        public int total;
        public bool waiting;
        public float widest = -1f, tagWidth;
    }

    CutsceneAsset asset;
    bool full;
    Vector3 origin;
    Action done;
    Camera stageCam;
    Camera mainCam;
    int mainMask;
    GameObject stage;
    readonly Dictionary<string, Puppet> puppets = new Dictionary<string, Puppet>();
    Bubble bubble;
    int running;
    bool skipping;
    bool finished;
    float fadeAlpha;
    Vector2 camTarget;
    float shakeUntil;
    float captionStart = -99f, captionTotal;
    string captionText;
    //choices
    CutsceneStep choiceStep;
    int choiceIndex;
    int choicePicked = -1;
    CutsceneStep choiceWidthFor;
    float choiceWidth;
    float navCooldown;
    readonly List<FloatingText> floaters = new List<FloatingText>();
    static Sprite whiteSprite;

    class FloatingText { public Vector2 world; public string text; public Color color; public float start; }

    //---------------------------------------------------------------------------------------------------------------

    IEnumerator Run()
    {
        Setup();
        int i = 0;
        int guard = 0;
        List<CutsceneStep> steps = asset.steps;
        while (i < steps.Count && !finished && guard++ < 5000)
        {
            CutsceneStep s = steps[i++];
            if (!ConditionOk(s))
                continue;
            if (skipping)
            {
                //skipping: only the things later cutscenes remember still happen
                if (s.kind == StepKind.SetFlag)
                    CutsceneFlags.Set(s.flag, s.flagValue);
                else if (s.kind == StepKind.End)
                    break;
                continue;
            }
            switch (s.kind)
            {
                case StepKind.Label:
                    break;
                case StepKind.End:
                    i = steps.Count;
                    break;
                case StepKind.SetFlag:
                    CutsceneFlags.Set(s.flag, s.flagValue);
                    break;
                case StepKind.Jump:
                    {
                        int target = asset.FindLabel(s.label);
                        if (target >= 0)
                            i = target + 1;
                        break;
                    }
                case StepKind.Choice:
                    {
                        foreach (CutsceneChoice warm in s.choices)
                            SuStyle.Warm(warm.text, 28);
                        SuStyle.Warm(s.text ?? "", 28);
                        choiceStep = s;
                        choiceIndex = 0;
                        choicePicked = -1;
                        while (choicePicked < 0 && !skipping)
                            yield return null;
                        if (choicePicked >= 0 && choicePicked < s.choices.Count)
                        {
                            CutsceneChoice picked = s.choices[choicePicked];
                            CutsceneFlags.Set(picked.setFlag, true);
                            int target = asset.FindLabel(picked.gotoLabel);
                            if (target >= 0)
                                i = target + 1;
                        }
                        choiceStep = null;
                        break;
                    }
                default:
                    if (s.wait)
                        yield return StartCoroutine(Do(s));
                    else
                    {
                        running++;
                        StartCoroutine(Track(Do(s)));
                    }
                    break;
            }
            yield return null;
        }
        while (running > 0 && !skipping)
            yield return null;
        if (full)
        {
            //leave on a clean fade out so the next area does not pop in
            yield return StartCoroutine(FadeTo(1f, 0.35f));
        }
        Finish(true);
    }

    IEnumerator Track(IEnumerator routine)
    {
        yield return StartCoroutine(routine);
        running--;
    }

    bool ConditionOk(CutsceneStep s)
    {
        if (string.IsNullOrEmpty(s.condition))
            return true;
        if (s.condition.StartsWith("!"))
            return !CutsceneFlags.Get(s.condition.Substring(1));
        return CutsceneFlags.Get(s.condition);
    }

    //---------------------------------------------------------------------------------------------------------------

    void Setup()
    {
        mainCam = Camera.main;
        if (full)
        {
            stage = new GameObject("Stage");
            stage.transform.SetParent(transform, false);
            stage.transform.position = origin;

            GameObject camObject = new GameObject("Cutscene Camera");
            camObject.transform.SetParent(stage.transform, false);
            stageCam = camObject.AddComponent<Camera>();
            stageCam.orthographic = true;
            stageCam.orthographicSize = asset.cameraSize;
            stageCam.clearFlags = CameraClearFlags.SolidColor;
            stageCam.backgroundColor = asset.backgroundColor;
            stageCam.depth = 100f;
            stageCam.nearClipPlane = -50f;
            stageCam.farClipPlane = 50f;
            camTarget = asset.cameraStart;
            SetCamera(camTarget);

            //nothing from the game shows through, and the game's own HUD stays quiet
            if (mainCam != null)
            {
                mainMask = mainCam.cullingMask;
                mainCam.cullingMask = 0;
            }

            if (asset.background != null)
            {
                GameObject bg = new GameObject("Background");
                bg.transform.SetParent(stage.transform, false);
                bg.transform.localPosition = asset.backgroundOffset;
                bg.transform.localScale = Vector3.one * asset.backgroundScale;
                SpriteRenderer sr = bg.AddComponent<SpriteRenderer>();
                sr.sprite = asset.background;
                sr.sortingOrder = -100;
            }
            if (asset.floorColor.a > 0f)
            {
                GameObject floor = new GameObject("Floor");
                floor.transform.SetParent(stage.transform, false);
                floor.transform.localPosition = new Vector3(0f, asset.floorHeight - 6f, 0f);
                floor.transform.localScale = new Vector3(60f, 12f, 1f);
                SpriteRenderer fr = floor.AddComponent<SpriteRenderer>();
                fr.sprite = WhiteSprite();
                fr.color = asset.floorColor;
                fr.sortingOrder = -90;
            }
            fadeAlpha = 1f;
        }

        foreach (CutsceneActor def in asset.actors)
            puppets[def.id] = MakePuppet(def);

        if (full)
            StartCoroutine(FadeTo(0f, 0.5f));
    }

    Puppet MakePuppet(CutsceneActor def)
    {
        Puppet p = new Puppet { def = def, pos = def.start, facing = def.facing, visible = def.visibleAtStart };
        if (def.voiceOnly)
            return p;

        if (!full)
        {
            //an overlay cutscene lets Steven (or anyone already in the game) do the talking
            foreach (Fighter f in Fighter.All)
                if (f != null && f.DisplayName == def.id)
                    p.bound = f;
            if (p.bound != null)
                return p;
            return p;       //not in the game: stays unseen, speaks from the top of the screen
        }

        GameObject go = new GameObject(def.id);
        go.transform.SetParent(stage.transform, false);
        go.transform.localScale = Vector3.one * def.scale;
        p.body = go.transform;
        p.view = go.AddComponent<SpriteRenderer>();
        p.view.sortingOrder = 10 + puppets.Count;
        if (def.animations != null)
        {
            p.animator = go.AddComponent<CharacterAnimator>();
            p.animator.animations = def.animations;
            p.animator.Play(AnimState.Idle, true);
        }
        else if (def.sprite != null)
            p.view.sprite = def.sprite;
        else
        {
            //no art yet: a plain stand-in in the character's colour, with a name tag, until it is drawn
            p.view.sprite = SuStyle.CircleSprite;
            p.view.color = Color.Lerp(def.nameColor, SuStyle.Plum, 0.45f);
            p.body.localScale = new Vector3(0.9f, 1.9f, 1f) * def.scale;
        }
        Apply(p);
        return p;
    }

    void Apply(Puppet p)
    {
        if (p.body == null)
            return;
        p.body.gameObject.SetActive(p.visible);
        //still pictures stand on the floor whatever their pivot is; the plain stand-in is lifted by half its height
        float lift = 0f;
        if (p.animator == null)
            lift = p.def.sprite != null ? -p.def.sprite.bounds.min.y * p.def.scale : 0.95f * p.def.scale;
        p.body.localPosition = new Vector3(p.pos.x, p.pos.y + lift, 0f);
        if (p.animator != null)
            p.animator.SetFacing(p.facing);
        else if (p.view != null)
            p.view.flipX = p.facing < 0;
    }

    Puppet Get(string id)
    {
        return !string.IsNullOrEmpty(id) && puppets.TryGetValue(id, out Puppet p) ? p : null;
    }

    Vector3 World(Vector2 stagePosition)
    {
        return origin + (Vector3)stagePosition;
    }

    void SetCamera(Vector2 position)
    {
        if (stageCam != null)
            stageCam.transform.localPosition = new Vector3(position.x, position.y, -10f);
    }

    //---------------------------------------------------------------------------------------------------------------

    IEnumerator Do(CutsceneStep s)
    {
        switch (s.kind)
        {
            case StepKind.Say: return Say(s);
            case StepKind.Move: return Move(s);
            case StepKind.Pose: return Pose(s);
            case StepKind.Face: return Face(s);
            case StepKind.Wait: return Wait(s);
            case StepKind.Show: return Show(s, true);
            case StepKind.Hide: return Show(s, false);
            case StepKind.Camera: return CameraMove(s);
            case StepKind.Fade: return FadeTo(s.flagValue ? 1f : 0f, s.seconds > 0f ? s.seconds : 0.5f);
            case StepKind.Effect: return Effect(s);
            case StepKind.Caption: return Caption(s);
        }
        return Nothing();
    }

    static IEnumerator Nothing() { yield break; }

    IEnumerator Say(CutsceneStep s)
    {
        SuStyle.Warm(s.text ?? "", 27);
        SuStyle.Warm(s.actor ?? "", 22);
        Puppet speaker = Get(s.actor);
        bubble = new Bubble { speaker = speaker, def = asset.FindActor(s.actor), text = s.text ?? "", total = (s.text ?? "").Length };
        float shown = 0f;
        while (shown < bubble.total && !skipping)
        {
            shown += Time.deltaTime * 48f;
            bubble.shown = Mathf.Min(bubble.total, Mathf.FloorToInt(shown));
            if (ConfirmPressed())
                shown = bubble.total;
            yield return null;
        }
        bubble.shown = bubble.total;
        bubble.waiting = true;
        yield return null;
        float t = 0f;
        while (!skipping && !ConfirmPressed() && (s.seconds <= 0f || t < s.seconds))
        {
            t += Time.deltaTime;
            yield return null;
        }
        bubble = null;
    }

    IEnumerator Move(CutsceneStep s)
    {
        Puppet p = Get(s.actor);
        if (p == null || p.body == null)
            yield break;
        Vector2 from = p.pos, to = s.position;
        float distance = Vector2.Distance(from, to);
        float duration = s.seconds > 0f ? s.seconds : Mathf.Max(0.1f, distance / 3.2f);
        if (Mathf.Abs(to.x - from.x) > 0.05f)
            p.facing = to.x > from.x ? 1 : -1;
        PlayAnim(p, string.IsNullOrEmpty(s.animation) ? "Run" : s.animation);
        float t = 0f;
        while (t < duration && !skipping)
        {
            t += Time.deltaTime;
            p.pos = Vector2.Lerp(from, to, Mathf.Clamp01(t / duration));
            Apply(p);
            yield return null;
        }
        p.pos = to;
        if (s.facing != 0)
            p.facing = s.facing;
        PlayAnim(p, "Idle");
        Apply(p);
    }

    IEnumerator Pose(CutsceneStep s)
    {
        Puppet p = Get(s.actor);
        if (p == null)
            yield break;
        if (s.facing != 0)
            p.facing = s.facing;
        PlayAnim(p, string.IsNullOrEmpty(s.animation) ? "Idle" : s.animation, true);
        Apply(p);
        float t = 0f;
        float wait = s.seconds > 0f ? s.seconds : 0.4f;
        while (t < wait && !skipping)
        {
            t += Time.deltaTime;
            yield return null;
        }
        if (p.animator != null && AnimState.TryParse(s.animation, true, out AnimState state) && state != AnimState.Idle && state != AnimState.Run && s.seconds > 0f)
            PlayAnim(p, "Idle");
    }

    IEnumerator Face(CutsceneStep s)
    {
        Puppet p = Get(s.actor);
        if (p != null)
        {
            p.facing = s.facing != 0 ? s.facing : p.facing;
            Apply(p);
        }
        yield break;
    }

    IEnumerator Wait(CutsceneStep s)
    {
        if (s.seconds <= 0f)
        {
            //wait for everything still running in the background
            while (running > 1 && !skipping)
                yield return null;
            yield break;
        }
        float t = 0f;
        while (t < s.seconds && !skipping)
        {
            t += Time.deltaTime;
            yield return null;
        }
    }

    IEnumerator Show(CutsceneStep s, bool visible)
    {
        Puppet p = Get(s.actor);
        if (p != null)
        {
            p.visible = visible;
            if (visible && s.atPosition)
                p.pos = s.position;
            if (s.facing != 0)
                p.facing = s.facing;
            Apply(p);
            if (visible)
                CombatFeedback.Puff(World(p.pos) + Vector3.up * 0.8f);
        }
        yield break;
    }

    IEnumerator CameraMove(CutsceneStep s)
    {
        if (stageCam == null)
            yield break;
        Vector2 from = stageCam.transform.localPosition, to = s.position;
        float sizeFrom = stageCam.orthographicSize, sizeTo = s.size > 0f ? s.size : sizeFrom;
        float duration = Mathf.Max(0.01f, s.seconds);
        float t = 0f;
        while (t < duration && !skipping)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
            SetCamera(Vector2.Lerp(from, to, k));
            stageCam.orthographicSize = Mathf.Lerp(sizeFrom, sizeTo, k);
            yield return null;
        }
        SetCamera(to);
        stageCam.orthographicSize = sizeTo;
    }

    IEnumerator FadeTo(float target, float seconds)
    {
        float start = fadeAlpha;
        float t = 0f;
        while (t < seconds && !skipping)
        {
            t += Time.deltaTime;
            fadeAlpha = Mathf.Lerp(start, target, Mathf.Clamp01(t / seconds));
            yield return null;
        }
        fadeAlpha = target;
    }

    IEnumerator Effect(CutsceneStep s)
    {
        Vector2 at = World(s.position);
        string kind = (s.animation ?? "").ToLowerInvariant();
        if (kind == "shake")
            shakeUntil = Time.time + Mathf.Max(0.2f, s.seconds);
        else if (kind == "text")
        {
            if (full)
                floaters.Add(new FloatingText { world = at, text = s.text, color = SuStyle.StarYellow, start = Time.time });
            else
                CombatFeedback.Text(at, s.text, SuStyle.StarYellow, 34);
        }
        else
            CombatFeedback.Puff(at);
        if (s.seconds > 0f && kind != "shake")
            yield return new WaitForSeconds(s.seconds);
    }

    IEnumerator Caption(CutsceneStep s)
    {
        captionText = s.text;
        captionStart = Time.time;
        captionTotal = Mathf.Max(1.5f, s.seconds);
        float t = 0f;
        while (t < captionTotal && !skipping)
        {
            t += Time.deltaTime;
            yield return null;
        }
        captionStart = -99f;
    }

    void PlayAnim(Puppet p, string name, bool restart = false)
    {
        if (p.animator == null)
            return;
        if (AnimState.TryParse(name, true, out AnimState state))
            p.animator.Play(state, restart);
    }

    //---------------------------------------------------------------------------------------------------------------

    static bool ConfirmPressed()
    {
        return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return)
            || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.J) || Input.GetMouseButtonDown(0)
            || GamePad.ConfirmPressed || Input.GetKeyDown(GamePad.Square) || Input.GetKeyDown(GamePad.Triangle);
    }

    private void Update()
    {
        if (finished)
            return;
        if (asset.skippable && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(GamePad.Circle)))
            skipping = true;

        if (choiceStep != null && choiceStep.choices.Count > 0)
        {
            int n = choiceStep.choices.Count;
            navCooldown -= Time.deltaTime;
            float v = Mathf.Abs(GamePad.Vertical) > 0.6f ? GamePad.Vertical : 0f;
            bool up = Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) || (v > 0f && navCooldown <= 0f);
            bool down = Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow) || (v < 0f && navCooldown <= 0f);
            if (up)
            {
                choiceIndex = (choiceIndex + n - 1) % n;
                navCooldown = 0.25f;
            }
            if (down)
            {
                choiceIndex = (choiceIndex + 1) % n;
                navCooldown = 0.25f;
            }
            for (int k = 0; k < n && k < 9; k++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + k))
                    choiceIndex = k;
            if (ConfirmPressed() || (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Alpha4)))
                choicePicked = choiceIndex;
        }

        if (stageCam != null && Time.time < shakeUntil)
        {
            Vector2 basePos = stageCam.transform.localPosition;
            stageCam.transform.localPosition = new Vector3(basePos.x + UnityEngine.Random.Range(-0.08f, 0.08f), basePos.y + UnityEngine.Random.Range(-0.08f, 0.08f), -10f);
        }
    }

    void Finish(bool invoke)
    {
        if (finished)
            return;
        finished = true;
        if (mainCam != null && full)
            mainCam.cullingMask = mainMask;
        if (Current == this)
            Current = null;
        StopAllCoroutines();
        Action callback = invoke ? done : null;
        Destroy(gameObject);
        callback?.Invoke();
    }

    private void OnDestroy()
    {
        if (Current == this)
        {
            Current = null;
            if (mainCam != null && full)
                mainCam.cullingMask = mainMask;
        }
    }

    //---------------------------------------------------------------------------------------------------------------
    // drawing

    Camera DrawCamera => full ? stageCam : Camera.main;

    private void OnGUI()
    {
        if (finished || Event.current.type != EventType.Repaint)
            return;
        GUI.depth = -50;
        SuStyle.Begin();
        float W = SuStyle.W, H = SuStyle.H;

        if (full)
        {
            //cinema bars
            Fill(new Rect(-100f, -100f, W + 200f, 144f), Color.black);
            Fill(new Rect(-100f, H - 44f, W + 200f, 144f), Color.black);
        }

        DrawFloaters();
        DrawBubble(W, H);
        DrawChoices(W, H);

        if (captionStart > 0f)
            SuStyle.Banner(captionText, SuStyle.StarYellow, Time.time - captionStart, captionTotal, H * 0.5f);

        if (asset.skippable && !skipping)
            SuStyle.Text(new Rect(W - 330f, full ? H - 40f : 14f, 310f, 30f), GamePad.Connected ? "Circle: skip" : "Esc: skip", 20, new Color(1f, 0.96f, 0.86f, 0.75f), TextAnchor.MiddleRight, 2f);

        if (fadeAlpha > 0.001f)
        {
            Color c = SuStyle.Plum;
            c.a = fadeAlpha;
            Fill(new Rect(-50f, -50f, W + 100f, H + 100f), c);
        }
        SuStyle.End();
    }

    static Sprite WhiteSprite()
    {
        if (whiteSprite == null)
        {
            Texture2D t = new Texture2D(1, 1);
            t.SetPixel(0, 0, Color.white);
            t.Apply();
            whiteSprite = Sprite.Create(t, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }
        return whiteSprite;
    }

    static Texture2D solid;

    static void Fill(Rect rect, Color color)
    {
        if (solid == null)
        {
            solid = new Texture2D(1, 1);
            solid.SetPixel(0, 0, Color.white);
            solid.Apply();
        }
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, solid);
        GUI.color = old;
    }

    //where on the reference-size screen a puppet's head is
    bool HeadPoint(Puppet p, CutsceneActor def, out Vector2 point)
    {
        point = new Vector2(SuStyle.W * 0.5f, 120f);
        if (p == null || def == null || def.voiceOnly)
            return false;
        Camera cam = DrawCamera;
        if (cam == null)
            return false;
        Vector3 world;
        if (p.bound != null)
            world = p.bound.Position + Vector2.up * 1.6f;
        else if (p.body != null && p.visible)
            world = World(p.pos) + Vector3.up * def.headHeight * def.scale;
        else
            return false;
        Vector3 screen = cam.WorldToScreenPoint(world);
        if (screen.z < 0f)
            return false;
        point = new Vector2(screen.x / SuStyle.Scale, (Screen.height - screen.y) / SuStyle.Scale);
        return true;
    }

    //line breaks typed into the text start a new line; everything else wraps at the width
    List<string> Wrap(string text, int size, float maxWidth)
    {
        List<string> lines = new List<string>();
        foreach (string paragraph in text.Replace("\r", "").Split('\n'))
        {
            string line = "";
            foreach (string word in paragraph.Split(' '))
            {
                string tryLine = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && SuStyle.TextWidth(tryLine, size) > maxWidth)
                {
                    lines.Add(line);
                    line = word;
                }
                else
                    line = tryLine;
            }
            lines.Add(line);
        }
        return lines;
    }

    void DrawBubble(float W, float H)
    {
        if (bubble == null || string.IsNullOrEmpty(bubble.text))
            return;
        const int size = 27;
        const float lineHeight = 36f;
        if (bubble.lines == null)
            bubble.lines = Wrap(bubble.text, size, 560f);

        //measured once per bubble: measuring text at several sizes every frame makes the font texture thrash and text flicker pale
        if (bubble.widest < 0f)
        {
            bubble.widest = 0f;
            foreach (string l in bubble.lines)
                bubble.widest = Mathf.Max(bubble.widest, SuStyle.TextWidth(l, size));
            //measuring and drawing can differ by a few pixels (and symbols like the music note come from a fallback font), so leave room
            bubble.widest = bubble.widest * 1.06f + 12f;
            bubble.tagWidth = bubble.def != null ? SuStyle.TextWidth(bubble.def.displayName ?? "", 22) + 40f : 0f;
        }
        float width = bubble.widest + 56f, height = bubble.lines.Count * lineHeight + 34f;

        bool anchored = HeadPoint(bubble.speaker, bubble.def, out Vector2 head);
        float x, y;
        if (anchored)
        {
            x = Mathf.Clamp(head.x - width * 0.5f, 24f, W - 24f - width);
            y = Mathf.Clamp(head.y - 26f - height, full ? 56f : 24f, H - height - 60f);
        }
        else
        {
            //a voice from off screen, or the narrator: at the top of the screen, or low for the narrator
            bool narrator = bubble.def == null;
            x = (W - width) * 0.5f;
            y = narrator ? H - height - 80f : (full ? 70f : 30f);
        }
        Rect rect = new Rect(x, y, width, height);
        SuStyle.OutlinedPill(rect, SuStyle.Cream, SuStyle.Plum, 4f, 24f);

        if (anchored)
        {
            float tx = Mathf.Clamp(head.x, rect.x + 34f, rect.xMax - 34f);
            SuStyle.Shape(SuStyle.DiamondTexture, new Rect(tx - 15f, rect.yMax - 12f, 30f, 30f), SuStyle.Plum);
            SuStyle.Shape(SuStyle.DiamondTexture, new Rect(tx - 10f, rect.yMax - 12f, 20f, 20f), SuStyle.Cream);
            SuStyle.Shape(SuStyle.DiamondTexture, new Rect(tx - 22f, rect.yMax - 18f, 44f, 12f), SuStyle.Cream);
        }

        GUI.color = Color.white;
        //the whole paragraph in one label (the lines are already wrapped), typed out up to the characters shown so far
        System.Text.StringBuilder typed = new System.Text.StringBuilder();
        int remaining = bubble.shown;
        for (int i = 0; i < bubble.lines.Count; i++)
        {
            string l = bubble.lines[i];
            typed.Append(remaining >= l.Length ? l : l.Substring(0, Mathf.Max(0, remaining)));
            if (i < bubble.lines.Count - 1)
                typed.Append('\n');
            remaining -= l.Length + 1;
        }
        SuStyle.PlainText(new Rect(rect.x + 28f, rect.y + 22f, width - 40f, height - 24f), typed.ToString(), size, SuStyle.Plum, TextAnchor.UpperLeft);

        if (bubble.def != null && !string.IsNullOrEmpty(bubble.def.displayName))
        {
            Rect tag = new Rect(rect.x + 16f, rect.y - 20f, bubble.tagWidth, 36f);
            SuStyle.OutlinedPill(tag, bubble.def.nameColor, SuStyle.Plum, 3f, 16f);
            SuStyle.Text(tag, bubble.def.displayName, 22, SuStyle.Plum, TextAnchor.MiddleCenter, 0f);
        }

        if (bubble.waiting)
        {
            float bob = Mathf.Sin(Time.time * 7f) * 4f;
            SuStyle.Shape(SuStyle.DiamondTexture, new Rect(rect.xMax - 40f, rect.yMax - 36f + bob, 20f, 20f), SuStyle.RoseDeep, 180f);
        }
    }

    void DrawChoices(float W, float H)
    {
        if (choiceStep == null || choiceStep.choices.Count == 0)
            return;
        int n = choiceStep.choices.Count;
        if (choiceWidthFor != choiceStep)
        {
            choiceWidthFor = choiceStep;
            choiceWidth = 0f;
            foreach (CutsceneChoice c in choiceStep.choices)
                choiceWidth = Mathf.Max(choiceWidth, SuStyle.TextWidth(c.text, 28));
        }
        float width = Mathf.Min(W - 80f, choiceWidth + 120f);
        float rowHeight = 62f;
        float top = H - 70f - n * (rowHeight + 10f);
        if (!string.IsNullOrEmpty(choiceStep.text))
            SuStyle.Text(new Rect((W - width) * 0.5f, top - 54f, width, 44f), choiceStep.text, 28, SuStyle.Cream, TextAnchor.MiddleCenter, 3f);
        for (int i = 0; i < n; i++)
        {
            Rect row = new Rect((W - width) * 0.5f, top + i * (rowHeight + 10f), width, rowHeight);
            bool on = i == choiceIndex;
            SuStyle.OutlinedPill(row, on ? SuStyle.Rose : SuStyle.PlumSoft, on ? SuStyle.StarYellow : SuStyle.Cream, on ? 5f : 3f, 28f);
            SuStyle.FitText(row, choiceStep.choices[i].text, 28, 16, on ? SuStyle.Plum : SuStyle.Cream, TextAnchor.MiddleCenter, on ? 0f : 2f, 40f);
            if (on)
                SuStyle.Star(new Rect(row.x - 18f, row.center.y - 20f, 40f, 40f), SuStyle.StarYellow, Time.time * 90f);
        }
    }

    void DrawFloaters()
    {
        Camera cam = DrawCamera;
        if (cam == null)
            return;
        for (int i = floaters.Count - 1; i >= 0; i--)
        {
            FloatingText f = floaters[i];
            float age = Time.time - f.start;
            if (age > 1.4f)
            {
                floaters.RemoveAt(i);
                continue;
            }
            Vector3 screen = cam.WorldToScreenPoint(f.world);
            Color c = f.color;
            c.a = 1f - Mathf.Clamp01((age - 0.9f) / 0.5f);
            SuStyle.Text(new Rect(screen.x / SuStyle.Scale - 150f, (Screen.height - screen.y) / SuStyle.Scale - age * 60f - 20f, 300f, 50f), f.text, 38, c, TextAnchor.MiddleCenter, 3f);
        }
    }

}
