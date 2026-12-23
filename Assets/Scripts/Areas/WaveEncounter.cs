using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

//One step of the encounter. A wave is a stream of enemies, not a burst: they trickle in one at a time
[System.Serializable]
public class Wave
{
    public string name = "Wave";
    //how many enemies this wave sends in total
    public int count = 5;
    //seconds between one enemy arriving and the next
    public float spawnInterval = 2f;
    //no more enemies arrive while this many are alive. Stops the arena from clogging up
    public int maxAlive = 4;
    //a quiet moment before the wave, with the warning on screen. Gives the party time to breathe
    public float warningTime = 4f;
}

//A rolling wave fight for an Area. Enemies keep arriving from both ends of the arena a few at a time, each wave a bit
//bigger and faster than the last up to a peak and then easing off, until every wave has been sent and beaten.
//It only runs while its area is switched on, so leaving the room pauses the fight.
public class WaveEncounter : MonoBehaviour
{

    public GameObject enemyPrefab;
    [Tooltip("Where enemies walk in from. They alternate sides, favouring whichever side has fewer enemies")]
    public Transform leftSpawn, rightSpawn;
    [Tooltip("Enemies appear anywhere between the two spawn points (not just at the ends), away from the party, so nobody gets cornered")]
    public bool spawnAnywhere = true;
    [Tooltip("Try to appear at least this far from every party member")]
    public float minSpawnDistance = 4f;
    public float spawnWarningTime = 0.7f;

    public Wave[] waves;

    //the enemy's face, shown at the end of the progress bar
    public Sprite enemyIcon;

    [Header("Rules")]
    //never more than this many enemies alive at once, whatever the wave says
    public int absoluteMaxAlive = 8;
    //seconds after the area opens before the first warning
    public float startDelay = 2f;
    //enemies from waves hunt the whole arena, not just what is nearby
    public float enemyAggroRange = 60f;
    //everyone on the player's team recovers this much when a wave is announced (so a long fight is possible)
    public int partyHealPerWave = 2;

    public UnityEvent onCompleted;

    enum Phase { Warning, Spawning, Draining, Finished }

    Phase phase = Phase.Warning;
    int waveIndex = -1;
    int spawnedInWave;
    float timer;
    bool lastSpawnLeft;
    float bannerUntil;
    float bannerSeconds = 1f;
    string bannerText = "";
    Color bannerColor = Color.white;

    readonly List<Fighter> spawned = new List<Fighter>();
    int pending;

    public int Alive
    {
        get
        {
            int n = 0;
            n += pending;
            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                if (spawned[i] == null)
                    spawned.RemoveAt(i);
                else if (spawned[i].IsAlive)
                    n++;
            }
            return n;
        }
    }

    public bool IsFinished => phase == Phase.Finished;

    //for picking a game back up after the waves were already won
    public void MarkFinished()
    {
        phase = Phase.Finished;
        waveIndex = waves.Length;
    }

    //progress: every enemy in every wave, and how many have been beaten so far
    int killed;
    int milestone;
    float lastKillTime = -10f;
    public int Killed => killed;
    public int TotalEnemies
    {
        get
        {
            int n = 0;
            foreach (Wave w in waves)
                n += w.count;
            return n;
        }
    }
    static readonly string[] milestoneText = { "KEEP IT UP!", "HALFWAY THERE!", "ALMOST DONE!" };
    static readonly float[] milestoneAt = { 0.25f, 0.5f, 0.8f };

    private void OnEnable()
    {
        //start (or carry on) when the area is switched on
        if (waveIndex < 0 && phase == Phase.Warning)
        {
            timer = startDelay;
            NextWave(true);
        }
    }

    //line up the next wave: warn first, spawn after
    void NextWave(bool first = false)
    {
        waveIndex++;
        spawnedInWave = 0;
        if (waveIndex >= waves.Length)
        {
            phase = Phase.Draining;
            return;
        }
        phase = Phase.Warning;
        timer = (first ? startDelay : 0f) + waves[waveIndex].warningTime;
        Banner("MORE CENTIPEDES INCOMING!", new Color(1f, 0.55f, 0.3f), Mathf.Max(2.5f, timer));
    }

    void Banner(string text, Color color, float seconds)
    {
        bannerText = text;
        bannerColor = color;
        bannerUntil = Time.time + seconds;
        bannerSeconds = seconds;
    }

    private void Update()
    {
        switch (phase)
        {
            case Phase.Warning:
                timer -= Time.deltaTime;
                if (timer <= 0f)
                    BeginSpawning();
                break;

            case Phase.Spawning:
                Wave wave = waves[waveIndex];
                timer -= Time.deltaTime;
                if (timer <= 0f && Alive < Mathf.Min(wave.maxAlive, absoluteMaxAlive))
                {
                    SpawnOne();
                    spawnedInWave++;
                    timer = wave.spawnInterval;
                }
                //all sent: the next wave's warning starts while this one is still being fought
                if (spawnedInWave >= wave.count)
                    NextWave();
                break;

            case Phase.Draining:
                if (Alive == 0)
                {
                    phase = Phase.Finished;
                    Banner("ALL CLEAR!", new Color(0.5f, 1f, 0.55f), 4f);
                    onCompleted?.Invoke();
                }
                break;
        }
    }

    void BeginSpawning()
    {
        phase = Phase.Spawning;
        timer = 0f;
        if (partyHealPerWave > 0)
            foreach (Fighter f in Fighter.All)
                if (f.team == Team.Gems && f.IsAlive && f.Health < f.maxHealth)
                    f.Heal(partyHealPerWave);
    }

    void SpawnOne()
    {
        Vector2 point;
        int facing;
        if (spawnAnywhere)
            point = PickSpot(out facing);
        else
        {
            //the old way: the end with fewer enemies near it gets the next one
            float middle = (leftSpawn.position.x + rightSpawn.position.x) * 0.5f;
            int onLeft = 0, onRight = 0;
            foreach (Fighter f in spawned)
            {
                if (f == null || !f.IsAlive)
                    continue;
                if (f.Position.x < middle)
                    onLeft++;
                else
                    onRight++;
            }
            bool left = onLeft == onRight ? !lastSpawnLeft : onLeft < onRight;
            lastSpawnLeft = left;
            point = (left ? leftSpawn : rightSpawn).position;
            facing = left ? 1 : -1;
        }
        StartCoroutine(SpawnAt(point, facing));
    }

    //a spot along the floor far from the party (and not on top of other enemies): the best of a handful of random tries
    Vector2 PickSpot(out int facing)
    {
        float x0 = Mathf.Min(leftSpawn.position.x, rightSpawn.position.x) + 1f, x1 = Mathf.Max(leftSpawn.position.x, rightSpawn.position.x) - 1f;
        float y = leftSpawn.position.y;
        float bestScore = float.MinValue, bestX = x0;
        for (int i = 0; i < 14; i++)
        {
            float x = Random.Range(x0, x1);
            float party = 99f, enemy = 99f;
            foreach (Fighter f in Fighter.All)
            {
                if (!f.IsAlive)
                    continue;
                float d = Mathf.Abs(f.Position.x - x);
                if (f.team == Team.Gems)
                    party = Mathf.Min(party, d);
                else if (f.team == Team.Centipedes)
                    enemy = Mathf.Min(enemy, d);
            }
            float score = Mathf.Min(party, minSpawnDistance * 2f) + 0.3f * Mathf.Min(enemy, 5f) + (party < minSpawnDistance ? -10f : 0f);
            if (score > bestScore)
            {
                bestScore = score;
                bestX = x;
            }
        }
        //they come in facing the nearest of the party
        float nearest = 0f, nearestDistance = float.MaxValue;
        foreach (Fighter f in Fighter.All)
            if (f.team == Team.Gems && f.IsAlive && Mathf.Abs(f.Position.x - bestX) < nearestDistance)
            {
                nearestDistance = Mathf.Abs(f.Position.x - bestX);
                nearest = f.Position.x;
            }
        facing = nearest >= bestX ? 1 : -1;
        return new Vector2(bestX, y);
    }

    //a warning mark first, so nothing appears out of thin air right next to someone
    System.Collections.IEnumerator SpawnAt(Vector2 point, int facing)
    {
        pending++;
        if (spawnWarningTime > 0f)
        {
            CombatFeedback.Text(point + Vector2.up * 1.1f, "!", SuStyle.Coral, 44);
            CombatFeedback.Puff(point + Vector2.up * 0.2f);
            yield return new WaitForSeconds(spawnWarningTime);
        }
        pending--;
        GameObject enemy = Instantiate(enemyPrefab, point, Quaternion.identity, transform);
        enemy.name = enemyPrefab.name;
        Fighter fighter = enemy.GetComponent<Fighter>();
        fighter.Motor.Face(facing);
        CentipedeBrain brain = enemy.GetComponent<CentipedeBrain>();
        if (brain != null)
            brain.aggroRange = enemyAggroRange;
        spawned.Add(fighter);
        fighter.Died += OnEnemyDied;
        CombatFeedback.Puff(point + Vector2.up * 0.3f);
    }

    void OnEnemyDied(Fighter f)
    {
        killed++;
        lastKillTime = Time.time;
        int total = TotalEnemies;
        if (milestone < milestoneAt.Length && killed >= milestoneAt[milestone] * total && phase != Phase.Finished)
        {
            //don't talk over a wave warning
            if (phase != Phase.Warning)
                Banner(milestoneText[milestone], new Color(1f, 0.9f, 0.4f), 2.5f);
            milestone++;
        }
    }

    //----- the cue and the progress bar -----

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint)
            return;
        SuStyle.Begin();
        Draw();
        SuStyle.End();
    }

    //Layout zones (virtual screen, at least 1000 wide): the party panel owns the top-left (x up to ~305),
    //the progress bar the top-centre, and the banner sits under the bar between the two side margins,
    //so none of them can land on another.
    void Draw()
    {
        float W = SuStyle.W, H = SuStyle.H;
        float margin = 330f;

        //the banner: a ribbon that pops in with a star on each side
        if (Time.time < bannerUntil)
            SuStyle.Banner(bannerText, bannerColor, bannerSeconds - (bannerUntil - Time.time), bannerSeconds);

        //while a wave is being announced a gem-shaped warning flashes at both edges, so you know they come from both sides
        if (phase == Phase.Warning)
        {
            float flash = Mathf.PingPong(Time.time * 3f, 1f);
            Color gem = Color.Lerp(SuStyle.Coral, SuStyle.StarYellow, flash);
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? 10f : W - 90f;
                Rect r = new Rect(x, H * 0.64f - 52f, 80f, 100f);
                SuStyle.Shape(SuStyle.DiamondTexture, new Rect(r.x - 6f, r.y - 6f, r.width + 12f, r.height + 12f), SuStyle.Plum);
                SuStyle.Shape(SuStyle.DiamondTexture, r, gem);
                SuStyle.Text(r, "!", 44, SuStyle.Cream, TextAnchor.MiddleCenter, 3f);
            }
        }

        if (phase == Phase.Finished)
            return;

        //progress across the top: how much of the whole fight is beaten, a star riding the tip of the fill,
        //a tick where each wave ends and the centipede's own face at the far end
        int total = Mathf.Max(1, TotalEnemies);
        float fraction = (float)killed / total;
        float barWidth = Mathf.Clamp(W - 2f * margin, 300f, 440f);
        float bump = Mathf.Clamp01(1f - (Time.time - lastKillTime) * 3f);
        Rect bar = new Rect((W - barWidth) * 0.5f - bump * 3f, 20f - bump * 2f, barWidth + bump * 6f, 20f + bump * 4f);
        Color fill = fraction < 0.5f ? Color.Lerp(SuStyle.Rose, SuStyle.StarYellow, fraction * 2f) : Color.Lerp(SuStyle.StarYellow, SuStyle.Mint, (fraction - 0.5f) * 2f);
        SuStyle.Bar(bar, fraction, fill, 3f);
        int running = 0;
        Color tick = new Color(SuStyle.Plum.r, SuStyle.Plum.g, SuStyle.Plum.b, 0.5f);
        for (int i = 0; i < waves.Length - 1; i++)
        {
            running += waves[i].count;
            SuStyle.Pill(new Rect(bar.x + bar.width * running / total - 1.5f, bar.y + 4f, 3f, bar.height - 8f), tick, 1.5f);
        }
        //the star rides the end of the fill
        float tipX = bar.x + Mathf.Max(bar.height, bar.width * fraction) - bar.height * 0.5f;
        SuStyle.Star(new Rect(tipX - 13f, bar.center.y - 13f, 26f, 26f), SuStyle.StarYellow, Time.time * 60f);
        //the enemy's face
        Rect icon = new Rect(bar.xMax + 10f, bar.center.y - 20f, 40f, 40f);
        SuStyle.OutlinedPill(icon, SuStyle.PlumSoft, SuStyle.Rose, 3f, 14f);
        if (enemyIcon != null)
        {
            Rect r = enemyIcon.textureRect;
            Texture2D tex = enemyIcon.texture;
            float aspect = r.width / r.height, w = Mathf.Min(34f, 34f * aspect), h = w / aspect;
            GUI.DrawTextureWithTexCoords(new Rect(icon.center.x - w * 0.5f, icon.center.y - h * 0.5f, w, h), tex, new Rect(r.x / tex.width, r.y / tex.height, r.width / tex.width, r.height / tex.height));
        }
        SuStyle.Text(new Rect(bar.x, bar.yMax + 6f, bar.width, 26f), "Defeated " + killed + " / " + total, 20, SuStyle.Cream, TextAnchor.MiddleCenter, 2f);
        SuStyle.Text(new Rect(icon.x - 10f, icon.yMax + 0f, icon.width + 20f, 22f), "x" + Alive, 16, SuStyle.Cream, TextAnchor.MiddleCenter, 2f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        if (leftSpawn != null)
            Gizmos.DrawWireSphere(leftSpawn.position, 0.4f);
        if (rightSpawn != null)
            Gizmos.DrawWireSphere(rightSpawn.position, 0.4f);
    }

}
