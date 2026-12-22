using UnityEngine;

//A blob of acid from the mama centipede. It flies, and stops at the first thing it touches:
//a cover pillar or a wall (splat), or one of the Crystal Gems (damage, and it can't be blocked).
public class AcidShot : MonoBehaviour
{

    public Vector2 velocity;
    public float gravity;
    public float radius = 0.22f;
    public int damage = 1;
    public float life = 8f;

    static readonly Color Green = new Color(0.55f, 1f, 0.3f);
    static readonly Collider2D[] buffer = new Collider2D[16];
    float age;
    Transform art;

    public static AcidShot Spawn(Vector2 position, Vector2 velocity, float gravity = 0f, float size = 1f)
    {
        GameObject go = new GameObject("acid");
        go.transform.position = position;
        AcidShot shot = go.AddComponent<AcidShot>();
        shot.velocity = velocity;
        shot.gravity = gravity;
        shot.radius = 0.22f * size;

        //a dark rim behind a bright blob
        SpriteRenderer rim = go.AddComponent<SpriteRenderer>();
        rim.sprite = SuStyle.CircleSprite;
        rim.color = new Color(0.12f, 0.35f, 0.12f);
        rim.sortingOrder = 46;
        go.transform.localScale = Vector3.one * shot.radius * 2f * 4f * 1.25f;
        GameObject blob = new GameObject("blob");
        blob.transform.SetParent(go.transform, false);
        blob.transform.localScale = Vector3.one * 0.8f;
        SpriteRenderer sr = blob.AddComponent<SpriteRenderer>();
        sr.sprite = SuStyle.CircleSprite;
        sr.color = Green;
        sr.sortingOrder = 47;
        shot.art = go.transform;
        return shot;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age > life)
        {
            Destroy(gameObject);
            return;
        }
        velocity.y -= gravity * Time.deltaTime;
        transform.position += (Vector3)(velocity * Time.deltaTime);
        //wobble a little so it looks gooey
        float wob = 1f + Mathf.Sin(age * 25f) * 0.08f;
        art.localScale = new Vector3(radius * 2f * 4f * 1.25f * wob, radius * 2f * 4f * 1.25f / wob, 1f);

        int count = Physics2D.OverlapCircleNonAlloc(transform.position, radius, buffer);
        for (int i = 0; i < count; i++)
        {
            Collider2D c = buffer[i];
            if (c.GetComponentInParent<MamaCentipede>() != null || c.GetComponent<AcidShot>() != null)
                continue;

            if (c.GetComponent<AcidBlocker>() != null)
            {
                Splat();
                return;
            }

            Fighter f = c.GetComponentInParent<Fighter>();
            if (f != null)
            {
                if (f.team == Team.Gems && f.IsAlive)
                {
                    f.TakeEnvironmentalHit(damage, transform.position, 0.25f, new Vector2(3f, 3.5f));
                    Splat();
                    return;
                }
                continue;
            }

            //passes through triggers (gates) and one way platforms, splats on everything else solid
            if (c.isTrigger || c.usedByEffector)
                continue;
            Splat();
            return;
        }
    }

    void Splat()
    {
        CombatFeedback.Splat(transform.position);
        Destroy(gameObject);
    }

}
