//What other scripts (carrying, power ups) need to know about a character's movement, so they work with
//any motor. Both the old KittykatMove and the new PlatformerMotor have it.
public interface IMotor
{
    //-1 = looking left, 1 = looking right
    int Facing { get; }

    //power ups multiply the jump height (2 = twice as high)
    float JumpMultiplier { get; set; }
}
