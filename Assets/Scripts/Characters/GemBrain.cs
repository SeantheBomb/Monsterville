using System.Collections.Generic;
using UnityEngine;

public enum GemRole { Custom, Tank, Flanker, Brawler }

//which enemy a Gem likes to go for
public enum TargetPreference { Nearest, Weakest, Strongest, NearestToLeader }

//which side of the enemy a Gem tries to stand on
public enum ApproachSide { Nearest, LeaderSide, FarSide }

//A Crystal Gem fighting on its own. Same rules as a player (it only uses the Fighter's Move / Jump / Attack / SetBlocking)
//but it plays smarter than a centipede, and every Gem plays differently because of its role:
//  Tank     holds the line between the enemies and the leader, blocks a lot, soaks hits for the others.
//  Flanker  circles round to the far side of the pack, goes for the weak ones and hit-and-runs.
//  Brawler  charges in at whatever is hardest to deal with and keeps swinging.
//The team part: Gems claim targets so two of them don't go for the same enemy, keep apart from each other,
//and rest in their own spot around the leader when there is nothing to fight.
//Switch the brain off and turn a PlayerBrain on and the same Gem is playable.
public class GemBrain : FighterBrain
{

    static readonly List<GemBrain> all = new List<GemBrain>();

    [Tooltip("Pick a role then use the component menu 'Apply Role Preset' to fill in the numbers below")]
    public GemRole role = GemRole.Custom;

    [Tooltip("Who to stay near when there is nothing to fight. Found automatically (the player) if left empty")]
    public Fighter leader;
    public float sightRange = 16f;

    [Header("Choosing a fight")]
    public TargetPreference preference = TargetPreference.Nearest;
    public ApproachSide approach = ApproachSide.Nearest;
    //won't go further than this from the leader to chase something (the tank stays close, the others roam)
    public float leash = 12f;
    //how strongly it avoids an enemy another Gem has already claimed
    public float claimPenalty = 12f;

    [Header("Fighting style")]
    //0 = never blocks, 1 = always blocks a telegraphed hit
    [Range(0f, 1f)] public float blockChance = 0.6f;
    //retreats to the leader when health is at or below this fraction
    [Range(0f, 1f)] public float retreatHealth = 0.3f;
    //after every attack, backs off for this long (hit and run). 0 = stands and trades
    public float kiteTime = 0f;
    //rest between attacks
    public float attackPause = 0.15f;

    [Header("Team")]
    //stays at least this far from other Gems while walking about
    public float spacing = 1.6f;
    //where it waits when there is nothing to fight: this far from the leader towards the middle of the arena
    //(positive = in front of the leader, negative = behind)
    public float idleOffset = 1.5f;
    public float thinkInterval = 0.12f;

    //----- the boss fight -----
    //While the boss is up in the air shooting, the Gems stay behind their cover pillar (facing it). The moment it is stunned
    //they all run out and attack it, each taking a different part of its long body, until it gets up again.
    MamaCentipede boss;
    AcidBlocker cover;
    int bossSlot, bossSlots = 1;
    float coverSide = 1f;

    public bool InBossFight => boss != null;

    public void EnterBossFight(MamaCentipede mama, AcidBlocker coverPost, int slot, int slotCount)
    {
        boss = mama;
        cover = coverPost;
        bossSlot = slot;
        bossSlots = Mathf.Max(1, slotCount);
        target = null;
        retreating = false;
    }

    public void LeaveBossFight()
    {
        boss = null;
        cover = null;
    }

    Fighter target;
    float nextThink;
    bool retreating;
    float stuckTime;
    float lastX;
    float nextAttackAllowed;
    float kiteUntil;
    FighterState lastState;

    public Fighter Target => target;

    //----- roles -----

    [ContextMenu("Apply Role Preset")]
    public void ApplyRolePreset()
    {
        switch (role)
        {
            case GemRole.Tank:
                preference = TargetPreference.NearestToLeader;
                approach = ApproachSide.LeaderSide;
                leash = 5f; blockChance = 0.95f; retreatHealth = 0.12f; kiteTime = 0f; attackPause = 0.3f;
                spacing = 1.4f; idleOffset = 1.6f; claimPenalty = 12f;
                break;
            case GemRole.Flanker:
                preference = TargetPreference.Weakest;
                approach = ApproachSide.FarSide;
                leash = 14f; blockChance = 0.5f; retreatHealth = 0.45f; kiteTime = 0.5f; attackPause = 0.05f;
                spacing = 2.2f; idleOffset = -2.5f; claimPenalty = 12f;
                break;
            case GemRole.Brawler:
                preference = TargetPreference.Strongest;
                approach = ApproachSide.Nearest;
                leash = 10f; blockChance = 0.2f; retreatHealth = 0.2f; kiteTime = 0f; attackPause = 0f;
                spacing = 1.8f; idleOffset = 3f; claimPenalty = 12f;
                break;
        }
    }

    //----- setup -----

    protected override void Awake()
    {
        base.Awake();
    }

    private void OnEnable() { all.Add(this); }
    private void OnDisable() { all.Remove(this); }

    private void Start()
    {
        if (leader == null)
            foreach (Fighter f in Fighter.All)
                if (f.GetComponent<PlayerBrain>() != null && f.GetComponent<PlayerBrain>().enabled)
                    leader = f;
    }

    //----- each frame -----

    private void Update()
    {
        if (!fighter.IsAlive)
            return;

        if (boss != null)
        {
            BossStep();
            return;
        }

        //hit-and-run: the moment an attack ends, start backing off
        if (lastState == FighterState.Attack && fighter.State != FighterState.Attack)
        {
            nextAttackAllowed = Time.time + attackPause;
            if (kiteTime > 0f)
                kiteUntil = Time.time + kiteTime;
        }
        lastState = fighter.State;

        //being hit or mid-attack is the Fighter's business
        if (fighter.State == FighterState.Hurt || fighter.State == FighterState.Attack)
            return;

        if (Time.time >= nextThink)
        {
            nextThink = Time.time + thinkInterval;
            target = PickTarget();
            float health01 = (float)fighter.Health / fighter.maxHealth;
            if (health01 <= retreatHealth)
                retreating = true;
            else if (health01 > retreatHealth + 0.3f)
                retreating = false;
        }

        if (target == null || !target.IsAlive)
        {
            fighter.SetBlocking(false);
            GoTo(HomeX());
            return;
        }

        float dx = target.Position.x - fighter.Position.x;
        float dir = Mathf.Sign(dx);
        float gap = Mathf.Abs(dx) - HalfWidth(fighter) - HalfWidth(target);

        //1. an enemy is about to hit us from the front: guard
        if (IncomingHit(target, dir) && Random.value < blockChance * Time.deltaTime * 20f)
        {
            fighter.Move(0f);
            fighter.Motor.Face((int)dir);
            fighter.SetBlocking(true);
            return;
        }
        fighter.SetBlocking(false);

        //2. hurt: fall back to the leader and let the others cover
        if (retreating)
        {
            if (leader != null && leader != fighter && Mathf.Abs(leader.Position.x - fighter.Position.x) > 2.5f)
                GoTo(leader.Position.x);
            else
                fighter.Move(-dir);
            return;
        }

        //3. hit-and-run: just attacked, back off a moment
        if (Time.time < kiteUntil)
        {
            fighter.Move(-dir);
            return;
        }

        //4. in range: hit
        if (gap <= fighter.Reach * 0.85f && Time.time >= nextAttackAllowed)
        {
            fighter.Move(0f);
            fighter.Motor.Face((int)dir);
            fighter.Attack();
            return;
        }

        //5. enemy is winding up and we're in its range but can't reach it yet: step out of it
        if (target.IsWindingUp && gap < target.Reach + 0.2f && gap > fighter.Reach * 0.85f)
        {
            fighter.Move(-dir);
            return;
        }

        //6. close in to the spot this role likes, on the side of the enemy this role likes
        GoTo(AttackSpot(dir), true);
        if (target.Position.y - fighter.Position.y > 0.9f && fighter.Motor.IsGrounded)
            fighter.Jump();
        fighter.SetJumpHeld(true);
    }

    void BossStep()
    {
        if (fighter.State == FighterState.Hurt || fighter.State == FighterState.Attack)
            return;

        //beaten: stand around cheering near Steven
        if (boss.CurrentPhase == MamaCentipede.Phase.Defeated || !boss.gameObject.activeInHierarchy)
        {
            fighter.SetBlocking(false);
            GoTo(HomeX());
            return;
        }

        if (!boss.IsStunned)
        {
            fighter.SetBlocking(false);
            if (cover == null)
            {
                fighter.Move(0f);
                return;
            }
            //stand on the side of the pillar away from the head. Only swap sides once the head is clearly past
            Bounds c = cover.Bounds;
            float headSide = boss.HeadPosition.x - c.center.x;
            if (Mathf.Abs(headSide) > 0.6f)
                coverSide = -Mathf.Sign(headSide);
            float standX = c.center.x + coverSide * (c.extents.x + HalfWidth(fighter) + 0.15f);
            if (Mathf.Abs(standX - fighter.Position.x) > 0.12f)
                GoTo(standX, true);
            else
            {
                fighter.Move(0f);
                fighter.SetJumpHeld(false);
                fighter.Motor.Face(boss.HeadPosition.x >= fighter.Position.x ? 1 : -1);
            }
            return;
        }

        //stunned: everyone gets a different part of the body, so they don't pile onto one spot
        int index = Mathf.RoundToInt((bossSlot + 0.5f) / bossSlots * (boss.TargetCount - 1));
        Vector2 spot = boss.TargetPosition(index);
        float radius = boss.TargetRadius(index);
        float dx = spot.x - fighter.Position.x;
        float dir = Mathf.Sign(dx == 0f ? 1f : dx);
        float gap = Mathf.Abs(dx) - HalfWidth(fighter) - radius * 0.6f;
        if (gap <= fighter.Reach * 0.85f && Mathf.Abs(spot.y - fighter.Position.y) < 1.6f)
        {
            fighter.Move(0f);
            fighter.Motor.Face((int)dir);
            if (Time.time >= nextAttackAllowed)
            {
                fighter.Attack();
                nextAttackAllowed = Time.time + attackPause;
            }
            return;
        }
        GoTo(spot.x - dir * (HalfWidth(fighter) + radius * 0.6f + fighter.Reach * 0.5f), true);
        if (spot.y - fighter.Position.y > 0.9f && fighter.Motor.IsGrounded)
            fighter.Jump();
        fighter.SetJumpHeld(true);
    }

    //where to stand to fight this enemy: just inside our reach, on our preferred side of it
    float AttackSpot(float directDir)
    {
        float standOff = HalfWidth(fighter) + HalfWidth(target) + fighter.Reach * 0.6f;
        float side = -directDir;   //default: the side we are already on
        if (leader != null && leader != fighter)
        {
            float towardLeader = Mathf.Sign(leader.Position.x - target.Position.x);
            if (approach == ApproachSide.LeaderSide)
                side = towardLeader == 0f ? side : towardLeader;
            else if (approach == ApproachSide.FarSide)
                side = towardLeader == 0f ? side : -towardLeader;
        }
        float spot = target.Position.x + side * standOff;

        //don't stack on another Gem: shift along if one is already there
        foreach (GemBrain other in all)
        {
            if (other == this || !other.fighter.IsAlive)
                continue;
            float otherX = other.fighter.Position.x;
            if (Mathf.Abs(otherX - spot) < spacing * 0.5f)
                spot += (spot >= otherX ? 1f : -1f) * spacing * 0.5f;
        }
        return spot;
    }

    //where to wait when nothing is going on: our own slot around the leader, towards the middle of the arena
    float HomeX()
    {
        if (leader == null || leader == fighter || !leader.IsAlive)
            return fighter.Position.x;
        float middle = AreaManager.Instance != null && AreaManager.Instance.Current != null
            ? AreaManager.Instance.Current.transform.position.x : leader.Position.x;
        float forward = Mathf.Sign(middle - leader.Position.x);
        if (forward == 0f)
            forward = 1f;
        float spot = leader.Position.x + forward * idleOffset;
        foreach (GemBrain other in all)
        {
            if (other == this || !other.fighter.IsAlive)
                continue;
            float otherX = other.fighter.Position.x;
            if (Mathf.Abs(otherX - spot) < spacing * 0.6f)
                spot += (spot >= otherX ? 1f : -1f) * spacing * 0.6f;
        }
        return spot;
    }

    //walk to an x position, hopping if blocked. Stops when close enough
    void GoTo(float x, bool eager = false)
    {
        float dx = x - fighter.Position.x;
        if (Mathf.Abs(dx) < (eager ? 0.05f : 0.3f))
        {
            fighter.Move(0f);
            fighter.SetJumpHeld(false);
            return;
        }
        fighter.Move(Mathf.Sign(dx));
        AvoidObstacles();
    }

    //----- picking a fight -----

    //the enemy this Gem wants most: its preference, its leash, and whether a teammate already has it
    Fighter PickTarget()
    {
        Fighter best = null;
        float bestScore = float.MinValue;
        float leaderX = leader != null ? leader.Position.x : fighter.Position.x;
        foreach (Fighter other in Fighter.All)
        {
            if (!other.IsAlive || !fighter.IsEnemy(other))
                continue;
            float distance = Vector2.Distance(other.Position, fighter.Position);
            if (distance > sightRange)
                continue;

            float score = -distance * 0.5f;
            float health01 = (float)other.Health / other.maxHealth;
            switch (preference)
            {
                case TargetPreference.Nearest:
                    score -= distance * 0.8f;
                    break;
                case TargetPreference.Weakest:
                    score += (1f - health01) * 4f - other.Health * 0.5f;
                    break;
                case TargetPreference.Strongest:
                    score += other.Health * 1.2f + (other.IsWindingUp ? 1f : 0f);
                    break;
                case TargetPreference.NearestToLeader:
                    score += Mathf.Max(0f, 6f - Mathf.Abs(other.Position.x - leaderX)) * 0.9f;
                    break;
            }

            //stay within the leash of the leader
            score -= Mathf.Max(0f, Mathf.Abs(other.Position.x - leaderX) - leash) * 1.2f;

            //someone else is already on this one: look for another unless it's the only choice
            foreach (GemBrain mate in all)
                if (mate != this && mate.fighter.IsAlive && mate.target == other)
                    score -= claimPenalty;

            //keep hold of the current target so it doesn't dither
            if (other == target)
                score += 1.2f;

            if (score > bestScore)
            {
                bestScore = score;
                best = other;
            }
        }
        return best;
    }

    //is this enemy swinging at us, from the side we are facing/standing on, and close enough to land it
    bool IncomingHit(Fighter enemy, float dirToEnemy)
    {
        if (!enemy.IsWindingUp)
            return false;
        if (enemy.Facing != -(int)dirToEnemy)
            return false;
        float gap = Mathf.Abs(enemy.Position.x - fighter.Position.x) - HalfWidth(fighter) - HalfWidth(enemy);
        return gap < enemy.Reach + 0.25f;
    }

    //if we're pushing against something and not getting anywhere, hop
    void AvoidObstacles()
    {
        float x = fighter.Position.x;
        if (Mathf.Abs(x - lastX) < 0.005f && fighter.Motor.IsGrounded)
            stuckTime += Time.deltaTime;
        else
            stuckTime = 0f;
        lastX = x;
        if (stuckTime > 0.15f)
        {
            fighter.Jump();
            fighter.SetJumpHeld(true);
            stuckTime = 0f;
        }
    }

    static float HalfWidth(Fighter f)
    {
        return f.Motor.Body != null ? f.Motor.Body.bounds.extents.x : 0.3f;
    }

}
