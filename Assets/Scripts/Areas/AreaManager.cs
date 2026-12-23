using System.Collections;
using UnityEngine;

//Switches between the Areas of one scene. Only the current area is active, the rest are switched off completely.
//Anything that should follow the player through a gate (the carried freezer) is moved into the new area.
public class AreaManager : MonoBehaviour
{

    public static AreaManager Instance { get; private set; }

    //true while the screen is fading between areas, so players know to stand still
    public static bool Busy => Instance != null && Instance.busy;

    public Area[] areas;
    public Area startArea;
    public float fadeTime = 0.3f;

    public Area Current { get; private set; }

    //raised once the traveller has landed in the new area (the screen is still covered)
    public event System.Action<Area> Arrived;

    bool busy;
    float fade;
    Texture2D black;

    private void Awake()
    {
        Instance = this;
        black = new Texture2D(1, 1);
        black.SetPixel(0, 0, Color.black);
        black.Apply();

        Current = startArea != null ? startArea : (areas.Length > 0 ? areas[0] : null);
        foreach (Area area in areas)
            if (area != null)
                area.gameObject.SetActive(area == Current);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    //fade out, swap areas, move the traveller (and whatever they carry) to the spawn point, fade in
    public void GoTo(Area area, Vector3 spawn, Fighter traveller)
    {
        if (!busy && area != null)
            StartCoroutine(Travel(area, spawn, traveller));
    }

    //same as GoTo but with no fade out first: the screen is covered at once, then opens. For picking a game back up
    public void JumpTo(Area area, Vector3 spawn, Fighter traveller)
    {
        if (!busy && area != null)
            StartCoroutine(Travel(area, spawn, traveller, true));
    }

    IEnumerator Travel(Area area, Vector3 spawn, Fighter traveller, bool instant = false)
    {
        busy = true;
        if (instant)
            fade = 1f;
        else
            yield return Fade(1f);

        CarryRigidbodyPickup carried = null;
        CarryRigidbody carrier = traveller.GetComponent<CarryRigidbody>();
        if (carrier != null)
            carried = carrier.Carried;

        //turn the new area on first and move the carried thing into it, otherwise it goes off with the old area
        area.gameObject.SetActive(true);
        if (carried != null)
            carried.transform.SetParent(area.transform, true);

        Vector3 oldPosition = traveller.transform.position;
        Area old = Current;
        if (old != null && old != area)
            old.gameObject.SetActive(false);
        Current = area;

        traveller.Motor.Teleport(spawn);
        traveller.SetRespawnPoint(spawn);
        if (carried != null)
        {
            Rigidbody2D body = carried.GetComponent<Rigidbody2D>();
            Vector3 offset = carried.transform.position - oldPosition;
            carried.transform.position = spawn + offset;
            if (body != null)
                body.linearVelocity = Vector2.zero;
        }

        BringFreezerToBossFight(area, traveller, carried);

        Arrived?.Invoke(area);

        //let physics settle for a moment before handing control back
        yield return new WaitForSeconds(0.1f);
        yield return Fade(0f);
        busy = false;
    }

    //the freezer is the only way to hurt the boss. If it got left behind (thrown away in the last fight, a cutscene in between),
    //it turns up beside Steven when the boss fight starts
    static void BringFreezerToBossFight(Area area, Fighter traveller, CarryRigidbodyPickup carried)
    {
        if (area.GetComponentInChildren<BossFight>(true) == null)
            return;
        foreach (CarryRigidbodyPickup item in FindObjectsByType<CarryRigidbodyPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (item == carried || item.IsHeld || item.GetComponentInParent<Area>() == area)
                continue;
            item.transform.SetParent(area.transform, true);
            item.gameObject.SetActive(true);
            item.transform.position = traveller.transform.position + new Vector3(1.5f, 0.6f, 0f);
            Rigidbody2D body = item.GetComponent<Rigidbody2D>();
            if (body != null)
                body.linearVelocity = Vector2.zero;
        }
    }

    IEnumerator Fade(float target)
    {
        while (!Mathf.Approximately(fade, target))
        {
            fade = Mathf.MoveTowards(fade, target, Time.unscaledDeltaTime / Mathf.Max(fadeTime, 0.01f));
            yield return null;
        }
    }

    private void OnGUI()
    {
        if (fade <= 0f)
            return;
        GUI.depth = -100;
        //the screen fills with plum while a big pink star swells and spins over it
        GUI.color = new Color(SuStyle.Plum.r, SuStyle.Plum.g, SuStyle.Plum.b, Mathf.Clamp01(fade * 1.3f));
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), black);
        GUI.color = Color.white;
        float size = Screen.height * 2.4f * fade * fade;
        SuStyle.Shape(SuStyle.StarTexture, new Rect((Screen.width - size) * 0.5f, (Screen.height - size) * 0.5f, size, size), new Color(SuStyle.Rose.r, SuStyle.Rose.g, SuStyle.Rose.b, fade), fade * 70f);
    }

}
