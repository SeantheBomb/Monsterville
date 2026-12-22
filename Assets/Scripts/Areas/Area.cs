using UnityEngine;

//One part of the scene, like the outdoor platforming course or the inside of the temple. Put everything that belongs to
//it under this object. The AreaManager only keeps one area switched on at a time, and areas can only be entered
//through an AreaGate, so they can sit anywhere in the scene (interiors are usually parked far away from the outdoors).
public class Area : MonoBehaviour
{

    public string displayName = "Area";

    [Tooltip("Where the player appears when entering without a more specific spawn point")]
    public Transform spawnPoint;

    [Tooltip("Keep the camera inside this area's Backdrop so it never shows the empty space past its edges")]
    public bool clampCameraToBackdrop;

    public Vector3 SpawnPosition => spawnPoint != null ? spawnPoint.position : transform.position;

}
