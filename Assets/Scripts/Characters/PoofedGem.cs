using UnityEngine;

//A Crystal Gem's gem lying on the floor while they are poofed. Bobs a little with a soft glow in their colour,
//and blinks faster as the moment they return gets close.
public class PoofedGem : MonoBehaviour
{

    SpriteRenderer art, glow;
    Color glowColor;
    float born, sit, baseY;

    public static PoofedGem Create(Sprite sprite, Vector2 feet, Transform parent, Color glowColor, float sitTime)
    {
        GameObject go = new GameObject("Poofed Gem");
        if (parent != null)
            go.transform.SetParent(parent, true);
        //the gem is drawn in the middle of its picture, a little above the bottom edge
        go.transform.position = new Vector3(feet.x, feet.y + sprite.bounds.extents.y - 0.28f + 0.02f, 0f);
        PoofedGem g = go.AddComponent<PoofedGem>();
        g.glowColor = glowColor;
        g.born = Time.time;
        g.sit = sitTime;
        g.baseY = go.transform.position.y;

        GameObject glowGo = new GameObject("Glow");
        glowGo.transform.SetParent(go.transform, false);
        g.glow = glowGo.AddComponent<SpriteRenderer>();
        g.glow.sprite = SuStyle.CircleSprite;
        g.glow.sortingOrder = 41;
        float d = 1.3f / SuStyle.CircleSprite.bounds.size.x;
        glowGo.transform.localScale = new Vector3(d, d, 1f);

        GameObject artGo = new GameObject("Gem");
        artGo.transform.SetParent(go.transform, false);
        g.art = artGo.AddComponent<SpriteRenderer>();
        g.art.sprite = sprite;
        g.art.sortingOrder = 43;
        return g;
    }

    private void Update()
    {
        float age = Time.time - born;
        float left = sit - age;
        transform.position = new Vector3(transform.position.x, baseY + Mathf.Sin(age * 3f) * 0.05f, 0f);
        float pulse = 0.5f + 0.5f * Mathf.Sin(age * 4f);
        Color c = glowColor; c.a = 0.18f + 0.22f * pulse;
        glow.color = c;
        //about to return: blink
        bool show = left > 2f || Mathf.PingPong(Time.time * 8f, 1f) > 0.35f;
        art.enabled = show;
    }

}
