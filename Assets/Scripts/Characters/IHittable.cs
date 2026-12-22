//Anything that isn't a Fighter but can still be hit by one. The boss uses this, so the Gems' normal attacks work on it
//without any special treatment. Fighter.DealHits asks the thing it hit for this when it isn't a Fighter.
public interface IHittable
{
    void ReceiveHit(Fighter attacker, AttackData attack);
}
