using UnityEngine;

//Side-scrolling movement for any character: run, jump (tuned in world units), ride moving platforms, get knocked back.
//It reads no input. Something else (a PlayerBrain, a bot, the Fighter) tells it what to do each frame:
//Move(), Jump() and SetJumpHeld(). That is what lets players, Gems and enemies all share one set of movement.
[RequireComponent(typeof(Rigidbody2D))]
public class PlatformerMotor : MonoBehaviour, IMotor
{

    public float speed = 5f;

    [Header("Jump")]
    //the tallest ledge the character can hop up onto, in world units. Build the levels on this number
    public float jumpHeight = 1f;
    //a little extra height on top, otherwise a ledge exactly jumpHeight tall can only be touched, not landed on
    public float jumpClearance = 0.15f;
    //seconds from leaving the ground to the top of a full jump. Shorter = snappier and a narrower jump
    public float timeToApex = 0.3f;
    //gravity multiplier while rising with the jump button let go. Gives short hops
    public float jumpCutMultiplier = 2f;
    //you can still jump this long after walking off an edge
    public float coyoteTime = 0.1f;
    //a jump pressed this long before landing still counts
    public float jumpBufferTime = 0.1f;

    [Header("Ground check")]
    [SerializeField] float groundCheckDepth = 0.06f;

    [Header("Knockback")]
    //how fast a knocked back character slows down on the ground (units/s^2). In the air they keep sliding
    public float knockbackFriction = 25f;

    //power ups multiply the jump height (2 = twice as high)
    public float jumpMultiplier = 1f;

    Rigidbody2D rb;
    Collider2D col;

    bool isGrounded;
    int facing = 1;

    float moveInput;
    bool jumpHeld;
    float coyoteCounter, jumpBufferCounter;

    bool controlled = true;
    float speedScale = 1f;
    bool facingLocked;
    float slideX;

    //what we're standing on, so we can ride things that move
    Transform lastGround;
    Vector3 lastGroundPosition;

    readonly Collider2D[] groundHits = new Collider2D[8];

    public int Facing => facing;
    public float JumpMultiplier { get => jumpMultiplier; set => jumpMultiplier = value; }
    public bool IsGrounded => isGrounded;
    public Vector2 Velocity => rb != null ? rb.linearVelocity : Vector2.zero;
    public Collider2D Body => col;
    public Vector2 PhysicsPosition => rb != null ? rb.position : (Vector2)transform.position;

    //gravity (units/s^2) that makes a jump to apexHeight take timeToApex to peak
    public static float JumpGravity(float apexHeight, float timeToApex)
    {
        return 2f * apexHeight / (timeToApex * timeToApex);
    }

    //launch speed that really peaks at apexHeight. Box2D applies gravity and then moves, so the plain
    //sqrt(2 * g * h) would fall about speed * dt / 2 short of the top
    public static float JumpSpeed(float apexHeight, float gravity, float fixedDt)
    {
        float gdt = gravity * fixedDt;
        return (gdt + Mathf.Sqrt(gdt * gdt + 8f * gravity * apexHeight)) * 0.5f;
    }

    float FullJumpHeight => jumpHeight + jumpClearance;
    public float Gravity => JumpGravity(FullJumpHeight, timeToApex);

    //the Rigidbody2D gravity scale that gives this jump gravity. Throwables use the same one so everything feels alike
    public float GravityScale => Gravity / Mathf.Max(Mathf.Abs(Physics2D.gravity.y), 0.01f);

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
    }

    private void Start()
    {
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.freezeRotation = true;
        //no friction: sideways speed is set directly, so nothing needs it to stop, and it stops sticking to walls
        col.sharedMaterial = new PhysicsMaterial2D(name) { friction = 0f, bounciness = 0f };
    }

    //----- what a brain (or the Fighter) tells the motor -----

    //-1 = left, 1 = right, 0 = stand still. Turns to face that way unless facing is locked
    public void Move(float direction)
    {
        moveInput = Mathf.Clamp(direction, -1f, 1f);
        if (!facingLocked && controlled && moveInput != 0f)
            facing = moveInput > 0f ? 1 : -1;
    }

    //press jump this frame. Remembered for jumpBufferTime so an early press still counts
    public void Jump()
    {
        jumpBufferCounter = jumpBufferTime;
    }

    //is the jump button still down. Letting go while rising cuts the jump short
    public void SetJumpHeld(bool held)
    {
        jumpHeld = held;
    }

    public void Face(int direction)
    {
        if (direction != 0)
            facing = direction > 0 ? 1 : -1;
    }

    //false = ignore Move and Jump (stunned, dead). The character just slides to a stop
    public void SetControlled(bool value)
    {
        controlled = value;
    }

    //0 = rooted, 1 = full speed. Attacks and blocks slow the character with this
    public void SetSpeedScale(float scale)
    {
        speedScale = scale;
    }

    //stop turning around to match the move direction (mid-attack, blocking)
    public void LockFacing(bool locked)
    {
        facingLocked = locked;
    }

    //launch the character: horizontal slides then slows down on the ground, vertical is a normal jump-like launch
    public void Knockback(Vector2 velocity)
    {
        slideX = velocity.x;
        rb.linearVelocity = new Vector2(velocity.x, velocity.y);
    }

    //put the character somewhere (area gates use this). Clears all movement
    public void Teleport(Vector2 position)
    {
        rb.position = position;
        transform.position = position;
        rb.linearVelocity = Vector2.zero;
        slideX = 0f;
        lastGround = null;
    }

    //----- movement -----

    private void FixedUpdate()
    {
        isGrounded = CheckGround(out Collider2D ground);

        //ride whatever we're standing on if it moves (MoveBlock just shifts its transform)
        if (isGrounded && ground.attachedRigidbody == null && ground.transform == lastGround)
            rb.position += (Vector2)(ground.transform.position - lastGroundPosition);
        lastGround = isGrounded ? ground.transform : null;
        if (lastGround != null)
            lastGroundPosition = lastGround.position;

        coyoteCounter = isGrounded ? coyoteTime : coyoteCounter - Time.fixedDeltaTime;

        float vy = rb.linearVelocity.y;

        if (controlled && jumpBufferCounter > 0f && coyoteCounter > 0f)
        {
            vy = JumpSpeed(FullJumpHeight * jumpMultiplier, Gravity, Time.fixedDeltaTime);
            jumpBufferCounter = 0f;
            coyoteCounter = 0f;
        }
        jumpBufferCounter -= Time.fixedDeltaTime;

        //let go of jump while rising and gravity gets stronger, so a tap is a short hop and holding gets the full jump
        bool cutJump = vy > 0f && !jumpHeld && controlled;
        rb.gravityScale = GravityScale * (cutJump ? jumpCutMultiplier : 1f);

        float vx;
        if (controlled)
        {
            vx = moveInput * speed * speedScale;
            slideX = 0f;
        }
        else
        {
            //not in control: keep the knockback speed, slowing down on the ground
            if (isGrounded)
                slideX = Mathf.MoveTowards(slideX, 0f, knockbackFriction * Time.fixedDeltaTime);
            vx = slideX;
        }
        rb.linearVelocity = new Vector2(vx, vy);
    }

    //a thin box under the feet. Only counts things that are really below us and only when we aren't rising,
    //so jumping up through a one way platform never counts as standing on it
    bool CheckGround(out Collider2D ground)
    {
        ground = null;
        if (rb.linearVelocity.y > 0.1f)
            return false;

        Bounds b = col.bounds;
        Vector2 center = new Vector2(b.center.x, b.min.y - groundCheckDepth * 0.5f);
        Vector2 size = new Vector2(b.size.x * 0.9f, groundCheckDepth);

        ContactFilter2D filter = ContactFilter2D.noFilter;
        filter.useTriggers = false;

        int count = Physics2D.OverlapBox(center, size, 0f, filter, groundHits);
        for (int i = 0; i < count; i++)
        {
            Collider2D hit = groundHits[i];
            if (hit.attachedRigidbody == rb || Physics2D.GetIgnoreCollision(col, hit))
                continue;
            if (hit.bounds.max.y > b.min.y + 0.1f)
                continue;
            ground = hit;
            return true;
        }
        return false;
    }

    //in the Scene view: the ledge height reachable (green) and the arc of a full jump at full speed (yellow)
    private void OnDrawGizmosSelected()
    {
        Collider2D c = GetComponent<Collider2D>();
        Vector3 feet = c != null && c.bounds.size.x > 0f ? new Vector3(c.bounds.center.x, c.bounds.min.y) : transform.position;

        Gizmos.color = Color.green;
        Gizmos.DrawLine(feet + new Vector3(-1.5f, jumpHeight), feet + new Vector3(1.5f, jumpHeight));

        float dt = Time.fixedDeltaTime;
        float g = Gravity;
        float vy = JumpSpeed(FullJumpHeight, g, dt);
        float x = 0f, y = 0f;
        Vector3 previous = feet;
        Gizmos.color = Color.yellow;
        for (int i = 0; i < 200; i++)
        {
            vy -= g * dt;
            x += facing * speed * dt;
            y += vy * dt;
            if (y < 0f)
                break;
            Vector3 point = feet + new Vector3(x, y);
            Gizmos.DrawLine(previous, point);
            previous = point;
        }
        Gizmos.DrawWireSphere(previous, 0.1f);
    }
}
