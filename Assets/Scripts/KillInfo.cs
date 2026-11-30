using UnityEngine;

// How an enemy was killed (used for the style bonuses in the score)
public enum KillStyle
{
    Gun,          // a normal bullet: no bonus
    Melee,
    Thrown,
    Reflected,    // an enemy bullet sent back by a parry
    PierceExtra,  // the 2nd, 3rd... enemy killed by one piercing bullet
    Finisher
}

// Everything the score needs to know about one kill
public struct KillInfo
{
    public int baseScore;
    public KillStyle style;
    public bool unaware;      // the enemy had not noticed the player
    public Vector2 position;
}