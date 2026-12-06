using UnityEngine;

public enum PowerupType
{
    ExtraLife,
    Invincibility,
    FireballPickup
}

// A pickup box. Plain data: BoxWorld owns it, PlayerController applies its effect on touch.
public class Powerup
{
    public int Id;
    public PowerupType Type;
    public Vector3 Position;
    public Vector3 Scale;
    public bool Collected;

    public Matrix4x4 Matrix => Matrix4x4.TRS(Position, Quaternion.identity, Scale);
}
