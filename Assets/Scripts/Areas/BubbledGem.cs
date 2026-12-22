using UnityEngine;

//The end of the boss fight, like in the show: her gem is left on the floor, then a pink bubble forms around it
//and it floats up and away.
public class BubbledGem : MonoBehaviour
{

    const float Sit = 1.8f, Grow = 0.7f, Float = 6f;

    SpriteRenderer art, glow, bubbleRim, bubble, shine;
    float born, baseY;
    bool popped;

    public static BubbledGem Create(Sprite sprite, Vector2 feet, Transform parent)
    {
        GameObject go = new GameObject("Bubbled Gem");
        if (parent != null)
            go.transform.SetParent(parent, true);
        go.transform.position = new Vector3(feet.x, feet.y + sprite.bounds.extents.y - 0.28f + 0.02f, 0f);
        BubbledGem g = go.AddComponent<BubbledGem>();
        g.born = Time.time;
        g.baseY = go.transform.position.y;

        g.glow = Part(go.transform, "Glow", SuStyle.CircleSprite, 1.4f, 41);
        g.art = Part(go.transform, "Gem", sprite, 0f, 43);
        g.bubbleRim = Part(go.transform, "Rim", SuStyle.CircleSprite, 1f, 44);
        g.bubble = Part(go.transform, "Bubble", SuStyle.CircleSprite, 0.94f, 45);
        g.shine = Part(go.transform, "Shine", SuStyle.CircleSprite, 0.2f, 46);
        g.shine.transform.localPosition = new Vector3(-0.28f, 0.3f, 0f);
        g.SetBubble(0f, 1f);
        CombatFeedback.Puff(go.transform.position);
        return g;
    }

    static SpriteRenderer Part(Transform parent, string name, Sprite sprite, float diameter, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        SpriteRenderer r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.sortingOrder = order;
        if (diameter > 0f)
        {
            float s = diameter / sprite.bounds.size.x;
            go.transform.localScale = new Vector3(s, s, 1f);
        }
        return r;
    }

    //how big the bubble is (0 = not there yet) and how see-through the whole thing is
    void SetBubble(float size, float alpha)
    {
        bubbleRim.enabled = bubble.enabled = shine.enabled = size > 0.01f;
        float d = 1.9f * size;
        bubbleRim.transform.localScale = Vector3.one * (d / bubbleRim.sprite.bounds.size.x);
        bubble.transform.localScale = Vector3.one * (d * 0.94f / bubble.sprite.bounds.size.x);
        shine.transform.localScale = Vector3.one * (0.3f * size / shine.sprite.bounds.size.x);
        shine.transform.localPosition = new Vector3(-0.42f * size, 0.45f * size, 0f);
        bubbleRim.color = new Color(SuStyle.Rose.r, SuStyle.Rose.g, SuStyle.Rose.b, 0.75f * alpha);
        bubble.color = new Color(1f, 0.82f, 0.92f, 0.3f * alpha);
        shine.color = new Color(1f, 1f, 1f, 0.85f * alpha);
    }

    private void Update()
    {
        float age = Time.time - born;
        float bob = Mathf.Sin(age * 3f) * 0.05f;
        float pulse = 0.5f + 0.5f * Mathf.Sin(age * 4f);
        glow.color = new Color(1f, 1f, 0.7f, 0.15f + 0.2f * pulse);

        if (age < Sit)
        {
            transform.position = new Vector3(transform.position.x, baseY + bob, 0f);
            return;
        }

        if (!popped)
        {
            popped = true;
            CombatFeedback.Text((Vector2)transform.position + Vector2.up * 1.6f, "BUBBLED!", SuStyle.Rose, 44);
        }

        float grown = age - Sit;
        //pops out a bit too big, then settles
        float size = Mathf.Clamp01(grown / Grow);
        size = size < 1f ? size * (1f + 0.25f * Mathf.Sin(size * Mathf.PI)) : 1f;

        float flying = Mathf.Max(0f, grown - Grow - 0.4f);
        float fade = Mathf.Clamp01((Float - flying) / 1.2f);
        float rise = flying * 0.8f + flying * flying * 0.35f;
        transform.position = new Vector3(transform.position.x + Mathf.Cos(flying * 1.6f) * 0.35f * Time.deltaTime, baseY + bob + rise, 0f);
        SetBubble(size, fade);
        Color g = art.color; g.a = fade; art.color = g;
        Color gl = glow.color; gl.a *= fade; glow.color = gl;
        if (flying >= Float)
            Destroy(gameObject);
    }

}
