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
    //hold the button longer to throw further. Range scales linearly with hold time:
    //tap = minThrowRange, hold for maxChargeTime (or more) = maxThrowRange
    [SerializeField] float minThrowRange = 2f;
    [SerializeField] float maxThrowRange = 12f;
    [SerializeField] float maxChargeTime = 1.5f;
    [SerializeField, Range(5f, 85f)] float throwAngle = 45f;

    KittykatMove mover;

    bool pressInput = false;
    bool releaseInput = false;
    bool charging = false;
    float chargeTime;

    //0 to 1, hook a charge bar up to this
    public float Charge01 => maxChargeTime > 0f ? Mathf.Clamp01(chargeTime / maxChargeTime) : 1f;
    public bool IsCarrying => carry != null;

    int facing => mover != null ? mover.facing : 1;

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


    // Start is called before the first frame update
    void Start()
    {
        mover = GetComponent<KittykatMove>();
    }

    private void Update()
    {
        if (Input.GetKeyDown(pickUp))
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

        if (Input.GetKeyUp(pickUp))
            releaseInput = true;

        if (charging && Input.GetKey(pickUp))
            chargeTime = Mathf.Min(chargeTime + Time.deltaTime, maxChargeTime);
    }

    //after the kitty has moved for this frame, so the held object never lags behind
    private void LateUpdate()
    {
        if (carry != null)
            carry.transform.position = HoldPosition;
    }


    // Update is called once per frame
    void FixedUpdate()
    {
        if (carry != null)
        {
            inTrigger = null;
            prompt.SetActive(false);

            //the release that belongs to the pickup press doesn't count, only a charged one
            if (releaseInput && charging)
            {
                carry.transform.position = HoldPosition;
                carry.Throw(carry.GetThrowVelocity(ThrowRange, throwAngle, facing));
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
                prompt.SetActive(true);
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
                prompt.SetActive(false);
            }
        }
        pressInput = false;
        releaseInput = false;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = inTrigger ? Color.green : Color.red;
        Gizmos.DrawWireSphere(transform.position, pickUpRange);

        //predicted flight path while holding something, so you can see where a throw would land
        if (carry != null && carryPoint != null)
        {
            Vector2 velocity = carry.GetThrowVelocity(ThrowRange, throwAngle, facing);
            float g = carry.Gravity;
            float flightTime = 2f * velocity.y / g;

            Vector3 previous = HoldPosition;
            Gizmos.color = Color.yellow;
            for (int i = 1; i <= 20; i++)
            {
                float t = flightTime * i / 20f;
                Vector3 point = HoldPosition + new Vector3(velocity.x * t, velocity.y * t - 0.5f * g * t * t, 0f);
                Gizmos.DrawLine(previous, point);
                previous = point;
            }
            Gizmos.DrawWireSphere(previous, 0.25f);
        }
    }
}
