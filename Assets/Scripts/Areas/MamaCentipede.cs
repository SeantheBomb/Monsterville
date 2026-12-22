using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

//The boss of level 1. A long chain of pieces: the head leads and aims, the mane sits on the head, then a row of body
//segments and the tail follow along the exact path the head has flown, like the centipede in the old arcade game.
//
//The fight goes in a loop:
//  Active     it flies around the room spitting acid (aimed volleys, rings, snipes at the Gems, acid rain)
//  Stunned    Steven hit it with the freezer. It crashes to the floor and the Gems can hurt it. Only now.
//  Recovering it picks itself up (no shooting yet) and goes back to Active
//Everything it needs to know about the room comes from where this object is: the floor is the height of this object,
//and it patrols halfWidth to each side.
public class MamaCentipede : MonoBehaviour, IHittable
{

    [Tooltip("Her gem, left behind when she is defeated")]
    public Sprite gemSprite;

    public enum Phase { Waiting, Active, Stunned, Recovering, Defeated }

    [Header("Art (32x32 sprites facing left)")]
    public Sprite headSprite;
    public Sprite maneSprite;
    public Sprite bodySprite;
    public Sprite tailSprite;
    [Tooltip("Played on each piece when it is defeated")]
    public GameObject poofPrefab;

    [Header("Body")]
    public int bodyCount = 9;
    //distance between the middles of neighbouring pieces
    public float spacing = 1.35f;
    public float headScale = 2.2f;
    public float maneScale = 2.4f;
    public float bodyScaleFront = 1.9f;
    public float bodyScaleBack = 1.35f;
    public float tailScale = 1.5f;

    [Header("Fight")]
    public int maxHealth = 140;
    public float stunTime = 6f;
    //the freezer's own impact
    public int freezerDamage = 8;
    public float recoverTime = 1.3f;

    [Header("Flying")]
    //how far from the middle it swings to each side
    public float halfWidth = 13f;
    //height of the head above the floor, and how much it swoops up and down
    public float cruiseHeight = 3.3f;
    public float swoopHeight = 1.5f;
    //how fast it goes around (radians per second of its patrol path)
    public float patrolSpeed = 0.55f;
    public float maxSpeed = 8.5f;

    [Header("Acid")]
    public int acidDamage = 1;

    public UnityEvent onDefeated;
    public event Action Began, GotStunned, Recovered, Defeated;

    class Piece
    {
        public Transform transform;
        public SpriteRenderer view;
        public Rigidbody2D body;
        public float distance;     //how far behind the head along the path
        public float scale;
        public float radius;
        public bool hittable;
        public bool isHead;
        public Vector2 position;
    }

    readonly List<Piece> pieces = new List<Piece>();
    readonly List<Piece> targets = new List<Piece>();   //everything that can be hit (not the mane)
    Piece head, mane;
    readonly List<Vector2> trail = new List<Vector2>();
    Vector2 headPosition;
    Vector2 smoothDirection = Vector2.left;
    float patrolTime;
    float floorY;
    float sag;                  //0 = flying, 1 = flat on the floor
    float flatDirection = -1f;
    float phaseTimer;
    float stunLockUntil;
    float charge;               //0 to 1 while it winds up an attack
    float flash;
    float armorMessageAt;
    bool built;
    Transform[] stars;

    public Phase CurrentPhase { get; private set; } = Phase.Waiting;
    public int Health { get; private set; }
    public bool IsStunned => CurrentPhase == Phase.Stunned;
    public bool InCombat => CurrentPhase == Phase.Active || CurrentPhase == Phase.Stunned || CurrentPhase == Phase.Recovering;
    public Vector2 HeadPosition => headPosition;
    public int TargetCount => targets.Count;
    public Vector2 TargetPosition(int i) => targets[Mathf.Clamp(i, 0, targets.Count - 1)].position;
    public float TargetRadius(int i) => targets[Mathf.Clamp(i, 0, targets.Count - 1)].radius;
    //1 right after it is stunned, down to 0 when it gets back up
    public float StunLeft01 => CurrentPhase == Phase.Stunned ? Mathf.Clamp01(phaseTimer / stunTime) : 0f;
    float Rage => 1f + 0.6f * (1f - Health / (float)Mathf.Max(maxHealth, 1));

    //----- building the chain -----

    void Build()
    {
        if (built)
            return;
        built = true;
        floorY = transform.position.y;
        Health = maxHealth;

        mane = Make("Mane", maneSprite, maneScale, 40, false, 0f);
        head = Make("Head", headSprite, headScale, 42, true, 0f);
        head.isHead = true;
        for (int i = 0; i < bodyCount; i++)
        {
            float t = bodyCount <= 1 ? 0f : i / (float)(bodyCount - 1);
            float scale = Mathf.Lerp(bodyScaleFront, bodyScaleBack, t);
            //earlier pieces are drawn on top of the ones behind them
            Make("Body " + (i + 1), bodySprite, scale, 38 - i, true, 0.55f * headScale * 0.5f + (i + 1) * spacing);
        }
        Make("Tail", tailSprite, tailScale, 20, true, 0.55f * headScale * 0.5f + (bodyCount + 1) * spacing + 0.1f);

        stars = new Transform[3];
        for (int i = 0; i < 3; i++)
        {
            GameObject go = new GameObject("stun star");
            go.transform.SetParent(transform, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SuStyle.StarSprite;
            sr.color = SuStyle.StarYellow;
            sr.sortingOrder = 60;
            go.transform.localScale = Vector3.one * 2.4f;
            go.SetActive(false);
            stars[i] = go.transform;
        }
    }

    Piece Make(string pieceName, Sprite sprite, float scale, int order, bool hittable, float distance)
    {
        GameObject go = new GameObject(pieceName);
        go.transform.SetParent(transform, false);
        Piece p = new Piece { transform = go.transform, scale = scale, hittable = hittable, distance = distance };
        p.view = go.AddComponent<SpriteRenderer>();
        p.view.sprite = sprite;
        p.view.sortingOrder = order;
        go.transform.localScale = Vector3.one * scale;
        p.radius = 0.4f * scale;
        if (hittable)
        {
            //triggers on a kinematic body, so the Gems' attack boxes find them but nobody gets pushed around
            p.body = go.AddComponent<Rigidbody2D>();
            p.body.bodyType = RigidbodyType2D.Kinematic;
            CircleCollider2D c = go.AddComponent<CircleCollider2D>();
            c.isTrigger = true;
            c.radius = 0.4f;
            targets.Add(p);
        }
        pieces.Add(p);
        return p;
    }

    //----- starting the fight -----

    //it drops in through the top of the room and starts attacking
    public void Begin()
    {
        if (CurrentPhase != Phase.Waiting)
            return;
        Build();
        headPosition = new Vector2(transform.position.x + halfWidth, floorY + 11f);
        trail.Clear();
        trail.Add(headPosition);
        for (int i = 1; i < 200; i++)
            trail.Add(headPosition + new Vector2(0f, i * 0.12f));
        smoothDirection = Vector2.down;
        patrolTime = 0f;
        CurrentPhase = Phase.Active;
        PlaceEverything(0f);
        Began?.Invoke();
        StartCoroutine(FightLoop());
    }

    private void OnDisable()
    {
        StopAllCoroutines();
    }

    //----- every frame -----

    private void Update()
    {
        if (!built || CurrentPhase == Phase.Waiting)
            return;
        float dt = Time.deltaTime;
        flash = Mathf.Max(0f, flash - dt * 4f);

        switch (CurrentPhase)
        {
            case Phase.Active:
                patrolTime += dt * Rage;
                headPosition = Vector2.MoveTowards(headPosition, Patrol(patrolTime), maxSpeed * Mathf.Min(Rage, 1.3f) * dt);
                sag = Mathf.MoveTowards(sag, 0f, dt / 0.5f);
                break;

            case Phase.Stunned:
                //crashes to the floor, the body flattens out behind the head
                headPosition = Vector2.MoveTowards(headPosition, new Vector2(headPosition.x, floorY + head.radius), 9f * dt);
                sag = Mathf.MoveTowards(sag, 1f, dt / 0.45f);
                phaseTimer -= dt;
                if (phaseTimer <= 0f)
                {
                    CurrentPhase = Phase.Recovering;
                    phaseTimer = recoverTime;
                }
                break;

            case Phase.Recovering:
                patrolTime += dt * Rage;
                headPosition = Vector2.MoveTowards(headPosition, Patrol(patrolTime), maxSpeed * dt);
                sag = Mathf.MoveTowards(sag, 0f, dt / recoverTime);
                phaseTimer -= dt;
                if (phaseTimer <= 0f)
                {
                    CurrentPhase = Phase.Active;
                    Recovered?.Invoke();
                }
                break;
        }

        if (CurrentPhase != Phase.Defeated)
        {
            PlaceEverything(dt);
            if (CurrentPhase == Phase.Active)
                HurtTouching();
            if (CurrentPhase == Phase.Active || CurrentPhase == Phase.Recovering)
                CheckFreezer();
        }
    }

    Vector2 Patrol(float t)
    {
        float w = patrolSpeed;
        return new Vector2(transform.position.x + halfWidth * Mathf.Sin(t * w),
                           floorY + cruiseHeight + swoopHeight * Mathf.Sin(t * w * 2f + 0.8f));
    }

    //----- the snake -----

    void PlaceEverything(float dt)
    {
        //nothing to place before the fight has begun
        if (trail.Count < 2 || pieces.Count == 0)
            return;
        //remember where the head has been
        trail[0] = headPosition;
        if (Vector2.Distance(trail[0], trail[1]) > 0.12f)
            trail.Insert(1, trail[0]);
        float needed = pieces[pieces.Count - 1].distance + 3f;
        float length = 0f;
        for (int i = 1; i < trail.Count; i++)
        {
            length += Vector2.Distance(trail[i - 1], trail[i]);
            if (length > needed)
            {
                if (trail.Count > i + 2)
                    trail.RemoveRange(i + 2, trail.Count - (i + 2));
                break;
            }
        }

        //when flat on the floor the body lies in a straight line away from the head
        float lowest = floorY;
        for (int i = 0; i < targets.Count; i++)
        {
            Piece p = targets[i];
            Vector2 onPath = p.isHead ? headPosition : PointAt(p.distance);
            float along = p.distance;
            float flatX = headPosition.x + flatDirection * along;
            flatX = Mathf.Clamp(flatX, transform.position.x - halfWidth - 3f, transform.position.x + halfWidth + 3f);
            Vector2 flat = new Vector2(flatX, lowest + p.radius);
            p.position = Vector2.Lerp(onPath, flat, sag);
        }
        mane.position = head.position + (-smoothDirection) * (0.35f * headScale);

        //face along the body
        Vector2 headDirection = (head.position - targets[1].position);
        if (headDirection.sqrMagnitude > 0.0001f)
            smoothDirection = Vector2.Lerp(smoothDirection, headDirection.normalized, dt <= 0f ? 1f : Mathf.Clamp01(dt * 10f)).normalized;

        float time = Time.time;
        for (int i = 0; i < targets.Count; i++)
        {
            Piece p = targets[i];
            Vector2 ahead = i == 0 ? p.position + smoothDirection : targets[i - 1].position;
            Vector2 behind = i == targets.Count - 1 ? p.position : targets[i + 1].position;
            Vector2 dir = ahead - behind;
            if (dir.sqrMagnitude < 0.0001f)
                dir = smoothDirection;
            if (i == 0)
                dir = smoothDirection;
            Draw(p, dir, time);
        }
        Draw(mane, smoothDirection, time);
        UpdateStars(time);
    }

    //the point this far back along the head's path
    Vector2 PointAt(float distance)
    {
        float remaining = distance;
        for (int i = 0; i < trail.Count - 1; i++)
        {
            float length = Vector2.Distance(trail[i], trail[i + 1]);
            if (remaining <= length)
                return length <= 0.0001f ? trail[i] : Vector2.Lerp(trail[i], trail[i + 1], remaining / length);
            remaining -= length;
        }
        return trail[trail.Count - 1];
    }

    void Draw(Piece p, Vector2 direction, float time)
    {
        p.transform.position = p.position;
        if (p.body != null)
            p.body.position = p.position;

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        float legs = 1f;
        if (p == head || p == mane)
        {
            //the art looks left: when heading right it is flipped, and either way it stays the right way up
            if (direction.x >= 0f)
            {
                p.view.flipX = true;
            }
            else
            {
                p.view.flipX = false;
                angle += 180f;
            }
        }
        else
        {
            if (angle > 90f) angle -= 180f;
            if (angle < -90f) angle += 180f;
            //the little legs scurry: the body squashes and stretches along its length as it goes
            legs = 1f + 0.05f * Mathf.Sin(time * 14f + p.distance * 1.7f);
        }
        p.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        float pulse = p == head ? 1f + charge * 0.12f * Mathf.Sin(time * 30f) : 1f;
        p.transform.localScale = new Vector3(p.scale * pulse, p.scale * legs * pulse, 1f);

        Color tint = Color.white;
        if (CurrentPhase == Phase.Stunned)
            tint = Color.Lerp(new Color(0.7f, 0.88f, 1f), Color.white, 0.5f + 0.5f * Mathf.Sin(time * 8f));
        if (p == head && charge > 0f)
            tint = Color.Lerp(tint, new Color(0.6f, 1f, 0.35f), charge);
        tint = Color.Lerp(tint, new Color(1f, 0.55f, 0.55f), flash);
        p.view.color = tint;
    }

    void UpdateStars(float time)
    {
        bool on = CurrentPhase == Phase.Stunned;
        for (int i = 0; i < stars.Length; i++)
        {
            if (stars[i].gameObject.activeSelf != on)
                stars[i].gameObject.SetActive(on);
            if (!on)
                continue;
            float a = time * 3.5f + i * Mathf.PI * 2f / stars.Length;
            stars[i].position = head.position + new Vector2(Mathf.Cos(a) * 1.3f, 0.9f + Mathf.Sin(a) * 0.35f);
            stars[i].Rotate(0f, 0f, 200f * Time.deltaTime);
        }
    }

    //----- touching things -----

    //the body hurts anyone it touches (the Gems and Steven), except while it is stunned
    void HurtTouching()
    {
        foreach (Fighter f in Fighter.All)
        {
            if (f.team != Team.Gems || !f.IsAlive || f.Motor == null || f.Motor.Body == null)
                continue;
            foreach (Piece p in targets)
            {
                Vector2 near = f.Motor.Body.ClosestPoint(p.position);
                if (Vector2.Distance(near, p.position) < p.radius)
                {
                    float side = Mathf.Sign(f.Position.x - p.position.x);
                    f.TakeEnvironmentalHit(acidDamage, p.position, 0.3f, new Vector2(5f * (side == 0 ? 1 : side), 5f));
                    break;
                }
            }
        }
    }

    //a thrown freezer that reaches any part of the body stuns it
    void CheckFreezer()
    {
        if (Time.time < stunLockUntil)
            return;
        foreach (CarryRigidbodyPickup item in CarryRigidbodyPickup.All)
        {
            if (!item.Dangerous)
                continue;
            foreach (Piece p in targets)
            {
                if (Vector2.Distance(item.Center, p.position) < p.radius * 1.2f + item.HalfSize.magnitude * 0.8f)
                {
                    float side = Mathf.Sign(item.Center.x - p.position.x);
                    item.Bounce(new Vector2(2.5f * (side == 0 ? 1 : side), 2.5f));
                    Stun();
                    Damage(freezerDamage, p.position, side == 0 ? 1 : (int)side);
                    return;
                }
            }
        }
    }

    //----- being stunned and hit -----

    public void Stun()
    {
        if (CurrentPhase != Phase.Active && CurrentPhase != Phase.Recovering)
            return;
        CurrentPhase = Phase.Stunned;
        phaseTimer = stunTime;
        charge = 0f;
        //the body lies out towards the middle of the room
        flatDirection = headPosition.x > transform.position.x ? -1f : 1f;
        flash = 1f;
        StopCoroutines();
        CombatFeedback.Text(headPosition + Vector2.up * 1.6f, "STUNNED!", SuStyle.Sky, 40);
        CombatFeedback.Puff(headPosition);
        GotStunned?.Invoke();
    }

    void StopCoroutines()
    {
        StopAllCoroutines();
        //a new fight loop starts once it is Active again
        StartCoroutine(FightLoop());
    }

    //the Gems' (and Steven's) attacks land here. Only works while it is stunned
    public void ReceiveHit(Fighter attacker, AttackData attack)
    {
        int nearest = 0;
        float best = float.MaxValue;
        for (int i = 0; i < targets.Count; i++)
        {
            float d = Vector2.Distance(targets[i].position, attacker.Position);
            if (d < best) { best = d; nearest = i; }
        }
        Vector2 point = targets[nearest].position;
        int away = attacker.Facing;

        if (CurrentPhase != Phase.Stunned)
        {
            if (Time.time > armorMessageAt)
            {
                armorMessageAt = Time.time + 0.5f;
                CombatFeedback.Text(point + Vector2.up, "ARMORED!", new Color(0.75f, 0.75f, 0.8f), 24);
            }
            return;
        }

        Damage(attack.damage, point, away);
    }

    void Damage(int amount, Vector2 point, int away)
    {
        if (CurrentPhase == Phase.Defeated)
            return;
        Health = Mathf.Max(0, Health - amount);
        flash = 1f;
        CombatFeedback.Hit(point, point + Vector2.up * 0.8f, amount, away, Health <= 0);
        if (Health <= 0)
            Defeat();
    }

    void Defeat()
    {
        CurrentPhase = Phase.Defeated;
        StopAllCoroutines();
        StartCoroutine(DefeatRoutine());
    }

    IEnumerator DefeatRoutine()
    {
        for (int i = 0; i < stars.Length; i++)
            stars[i].gameObject.SetActive(false);
        //pieces pop one after another from the head to the tail
        foreach (Piece p in pieces)
        {
            CombatFeedback.Puff(p.position);
            if (poofPrefab != null)
            {
                GameObject poof = Instantiate(poofPrefab, p.position - new Vector2(0f, p.radius), Quaternion.identity);
                poof.transform.localScale = Vector3.one * p.scale * 0.7f;
            }
            p.view.enabled = false;
            if (p.body != null)
                p.body.simulated = false;
            yield return new WaitForSeconds(0.18f);
        }
        //she is poofed: her gem is left on the floor, then bubbled
        if (gemSprite != null)
            BubbledGem.Create(gemSprite, new Vector2(headPosition.x, floorY), transform.parent);
        Defeated?.Invoke();
        onDefeated?.Invoke();
        gameObject.SetActive(false);
    }

    //----- the acid -----

    IEnumerator FightLoop()
    {
        while (CurrentPhase != Phase.Defeated)
        {
            //wait for the fight to be on
            if (CurrentPhase != Phase.Active)
            {
                yield return null;
                continue;
            }
            int step = 0;
            while (CurrentPhase == Phase.Active)
            {
                yield return Wait(1.1f / Rage);
                if (CurrentPhase != Phase.Active) break;
                switch (step % 6)
                {
                    case 0: yield return Snipe(); break;
                    case 1: yield return Volley(3, 5, 13f, 7f); break;
                    case 2: yield return Ring(12, 3.6f); break;
                    case 3: yield return Rain(4f); break;
                    case 4: yield return Volley(2, 7, 11f, 6.5f); break;
                    case 5: yield return Ring(16, 3.2f); break;
                }
                step++;
            }
        }
    }

    //waits, but gives up as soon as it is no longer attacking
    IEnumerator Wait(float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end && CurrentPhase == Phase.Active)
            yield return null;
    }

    //the head glows green while it winds up
    IEnumerator Telegraph(float seconds)
    {
        float start = Time.time;
        while (Time.time - start < seconds && CurrentPhase == Phase.Active)
        {
            charge = (Time.time - start) / seconds;
            yield return null;
        }
        charge = 0f;
    }

    Fighter FindPlayer()
    {
        foreach (Fighter f in Fighter.All)
            if (f.team == Team.Gems && f.IsAlive && f.GetComponent<PlayerBrain>() != null && f.GetComponent<PlayerBrain>().enabled)
                return f;
        return null;
    }

    void Shoot(Vector2 direction, float speed, float gravity = 0f, float size = 1f)
    {
        AcidShot shot = AcidShot.Spawn(headPosition + direction.normalized * 0.9f, direction.normalized * speed, gravity, size);
        shot.damage = acidDamage;
    }

    //fans of acid thrown at Steven
    IEnumerator Volley(int volleys, int fan, float spreadDegrees, float speed)
    {
        for (int v = 0; v < volleys; v++)
        {
            yield return Telegraph(0.5f / Rage);
            if (CurrentPhase != Phase.Active) yield break;
            Fighter player = FindPlayer();
            Vector2 target = player != null ? player.Position : (Vector2)transform.position;
            Vector2 aim = (target - headPosition).normalized;
            float baseAngle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
            for (int i = 0; i < fan; i++)
            {
                float a = baseAngle + (i - (fan - 1) * 0.5f) * (spreadDegrees * 2f / Mathf.Max(fan - 1, 1));
                Vector2 d = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                Shoot(d, speed * Mathf.Min(Rage, 1.25f));
            }
            yield return Wait(0.55f / Rage);
            if (CurrentPhase != Phase.Active) yield break;
        }
    }

    //slow ring of acid in every direction: weave between the gaps
    IEnumerator Ring(int count, float speed)
    {
        for (int ring = 0; ring < 2; ring++)
        {
            yield return Telegraph(0.45f / Rage);
            if (CurrentPhase != Phase.Active) yield break;
            float offset = ring * 180f / count;
            for (int i = 0; i < count; i++)
            {
                float a = (offset + i * 360f / count) * Mathf.Deg2Rad;
                Shoot(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), speed, 0f, 1.15f);
            }
            yield return Wait(0.7f / Rage);
            if (CurrentPhase != Phase.Active) yield break;
        }
    }

    //one shot at each Gem. They must be behind cover
    IEnumerator Snipe()
    {
        yield return Telegraph(0.6f / Rage);
        if (CurrentPhase != Phase.Active) yield break;
        foreach (Fighter f in new List<Fighter>(Fighter.All))
        {
            if (f.team != Team.Gems || !f.IsAlive || f.GetComponent<PlayerBrain>() != null && f.GetComponent<PlayerBrain>().enabled)
                continue;
            Shoot(f.Position - headPosition, 8.5f * Mathf.Min(Rage, 1.25f), 0f, 1.2f);
            yield return Wait(0.35f / Rage);
            if (CurrentPhase != Phase.Active) yield break;
        }
    }

    //acid drips from along the body as it sweeps over the room
    IEnumerator Rain(float seconds)
    {
        yield return Telegraph(0.4f / Rage);
        float end = Time.time + seconds;
        while (Time.time < end && CurrentPhase == Phase.Active)
        {
            Piece p = targets[UnityEngine.Random.Range(1, targets.Count)];
            AcidShot shot = AcidShot.Spawn(p.position + Vector2.down * 0.3f, new Vector2(UnityEngine.Random.Range(-0.6f, 0.6f), -2f), 5f, 1f);
            shot.damage = acidDamage;
            yield return Wait(0.26f / Rage);
        }
    }

}
