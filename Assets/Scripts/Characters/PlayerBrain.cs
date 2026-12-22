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
        if (AreaManager.Busy)
        {
            fighter.Move(0f);
            fighter.SetBlocking(false);
            return;
        }

        bool left = Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A);
        bool right = Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D);
        fighter.Move(left == right ? 0f : (right ? 1f : -1f));

        fighter.SetJumpHeld(Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.Space));
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.Space))
            fighter.Jump();

        fighter.SetBlocking(Input.GetKey(blockKey) || Input.GetKey(blockKeyAlt));
        if (Input.GetKeyDown(attackKey) || Input.GetKeyDown(attackKeyAlt))
            fighter.Attack();
    }

}
