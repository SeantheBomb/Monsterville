using UnityEngine;

//What happens to a Crystal Gem who is knocked out: the body poofs away, leaving their gem on the floor, and after a while
//they re-form on the same spot. Works from the clock rather than a coroutine, so it still finishes if the area they were
//in was switched off in the meantime. The Gem's object stays switched on (just invisible) so the party panel keeps their card.
[RequireComponent(typeof(Fighter))]
public class GemPoof : MonoBehaviour
{

    public Sprite gemSprite;
    public GameObject poofPrefab;
    [Tooltip("Seconds the gem sits there before they re-form")]
    public float sitTime = 12f;
    [Tooltip("Seconds the fallen body is shown before it poofs")]
    public float fallDelay = 0.8f;

    Fighter fighter;
    SpriteRenderer[] views;
    PoofedGem gem;
    bool pending, hidden;
    float poofAt, reviveAt;
    Vector2 feet;

    public bool IsPoofed => hidden;

    private void Awake()
    {
        fighter = GetComponent<Fighter>();
        views = GetComponentsInChildren<SpriteRenderer>(true);
    }

    private void OnEnable() { fighter.Died += OnDied; }
    private void OnDisable() { fighter.Died -= OnDied; }

    void OnDied(Fighter f)
    {
        pending = true;
        poofAt = Time.time + fallDelay;
    }

    private void Update()
    {
        if (pending && Time.time >= poofAt)
        {
            pending = false;
            if (!fighter.IsAlive)
                Poof();
        }
        else if (hidden && Time.time >= reviveAt)
            ReviveNow();
    }

    void Poof()
    {
        feet = new Vector2(fighter.Position.x, fighter.Motor.Body.bounds.min.y);
        if (poofPrefab != null)
            Instantiate(poofPrefab, feet, Quaternion.identity);
        else
            CombatFeedback.Puff(fighter.Position);
        foreach (SpriteRenderer v in views)
            if (v != null)
                v.enabled = false;
        hidden = true;
        reviveAt = Time.time + sitTime;
        if (gemSprite != null)
            gem = PoofedGem.Create(gemSprite, feet, transform.parent, SuStyle.GemColor(fighter.DisplayName), sitTime);
    }

    //back on their feet right now, wherever the gem is (also used when a fight starts and everyone is brought back)
    public void ReviveNow()
    {
        pending = false;
        if (hidden)
        {
            hidden = false;
            foreach (SpriteRenderer v in views)
                if (v != null)
                    v.enabled = true;
            if (gem != null)
                Destroy(gem.gameObject);
            gem = null;
            fighter.Revive();
            fighter.Motor.Teleport(new Vector3(feet.x, feet.y + 0.05f, 0f));
            CombatFeedback.Puff(fighter.Position);
        }
        else if (!fighter.IsAlive)
            fighter.Revive();
    }

}
