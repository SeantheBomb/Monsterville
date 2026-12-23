using System.Collections;
using System.Collections.Generic;
using UnityEngine;



[RequireComponent(typeof(Rigidbody2D))]
public class CarryRigidbodyPickup : MonoBehaviour
{

    //how long the thrown object ignores whoever threw it (it also waits until it's fully clear of them)
    [SerializeField] float ignoreCarrierTime = 0.25f;

    //every pickup that is switched on (the boss looks for a thrown one)
    public static readonly List<CarryRigidbodyPickup> All = new List<CarryRigidbodyPickup>();

    Rigidbody2D body;
    Collider2D[] colliders;
    CarryRigidbody carrier;

    //set when thrown or placed, cleared the first time it touches something
    bool thrown;

    //size of the object and where its middle is compared to its pivot, so a carrier can line it up with the ground
    public Vector2 HalfSize { get; private set; }
    public Vector2 CenterOffset { get; private set; }

    //effective gravity on this body, used to work out where a throw will land
    public float Gravity => Mathf.Max(Mathf.Abs(Physics2D.gravity.y) * body.gravityScale, 0.01f);

    private void OnEnable() { All.Add(this); }
    private void OnDisable() { All.Remove(this); }

    //true from the moment it is thrown until it first touches something
    public bool IsHeld => carrier != null;
    public bool InFlight => thrown && body != null && body.simulated;

    //still a weapon: in flight, or just after bumping into scenery (a clipped platform edge shouldn't waste a good throw)
    float armedUntil;
    public bool Dangerous => body != null && body.simulated && (thrown || Time.time < armedUntil) && body.linearVelocity.magnitude > 1.5f;

    //babies it has already smashed on this throw
    readonly HashSet<Fighter> smashed = new HashSet<Fighter>();
    readonly Collider2D[] overlapBuffer = new Collider2D[16];
    public Vector2 Velocity => body.linearVelocity;
    public Vector2 Center => (Vector2)transform.position + CenterOffset;

    //knocked away by something it hit: no longer in flight
    public void Bounce(Vector2 velocity)
    {
        thrown = false;
        armedUntil = 0f;
        IgnoreFighters(false);
        body.angularVelocity = 0f;
        body.linearVelocity = velocity;
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        colliders = GetComponentsInChildren<Collider2D>();
        Measure();
    }

    void Measure()
    {
        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        foreach (Collider2D c in colliders)
        {
            if (c is BoxCollider2D box)
            {
                //worked out by hand because Collider2D.bounds isn't reliable this early
                Vector3 scale = transform.lossyScale;
                Vector3 size = new Vector3(box.size.x * Mathf.Abs(scale.x), box.size.y * Mathf.Abs(scale.y), 0f);
                bounds.Encapsulate(new Bounds(transform.TransformPoint(box.offset), size));
            }
            else if (c.bounds.size != Vector3.zero)
                bounds.Encapsulate(c.bounds);
        }
        HalfSize = bounds.extents;
        CenterOffset = bounds.center - transform.position;
    }

    public void Pickup(CarryRigidbody newCarrier)
    {
        StopAllCoroutines();
        carrier = newCarrier;
        thrown = false;

        //kill any leftover motion so it doesn't come back when we drop it
        body.linearVelocity = Vector2.zero;
        body.angularVelocity = 0f;
        body.simulated = false;
    }

    public void Drop()
    {
        if (carrier == null)
            return;

        body.simulated = true;
        StartCoroutine(IgnoreCarrier(carrier.GetComponentsInChildren<Collider2D>()));
        carrier = null;
    }

    public void Throw(Vector2 throwVelocity)
    {
        Drop();
        thrown = true;
        smashed.Clear();
        //it flies straight through every fighter: allies never block a throw, and the centipedes get smashed instead
        IgnoreFighters(true);
        body.angularVelocity = 0f;
        body.linearVelocity = throwVelocity;
    }

    //set it down gently at a spot (a pivot position), for stacking and stepping stones
    public void Place(Vector2 pivotPosition, Vector2 push)
    {
        transform.position = pivotPosition;
        Throw(push);
    }

    //thrown things stop dead the first time they touch anything, so they land right where the arc says
    //instead of skidding on. Hitting a wall makes them drop straight down
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (!thrown)
            return;

        //a fighter that walked into the flight path after the throw: pass through it too
        if (collision.collider.GetComponentInParent<Fighter>() != null)
        {
            IgnoreWith(collision.collider, true);
            return;
        }

        thrown = false;
        armedUntil = Time.time + 0.4f;
        IgnoreFighters(false);
        body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
        body.angularVelocity = 0f;
    }

    private void FixedUpdate()
    {
        if (!Dangerous || body.linearVelocity.magnitude < 3f)
            return;
        //anything small enough to be a centipede baby dies when it is hit
        Vector2 size = HalfSize * 2.2f;
        int count = Physics2D.OverlapBoxNonAlloc(Center, size, 0f, overlapBuffer);
        for (int i = 0; i < count; i++)
        {
            Fighter f = overlapBuffer[i] != null ? overlapBuffer[i].GetComponentInParent<Fighter>() : null;
            if (f == null || f.team != Team.Centipedes || !f.IsAlive || !smashed.Add(f))
                continue;
            int side = f.Position.x >= Center.x ? 1 : -1;
            f.TakeEnvironmentalHit(999, Center, 0.4f, new Vector2(4f * side, 5f));
            CombatFeedback.Text(f.Position + Vector2.up * 1.2f, "SMASH!", SuStyle.Sky, 30);
        }
    }

    void IgnoreFighters(bool ignore)
    {
        foreach (Fighter f in Fighter.All)
            foreach (Collider2D c in f.GetComponentsInChildren<Collider2D>())
                IgnoreWith(c, ignore);
    }

    void IgnoreWith(Collider2D other, bool ignore)
    {
        foreach (Collider2D mine in colliders)
            if (mine != null && other != null)
                Physics2D.IgnoreCollision(mine, other, ignore);
    }

    //launch velocity that lands the object 'range' units away (at the same height it left from)
    //range = v^2 * sin(2 * angle) / g   ->   v = sqrt(range * g / sin(2 * angle))
    public Vector2 GetThrowVelocity(float range, float angle, int facing)
    {
        float rad = Mathf.Clamp(angle, 5f, 85f) * Mathf.Deg2Rad;
        float speed = Mathf.Sqrt(range * Gravity / Mathf.Sin(2f * rad));
        return new Vector2(Mathf.Cos(rad) * facing, Mathf.Sin(rad)) * speed;
    }

    //stops the thrown object popping against the thrower's head when it's released
    IEnumerator IgnoreCarrier(Collider2D[] others)
    {
        SetIgnore(others, true);
        yield return new WaitForSeconds(ignoreCarrierTime);

        while (Overlapping(others))
            yield return new WaitForFixedUpdate();

        SetIgnore(others, false);
    }

    void SetIgnore(Collider2D[] others, bool ignore)
    {
        foreach (Collider2D mine in colliders)
            foreach (Collider2D other in others)
                if (mine != null && other != null)
                    Physics2D.IgnoreCollision(mine, other, ignore);
    }

    bool Overlapping(Collider2D[] others)
    {
        foreach (Collider2D mine in colliders)
            foreach (Collider2D other in others)
                if (mine != null && other != null && mine.Distance(other).isOverlapped)
                    return true;
        return false;
    }

}
