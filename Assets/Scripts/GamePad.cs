using UnityEngine;

//PlayStation controller support on top of the old Input Manager, in one place so every script asks the same questions.
//Layout (the DualShock 4 / DualSense as Windows reports them; the stick and d-pad both work):
//  left stick / d-pad ... move, aim the freezer (up / down), and down at a doorway to go through it
//  Cross ......... jump        Square ........ attack      Circle ........ block (hold)
//  Triangle ...... pick up the freezer, hold to charge a throw, let go to throw
//  L1 / R1 ....... block / attack too, for comfort         Options or Cross ... Replay
//The axes PadLeftX, PadLeftY, PadDpadX and PadDpadY are added to the Input Manager by the project (see ProjectSettings).
public static class GamePad
{

    const float Dead = 0.35f;

    public const KeyCode Cross = KeyCode.JoystickButton1;
    public const KeyCode Square = KeyCode.JoystickButton0;
    public const KeyCode Circle = KeyCode.JoystickButton2;
    public const KeyCode Triangle = KeyCode.JoystickButton3;
    public const KeyCode L1 = KeyCode.JoystickButton4;
    public const KeyCode R1 = KeyCode.JoystickButton5;
    public const KeyCode Options = KeyCode.JoystickButton9;

    //is a controller plugged in? (decides whether prompts show buttons or keys)
    public static bool Connected
    {
        get
        {
            foreach (string name in Input.GetJoystickNames())
                if (!string.IsNullOrEmpty(name))
                    return true;
            return false;
        }
    }

    //prompts are written for the keyboard ("Press S to go outside"); with a controller they name its buttons instead
    public static string Adapt(string text)
    {
        if (!Connected || string.IsNullOrEmpty(text))
            return text;
        return text.Replace("Press S ", "Press Down ").Replace("Press E ", "Press Triangle ");
    }

    static float Axis(string name)
    {
        try { return Input.GetAxisRaw(name); }
        catch (System.ArgumentException) { return 0f; } //the axis isn't set up in this project's Input Manager
    }

    //-1 to 1, left is negative. The stick or the d-pad, whichever is pushed further
    public static float Horizontal
    {
        get
        {
            float stick = Axis("PadLeftX"), pad = Axis("PadDpadX");
            float v = Mathf.Abs(pad) > Mathf.Abs(stick) ? pad : stick;
            return Mathf.Abs(v) < Dead ? 0f : Mathf.Sign(v);
        }
    }

    //up is positive
    public static float Vertical
    {
        get
        {
            //the stick reports up as negative, the d-pad reports up as positive on Windows
            float stick = -Axis("PadLeftY"), pad = Axis("PadDpadY");
            float v = Mathf.Abs(pad) > Mathf.Abs(stick) ? pad : stick;
            return Mathf.Abs(v) < Dead ? 0f : v;
        }
    }

    public static bool Down => Vertical < -0.6f;

    public static bool JumpHeld => Input.GetKey(Cross);
    public static bool JumpPressed => Input.GetKeyDown(Cross);
    public static bool AttackPressed => Input.GetKeyDown(Square) || Input.GetKeyDown(R1);
    public static bool BlockHeld => Input.GetKey(Circle) || Input.GetKey(L1);

    public static bool GrabPressed => Input.GetKeyDown(Triangle);
    public static bool GrabHeld => Input.GetKey(Triangle);
    public static bool GrabReleased => Input.GetKeyUp(Triangle);

    //menus: Cross or Options
    public static bool ConfirmPressed => Input.GetKeyDown(Cross) || Input.GetKeyDown(Options);

    //edge detection for "down" (stepping through a doorway)
    static bool wasDown;
    static int downFrame = -1;
    public static bool DownPressed
    {
        get
        {
            if (downFrame != Time.frameCount)
            {
                downFrame = Time.frameCount;
                bool now = Down;
                downPressedThisFrame = now && !wasDown;
                wasDown = now;
            }
            return downPressedThisFrame;
        }
    }
    static bool downPressedThisFrame;

}
