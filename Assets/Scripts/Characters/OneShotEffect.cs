using UnityEngine;

//An effect that plays once where it is spawned and then removes itself, like the poof when a centipede vanishes.
//With animations it plays the first one (the Idle tag, or the only animation in the file) through once.
//Without any art it makes a puff of smoke from code, so there is always something to see.
public class OneShotEffect : MonoBehaviour
{

    //how long the stand-in puff lives for when there is no art
    public float fallbackTime = 0.8f;

    CharacterAnimator animator;
    float age;
    bool hasArt;

    private void Start()
    {
        animator = GetComponentInChildren<CharacterAnimator>();
        hasArt = animator != null && animator.Has(AnimState.Idle);
        if (hasArt)
        {
            animator.playOnce = true;
            animator.Play(AnimState.Idle, true);
        }
        else
            CombatFeedback.Puff(transform.position);
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (hasArt ? (animator.Finished && age > 0.05f) : age >= fallbackTime)
            Destroy(gameObject, hasArt ? 0.15f : 0f);
    }

}
