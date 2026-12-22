using UnityEngine;

//Plays a character's Aseprite animations on its SpriteRenderer. Something else (a motor, a fighter) decides WHICH
//animation to play; this only plays it, flips it to face left or right, and falls back to Idle for missing ones.
[RequireComponent(typeof(SpriteRenderer))]
public class CharacterAnimator : MonoBehaviour
{

    public CharacterAnimations animations;

    //the art is drawn looking right. Untick if a character is drawn looking left
    public bool artFacesRight = true;

    //playback speed multiplier, 1 = the speed it was drawn at
    [Min(0.1f)] public float speed = 1f;

    SpriteRenderer view;
    FrameAnimation current;
    AnimState state;
    int frame;
    float timer;
    bool holding;
    bool finished;

    public AnimState State => state;

    //true once a one-shot animation (punch, hurt) has played its last frame
    public bool Finished => finished;

    //how long the animation for this state runs, in seconds. Handy for lining attacks up with their animation
    public float LengthOf(AnimState animState)
    {
        FrameAnimation animation = animations != null ? animations.GetOrIdle(animState) : null;
        return animation != null ? animation.Length : 0f;
    }

    //has this animation really been drawn (and tagged), or would it just show Idle
    public bool Has(AnimState animState)
    {
        if (animations == null)
            return false;
        FrameAnimation animation = animations.Get(animState);
        return animation != null && animation.IsValid;
    }

    //play every animation once and stop on the last frame (effects like the death poof)
    public bool playOnce;

    bool Loops(AnimState animState)
    {
        return !playOnce && (animState == AnimState.Idle || animState == AnimState.Run);
    }

    private void Awake()
    {
        view = GetComponent<SpriteRenderer>();
        Play(AnimState.Idle, true);
    }

    //start an animation. Does nothing if it's already the one playing, unless restart is set
    public void Play(AnimState newState, bool restart = false)
    {
        FrameAnimation next = animations != null ? animations.GetOrIdle(newState) : null;
        if (!restart && newState == state && next == current && !holding)
            return;

        state = newState;
        current = next;
        frame = 0;
        timer = 0f;
        holding = false;
        finished = false;
        Show();
    }

    //show one still frame of an animation (counted from 0, anything too big means the last one) and hold it.
    //Used for the jump, where the pose depends on whether we're rising or falling instead of on time
    public void Pose(AnimState newState, int frameIndex)
    {
        FrameAnimation next = animations != null ? animations.GetOrIdle(newState) : null;
        state = newState;
        current = next;
        holding = true;
        finished = false;
        frame = next != null ? Mathf.Clamp(frameIndex, 0, next.frames.Length - 1) : 0;
        Show();
    }

    public void SetFacing(int facing)
    {
        if (view == null)
            view = GetComponent<SpriteRenderer>();
        view.flipX = artFacesRight ? facing < 0 : facing > 0;
    }

    private void Update()
    {
        if (current == null || holding || finished)
            return;

        timer += Time.deltaTime * speed;
        int count = current.frames.Length;
        while (timer >= Mathf.Max(current.durations[frame], 0.01f))
        {
            timer -= Mathf.Max(current.durations[frame], 0.01f);
            frame++;
            if (frame >= count)
            {
                if (Loops(state))
                    frame = 0;
                else
                {
                    frame = count - 1;
                    finished = true;
                    break;
                }
            }
        }
        Show();
    }

    void Show()
    {
        if (current != null && current.IsValid && view != null)
            view.sprite = current.frames[frame];
    }

}
