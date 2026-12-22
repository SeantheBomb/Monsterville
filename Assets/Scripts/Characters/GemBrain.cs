using UnityEngine;

//A Crystal Gem fighting on its own. Same rules as a player (it only uses the Fighter's Move / Jump / Attack / SetBlocking)
//but it plays smarter than a centipede:
// - picks its target by how dangerous and how hurt it is, not just who is closest, and helps whoever is in trouble
// - keeps just outside the enemy's reach until it can hit, instead of walking into punches
// - blocks when an enemy is winding up a punch at it
// - backs off to recover when low on health, and returns to the party when there is nothing to fight
// - jumps over things in its way
//Switch it off and turn a PlayerBrain on and the same Gem is playable.
public class GemBrain : FighterBrain
{

    [Tooltip("Who to stay near when there is nothing to fight. Found automatically (the player) if left empty")]
    public Fighter leader;
    public float followDistance = 2.5f;
    public float sightRange = 14f;

    [Header("Skill")]
    //0 = never blocks, 1 = always blocks a telegraphed hit
    [Range(0f, 1f)] public float blockChance = 0.8f;
    //retreats when health is at or below this fraction
    [Range(0f, 1f)] public float retreatHealth = 0.35f;
    //a short pause between decisions so it doesn't look robotic
    public float thinkInterval = 0.12f;

    Fighter target;
    float nextThink;
    bool retreating;
    float stuckTime;
    float lastX;

    private void Start()
    {
        if (leader == null)
            foreach (Fighter f in Fighter.All)
                if (f.GetComponent<PlayerBrain>() != null && f.GetComponent<PlayerBrain>().enabled)
                    leader = f;
    }

    private void Update()
    {
        if (!fighter.IsAlive)
            return;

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

        if (target == null)
        {
            Follow();
            return;
        }

        float dx = target.Position.x - fighter.Position.x;
        float dir = Mathf.Sign(dx);
        float gap = Mathf.Abs(dx) - HalfWidth(fighter) - HalfWidth(target);
        float theirReach = target.Reach + 0.1f;

        //1. someone is about to hit us from the front: put the guard up
        if (IncomingHit(target, dir) && Random.value < blockChance * Time.deltaTime * 20f)
        {
            fighter.Move(0f);
            fighter.Motor.Face((int)dir);
            fighter.SetBlocking(true);
            return;
        }
        fighter.SetBlocking(false);

        //2. hurt: keep away from the enemy
        if (retreating)
        {
            fighter.Move(-dir);
            AvoidObstacles(-dir);
            return;
        }

        //3. close enough: hit. A just-hit enemy can't hit back, so press the attack
        if (gap <= fighter.Reach * 0.8f)
        {
            fighter.Move(0f);
            fighter.Motor.Face((int)dir);
            fighter.Attack();
            return;
        }

        //4. enemy is about to swing and we're in its range but can't reach it: step back out of it
        if (target.IsWindingUp && gap < theirReach + 0.2f)
        {
            fighter.Move(-dir);
            return;
        }

        //5. otherwise close in, and jump up if the target is on a ledge above us
        fighter.Move(dir);
        AvoidObstacles(dir);
        if (target.Position.y - fighter.Position.y > 0.9f && fighter.Motor.IsGrounded)
            fighter.Jump();
        fighter.SetJumpHeld(true);
    }

    //the enemy to fight: the one most worth hitting. Closer, weaker and the ones threatening a teammate score higher
    Fighter PickTarget()
    {
        Fighter best = null;
        float bestScore = float.MinValue;
        foreach (Fighter other in Fighter.All)
        {
            if (!other.IsAlive || !fighter.IsEnemy(other))
                continue;
            float distance = Vector2.Distance(other.Position, fighter.Position);
            if (distance > sightRange)
                continue;

            float score = -distance;
            score += (1f - (float)other.Health / other.maxHealth) * 2f;
            //keeping hold of the current target stops it dithering between two
            if (other == target)
                score += 1f;
            //enemies close to the leader are a danger to them
            if (leader != null && leader.IsAlive)
                score += Mathf.Max(0f, 3f - Mathf.Abs(other.Position.x - leader.Position.x));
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

    //nothing to fight: stay with the leader
    void Follow()
    {
        fighter.SetBlocking(false);
        if (leader == null || !leader.IsAlive)
        {
            fighter.Move(0f);
            return;
        }
        float dx = leader.Position.x - fighter.Position.x;
        if (Mathf.Abs(dx) > followDistance)
        {
            fighter.Move(Mathf.Sign(dx));
            AvoidObstacles(Mathf.Sign(dx));
        }
        else
            fighter.Move(0f);
    }

    //if we're pushing against something and not getting anywhere, hop
    void AvoidObstacles(float dir)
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
