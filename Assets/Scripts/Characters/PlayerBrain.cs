using UnityEngine;

//Keyboard control for a Fighter: arrows or A/D to move, Up or Space to jump, J or Z to punch, K or X to block.
public class PlayerBrain : FighterBrain
{

    public KeyCode attackKey = KeyCode.J;
    public KeyCode attackKeyAlt = KeyCode.Z;
    public KeyCode blockKey = KeyCode.K;
    public KeyCode blockKeyAlt = KeyCode.X;

    private void Update()
    {
        //standing still while the screen fades between areas
        if (AreaManager.Busy || CutscenePlayer.Blocking)
        {
            fighter.Move(0f);
            fighter.SetBlocking(false);
            return;
        }

        bool left = Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A);
        bool right = Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D);
        float pad = GamePad.Horizontal;
        if (left == right && pad != 0f)
            fighter.Move(pad);
        else
            fighter.Move(left == right ? 0f : (right ? 1f : -1f));

        fighter.SetJumpHeld(Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.Space) || GamePad.JumpHeld);
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.Space) || GamePad.JumpPressed)
            fighter.Jump();

        fighter.SetBlocking(Input.GetKey(blockKey) || Input.GetKey(blockKeyAlt) || GamePad.BlockHeld);
        if (Input.GetKeyDown(attackKey) || Input.GetKeyDown(attackKeyAlt) || GamePad.AttackPressed)
            fighter.Attack();
    }

}
