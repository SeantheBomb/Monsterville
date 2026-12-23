using System.Collections.Generic;
using UnityEngine;

//Keeps everything inside its Area: invisible walls at the left and right edges (so nobody walks off the map and the freezer
//can't be thrown out of it), and a safety net underneath. Anything that still ends up outside, like a fall through a gap,
//is put back where the player last stood safely: the player and the Gems stand back up there and the freezer lands beside them.
//Put it on the Area itself. Min and max are in the area's own space.
[RequireComponent(typeof(Area))]
public class WorldBounds : MonoBehaviour
{

    public Vector2 min = new Vector2(-18f, -8f);
    public Vector2 max = new Vector2(18f, 30f);
    [Tooltip("Build the invisible side walls. Turn off when the area already has real walls")]
    public bool buildWalls = true;
    [Tooltip("How far below the lowest floor something can fall before it is put back")]
    public float fallMargin = 3f;

    Area area;
    Fighter player;
    Vector2 lastSafe;
    float nextSafeCheck;
    bool walled;

    private void Awake()
    {
        area = GetComponent<Area>();
        BuildWalls();
    }

    private void OnEnable()
    {
        player = null;
        lastSafe = area != null ? (Vector2)area.SpawnPosition : (Vector2)transform.position;
    }

    void BuildWalls()
    {
        if (walled || !buildWalls)
            return;
        walled = true;
        PhysicsMaterial2D slick = new PhysicsMaterial2D("Wall") { friction = 0f, bounciness = 0f };
        float height = max.y - min.y + 20f;
        for (int side = 0; side < 2; side++)
        {
            GameObject wall = new GameObject(side == 0 ? "Bounds Wall Left" : "Bounds Wall Right");
            wall.transform.SetParent(transform, false);
            float x = side == 0 ? min.x - 0.5f : max.x + 0.5f;
            wall.transform.localPosition = new Vector3(x, min.y + height * 0.5f - 10f, 0f);
            BoxCollider2D box = wall.AddComponent<BoxCollider2D>();
            box.size = new Vector2(1f, height);
            box.sharedMaterial = slick;
        }
    }

    Rect WorldRect => new Rect((Vector2)transform.position + min, max - min);

    private void Update()
    {
        if (AreaManager.Instance == null || AreaManager.Instance.Current != area || AreaManager.Busy || CutscenePlayer.Blocking)
            return;
        if (player == null)
        {
            foreach (Fighter f in Fighter.All)
                if (f.GetComponent<PlayerBrain>() != null)
                    player = f;
            if (player == null)
                return;
        }
        Rect box = WorldRect;

        //remember the last safe place the player stood: on the ground, well inside the map
        if (Time.time >= nextSafeCheck && player.IsAlive && player.Motor.IsGrounded && InsideBox(player.Position, box, 0.5f))
        {
            lastSafe = player.Position;
            nextSafeCheck = Time.time + 0.3f;
        }

        foreach (Fighter f in Fighter.All)
        {
            if (f == null || !f.IsAlive)
                continue;
            if (Outside(f.Position, box))
                Rescue(f);
        }
        foreach (CarryRigidbodyPickup item in CarryRigidbodyPickup.All)
            if (item != null && Outside(item.Center, box))
                RescueItem(item);
    }

    static bool InsideBox(Vector2 p, Rect box, float margin) =>
        p.x > box.xMin + margin && p.x < box.xMax - margin && p.y > box.yMin - margin;

    bool Outside(Vector2 p, Rect box) => p.x < box.xMin - 1f || p.x > box.xMax + 1f || p.y < box.yMin - fallMargin;

    void Rescue(Fighter f)
    {
        if (f.team == Team.Centipedes)
        {
            //a baby that fell out of the world is simply gone
            f.TakeEnvironmentalHit(999, f.Position, 0f, Vector2.zero);
            return;
        }
        Vector2 spot = lastSafe + new Vector2(f == player ? 0f : Random.Range(-1.5f, 1.5f), 0.3f);
        f.Motor.Teleport(new Vector3(spot.x, spot.y, 0f));
        CombatFeedback.Puff(spot);
    }

    void RescueItem(CarryRigidbodyPickup item)
    {
        //back beside the player, set down gently
        Vector2 spot = lastSafe + new Vector2(player != null ? player.Facing * 1.2f : 1.2f, 0.6f);
        item.Place(spot - item.CenterOffset, Vector2.zero);
        CombatFeedback.Puff(spot);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 1f, 0.5f, 0.8f);
        Vector3 c = transform.position + (Vector3)((min + max) * 0.5f);
        Gizmos.DrawWireCube(c, max - min);
    }

}
