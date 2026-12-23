using System.Collections;
using UnityEngine;

//Sends the player on to another area (usually a cutscene) a moment after a wave encounter is won,
//so the story carries on without making them walk to a gate.
public class AreaOnWavesCleared : MonoBehaviour
{
    public WaveEncounter waves;
    public Area destination;
    [Tooltip("Where in the destination the player appears. Empty = its own spawn point")]
    public Transform destinationSpawn;
    [Tooltip("Seconds to enjoy the ALL CLEAR banner first")]
    public float delay = 2.5f;

    bool started;

    private void Update()
    {
        if (started || waves == null || !waves.IsFinished || AreaManager.Instance == null)
            return;
        Area own = GetComponentInParent<Area>();
        if (own == null || AreaManager.Instance.Current != own)
            return;
        started = true;
        StartCoroutine(Go());
    }

    private void OnDisable()
    {
        started = false;
    }

    IEnumerator Go()
    {
        yield return new WaitForSeconds(delay);
        while (AreaManager.Busy || CutscenePlayer.Blocking)
            yield return null;
        Fighter player = null;
        foreach (Fighter f in Fighter.All)
            if (f != null && f.GetComponent<PlayerBrain>() != null)
                player = f;
        Area own = GetComponentInParent<Area>();
        if (player == null || destination == null || AreaManager.Instance.Current != own)
        {
            started = false;
            yield break;
        }
        Vector3 spawn = destinationSpawn != null ? destinationSpawn.position : destination.SpawnPosition;
        AreaManager.Instance.GoTo(destination, spawn, player);
    }
}
