using UnityEngine;

//A doorway between two areas. Stand in its trigger and press the enter key (Down arrow or S) to go through.
//It can ask for something to be carried first, like the cookie cat freezer for the Crystal Gems temple.
[RequireComponent(typeof(Collider2D))]
public class AreaGate : MonoBehaviour
{

    public Area destination;
    [Tooltip("Where to appear. Leave empty to use the destination area's own spawn point")]
    public Transform destinationSpawn;

    [Header("Rules")]
    [Tooltip("Only opens while the player is carrying this. Leave empty for a gate that is always open")]
    public CarryRigidbodyPickup requiredItem;
    public string enterPrompt = "Press S to go inside";
    public string lockedPrompt = "You need to bring the freezer";
    [Tooltip("Stays shut until this wave fight has been won")]
    public WaveEncounter mustFinish;
    public string notFinishedPrompt = "Defeat the centipedes first!";
    public KeyCode enterKey = KeyCode.S;
    public KeyCode enterKeyAlt = KeyCode.DownArrow;
    [Tooltip("Go through as soon as the player touches the gate, no key needed")]
    public bool autoEnter;

    Fighter inside;

    private void Reset()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    bool CanEnter()
    {
        if (mustFinish != null && !mustFinish.IsFinished)
            return false;
        if (requiredItem == null)
            return true;
        CarryRigidbody carrier = inside != null ? inside.GetComponent<CarryRigidbody>() : null;
        return carrier != null && carrier.Carried == requiredItem;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerBrain player = other.GetComponentInParent<PlayerBrain>();
        if (player != null)
            inside = player.GetComponent<Fighter>();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        PlayerBrain player = other.GetComponentInParent<PlayerBrain>();
        if (player != null && player.GetComponent<Fighter>() == inside)
            inside = null;
    }

    private void OnDisable()
    {
        inside = null;
    }

    private void Update()
    {
        if (inside == null || AreaManager.Busy || AreaManager.Instance == null || destination == null)
            return;
        if (!CanEnter())
            return;
        if (autoEnter || Input.GetKeyDown(enterKey) || Input.GetKeyDown(enterKeyAlt) || GamePad.DownPressed)
        {
            Vector3 spawn = destinationSpawn != null ? destinationSpawn.position : destination.SpawnPosition;
            AreaManager.Instance.GoTo(destination, spawn, inside);
            inside = null;
        }
    }

    //a prompt at the bottom of the screen while standing in the doorway
    private void OnGUI()
    {
        if (inside == null || AreaManager.Busy || autoEnter)
            return;
        SuStyle.Begin();
        bool can = CanEnter();
        string text = GamePad.Adapt(can ? enterPrompt : (mustFinish != null && !mustFinish.IsFinished ? notFinishedPrompt : lockedPrompt));
        //a rounded card sized to its words, pink when the way is open and grey while it's locked
        float width = Mathf.Min(SuStyle.W - 40f, Mathf.Max(220f, SuStyle.TextWidth(text, 24) + 56f));
        Rect card = new Rect((SuStyle.W - width) * 0.5f, SuStyle.H - 96f, width, 46f);
        Color edge = can ? SuStyle.Rose : new Color(0.6f, 0.58f, 0.68f);
        SuStyle.OutlinedPill(card, SuStyle.PlumSoft, edge, 3f, 20f);
        SuStyle.FitText(card, text, 24, 14, can ? SuStyle.Cream : new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter, 2f, 24f);
        if (can)
            SuStyle.Star(new Rect(card.xMax - 12f, card.y - 12f, 26f, 26f), SuStyle.StarYellow, Mathf.Sin(Time.time * 3f) * 15f);
        SuStyle.End();
    }

    private void OnDrawGizmos()
    {
        Collider2D c = GetComponent<Collider2D>();
        if (c == null)
            return;
        Gizmos.color = destination == null ? Color.red : new Color(0.3f, 0.7f, 1f, 0.9f);
        Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
        if (destination != null)
        {
            Vector3 spawn = destinationSpawn != null ? destinationSpawn.position : destination.SpawnPosition;
            Gizmos.DrawLine(c.bounds.center, spawn);
        }
    }

}
