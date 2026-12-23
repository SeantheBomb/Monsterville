using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

//The life of a play session: checkpoints, dying, the "You died" screen and replaying from where you left off.
//A checkpoint is saved every time the player arrives in an area. Replay reloads the scene (so every enemy, the boss, the
//camera and the party start clean) and then puts the player back in that area with whatever they had been carrying.
public class GameLifecycle : MonoBehaviour
{

    public static GameLifecycle Instance { get; private set; }

    //these survive the scene reload
    static string checkpointArea;
    static bool checkpointCarrying;
    static bool wavesCleared;
    static readonly System.Collections.Generic.HashSet<string> tipsShown = new System.Collections.Generic.HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ForgetEverything()
    {
        checkpointArea = null;
        checkpointCarrying = false;
        wavesCleared = false;
        tipsShown.Clear();
    }

    string tip;
    float tipFrom, tipUntil;

    //a short hint at the bottom of the screen, once per play session
    public void Tip(string id, string keyboard, string pad, float seconds = 7f)
    {
        if (!tipsShown.Add(id))
            return;
        tip = GamePad.Connected ? pad : keyboard;
        tipFrom = Time.unscaledTime;
        tipUntil = Time.unscaledTime + seconds;
    }

    public Fighter player;
    public AreaManager areaManager;
    public WaveEncounter waves;
    public CarryRigidbodyPickup freezer;

    [System.Serializable]
    public class GemArt
    {
        public string gemName;
        public Sprite sprite;
    }

    [Header("Poofing")]
    public GemArt[] gemArt;
    public GameObject poofPrefab;

    [Tooltip("Seconds the fall plays out before the screen comes up")]
    public float deathDelay = 1.3f;
    [Tooltip("A knocked out Gem sits as their gem this long, then re-forms. They always come back, so a fight can't be lost by them all falling")]
    public float gemGetUpTime = 12f;

    enum State { Playing, Dying, GameOver, Restarting }
    State state = State.Playing;
    float stateStart;
    Texture2D black;

    private void Awake()
    {
        Instance = this;
        black = new Texture2D(1, 1);
        black.SetPixel(0, 0, Color.white);
        black.Apply();
    }

    private void Start()
    {
        if (player == null)
            foreach (Fighter f in FindObjectsByType<Fighter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (f.GetComponent<PlayerBrain>() != null)
                    player = f;
        if (areaManager == null)
            areaManager = FindFirstObjectByType<AreaManager>(FindObjectsInactive.Include);
        if (waves == null)
            waves = FindFirstObjectByType<WaveEncounter>(FindObjectsInactive.Include);
        if (freezer == null)
            freezer = FindFirstObjectByType<CarryRigidbodyPickup>(FindObjectsInactive.Include);

        //the player doesn't just pop back up any more: dying ends the attempt
        player.respawnAfterDeath = -1f;
        player.Died += OnPlayerDied;
        areaManager.Arrived += OnArrived;
        if (waves != null)
            waves.onCompleted.AddListener(() => wavesCleared = true);

        foreach (Fighter f in FindObjectsByType<Fighter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (f != player && f.team == Team.Gems && f.GetComponent<GemPoof>() == null)
            {
                GemPoof poof = f.gameObject.AddComponent<GemPoof>();
                poof.sitTime = gemGetUpTime;
                poof.poofPrefab = poofPrefab;
                if (gemArt != null)
                    foreach (GemArt art in gemArt)
                    if (art.gemName == f.DisplayName)
                        poof.gemSprite = art.sprite;
            }

        if (checkpointArea != null)
            StartCoroutine(Restore());
        else
            Tip("move", "Move with A / D or the arrow keys  -  jump with Space", "Move with the left stick  -  jump with X");
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
        //never leave the game frozen or sped up for whatever plays next
        Time.timeScale = 1f;
    }

    void OnArrived(Area area)
    {
        //story scenes are not places to restart from
        if (area.GetComponent<CutsceneArea>() != null)
            return;
        checkpointArea = area.name;
        if (area.name == "Area_TempleInside")
            Tip("fight", "Attack with J  -  block with K  -  hold both to stay safe!", "Attack with Square  -  block with Circle");
        CarryRigidbody carrier = player.GetComponent<CarryRigidbody>();
        checkpointCarrying = carrier != null && carrier.IsCarrying;
    }

    //back to the saved area, carrying what they carried, with the waves still won if they had been
    IEnumerator Restore()
    {
        yield return null;
        Area target = null;
        foreach (Area a in areaManager.areas)
            if (a != null && a.name == checkpointArea)
                target = a;
        if (target == null || target == areaManager.Current)
            yield break;

        if (wavesCleared && waves != null)
            waves.MarkFinished();

        //once the waves are won the freezer is needed to go on, so it always comes along
        CarryRigidbody carrier = player.GetComponent<CarryRigidbody>();
        if (carrier != null && freezer != null && (checkpointCarrying || wavesCleared) && !carrier.IsCarrying)
            carrier.Hold(freezer);

        areaManager.JumpTo(target, target.SpawnPosition, player);
    }

    void OnPlayerDied(Fighter f)
    {
        if (state != State.Playing)
            return;
        state = State.Dying;
        stateStart = Time.unscaledTime;
    }

    private void Update()
    {
        if (state == State.Dying && Time.unscaledTime - stateStart >= deathDelay)
        {
            state = State.GameOver;
            stateStart = Time.unscaledTime;
            //everything stops behind the screen
            Time.timeScale = 0f;
        }
        else if (state == State.GameOver && Time.unscaledTime - stateStart > 0.6f)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.J) || GamePad.ConfirmPressed)
                Replay();
        }
    }

    //the story is over: forget every checkpoint and start again from the very beginning
    public void NewGame()
    {
        if (state == State.Restarting)
            return;
        ForgetEverything();
        state = State.Restarting;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().path);
    }

    public void Replay()
    {
        if (state == State.Restarting)
            return;
        state = State.Restarting;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().path);
    }

    private void OnGUI()
    {
        if (Event.current.type == EventType.Repaint && tip != null && Time.unscaledTime < tipUntil && state == State.Playing && !CutscenePlayer.FullScreen)
        {
            float age = Time.unscaledTime - tipFrom, left = tipUntil - Time.unscaledTime;
            float a = Mathf.Clamp01(Mathf.Min(age * 3f, left * 2f));
            SuStyle.Begin();
            float width = Mathf.Min(SuStyle.W - 40f, Mathf.Max(260f, SuStyle.TextWidth(tip, 26) + 64f));
            Rect card = new Rect((SuStyle.W - width) * 0.5f, SuStyle.H - 210f, width, 52f);
            Color edge = SuStyle.Rose; edge.a = a;
            Color tipFill = SuStyle.PlumSoft; tipFill.a *= a;
            SuStyle.OutlinedPill(card, tipFill, edge, 3f, 22f);
            Color text = SuStyle.Cream; text.a = a;
            SuStyle.FitText(card, tip, 26, 14, text, TextAnchor.MiddleCenter, 2f, 28f);
            SuStyle.End();
        }
        if (state != State.GameOver && state != State.Restarting)
            return;
        float t = Time.unscaledTime - stateStart;
        GUI.depth = -200;

        //the screen goes plum
        float dim = Mathf.Clamp01(t / 0.5f);
        GUI.color = new Color(SuStyle.Plum.r, SuStyle.Plum.g, SuStyle.Plum.b, 0.9f * dim);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), black);
        GUI.color = Color.white;

        SuStyle.Begin();
        float pop = Mathf.Clamp01((t - 0.15f) / 0.35f);
        float bounce = 1f + 0.12f * Mathf.Sin(pop * Mathf.PI) ;
        float s = Mathf.SmoothStep(0.4f, 1f, pop) * bounce;
        float cx = SuStyle.W * 0.5f, cy = SuStyle.H * 0.5f;

        //a big pink star turning slowly behind the words
        float starSize = 360f * s;
        SuStyle.Star(new Rect(cx - starSize * 0.5f, cy - 40f - starSize * 0.5f, starSize, starSize), new Color(SuStyle.Rose.r, SuStyle.Rose.g, SuStyle.Rose.b, 0.35f * pop), Time.unscaledTime * 12f);

        Color cream = SuStyle.Cream; cream.a = pop;
        int titleSize = Mathf.RoundToInt(110f * s);
        SuStyle.Text(new Rect(cx - 400f, cy - 150f, 800f, 150f), "You died", titleSize, cream, TextAnchor.MiddleCenter, 5f);

        //the button
        Rect button = new Rect(cx - 130f, cy + 20f, 260f, 78f);
        bool hover = state == State.GameOver && button.Contains(Event.current.mousePosition);
        float buttonPop = Mathf.Clamp01((t - 0.45f) / 0.3f);
        Rect drawn = new Rect(button.center.x - button.width * 0.5f * buttonPop * (hover ? 1.06f : 1f), button.center.y - button.height * 0.5f * buttonPop * (hover ? 1.06f : 1f), button.width * buttonPop * (hover ? 1.06f : 1f), button.height * buttonPop * (hover ? 1.06f : 1f));
        Color fill = hover ? SuStyle.Rose : SuStyle.RoseDeep;
        SuStyle.OutlinedPill(drawn, fill, SuStyle.StarYellow, 5f, drawn.height * 0.5f);
        if (buttonPop > 0.9f)
        {
            SuStyle.Text(button, "Replay", 44, Color.white, TextAnchor.MiddleCenter, 3f);
            if (GamePad.Connected)
                SuStyle.Text(new Rect(cx - 200f, button.yMax + 16f, 400f, 30f), "Press X", 24, SuStyle.Cream, TextAnchor.MiddleCenter, 2f);
            float spin = Time.unscaledTime * 90f;
            SuStyle.Star(new Rect(button.x + 14f, button.center.y - 17f, 34f, 34f), SuStyle.StarYellow, spin);
            SuStyle.Star(new Rect(button.xMax - 48f, button.center.y - 17f, 34f, 34f), SuStyle.StarYellow, -spin);
            if (state == State.GameOver && GUI.Button(button, GUIContent.none, GUIStyle.none))
                Replay();
        }
        SuStyle.End();
    }

}
