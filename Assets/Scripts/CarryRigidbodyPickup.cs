using System.Collections;
using System.Collections.Generic;
using UnityEngine;



[RequireComponent(typeof(Rigidbody2D))]
public class CarryRigidbodyPickup : MonoBehaviour
{

    //how long the thrown object ignores whoever threw it (it also waits until it's fully clear of them)
    [SerializeField] float ignoreCarrierTime = 0.25f;

    Rigidbody2D body;
    Collider2D[] colliders;
    CarryRigidbody carrier;

    //effective gravity on this body, used to work out where a throw will land
    public float Gravity => Mathf.Max(Mathf.Abs(Physics2D.gravity.y) * body.gravityScale, 0.01f);

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        colliders = GetComponentsInChildren<Collider2D>();
    }

    public void Pickup(CarryRigidbody newCarrier)
    {
        StopAllCoroutines();
        carrier = newCarrier;

        //kill any leftover motion so it doesn't come back when we drop it
        body.velocity = Vector2.zero;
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
        body.angularVelocity = 0f;
        body.velocity = throwVelocity;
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
