using System.Collections;
using UnityEngine;

//An Area that plays a cutscene instead of a level. Put it on the same object as an Area, point it at a cutscene and the
//area to go to afterwards, then aim a gate (or BossFight.afterVictory, or the AreaManager's start area) at it.
//The cutscene's stage is built at this object's position, so give every cutscene area its own spot in the scene.
[RequireComponent(typeof(Area))]
public class CutsceneArea : MonoBehaviour
{

    public CutsceneAsset cutscene;
    [Tooltip("Where the story goes next. Empty = this is the end of the game")]
    public Area next;
    [Tooltip("Where in the next area the player appears. Empty = its own spawn point")]
    public Transform nextSpawn;
    [Tooltip("Only for the last cutscene: wait a moment on the end card, then start the whole game again")]
    public bool restartGameAtEnd = true;

    Area area;
    Coroutine routine;
    bool floorBuilt;

    private void Awake()
    {
        area = GetComponent<Area>();
    }

    private void OnEnable()
    {
        if (!Application.isPlaying || AreaManager.Instance == null)
            return;
        routine = StartCoroutine(Begin());
    }

    private void OnDisable()
    {
        if (routine != null)
            StopCoroutine(routine);
        routine = null;
        //the area got switched off mid-cutscene (a checkpoint restored, say): the cutscene has nothing left to show
        if (CutscenePlayer.FullScreen && CutscenePlayer.Current != null && CutscenePlayer.Current.name == "Cutscene: " + (cutscene != null ? cutscene.title : ""))
            CutscenePlayer.Current.Cancel();
    }

    IEnumerator Begin()
    {
        //start while the screen is still covered by the area change's fade, so the stage is already up when it opens
        //(waiting for the fade to finish showed the parking spot, Steven alone in a void, for a moment). Two frames is
        //enough for the area manager to finish moving in and for a checkpoint restore to have its say
        for (int i = 0; i < 2; i++)
            yield return null;
        AreaManager manager = AreaManager.Instance;
        if (manager == null || manager.Current != area || cutscene == null)
            yield break;

        Fighter player = FindPlayer();
        BuildFloor();
        if (player != null)
        {
            //parked out of sight, standing on a floor of its own, while the story plays
            player.Motor.Teleport(area.SpawnPosition);
            player.SetRespawnPoint(area.SpawnPosition);
        }
        CutscenePlayer.PlayFull(cutscene, transform.position, () => Finished(player));
    }

    void BuildFloor()
    {
        if (floorBuilt)
            return;
        floorBuilt = true;
        GameObject floor = new GameObject("Parking Floor");
        floor.transform.SetParent(transform, false);
        floor.transform.position = area.SpawnPosition + Vector3.down * 1.6f;
        floor.AddComponent<BoxCollider2D>().size = new Vector2(30f, 2f);
    }

    static Fighter FindPlayer()
    {
        foreach (Fighter f in FindObjectsByType<Fighter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (f.GetComponent<PlayerBrain>() != null)
                return f;
        return null;
    }

    void Finished(Fighter player)
    {
        AreaManager manager = AreaManager.Instance;
        if (manager == null)
            return;
        if (next != null)
        {
            manager.GoTo(next, nextSpawn != null ? nextSpawn.position : next.SpawnPosition, player);
            return;
        }
        if (restartGameAtEnd && GameLifecycle.Instance != null)
            GameLifecycle.Instance.NewGame();
    }

}
