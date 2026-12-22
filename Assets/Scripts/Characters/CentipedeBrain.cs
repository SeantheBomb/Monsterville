using UnityEngine;

//The centipede babies' brain, deliberately simple: go for whatever enemy is closest, walk up to it, hit it, repeat.
//No blocking, no dodging, no teamwork. That is what makes the Gems look smart next to them.
public class CentipedeBrain : FighterBrain
{

    //only notices enemies this close
    public float aggroRange = 12f;
    //starts punching when the target is within this distance (edge to edge)
    public float attackDistance = 0.45f;
    //rests this long between attacks
    public float attackCooldown = 1.1f;
    //a short random pause before reacting, so a pack doesn't move as one
    public Vector2 reactionDelay = new Vector2(0.1f, 0.4f);

    Fighter target;
    float nextAttackTime;
    float nextThinkTime;

    private void Update()
    {
        if (!fighter.IsAlive)
            return;

        if (Time.time >= nextThinkTime)
        {
            target = Closest();
            nextThinkTime = Time.time + Random.Range(reactionDelay.x, reactionDelay.y);
        }
        if (target == null || !target.IsAlive)
        {
            fighter.Move(0f);
            return;
        }

        float dx = target.Position.x - fighter.Position.x;
        float gap = Mathf.Abs(dx) - HalfWidth(fighter) - HalfWidth(target);

        if (gap > attackDistance)
            fighter.Move(Mathf.Sign(dx));
        else
        {
            //face them and hit
            fighter.Move(0f);
            fighter.Motor.Face((int)Mathf.Sign(dx));
            if (Time.time >= nextAttackTime && fighter.State == FighterState.Free)
            {
                fighter.Attack();
                nextAttackTime = Time.time + attackCooldown;
            }
        }
    }

    //the closest living enemy in range
    Fighter Closest()
    {
        Fighter best = null;
        float bestDistance = aggroRange;
        foreach (Fighter other in Fighter.All)
        {
            if (!other.IsAlive || !fighter.IsEnemy(other))
                continue;
            float distance = Vector2.Distance(other.Position, fighter.Position);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = other;
            }
        }
        return best;
    }

    static float HalfWidth(Fighter f)
    {
        return f.Motor.Body != null ? f.Motor.Body.bounds.extents.x : 0.3f;
    }

}
