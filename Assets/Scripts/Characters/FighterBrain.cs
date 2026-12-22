using UnityEngine;

//Decides what a Fighter does. A brain only ever calls the Fighter's Move / Jump / Attack / SetBlocking, never touches
//physics or animation, so a human, a Gem bot and a centipede all play by the same rules.
[RequireComponent(typeof(Fighter))]
public abstract class FighterBrain : MonoBehaviour
{

    protected Fighter fighter;

    protected virtual void Awake()
    {
        fighter = GetComponent<Fighter>();
    }

}
