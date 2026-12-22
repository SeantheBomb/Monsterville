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
        if (autoEnter || Input.GetKeyDown(enterKey) || Input.GetKeyDown(enterKeyAlt))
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
        GUIStyle style = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        style.normal.textColor = Color.white;
        string text = CanEnter() ? enterPrompt : lockedPrompt;
        Rect rect = new Rect(0, Screen.height - 90, Screen.width, 40);
        GUI.color = Color.black;
        GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), text, style);
        GUI.color = Color.white;
        GUI.Label(rect, text, style);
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
