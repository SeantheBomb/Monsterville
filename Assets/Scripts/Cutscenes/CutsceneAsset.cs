using System;
using System.Collections.Generic;
using UnityEngine;

public enum StepKind
{
    Say,        //an actor's speech bubble (or a narrator line when no actor is given)
    Move,       //walk an actor to a spot on the stage
    Pose,       //play one of an actor's animations, once or for a while
    Face,       //turn an actor left or right
    Wait,       //do nothing for a moment
    Show,       //an actor appears (optionally at a spot)
    Hide,       //an actor leaves
    Camera,     //pan and zoom the camera
    Fade,       //fade the screen to black or back in
    Effect,     //a puff, a hit spark, a splat, a poof, floating text
    Caption,    //a big title card ("THE END")
    Choice,     //Steven gets options; each can jump somewhere and set a flag
    Label,      //a named place Jump and Choice can go to
    Jump,       //go to a label (only if a flag has a value, when one is named)
    SetFlag,    //remember something for later cutscenes
    End         //finish the cutscene here
}

//One choice Steven can make
[Serializable]
public class CutsceneChoice
{
    public string text = "Option";
    [Tooltip("The label to continue from. Empty = just carry on with the next step")]
    public string gotoLabel;
    [Tooltip("A flag to set to true when this is picked")]
    public string setFlag;
}

//One thing that happens. Only the fields that matter for its kind are used
[Serializable]
public class CutsceneStep
{
    public StepKind kind = StepKind.Say;
    public string actor;
    [TextArea(2, 4)] public string text;
    public float seconds;
    public Vector2 position;
    [Tooltip("Show: appear at the position above instead of the actor's start spot")]
    public bool atPosition;
    [Tooltip("Camera: how much it sees (half the height). 0 = leave as it is")]
    public float size;
    [Tooltip("Only run this step when a flag is set. Start with ! to run it when the flag is NOT set")]
    public string condition;
    [Tooltip("Pose: the animation to play (Idle, Run, Jump, Hurt, Punch, Block). Move: leave empty for Run. Effect: puff, text or shake")]
    public string animation = "";
    [Tooltip("0 = leave as it is, 1 = right, -1 = left")]
    public int facing;
    [Tooltip("Wait for this to finish before the next step. Untick to let it run while the next steps start (walking while talking)")]
    public bool wait = true;
    public string label;
    public string flag;
    public bool flagValue = true;
    public List<CutsceneChoice> choices = new List<CutsceneChoice>();
    [Tooltip("A note for whoever edits this")]
    public string note;
}

//Someone who can appear in a cutscene
[Serializable]
public class CutsceneActor
{
    public string id = "Actor";
    public string displayName = "Actor";
    public Color nameColor = new Color(0.97f, 0.52f, 0.68f);
    [Tooltip("Their animations (from the Aseprite baker). Leave empty to use the still picture below")]
    public CharacterAnimations animations;
    public Sprite sprite;
    public Vector2 start;
    [Tooltip("1 = right, -1 = left")]
    public int facing = 1;
    public float scale = 1f;
    public bool visibleAtStart = true;
    [Tooltip("No body at all. Their speech bubble just appears at the top of the screen (someone shouting from far away)")]
    public bool voiceOnly;
    [Tooltip("How high above their feet the speech bubble's tail points")]
    public float headHeight = 1.7f;
}

//A whole cutscene: a stage (picture, camera), the actors and the list of steps. Edit it with Window > Cutscene Editor
[CreateAssetMenu(menuName = "Cutscene", fileName = "New Cutscene")]
public class CutsceneAsset : ScriptableObject
{

    public string title = "Cutscene";
    [Header("Stage")]
    public Sprite background;
    public Vector2 backgroundOffset;
    public float backgroundScale = 1f;
    [Tooltip("Half the height the camera sees")]
    public float cameraSize = 3.6f;
    public Vector2 cameraStart = new Vector2(0f, 2.2f);
    public Color backgroundColor = new Color(0.19f, 0.10f, 0.26f);
    [Tooltip("A plain floor strip under the actors when there is no background picture yet. Alpha 0 = none")]
    public Color floorColor = new Color(0f, 0f, 0f, 0f);
    public float floorHeight = 0.8f;

    [Header("Playback")]
    public bool skippable = true;
    [Tooltip("Mini cutscenes only: freeze the player while it plays")]
    public bool pausePlayer;

    public List<CutsceneActor> actors = new List<CutsceneActor>();
    public List<CutsceneStep> steps = new List<CutsceneStep>();

    public CutsceneActor FindActor(string id)
    {
        if (string.IsNullOrEmpty(id))
            return null;
        foreach (CutsceneActor a in actors)
            if (a.id == id)
                return a;
        return null;
    }

    public int FindLabel(string label)
    {
        if (string.IsNullOrEmpty(label))
            return -1;
        for (int i = 0; i < steps.Count; i++)
            if (steps[i].kind == StepKind.Label && steps[i].label == label)
                return i;
        return -1;
    }

}

//Things cutscenes remember (which choice was made, who was told what). Lives for one play session
public static class CutsceneFlags
{
    static readonly Dictionary<string, bool> flags = new Dictionary<string, bool>();

    public static bool Get(string name) => !string.IsNullOrEmpty(name) && flags.TryGetValue(name, out bool v) && v;
    public static void Set(string name, bool value) { if (!string.IsNullOrEmpty(name)) flags[name] = value; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { flags.Clear(); }
}
