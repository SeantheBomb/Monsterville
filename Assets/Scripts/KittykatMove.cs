using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

//The old Monsterville movement. Steven in the Steven Universe game uses PlatformerMotor instead
public class KittykatMove : MonoBehaviour, IMotor
{

    public int Facing => facing;
    public float JumpMultiplier { get => jumpMultiplier; set => jumpMultiplier = value; }

    public float speed = 5f;

    [Header("Jump")]
    //the tallest ledge Steven can hop up onto, in world units. Build the levels on this number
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

    //power ups multiply the jump height (2 = twice as high)
    public float jumpMultiplier = 1f;

    public AudioClip meow;

    [SerializeField] ButtonControl leftButton, rightButton, upButton;

    [Header("Ground check")]
    [SerializeField] float groundCheckDepth = 0.06f;

    Rigidbody2D rb;
    Collider2D col;

    AudioSource audio;

    bool isGrounded = false;

    //-1 = looking left, 1 = looking right. Remembers the last direction we moved
    public int facing = 1;

    public bool IsGrounded => isGrounded;

    float moveX;
    bool jumpHeld;
    float coyoteCounter, jumpBufferCounter;

    //what we're standing on, so we can ride things that move (like smalljump)
    Transform lastGround;
    Vector3 lastGroundPosition;

    readonly Collider2D[] groundHits = new Collider2D[8];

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

    //the Rigidbody2D gravity scale that gives Steven his jump gravity. Throwables use the same one so everything feels alike
    public float GravityScale => Gravity / Mathf.Max(Mathf.Abs(Physics2D.gravity.y), 0.01f);


    // Start is called before the first frame update
    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        audio = GetComponent<AudioSource>();

        //the camera rides on Steven, so draw him smoothly between physics steps
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        //no friction: sideways speed is set directly, so Steven doesn't need it to stop, and it stops him sticking to walls
        col.sharedMaterial = new PhysicsMaterial2D("Steven") { friction = 0f, bounciness = 0f };
    }

    // Update is called once per frame
    void Update()
    {
        if (Input.GetKey(KeyCode.LeftArrow) || leftButton.pressed || Input.GetKey(KeyCode.A))
        {
            moveX = speed;
            facing = -1;
            //transform.position += Vector3.left * speed * Time.deltaTime;
            //rb.MovePosition(rb.position + Vector2.left * speed * Time.deltaTime);
        }
        else if (Input.GetKey(KeyCode.RightArrow) || rightButton.pressed || Input.GetKey(KeyCode.D))
        {
            moveX = -speed;
            facing = 1;
            //transform.position += Vector3.right * speed * Time.deltaTime;
            //rb.MovePosition(rb.position + Vector2.right * speed * Time.deltaTime);
        }
        else
            moveX = 0;

        jumpHeld = Input.GetKey(KeyCode.UpArrow) || upButton.pressed || Input.GetKey(KeyCode.Space);

        if (Input.GetKeyDown(KeyCode.UpArrow) || upButton.pressedThisFrame || Input.GetKeyDown(KeyCode.Space))
            jumpBufferCounter = jumpBufferTime;

    }

    private void FixedUpdate()
    {
        isGrounded = CheckGround(out Collider2D ground);

        //ride whatever we're standing on if it moves (it has no rigidbody, MoveBlock just shifts its transform)
        if (isGrounded && ground.attachedRigidbody == null && ground.transform == lastGround)
            rb.position += (Vector2)(ground.transform.position - lastGroundPosition);
        lastGround = isGrounded ? ground.transform : null;
        if (lastGround != null)
            lastGroundPosition = lastGround.position;

        coyoteCounter = isGrounded ? coyoteTime : coyoteCounter - Time.fixedDeltaTime;

        float baseGravityScale = GravityScale;
        float vy = rb.linearVelocity.y;

        if (jumpBufferCounter > 0f && coyoteCounter > 0f)
        {
            vy = JumpSpeed(FullJumpHeight * jumpMultiplier, Gravity, Time.fixedDeltaTime);
            jumpBufferCounter = 0f;
            coyoteCounter = 0f;
            if(meow)audio.PlayOneShot(meow);
        }
        jumpBufferCounter -= Time.fixedDeltaTime;

        //let go of jump while rising and gravity gets stronger, so a tap is a short hop and holding gets the full jump
        bool cutJump = vy > 0f && !jumpHeld;
        rb.gravityScale = baseGravityScale * (cutJump ? jumpCutMultiplier : 1f);

        rb.linearVelocity = new Vector2(-moveX, vy);
    }

    //a thin box under Steven's feet. Only counts things that are really below us and only when we aren't rising,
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
            if (hit.attachedRigidbody == rb)
                continue;
            if (hit.bounds.max.y > b.min.y + 0.1f)
                continue;
            ground = hit;
            return true;
        }
        return false;
    }

    //in the Scene view: the ledge height he can reach (green) and the arc of a full jump at full speed (yellow)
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
