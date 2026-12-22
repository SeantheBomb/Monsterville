using UnityEngine;

//Marks a trigger area that stops acid (a pillar the Gems can hide behind). Characters walk through it freely.
[RequireComponent(typeof(Collider2D))]
public class AcidBlocker : MonoBehaviour
{

    private void Reset()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    public Bounds Bounds => GetComponent<Collider2D>().bounds;

}
