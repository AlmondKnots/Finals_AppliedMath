using UnityEngine;

// A patrolling enemy. Plain data: BoxWorld moves it, PlayerController reacts to touching it.
public class Enemy
{
    public int Id;
    public Vector3 StartPosition;
    public Vector3 Position;
    public Vector3 Scale;
    public float MinX;      // patrol limits (center of the enemy)
    public float MaxX;
    public float Speed;
    public int Direction = 1;   // 1 = right, -1 = left
    public bool Alive = true;

    public Matrix4x4 Matrix => Matrix4x4.TRS(Position, Quaternion.identity, Scale);
}
