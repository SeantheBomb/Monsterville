using UnityEngine;

//the animations every character can have. They match the tag names in the Aseprite file (Idle, Run, Jump, Hurt, Punch, Block)
public enum AnimState { Idle, Run, Jump, Hurt, Punch, Block }

[System.Serializable]
public class FrameAnimation
{
    public Sprite[] frames;
    //seconds each frame is shown for, straight from the Aseprite frame durations
    public float[] durations;

    public bool IsValid => frames != null && frames.Length > 0 && durations != null && durations.Length == frames.Length;

    public float Length
    {
        get
        {
            float total = 0f;
            if (durations != null)
                foreach (float d in durations)
                    total += d;
            return total;
        }
    }
}

//Everything the game needs from one character's .aseprite file. It's filled in automatically (see CharacterAnimationsBaker)
//every time the .aseprite file is imported, so re-saving in Aseprite is all it takes to update the game.
//Any animation without a tag in the Aseprite file is left empty and falls back to Idle.
public class CharacterAnimations : ScriptableObject
{
    public FrameAnimation idle, run, jump, hurt, punch, block;

    public FrameAnimation Get(AnimState state)
    {
        switch (state)
        {
            case AnimState.Run: return run;
            case AnimState.Jump: return jump;
            case AnimState.Hurt: return hurt;
            case AnimState.Punch: return punch;
            case AnimState.Block: return block;
            default: return idle;
        }
    }

    //the animation for this state, or Idle when it hasn't been drawn yet. Null only when there's no art at all
    public FrameAnimation GetOrIdle(AnimState state)
    {
        FrameAnimation animation = Get(state);
        if (animation != null && animation.IsValid)
            return animation;
        return idle != null && idle.IsValid ? idle : null;
    }
}
