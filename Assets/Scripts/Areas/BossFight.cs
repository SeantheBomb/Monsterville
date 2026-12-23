using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

//Runs the mama centipede fight in its arena. It lives under the boss Area and starts when that area is switched on.
//  - brings the Crystal Gems over from the room before (they were left in the temple) and sends each to its own cover pillar
//  - zooms the camera out so the whole fight can be seen
//  - starts the boss after a short intro, shows the boss's health, stun timer and a hint for what to do
//  - keeps the freezer within reach, and announces the win
public class BossFight : MonoBehaviour
{

    public MamaCentipede boss;
    public Area area;
    [Tooltip("The room the party is waiting in. Its Gems are moved into this arena")]
    public Area partyFrom;
    public AcidBlocker[] covers;
    [Tooltip("Where the Gems start, one per Gem")]
    public Transform[] partySpawns;
    [Tooltip("The camera never zooms out further than this, however far apart Steven and the boss get")]
    public float maxCameraSize = 6.4f;
    public float cameraSize = 4.8f;
    public float introTime = 3.5f;
    public string bossName = "MAMA CENTIPEDE";

    public UnityEvent onVictory;
    [Tooltip("The cutscene area to go to once the boss is beaten")]
    public Area afterVictory;
    public float afterVictoryDelay = 6.5f;

    readonly List<GemBrain> gems = new List<GemBrain>();
    //true while a boss fight has the camera, so other camera helpers stand aside
    public static bool Running { get; private set; }

    Camera cam;
    Transform camParent;
    Vector3 camLocalPosition;
    float oldCameraSize;
    Vector3 camVelocity;
    Vector3 camPosition;
    bool snapCamera;
    float sizeVelocity;
    float startTime;
    bool started, won;
    string banner = "";
    Color bannerColor;
    float bannerAt, bannerFor;
    float winTime;

    void Banner(string text, Color color, float seconds)
    {
        banner = text;
        bannerColor = color;
        bannerAt = Time.time;
        bannerFor = seconds;
    }

    private void OnEnable()
    {
        started = false;
        won = false;
        startTime = Time.time;
        Running = true;
        cam = Camera.main;
        if (cam != null)
        {
            //the camera stops following Steven for this fight and frames both him and the boss instead
            oldCameraSize = cam.orthographicSize;
            camParent = cam.transform.parent;
            camLocalPosition = cam.transform.localPosition;
            camPosition = cam.transform.position;
            snapCamera = true;
            cam.orthographicSize = cameraSize;
        }
        //one frame later, once everything in the new area has finished waking up
        StartCoroutine(GatherNextFrame());
        boss.Defeated += OnDefeated;
        Banner(bossName + " APPEARS!", SuStyle.RoseDeep, introTime);
    }

    private void OnDisable()
    {
        Running = false;
        if (cam != null)
        {
            cam.orthographicSize = oldCameraSize;
            if (camParent != null)
                cam.transform.localPosition = camLocalPosition;
        }
        if (boss != null)
            boss.Defeated -= OnDefeated;
    }

    IEnumerator GatherNextFrame()
    {
        yield return null;
        GatherParty();
    }

    //the Gems come along: they are moved out of the old room (which is switched off) into this one
    void GatherParty()
    {
        gems.Clear();
        List<Fighter> found = new List<Fighter>();
        if (partyFrom != null)
            foreach (GemBrain g in partyFrom.GetComponentsInChildren<GemBrain>(true))
                found.Add(g.GetComponent<Fighter>());
        foreach (GemBrain g in GetComponentsInChildren<GemBrain>(true))
            if (!found.Contains(g.GetComponent<Fighter>()))
                found.Add(g.GetComponent<Fighter>());

        for (int i = 0; i < found.Count; i++)
        {
            Fighter f = found[i];
            f.transform.SetParent(area.transform, true);
            f.gameObject.SetActive(true);
            Vector3 spawn = partySpawns != null && partySpawns.Length > 0 ? partySpawns[Mathf.Min(i, partySpawns.Length - 1)].position : area.SpawnPosition;
            GemPoof poof = f.GetComponent<GemPoof>();
            if (poof != null)
                poof.ReviveNow();
            else if (!f.IsAlive)
                f.Revive();
            f.Motor.Teleport(spawn);
            f.SetRespawnPoint(spawn);
            GemBrain brain = f.GetComponent<GemBrain>();
            brain.enabled = true;
            AcidBlocker post = covers != null && covers.Length > 0 ? covers[i % covers.Length] : null;
            brain.EnterBossFight(boss, post, i, found.Count);
            gems.Add(brain);
        }
    }

    private void Update()
    {
        if (!started && Time.time - startTime >= introTime)
        {
            started = true;
            boss.Begin();
        }
        if (!started || won)
            return;
        KeepFreezerClose();
    }

    //frames Steven and the boss's head together, zooming out as they get further apart, with the floor near the bottom
    private void LateUpdate()
    {
        if (cam == null || camParent == null)
            return;
        Fighter player = camParent.GetComponentInParent<Fighter>();
        if (player == null)
            return;
        float floorY = area.transform.position.y - 3.34f;
        bool bossOut = boss != null && boss.InCombat;
        float other = bossOut ? boss.HeadPosition.x : player.Position.x;
        float apart = Mathf.Abs(other - player.Position.x);
        float wanted = Mathf.Clamp((apart + 9f) * 0.5f / Mathf.Max(cam.aspect, 1f), cameraSize, maxCameraSize);
        cam.orthographicSize = Mathf.SmoothDamp(cam.orthographicSize, wanted, ref sizeVelocity, 0.5f);
        float size = cam.orthographicSize;
        float halfWidth = size * cam.aspect;
        float arenaX = area.transform.position.x;
        float x = (player.Position.x + other) * 0.5f;
        //when they are too far apart to fit, Steven stays comfortably on screen and the boss is allowed to leave it
        x = Mathf.Clamp(x, player.Position.x - halfWidth * 0.6f, player.Position.x + halfWidth * 0.6f);
        x = Mathf.Clamp(x, arenaX - 17f + halfWidth, arenaX + 17f - halfWidth);
        if (halfWidth >= 17f) x = arenaX;
        Vector3 target = new Vector3(x, floorY + size - 1.3f, cam.transform.position.z);
        //the camera stays Steven's child but is placed by hand each frame, from its own remembered position
        if (snapCamera)
        {
            camPosition = target;
            camVelocity = Vector3.zero;
            snapCamera = false;
        }
        camPosition = Vector3.SmoothDamp(camPosition, target, ref camVelocity, 0.25f);
        cam.transform.position = camPosition;
    }

    //if the freezer ends up somewhere Steven can't get to, it comes back to him
    void KeepFreezerClose()
    {
        Fighter player = null;
        foreach (Fighter f in Fighter.All)
            if (f.GetComponent<PlayerBrain>() != null && f.GetComponent<PlayerBrain>().enabled && f.IsAlive)
                player = f;
        if (player == null)
            return;
        foreach (CarryRigidbodyPickup item in CarryRigidbodyPickup.All)
        {
            CarryRigidbody carrier = player.GetComponent<CarryRigidbody>();
            if (carrier != null && carrier.Carried == item)
                continue;
            Vector2 away = item.Center - player.Position;
            bool lost = away.magnitude > 18f || item.transform.position.y > area.transform.position.y + 9f || item.transform.position.y < area.transform.position.y - 8f;
            if (lost)
            {
                item.transform.position = player.Position + new Vector2(0f, 1.2f);
                Rigidbody2D body = item.GetComponent<Rigidbody2D>();
                if (body != null)
                    body.linearVelocity = Vector2.zero;
            }
        }
    }

    void OnDefeated()
    {
        won = true;
        winTime = Time.time;
        Banner("YOU DID IT!", SuStyle.Mint, 5f);
        foreach (Fighter f in Fighter.All)
            if (f.team == Team.Gems && f.IsAlive)
                f.Heal(f.maxHealth);
        onVictory?.Invoke();
        if (afterVictory != null)
            StartCoroutine(GoToEnding());
    }

    IEnumerator GoToEnding()
    {
        yield return new WaitForSeconds(afterVictoryDelay);
        Fighter player = null;
        foreach (Fighter f in Fighter.All)
            if (f.GetComponent<PlayerBrain>() != null)
                player = f;
        if (player != null && AreaManager.Instance != null)
            AreaManager.Instance.GoTo(afterVictory, afterVictory.SpawnPosition, player);
    }

    //a bobbing star over the freezer when it is lying somewhere, so it is never lost
    void PointAtFreezer()
    {
        if (cam == null)
            return;
        foreach (CarryRigidbodyPickup item in CarryRigidbodyPickup.All)
        {
            Vector3 screen = cam.WorldToScreenPoint(item.Center + Vector2.up * 1.1f);
            if (screen.z < 0f)
                continue;
            float x = Mathf.Clamp(screen.x / SuStyle.Scale, 30f, SuStyle.W - 30f);
            float y = Mathf.Clamp((Screen.height - screen.y) / SuStyle.Scale, 120f, SuStyle.H - 200f) + Mathf.Sin(Time.time * 6f) * 6f;
            SuStyle.Star(new Rect(x - 20f, y - 20f, 40f, 40f), SuStyle.StarYellow, Time.time * 90f);
            SuStyle.Shape(SuStyle.DiamondTexture, new Rect(x - 9f, y + 20f, 18f, 18f), SuStyle.StarYellow, 180f);
        }
    }

    //----- what's on the screen -----

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint)
            return;
        SuStyle.Begin();
        float W = SuStyle.W, H = SuStyle.H;

        if (Time.time < bannerAt + bannerFor)
            SuStyle.Banner(banner, bannerColor, Time.time - bannerAt, bannerFor, 190f);

        if (started && !won && boss != null && boss.InCombat)
            DrawBossBar(W);

        DrawHint(W, H);
        SuStyle.End();
    }

    //the boss's health across the top, and underneath it a blue bar counting down the stun while the Gems have their chance
    void DrawBossBar(float W)
    {
        float width = Mathf.Clamp(W - 2f * 330f, 300f, 460f);
        Rect bar = new Rect((W - width) * 0.5f, 22f, width, 22f);
        float fraction = (float)boss.Health / boss.maxHealth;
        Color fill = Color.Lerp(SuStyle.RoseDeep, SuStyle.Coral, fraction);
        SuStyle.Bar(bar, fraction, fill, 3f);
        SuStyle.Star(new Rect(bar.x - 14f, bar.center.y - 15f, 30f, 30f), SuStyle.Rose, Time.time * 40f);
        SuStyle.Text(new Rect(bar.x, bar.yMax + 4f, bar.width, 26f), bossName, 20, SuStyle.Cream, TextAnchor.MiddleCenter, 2f);

        if (boss.IsStunned)
        {
            Rect stun = new Rect(bar.x + 40f, bar.yMax + 32f, bar.width - 80f, 12f);
            SuStyle.Bar(stun, boss.StunLeft01, SuStyle.Sky, 2f);
            SuStyle.Text(new Rect(bar.x, stun.yMax + 2f, bar.width, 24f), "NOW'S YOUR CHANCE!", 18, SuStyle.StarYellow, TextAnchor.MiddleCenter, 2f);
        }
    }

    //a short line at the bottom telling Steven what to do next
    void DrawHint(float W, float H)
    {
        if (boss == null || won || Time.time - startTime < introTime)
            return;
        string text = null;
        Fighter player = null;
        foreach (Fighter f in Fighter.All)
            if (f.GetComponent<PlayerBrain>() != null && f.GetComponent<PlayerBrain>().enabled)
                player = f;
        CarryRigidbody carrier = player != null ? player.GetComponent<CarryRigidbody>() : null;
        if (boss.CurrentPhase == MamaCentipede.Phase.Active || boss.CurrentPhase == MamaCentipede.Phase.Recovering)
        {
            if (carrier != null && !carrier.IsCarrying)
            {
                text = GamePad.Connected ? "Grab the freezer!  (Triangle)" : "Grab the freezer!  (E)";
                PointAtFreezer();
            }
            else if (carrier != null && Time.time - startTime < introTime + 25f)
                text = GamePad.Connected ? "Dodge the acid! Hold Triangle to throw the freezer at her (stick up / down aims)" : "Dodge the acid! Hold E to throw the freezer at her (W / S aims)";
        }
        else if (boss.IsStunned)
            text = "Gems, attack!";
        if (text == null)
            return;
        float width = Mathf.Min(W - 40f, SuStyle.TextWidth(text, 24) + 60f);
        Rect card = new Rect((W - width) * 0.5f, H - 150f, width, 44f);
        SuStyle.OutlinedPill(card, SuStyle.PlumSoft, SuStyle.StarYellow, 3f, 20f);
        SuStyle.FitText(card, text, 24, 14, SuStyle.Cream, TextAnchor.MiddleCenter, 2f, 24f);
    }

}
