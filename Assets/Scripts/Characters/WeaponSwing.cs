using UnityEngine;

//How a weapon sprite moves during an attack
public enum WeaponStyle { None, Slash, Thrust, Punch, Lash }

//Shows a character's own weapon art during an attack, driven by the attack's timings:
//wind-up (pulls back), strike (the fast part, when the hit can land), recovery (settles and fades).
//Created by Fighter when an attack starts; it follows the fighter and goes away if the attack is interrupted.
public class WeaponSwing : MonoBehaviour
{

    Fighter fighter;
    AttackData attack;
    WeaponStyle style;
    Transform pivot;
    SpriteRenderer view;
    float age;
    float scale;
    int facing;

    public static void Spawn(Fighter owner, AttackData attackData, Sprite sprite, WeaponStyle weaponStyle, float size)
    {
        GameObject go = new GameObject("weapon swing");
        WeaponSwing w = go.AddComponent<WeaponSwing>();
        w.fighter = owner;
        w.attack = attackData;
        w.style = weaponStyle;
        w.scale = size;
        w.facing = owner.Facing;

        //the pivot is the grip, so rotating swings the weapon around the hand
        w.pivot = new GameObject("pivot").transform;
        w.pivot.SetParent(go.transform, false);
        GameObject art = new GameObject("art");
        art.transform.SetParent(w.pivot, false);
        w.view = art.AddComponent<SpriteRenderer>();
        w.view.sprite = sprite;
        w.view.sortingOrder = 48;
        Vector2 grip = GripOf(weaponStyle);
        Bounds b = sprite.bounds;
        art.transform.localPosition = new Vector3(-(b.min.x + b.size.x * grip.x), -(b.min.y + b.size.y * grip.y), 0f);
        w.Place(0f);
    }

    //where the hand holds it, as a fraction of the sprite (0,0 = bottom left)
    static Vector2 GripOf(WeaponStyle s)
    {
        switch (s)
        {
            case WeaponStyle.Punch: return new Vector2(0.15f, 0.5f);
            case WeaponStyle.Lash: return new Vector2(0.08f, 0.1f);
            default: return new Vector2(0.06f, 0.08f);
        }
    }

    private void LateUpdate()
    {
        age += Time.deltaTime;
        if (fighter == null || !fighter.IsAlive || fighter.State != FighterState.Attack || age > attack.Total + 0.1f)
        {
            Destroy(gameObject);
            return;
        }
        Place(age);
    }

    static float Ease(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t); }

    void Place(float t)
    {
        float windup = Mathf.Clamp01(t / Mathf.Max(attack.startup, 0.01f));
        float strike = Mathf.Clamp01((t - attack.startup) / Mathf.Max(attack.active + 0.04f, 0.01f));
        float settle = Mathf.Clamp01((t - attack.startup - attack.active) / Mathf.Max(attack.recovery, 0.01f));
        float alpha = 1f - settle * settle;

        //the hand: a little in front of the chest
        Bounds body = fighter.Motor.Body.bounds;
        Vector2 drawnShift = (Vector2)fighter.transform.position - fighter.Motor.PhysicsPosition;
        Vector2 hand = (Vector2)body.center + drawnShift + new Vector2(facing * body.extents.x * 0.6f, body.extents.y * 0.1f);

        float angle = 0f;
        float forward = 0f;
        float stretch = 1f;
        float s = scale;
        switch (style)
        {
            case WeaponStyle.Slash:   //raised behind, then chopped down in front
                angle = Mathf.Lerp(Mathf.Lerp(0f, 70f, windup), -75f, Ease(strike));
                forward = 0.2f;
                break;
            case WeaponStyle.Thrust:  //held back pointing forward, then stabbed out
                angle = -45f;
                forward = Mathf.Lerp(Mathf.Lerp(0f, -0.25f, windup), attack.reach * 0.55f, Ease(strike));
                hand.y += 0.1f;
                break;
            case WeaponStyle.Punch:   //drawn back, then thrown out and big
                forward = Mathf.Lerp(Mathf.Lerp(0f, -0.2f, windup), attack.reach * 0.7f, Ease(strike));
                s *= Mathf.Lerp(0.8f, 1.25f, Ease(strike));
                break;
            case WeaponStyle.Lash:    //whipped up behind, then cracked forward and stretched
                angle = Mathf.Lerp(Mathf.Lerp(10f, 80f, windup), -35f, Ease(strike));
                stretch = Mathf.Lerp(0.7f, 1.5f, Ease(strike));
                forward = 0.1f;
                break;
        }

        transform.position = hand + new Vector2(facing * forward, 0f);
        transform.localScale = new Vector3(facing * s * stretch, s, 1f);
        pivot.localRotation = Quaternion.Euler(0f, 0f, angle);
        view.color = new Color(1f, 1f, 1f, alpha);
    }

}
