using UnityEngine;

//A mini cutscene inside a gameplay area: speech bubbles over the running game, no change of scene. It plays when its
//condition comes true. Several kinds are built in; call Play() from anything else (a UnityEvent, a script).
public class CutsceneTrigger : MonoBehaviour
{

    public enum When
    {
        EnterZone,          //the player walks into this object's trigger collider
        FreezerLeftBehind,  //the freezer is lying on the ground and the player has walked away from it
        AfterSeconds,       //a while after the area begins
        Manual              //only when Play() is called
    }

    public CutsceneAsset cutscene;
    public When when = When.EnterZone;
    [Tooltip("FreezerLeftBehind: how far away the player has to be")]
    public float distance = 10f;
    [Tooltip("FreezerLeftBehind / AfterSeconds: how long the condition has to hold")]
    public float seconds = 3f;
    [Tooltip("Play only one time. Otherwise it repeats, no sooner than the cooldown")]
    public bool once = true;
    public float cooldown = 40f;
    [Tooltip("Only play when this flag is set (start with ! for 'is not set')")]
    public string requireFlag;
    [Tooltip("Set this flag when it has played")]
    public string setFlag;

    float held;
    float readyAt;
    float areaStart;
    bool played;
    Fighter player;

    private void OnEnable()
    {
        areaStart = Time.time;
        held = 0f;
    }

    public void Play()
    {
        if (cutscene == null || CutscenePlayer.Playing || AreaManager.Busy)
            return;
        if (!string.IsNullOrEmpty(requireFlag))
        {
            bool negate = requireFlag.StartsWith("!");
            if (CutsceneFlags.Get(negate ? requireFlag.Substring(1) : requireFlag) == negate)
                return;
        }
        if (played && once || Time.time < readyAt)
            return;
        if (CutscenePlayer.PlayOverlay(cutscene) != null)
        {
            played = true;
            readyAt = Time.time + cooldown;
            held = 0f;
            CutsceneFlags.Set(setFlag, true);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (when != When.EnterZone)
            return;
        Fighter f = other.GetComponentInParent<Fighter>();
        if (f != null && f.GetComponent<PlayerBrain>() != null)
            Play();
    }

    private void Update()
    {
        if (when == When.EnterZone || when == When.Manual || cutscene == null || CutscenePlayer.Playing || AreaManager.Busy)
            return;
        if (when == When.AfterSeconds)
        {
            if (Time.time - areaStart >= seconds)
                Play();
            return;
        }

        //freezer left behind
        if (player == null)
            foreach (Fighter f in Fighter.All)
                if (f.GetComponent<PlayerBrain>() != null)
                    player = f;
        if (player == null || !player.IsAlive)
            return;
        bool far = false;
        foreach (CarryRigidbodyPickup item in CarryRigidbodyPickup.All)
        {
            if (item == null || !item.gameObject.activeInHierarchy)
                continue;
            if (!item.IsHeld && Vector2.Distance(item.Center, player.Position) > distance)
                far = true;
        }
        held = far ? held + Time.deltaTime : 0f;
        if (held >= seconds)
            Play();
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.28f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, 0.4f);
        Collider2D c = GetComponent<Collider2D>();
        if (c != null)
            Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
    }

}
