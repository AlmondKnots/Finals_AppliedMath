using UnityEngine;

// A projectile flying in a straight line. Plain data: BoxWorld moves it and checks what it hits.
public class Fireball
{
    public int Id;
    public Vector3 Position;
    public Vector3 Scale;
    public int Direction = 1;   // 1 = right, -1 = left
    public float Speed;
    public float TimeLeft;      // seconds until it fizzles out

    public Matrix4x4 Matrix => Matrix4x4.TRS(Position, Quaternion.identity, Scale);
}
