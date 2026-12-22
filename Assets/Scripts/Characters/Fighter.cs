using System;
using System.Collections.Generic;
using UnityEngine;

public enum Team { Gems, Centipedes, Neutral }

public enum FighterState { Free, Attack, Block, Hurt, Dead }

//One attack in a combo. Times are in seconds
[Serializable]
public class AttackData
{
    public string name = "Punch";

    [Header("Timing")]
    //wind up before the hit can land
    public float startup = 0.1f;
    //how long the hit can land for
    public float active = 0.12f;
    //cool down after, can't do anything else
    public float recovery = 0.2f;
    //press attack again this soon after this attack ends to go straight into the next attack in the list
    public float comboWindow = 0.25f;

    [Header("Hit")]
    public int damage = 1;
    //how hard the victim is thrown, x is away from the attacker
    public Vector2 knockback = new Vector2(4f, 3f);
    //how long the victim is stunned
    public float hitstun = 0.3f;

    [Header("Hitbox (in front of the attacker)")]
    //how far out from the body it reaches
    public float reach = 0.6f;
    //how tall the box is, centred on the body
    public float height = 0.8f;

    [Header("Movement")]
    //1 = can still run at full speed while attacking, 0 = rooted
    [Range(0f, 1f)] public float moveSpeedScale = 0f;

    public float Total => startup + active + recovery;
}

//Everything a character needs to fight: health, team, punch, block, getting hurt. It sits on top of a PlatformerMotor and
//never reads input. A brain (PlayerBrain, a bot) calls Move / Jump / Punch / SetBlocking and the Fighter does the rest, so
//players, Gems and centipedes all fight by the same rules.
[RequireComponent(typeof(PlatformerMotor))]
public class Fighter : MonoBehaviour
{

    public static readonly List<Fighter> All = new List<Fighter>();

    public Team team = Team.Gems;
    //shown on the party panel
    public string displayName = "";

    [Header("Health")]
    public int maxHealth = 5;
    //after being hit you can't be hit again for this long on top of the stun. Stops stun locks
    public float invulnerableAfterHit = 0.4f;
    //-1 = stays down. Otherwise comes back at its start position after this many seconds (useful for training dummies)
    public float respawnAfterDeath = -1f;

    [Header("Attacks (a longer list = a combo)")]
    public AttackData[] attacks = { new AttackData() };

    [Header("Block")]
    //1 = full damage gets through, 0 = a block stops everything. Only blocks hits from the front
    [Range(0f, 1f)] public float blockedDamageMultiplier = 0f;

    [Header("When it dies")]
    //how long the body lies there before it vanishes (only if vanishAfterDeath)
    public float corpseTime = 1f;
    //true = the body disappears after corpseTime (centipedes). False = it stays down, or respawns if respawnAfterDeath is set
    public bool vanishAfterDeath = false;
    //when the body vanishes, remove it from the scene for good (false = just switch it off)
    public bool destroyOnVanish = true;
    //spawned where it died, right before the body disappears. The poof animation goes here
    public GameObject deathEffect;
    //the effect starts this long before the body vanishes, so the poof is already covering it when it goes
    public float effectLead = 0.1f;

    [Header("Feedback")]
    //tint the sprite when hurt (red) or blocking (blue). Handy while the Hurt and Block art isn't drawn yet
    public bool tintFeedback = true;
    //a small health bar floating over this fighter's head (the party's health is on the HUD panel instead)
    public bool showFloatingBar = false;

    [Header("Weapon art")]
    //the weapon's own sprite, shown swinging during attacks (replaces the plain white slash)
    public Sprite weaponSprite;
    public WeaponStyle weaponStyle = WeaponStyle.Slash;
    public float weaponScale = 1f;
    //the sprite's normal colour. Tint a copy of one character's art to tell teams apart while the real art is still being drawn
    public Color baseColor = Color.white;

    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
    public int Health { get; private set; }
    public FighterState State { get; private set; } = FighterState.Free;
    public bool IsAlive => State != FighterState.Dead;
    public PlatformerMotor Motor { get; private set; }
    public int Facing => Motor.Facing;
    public Vector2 Position => Motor.Body != null ? (Vector2)Motor.Body.bounds.center : (Vector2)transform.position;
    public bool IsBlocking => State == FighterState.Block;
    public bool IsAttacking => State == FighterState.Attack;
    public int ComboIndex { get; private set; }
    public float StateTime => stateTime;
    public AttackData CurrentAttack => State == FighterState.Attack ? attacks[ComboIndex] : null;
    public float Reach => attacks.Length > 0 ? attacks[0].reach : 0.5f;
    //how long until the attack that's starting can hit (0 once it's active). Brains use this to know when to block
    public bool IsWindingUp => State == FighterState.Attack && stateTime < attacks[ComboIndex].startup + attacks[ComboIndex].active;

    public event Action<Fighter> Hurt;
    public event Action<Fighter> Died;

    CharacterAnimator animator;
    SpriteRenderer view;

    //what the brain asked for this frame
    float moveIntent;
    bool jumpHeld;
    bool blockHeld;
    bool attackQueued;

    float stateTime;
    float stateLength;
    float lastAttackEnd = -10f;
    float invulnerableUntil;
    bool vanished;
    bool effectSpawned;
    Vector3 startPosition;

    bool swingShown;
    readonly HashSet<Fighter> hitThisAttack = new HashSet<Fighter>();
    //things that aren't fighters (the boss) hit by this attack
    readonly HashSet<object> hitThings = new HashSet<object>();
    readonly Collider2D[] hitBuffer = new Collider2D[32];

    //----- what a brain tells the fighter -----

    public void Move(float direction) { moveIntent = direction; }
    public void Jump() { if (State == FighterState.Free) Motor.Jump(); }
    public void SetJumpHeld(bool held) { jumpHeld = held; }
    public void SetBlocking(bool block) { blockHeld = block; }

    //start an attack, or chain into the next one if one is already going
    public void Attack()
    {
        if (State == FighterState.Free)
        {
            bool chain = Time.time - lastAttackEnd <= attacks[Mathf.Clamp(ComboIndex, 0, attacks.Length - 1)].comboWindow
                && ComboIndex + 1 < attacks.Length;
            StartAttack(chain ? ComboIndex + 1 : 0);
        }
        else if (State == FighterState.Attack)
            attackQueued = true;
    }

    //----- setup -----

    private void Awake()
    {
        Motor = GetComponent<PlatformerMotor>();
        animator = GetComponentInChildren<CharacterAnimator>();
        view = animator != null ? animator.GetComponent<SpriteRenderer>() : null;
        //characters are always drawn in front of platforms, cover, scenery and the boss's body (the player in front of everyone),
        //but behind the effects (acid 46+, hit sparks, weapon swings)
        if (view != null)
            view.sortingOrder = Mathf.Max(view.sortingOrder, GetComponent<PlayerBrain>() != null ? 44 : (team == Team.Gems ? 43 : 41));
        Health = maxHealth;
        startPosition = transform.position;
    }

    //friends walk straight through each other instead of getting blocked (and don't stand on each other's heads).
    //Ignoring a pair of colliders sticks even when one of them is switched off for a while (area changes)
    private void OnEnable()
    {
        All.Add(this);
        if (Motor == null)
            Motor = GetComponent<PlatformerMotor>();
        Collider2D mine = Motor.Body != null ? Motor.Body : GetComponent<Collider2D>();
        if (mine == null)
            return;
        foreach (Fighter other in All)
        {
            if (other == this || other.team != team || team == Team.Neutral)
                continue;
            Collider2D theirs = other.Motor != null && other.Motor.Body != null ? other.Motor.Body : other.GetComponent<Collider2D>();
            if (theirs != null)
                Physics2D.IgnoreCollision(mine, theirs, true);
        }
    }
    private void OnDisable() { All.Remove(this); }

    //recover health (up to the maximum) with a green number
    public void Heal(int amount)
    {
        if (!IsAlive || amount <= 0)
            return;
        int gained = Mathf.Min(amount, maxHealth - Health);
        if (gained <= 0)
            return;
        Health += gained;
        CombatFeedback.Text(AboveHead(), "+" + gained, new Color(0.45f, 1f, 0.5f), 26);
    }

    //where this fighter comes back after dying (area changes update it)
    public void SetRespawnPoint(Vector3 position) { startPosition = position; }

    //switch collisions between this body and the others on or off. Friends always keep ignoring each other
    void SetCollisionWithFighters(bool collide)
    {
        Collider2D mine = Motor.Body != null ? Motor.Body : GetComponent<Collider2D>();
        if (mine == null)
            return;
        foreach (Fighter other in All)
        {
            if (other == this)
                continue;
            Collider2D theirs = other.Motor != null && other.Motor.Body != null ? other.Motor.Body : other.GetComponent<Collider2D>();
            if (theirs == null)
                continue;
            bool friends = other.team == team && team != Team.Neutral;
            Physics2D.IgnoreCollision(mine, theirs, !collide || friends);
        }
    }

    public void Revive()
    {
        vanished = false;
        effectSpawned = false;
        SetCollisionWithFighters(true);
        Health = maxHealth;
        State = FighterState.Free;
        Motor.SetControlled(true);
        Motor.Teleport(startPosition);
        invulnerableUntil = Time.time + 0.5f;
    }

    //----- the state machine -----

    private void Update()
    {
        stateTime += Time.deltaTime;

        switch (State)
        {
            case FighterState.Free: UpdateFree(); break;
            case FighterState.Attack: UpdateAttack(); break;
            case FighterState.Block: UpdateBlock(); break;
            case FighterState.Hurt:
                if (stateTime >= stateLength)
                    EnterFree();
                break;
            case FighterState.Dead:
                if (vanishAfterDeath && !effectSpawned && stateTime >= corpseTime - effectLead)
                    SpawnDeathEffect();
                if (vanishAfterDeath && stateTime >= corpseTime)
                    Vanish();
                else if (!vanishAfterDeath && respawnAfterDeath >= 0f && stateTime >= respawnAfterDeath)
                    Revive();
                break;
        }

        Motor.SetJumpHeld(jumpHeld);
        UpdateLook();
    }

    //the body is gone: poof where it lay, then switch it off
    void SpawnDeathEffect()
    {
        effectSpawned = true;
        //at the feet (the effect art sits on its bottom edge)
        Vector3 feet = new Vector3(Position.x, Motor.Body.bounds.min.y, 0f);
        if (deathEffect != null)
            Instantiate(deathEffect, feet, Quaternion.identity);
        else
            CombatFeedback.Puff(Position);
    }

    void Vanish()
    {
        if (!effectSpawned)
            SpawnDeathEffect();
        vanished = true;
        if (destroyOnVanish)
            Destroy(gameObject);
        else
            gameObject.SetActive(false);
    }

    void UpdateFree()
    {
        Motor.Move(moveIntent);
        if (blockHeld && Motor.IsGrounded)
            EnterBlock();
    }

    void UpdateAttack()
    {
        AttackData attack = attacks[ComboIndex];
        Motor.Move(moveIntent);

        if (stateTime >= attack.startup && stateTime < attack.startup + attack.active)
        {
            if (!swingShown)
            {
                swingShown = true;
                //no punch art yet: show the swing as a slash so you can see an attack happened
                if (weaponSprite == null && (animator == null || !animator.Has(AnimState.Punch)))
                    CombatFeedback.Swing(HitboxCenter(attack), new Vector2(attack.reach, attack.height), Facing, attack.active + 0.06f);
            }
            DealHits(attack);
        }

        if (stateTime >= attack.Total)
        {
            lastAttackEnd = Time.time;
            if (attackQueued && ComboIndex + 1 < attacks.Length)
                StartAttack(ComboIndex + 1);
            else
                EnterFree();
        }
    }

    void UpdateBlock()
    {
        Motor.Move(0f);
        if (!blockHeld || !Motor.IsGrounded)
            EnterFree();
    }

    void EnterFree()
    {
        State = FighterState.Free;
        Motor.SetControlled(true);
        Motor.SetSpeedScale(1f);
        Motor.LockFacing(false);
        stateTime = 0f;
        attackQueued = false;
        if (animator != null)
            animator.speed = 1f;
    }

    void StartAttack(int index)
    {
        ComboIndex = index;
        AttackData attack = attacks[index];
        State = FighterState.Attack;
        stateTime = 0f;
        stateLength = attack.Total;
        attackQueued = false;
        swingShown = false;
        hitThisAttack.Clear();
        hitThings.Clear();
        Motor.SetSpeedScale(attack.moveSpeedScale);
        Motor.LockFacing(true);
        PlayOneShot(AnimState.Punch, attack.Total);
        if (weaponSprite != null && weaponStyle != WeaponStyle.None)
            WeaponSwing.Spawn(this, attack, weaponSprite, weaponStyle, weaponScale);
    }

    void EnterBlock()
    {
        State = FighterState.Block;
        stateTime = 0f;
        Motor.SetSpeedScale(0f);
        Motor.LockFacing(true);
        PlayOneShot(AnimState.Block, 0f);
    }

    //play a non-looping animation from its first frame, stretched to take "duration" seconds (0 = normal speed)
    void PlayOneShot(AnimState state, float duration)
    {
        if (animator == null)
            return;
        animator.Play(state, true);
        float length = animator.LengthOf(state);
        animator.speed = animator.Has(state) && duration > 0f && length > 0f ? length / duration : 1f;
    }

    //hit everything in the box in front of us that we haven't hit yet and that isn't on our team
    void DealHits(AttackData attack)
    {
        Vector2 center = HitboxCenter(attack);
        Vector2 size = new Vector2(attack.reach, attack.height);

        int count = Physics2D.OverlapBoxNonAlloc(center, size, 0f, hitBuffer);
        for (int i = 0; i < count; i++)
        {
            Fighter target = hitBuffer[i].GetComponentInParent<Fighter>();
            if (target == null)
            {
                IHittable thing = hitBuffer[i].GetComponentInParent<IHittable>();
                if (thing != null && hitThings.Add(thing))
                    thing.ReceiveHit(this, attack);
                continue;
            }
            if (target == this || !IsEnemy(target) || hitThisAttack.Contains(target))
                continue;
            hitThisAttack.Add(target);
            target.TakeHit(this, attack);
        }
    }

    //the middle of the box in front of us that this attack hits
    public Vector2 HitboxCenter(AttackData attack)
    {
        Bounds body = Motor.Body.bounds;
        return new Vector2(body.center.x + Facing * (body.extents.x + attack.reach * 0.5f), body.center.y);
    }

    //a point above the head where it is DRAWN. The body is drawn smoothed between physics steps, so a marker that follows
    //the physics position instead would jitter against the camera
    public Vector2 DrawnAbove(float lift)
    {
        Bounds b = Motor.Body.bounds;
        Vector2 drawnShift = (Vector2)transform.position - Motor.PhysicsPosition;
        return new Vector2(b.center.x, b.max.y + lift) + drawnShift;
    }

    Vector2 AboveHead()
    {
        Bounds b = Motor.Body.bounds;
        return new Vector2(b.center.x, b.max.y + 0.3f);
    }

    public bool IsEnemy(Fighter other)
    {
        return other.team != team && other.team != Team.Neutral && team != Team.Neutral;
    }

    //----- being hit -----

    public void TakeHit(Fighter attacker, AttackData attack)
    {
        ApplyHit(attacker.Position, attacker.Facing, attacker.HitboxCenter(attack), attack, true);
    }

    //damage from something that isn't a fighter (acid, the boss's body). It can't be blocked: you have to get out of the way
    public void TakeEnvironmentalHit(int damage, Vector2 from, float hitstun, Vector2 knockback)
    {
        AttackData hit = new AttackData { name = "Environment", damage = damage, hitstun = hitstun, knockback = knockback };
        ApplyHit(from, 1, from, hit, false);
    }

    void ApplyHit(Vector2 fromPosition, int fromFacing, Vector2 hitCenter, AttackData attack, bool canBlock)
    {
        if (!IsAlive || Time.time < invulnerableUntil)
            return;

        float side = Mathf.Sign(Position.x - fromPosition.x);
        if (side == 0f)
            side = fromFacing;

        //blocking works on hits from the side we're facing
        bool fromFront = side == -Facing;
        Vector2 impact = Vector2.Lerp(hitCenter, Position, 0.5f);
        if (canBlock && IsBlocking && fromFront)
        {
            int through = Mathf.RoundToInt(attack.damage * blockedDamageMultiplier);
            if (through <= 0)
            {
                CombatFeedback.Block(impact, AboveHead(), (int)side);
                return;
            }
            Health -= through;
            CombatFeedback.Hit(impact, AboveHead(), through, (int)side, Health <= 0);
            if (Health <= 0)
                Die(side, attack);
            return;
        }

        Health -= attack.damage;
        CombatFeedback.Hit(impact, AboveHead(), attack.damage, (int)side, Health <= 0);
        Hurt?.Invoke(this);
        if (Health <= 0)
        {
            Die(side, attack);
            return;
        }

        State = FighterState.Hurt;
        stateTime = 0f;
        stateLength = attack.hitstun;
        attackQueued = false;
        invulnerableUntil = Time.time + attack.hitstun + invulnerableAfterHit;
        Motor.SetControlled(false);
        Motor.SetSpeedScale(1f);
        Motor.LockFacing(false);
        Motor.Knockback(new Vector2(attack.knockback.x * side, attack.knockback.y));
        PlayOneShot(AnimState.Hurt, attack.hitstun);
    }

    void Die(float side, AttackData attack)
    {
        Health = 0;
        State = FighterState.Dead;
        stateTime = 0f;
        Motor.SetControlled(false);
        Motor.Knockback(new Vector2(attack.knockback.x * side, attack.knockback.y));
        PlayOneShot(AnimState.Hurt, 0f);
        //a body doesn't block anyone: it passes through every fighter (ground still holds it up)
        SetCollisionWithFighters(false);
        Died?.Invoke(this);
    }

    //----- how it looks -----

    void UpdateLook()
    {
        if (animator == null)
            return;

        animator.SetFacing(Motor.Facing);

        if (State == FighterState.Free)
        {
            if (!Motor.IsGrounded)
                animator.Pose(AnimState.Jump, Motor.Velocity.y > 0.1f ? 0 : int.MaxValue);
            else if (Mathf.Abs(Motor.Velocity.x) > 0.1f)
                animator.Play(AnimState.Run);
            else
                animator.Play(AnimState.Idle);
        }

        if (tintFeedback && view != null)
        {
            Color tint = baseColor;
            if (State == FighterState.Dead && vanishAfterDeath && stateTime > corpseTime - 0.35f)
                tint = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.PingPong(Time.time * 14f, 1f) > 0.5f ? 0.9f : 0.25f);
            else if (State == FighterState.Hurt || State == FighterState.Dead)
                tint = Color.Lerp(baseColor, new Color(1f, 0.3f, 0.3f), 0.6f);
            else if (State == FighterState.Block)
                tint = Color.Lerp(baseColor, new Color(0.5f, 0.75f, 1f), 0.6f);
            else if (Time.time < invulnerableUntil)
                tint = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.PingPong(Time.time * 12f, 1f) > 0.5f ? 1f : 0.5f);
            view.color = tint;
        }
    }

    //the hitbox while it can hit (red), in the Scene view
    private void OnDrawGizmos()
    {
        if (State != FighterState.Attack || Motor == null || Motor.Body == null)
            return;
        AttackData attack = attacks[ComboIndex];
        Bounds body = Motor.Body.bounds;
        Vector2 center = new Vector2(body.center.x + Facing * (body.extents.x + attack.reach * 0.5f), body.center.y);
        bool active = stateTime >= attack.startup && stateTime < attack.startup + attack.active;
        Gizmos.color = active ? Color.red : new Color(1f, 0.6f, 0f, 0.5f);
        Gizmos.DrawWireCube(center, new Vector3(attack.reach, attack.height, 0f));
    }
}
