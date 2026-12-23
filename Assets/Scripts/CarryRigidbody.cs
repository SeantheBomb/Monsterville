using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CarryRigidbody : MonoBehaviour
{

    public Transform carryPoint;
    [SerializeField] CarryRigidbodyPickup carry;

    [SerializeField] KeyCode pickUp;
    [SerializeField] float pickUpRange = 5f;

    [SerializeField] GameObject prompt;

    [SerializeField] Collider2D inTrigger;

    [Header("Throw")]
    //a quick tap sets it down gently in front of us instead of throwing it
    [SerializeField] float tapPlaceTime = 0.15f;
    //hold the button longer to throw further. Past the tap, range scales linearly with hold time:
    //just past the tap = minThrowRange, held for maxChargeTime (or more) = maxThrowRange.
    //Range is how far it travels sideways before dropping back to the height it was thrown from
    [SerializeField] float minThrowRange = 1f;
    [SerializeField] float maxThrowRange = 7f;
    [SerializeField] float maxChargeTime = 2f;
    [SerializeField, Range(5f, 85f)] float throwAngle = 45f;
    [Tooltip("W and S tilt the throw while carrying, between these")]
    [SerializeField] float minAimAngle = 20f, maxAimAngle = 75f;
    [SerializeField] float aimTurnSpeed = 70f;

    [Header("Aim line")]
    //the flight path and landing spot, shown while the throw is charging
    [SerializeField] bool showAimLine = true;
    [SerializeField] Color aimColor = new Color(1f, 0.92f, 0.2f, 0.9f);
    [SerializeField] Color landingColor = new Color(0.3f, 1f, 0.4f, 0.9f);
    [SerializeField] float aimWidth = 0.08f;

    IMotor mover;
    Fighter fighter;
    Collider2D myCollider;
    Rigidbody2D myBody;

    LineRenderer aimLine, landingBox;
    int aimCount;
    bool nearPickup;
    static bool taughtThrow;

    //the box around the flight path while it is showing, so the camera can keep the whole arc in view
    public bool TryGetAimBounds(out Bounds bounds)
    {
        bounds = new Bounds();
        if (aimLine == null || !aimLine.enabled || aimCount < 2)
            return false;
        bounds = new Bounds(aimBuffer[0], Vector3.zero);
        for (int i = 1; i < aimCount; i++)
            bounds.Encapsulate(aimBuffer[i]);
        bounds.Encapsulate(carry != null ? carry.transform.position : transform.position);
        return true;
    }
    readonly Vector3[] aimBuffer = new Vector3[202];

    bool pressInput = false;
    bool releaseInput = false;
    bool charging = false;
    float chargeTime;

    //0 to 1 once we're past the tap, hook a charge bar up to this
    public float Charge01 => Mathf.Clamp01((chargeTime - tapPlaceTime) / Mathf.Max(maxChargeTime - tapPlaceTime, 0.01f));
    public bool IsCarrying => carry != null;
    //what's being held right now (null if nothing). Area gates check this and carry it through
    public CarryRigidbodyPickup Carried => carry;

    //puts something straight into our hands (used when a saved game is restored)
    public void Hold(CarryRigidbodyPickup thing)
    {
        thing.Pickup(this);
        carry = thing;
        charging = false;
        chargeTime = 0f;
    }

    int facing => mover != null ? mover.Facing : 1;

    float ThrowRange => Mathf.Lerp(minThrowRange, maxThrowRange, Charge01);

    //where the held object sits, mirrored so it's always on the side we're facing
    Vector3 HoldPosition
    {
        get
        {
            Vector3 offset = carryPoint.localPosition;
            return transform.position + new Vector3(Mathf.Abs(offset.x) * facing, offset.y, 0f);
        }
    }

    //where a tapped object gets set down: standing on our ground line, just in front of us
    Vector2 PlacePosition
    {
        get
        {
            Bounds me = myCollider.bounds;
            Vector2 half = carry.HalfSize;
            Vector2 center = new Vector2(me.center.x + facing * (me.extents.x + half.x + 0.05f), me.min.y + half.y + 0.05f);
            return center - carry.CenterOffset;
        }
    }


    // Start is called before the first frame update
    void Start()
    {
        mover = GetComponent<IMotor>();
        fighter = GetComponent<Fighter>();
        myCollider = GetComponent<Collider2D>();
        myBody = GetComponent<Rigidbody2D>();

        if (prompt != null)
            prompt.SetActive(false);
        aimLine = MakeLine("Aim Line", aimColor, false);
        landingBox = MakeLine("Landing Box", landingColor, true);
    }

    //world space line, so it doesn't care that it's parented to us. Borrows the kitty's sprite material (vertex coloured)
    LineRenderer MakeLine(string name, Color color, bool loop)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);

        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.loop = loop;
        line.widthMultiplier = aimWidth;
        line.numCapVertices = 4;
        line.numCornerVertices = 2;
        line.startColor = color;
        line.endColor = color;
        line.sortingOrder = 100;

        SpriteRenderer sprite = GetComponent<SpriteRenderer>();
        line.sharedMaterial = sprite != null ? sprite.sharedMaterial : new Material(Shader.Find("Sprites/Default"));

        line.enabled = false;
        return line;
    }

    private void Update()
    {
        //a fallen fighter can't grab or throw anything
        if (fighter != null && !fighter.IsAlive)
        {
            charging = false;
            pressInput = false;
            releaseInput = false;
            return;
        }

        //W aims the throw higher, S lower, and it stays that way for the next throw
        if (carry != null)
        {
            float tilt = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f) + GamePad.Vertical;
            throwAngle = Mathf.Clamp(throwAngle + tilt * aimTurnSpeed * Time.deltaTime, minAimAngle, maxAimAngle);
        }

        if (Input.GetKeyDown(pickUp) || GamePad.GrabPressed)
        {
            //while carrying, a fresh press starts the charge. Otherwise it's a pickup attempt
            if (carry != null)
            {
                charging = true;
                chargeTime = 0f;
            }
            else
                pressInput = true;
        }

        if (Input.GetKeyUp(pickUp) || GamePad.GrabReleased)
            releaseInput = true;

        if (charging && (Input.GetKey(pickUp) || GamePad.GrabHeld))
            chargeTime = Mathf.Min(chargeTime + Time.deltaTime, maxChargeTime);
    }

    //after the kitty has moved for this frame, so the held object never lags behind
    private void LateUpdate()
    {
        if (carry != null)
            carry.transform.position = HoldPosition;

        UpdateAimLine();
    }

    //only while the button is held past the tap, since before that it's a place not a throw
    void UpdateAimLine()
    {
        bool show = showAimLine && carry != null && charging && chargeTime >= tapPlaceTime;
        aimLine.enabled = show;
        landingBox.enabled = show;
        if (!show)
            return;

        int count = Trace(out Vector2 landing);
        aimCount = count;
        aimLine.positionCount = count;
        aimLine.SetPositions(aimBuffer);

        Vector2 half = carry.HalfSize;
        landingBox.positionCount = 4;
        landingBox.SetPosition(0, landing + new Vector2(-half.x, -half.y));
        landingBox.SetPosition(1, landing + new Vector2(-half.x, half.y));
        landingBox.SetPosition(2, landing + new Vector2(half.x, half.y));
        landingBox.SetPosition(3, landing + new Vector2(half.x, -half.y));
    }

    //steps the throw forward like the physics does, into aimBuffer, and stops where the block would hit something.
    //Returns how many points it wrote. landing is where the middle of the block ends up
    int Trace(out Vector2 landing)
    {
        Vector2 velocity = carry.GetThrowVelocity(ThrowRange, throwAngle, facing);
        float g = carry.Gravity;
        float dt = Time.fixedDeltaTime;
        Vector2 size = carry.HalfSize * 2f * 0.98f;
        Vector2 position = (Vector2)HoldPosition + carry.CenterOffset;

        int count = 0;
        aimBuffer[count++] = position;
        while (count < aimBuffer.Length)
        {
            velocity += Vector2.down * g * dt;
            Vector2 step = velocity * dt;

            if (FirstHit(position, size, step, velocity.y > 0f, out float distance))
            {
                position += step.normalized * distance;
                aimBuffer[count++] = position;
                break;
            }
            position += step;
            aimBuffer[count++] = position;
        }
        landing = position;
        return count;
    }


    // Update is called once per frame
    void FixedUpdate()
    {
        if (carry != null)
        {
            inTrigger = null;
            nearPickup = false;

            //the release that belongs to the pickup press doesn't count, only a charged one
            if (releaseInput && charging)
            {
                if (chargeTime < tapPlaceTime)
                    carry.Place(PlacePosition, new Vector2(facing * 0.5f, 0f));
                else
                {
                    carry.transform.position = HoldPosition;
                    carry.Throw(carry.GetThrowVelocity(ThrowRange, throwAngle, facing));
                    taughtThrow = true;
                }
                carry = null;
                charging = false;
                chargeTime = 0f;
            }
        }
        else {
            inTrigger = Physics2D.OverlapCircle(transform.position, pickUpRange, LayerMask.GetMask("Pickup"));
            CarryRigidbodyPickup carryInRange = inTrigger != null ? inTrigger.GetComponentInParent<CarryRigidbodyPickup>() : null;
            if (carryInRange != null)
            {
                nearPickup = true;
                if (pressInput)
                {
                    carryInRange.Pickup(this);
                    carry = carryInRange;
                    charging = false;
                    chargeTime = 0f;
                }
            }
            else
            {
                nearPickup = false;
            }
        }
        pressInput = false;
        releaseInput = false;
    }

    //the prompts at the bottom of the screen: how to pick it up, and how to throw it the first time
    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || fighter == null || !fighter.IsAlive || AreaManager.Busy || BossFight.Running || CutscenePlayer.FullScreen)
            return;
        string text = null;
        bool pad = GamePad.Connected;
        if (carry != null && !taughtThrow)
            text = pad ? "Hold Triangle, then let go to throw  -  stick up / down aims" : "Hold " + pickUp + ", then let go to throw  -  W / S aims";
        else if (carry == null && nearPickup)
            text = pad ? "Press Triangle to pick it up" : "Press " + pickUp + " to pick it up";
        if (text == null)
            return;
        SuStyle.Begin();
        float width = Mathf.Min(SuStyle.W - 40f, Mathf.Max(220f, SuStyle.TextWidth(text, 24) + 56f));
        Rect card = new Rect((SuStyle.W - width) * 0.5f, SuStyle.H - 156f, width, 46f);
        SuStyle.OutlinedPill(card, SuStyle.PlumSoft, SuStyle.StarYellow, 3f, 20f);
        SuStyle.FitText(card, text, 24, 14, SuStyle.Cream, TextAnchor.MiddleCenter, 2f, 24f);
        SuStyle.End();
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = inTrigger ? Color.green : Color.red;
        Gizmos.DrawWireSphere(transform.position, pickUpRange);

        if (carry == null || carryPoint == null || myCollider == null)
            return;

        Vector3 size = carry.HalfSize * 2f;

        //just tapping: show where it would be set down
        if (chargeTime < tapPlaceTime)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(PlacePosition + carry.CenterOffset, size);
            return;
        }

        //charging: the flight path, stopping where the block would hit something. The box is where it lands
        int count = Trace(out Vector2 landing);
        Gizmos.color = Color.yellow;
        for (int i = 1; i < count; i++)
            Gizmos.DrawLine(aimBuffer[i - 1], aimBuffer[i]);
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(landing, size);
    }

    //does a box moving by 'step' hit anything solid? Skips us, triggers, and one way platforms while rising through them
    bool FirstHit(Vector2 position, Vector2 size, Vector2 step, bool rising, out float distance)
    {
        distance = 0f;
        RaycastHit2D[] hits = Physics2D.BoxCastAll(position, size, 0f, step.normalized, step.magnitude);
        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider.isTrigger || hit.rigidbody == myBody)
                continue;
            //the freezer flies through every fighter, so the aim line does too
            if (hit.collider.GetComponentInParent<Fighter>() != null)
                continue;
            if (rising && hit.collider.usedByEffector)
                continue;
            distance = hit.distance;
            return true;
        }
        return false;
    }
}
