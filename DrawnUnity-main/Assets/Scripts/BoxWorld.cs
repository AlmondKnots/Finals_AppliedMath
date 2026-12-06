using System.Collections.Generic;
using UnityEngine;

// Only job: create and hold every box in the world, keeping each one's render matrix
// and CollisionManager entry in sync. Boxes are split into lists by color group, because
// each group is drawn with its own material (one DrawMeshInstanced call per material).
public class BoxWorld
{
    public List<Matrix4x4> PlayerMatrices { get; } = new List<Matrix4x4>();  // yellow player (1 entry)
    public List<Matrix4x4> Matrices { get; } = new List<Matrix4x4>();        // platforms and walls
    public List<Matrix4x4> GroundMatrices { get; } = new List<Matrix4x4>();  // green ground
    public List<Matrix4x4> DeadlyMatrices { get; } = new List<Matrix4x4>();  // red, hurts + teleports back
    public List<Matrix4x4> InstakillMatrices { get; } = new List<Matrix4x4>(); // black, HP straight to 0
    public List<Matrix4x4> GoalMatrices { get; } = new List<Matrix4x4>();    // blue, end goal
    public List<Matrix4x4> EnemyMatrices { get; } = new List<Matrix4x4>();   // orange, rebuilt every frame
    public List<Matrix4x4> ExtraLifeMatrices { get; } = new List<Matrix4x4>();     // pink pickups
    public List<Matrix4x4> InvincibilityMatrices { get; } = new List<Matrix4x4>(); // cyan pickups
    public List<Matrix4x4> FireballPickupMatrices { get; } = new List<Matrix4x4>();// purple pickups
    public List<Matrix4x4> FireballMatrices { get; } = new List<Matrix4x4>();      // flying fireballs, rebuilt every frame

    public List<Enemy> Enemies { get; } = new List<Enemy>();
    public List<Powerup> Powerups { get; } = new List<Powerup>();
    public List<Fireball> Fireballs { get; } = new List<Fireball>();
    public int PlayerId { get; private set; } = -1;

    private const float FireballSpeed = 12f;
    private const float FireballLifetime = 1.5f;
    private const float FireballSize = 0.4f;

    private readonly HashSet<int> deadlyIds = new HashSet<int>();
    private readonly HashSet<int> instakillIds = new HashSet<int>();
    private readonly HashSet<int> goalIds = new HashSet<int>();
    private readonly HashSet<int> fireballIds = new HashSet<int>();
    private readonly Dictionary<int, Enemy> enemiesById = new Dictionary<int, Enemy>();
    private readonly Dictionary<int, Powerup> powerupsById = new Dictionary<int, Powerup>();
    private readonly float width;
    private readonly float height;
    private readonly float depth;
    private int playerMatrixIndex = -1;

    public BoxWorld(float width, float height, float depth)
    {
        this.width = width;
        this.height = height;
        this.depth = depth;
    }

    public bool IsDeadly(int id) => deadlyIds.Contains(id);
    public bool IsInstakill(int id) => instakillIds.Contains(id);
    public bool IsGoal(int id) => goalIds.Contains(id);
    public bool IsEnemy(int id) => enemiesById.ContainsKey(id);
    public bool TryGetEnemy(int id, out Enemy enemy) => enemiesById.TryGetValue(id, out enemy);
    public bool TryGetPowerup(int id, out Powerup powerup) => powerupsById.TryGetValue(id, out powerup);

    // Solid boxes stop the player. Deadly boxes, the goal, enemies, pickups and fireballs are touched, not bumped into.
    public bool IsSolid(int id) =>
        !deadlyIds.Contains(id) && !instakillIds.Contains(id) && !goalIds.Contains(id) &&
        !enemiesById.ContainsKey(id) && !powerupsById.ContainsKey(id) && !fireballIds.Contains(id);

    public void CreatePlayer(Vector3 position)
    {
        PlayerId = AddBox(position, Quaternion.identity, Vector3.one, ScaledSize(Vector3.one), true, PlayerMatrices);
        playerMatrixIndex = PlayerMatrices.Count - 1;
    }

    public void CreateGround(Vector3 position, float groundWidth, float groundZDepth)
    {
        Vector3 scale = new Vector3(groundWidth, 1f, groundZDepth);
        AddBox(position, Quaternion.identity, scale, ScaledSize(scale), false, GroundMatrices);
    }

    // A solid box the player can stand on or bump into. "center" is the middle of the box.
    public int CreatePlatform(Vector3 center, Vector3 scale)
    {
        return AddBox(center, Quaternion.identity, scale, ScaledSize(scale), false, Matrices);
    }

    // A box that hurts the player on touch. It is NOT solid.
    public int CreateDeadly(Vector3 center, Vector3 scale)
    {
        int id = AddBox(center, Quaternion.identity, scale, ScaledSize(scale), false, DeadlyMatrices);
        deadlyIds.Add(id);
        return id;
    }

    // A box that sets the player's HP to 0 on touch. It is NOT solid.
    public int CreateInstakill(Vector3 center, Vector3 scale)
    {
        int id = AddBox(center, Quaternion.identity, scale, ScaledSize(scale), false, InstakillMatrices);
        instakillIds.Add(id);
        return id;
    }

    // The end of the level. It is NOT solid: touching it wins the game.
    public int CreateGoal(Vector3 center, Vector3 scale)
    {
        int id = AddBox(center, Quaternion.identity, scale, ScaledSize(scale), false, GoalMatrices);
        goalIds.Add(id);
        return id;
    }

    // An enemy that walks left and right between minX and maxX. It is NOT solid.
    public Enemy CreateEnemy(Vector3 center, Vector3 scale, float minX, float maxX, float speed)
    {
        int id = CollisionManager.Instance.RegisterCollider(center, ScaledSize(scale));
        Enemy enemy = new Enemy
        {
            Id = id,
            StartPosition = center,
            Position = center,
            Scale = scale,
            MinX = minX,
            MaxX = maxX,
            Speed = speed
        };
        Enemies.Add(enemy);
        enemiesById[id] = enemy;
        CollisionManager.Instance.UpdateMatrix(id, enemy.Matrix);
        EnemyMatrices.Add(enemy.Matrix);
        return enemy;
    }

    // Move every living enemy and rebuild the list of matrices to draw.
    public void UpdateEnemies(float deltaTime)
    {
        EnemyMatrices.Clear();

        foreach (Enemy e in Enemies)
        {
            if (!e.Alive) continue;

            Vector3 next = e.Position + Vector3.right * (e.Direction * e.Speed * deltaTime);
            bool turnAround = next.x < e.MinX || next.x > e.MaxX || BlockedBySolid(e.Id, next);

            if (turnAround) e.Direction = -e.Direction;
            else e.Position = next;

            Matrix4x4 matrix = e.Matrix;
            CollisionManager.Instance.UpdateCollider(e.Id, e.Position, ScaledSize(e.Scale));
            CollisionManager.Instance.UpdateMatrix(e.Id, matrix);
            EnemyMatrices.Add(matrix);
        }
    }

    public void KillEnemy(Enemy enemy)
    {
        if (!enemy.Alive) return;
        enemy.Alive = false;
        CollisionManager.Instance.RemoveCollider(enemy.Id);
        enemiesById.Remove(enemy.Id);
    }

    // Puts every enemy back at its start (and revives dead ones). Used when the run restarts.
    public void ResetEnemies()
    {
        foreach (Enemy e in Enemies)
        {
            if (!e.Alive)
            {
                e.Id = CollisionManager.Instance.RegisterCollider(e.StartPosition, ScaledSize(e.Scale));
                enemiesById[e.Id] = e;
                e.Alive = true;
            }
            e.Position = e.StartPosition;
            e.Direction = 1;
            CollisionManager.Instance.UpdateCollider(e.Id, e.Position, ScaledSize(e.Scale));
            CollisionManager.Instance.UpdateMatrix(e.Id, e.Matrix);
        }
    }

    // ---------------------------------------------------------------- powerups

    // A small pickup box. It is NOT solid: touching it collects it.
    public Powerup CreatePowerup(PowerupType type, Vector3 center, Vector3 scale)
    {
        int id = CollisionManager.Instance.RegisterCollider(center, ScaledSize(scale));
        Powerup powerup = new Powerup { Id = id, Type = type, Position = center, Scale = scale };
        Powerups.Add(powerup);
        powerupsById[id] = powerup;
        CollisionManager.Instance.UpdateMatrix(id, powerup.Matrix);
        RebuildPowerupMatrices();
        return powerup;
    }

    // Removes the pickup from the world (collider and drawing). The effect is applied by the player.
    public void CollectPowerup(Powerup powerup)
    {
        if (powerup.Collected) return;
        powerup.Collected = true;
        CollisionManager.Instance.RemoveCollider(powerup.Id);
        powerupsById.Remove(powerup.Id);
        RebuildPowerupMatrices();
    }

    // Brings every collected pickup back. Used when the run restarts.
    public void ResetPowerups()
    {
        foreach (Powerup p in Powerups)
        {
            if (!p.Collected) continue;
            p.Id = CollisionManager.Instance.RegisterCollider(p.Position, ScaledSize(p.Scale));
            powerupsById[p.Id] = p;
            CollisionManager.Instance.UpdateMatrix(p.Id, p.Matrix);
            p.Collected = false;
        }
        RebuildPowerupMatrices();
    }

    private void RebuildPowerupMatrices()
    {
        ExtraLifeMatrices.Clear();
        InvincibilityMatrices.Clear();
        FireballPickupMatrices.Clear();

        foreach (Powerup p in Powerups)
        {
            if (p.Collected) continue;
            switch (p.Type)
            {
                case PowerupType.ExtraLife: ExtraLifeMatrices.Add(p.Matrix); break;
                case PowerupType.Invincibility: InvincibilityMatrices.Add(p.Matrix); break;
                case PowerupType.FireballPickup: FireballPickupMatrices.Add(p.Matrix); break;
            }
        }
    }

    // ---------------------------------------------------------------- fireballs

    // Shoots a fireball from "position" to the right (1) or left (-1).
    public void SpawnFireball(Vector3 position, int direction)
    {
        Vector3 scale = Vector3.one * FireballSize;
        int id = CollisionManager.Instance.RegisterCollider(position, ScaledSize(scale));
        fireballIds.Add(id);
        Fireballs.Add(new Fireball
        {
            Id = id,
            Position = position,
            Scale = scale,
            Direction = direction,
            Speed = FireballSpeed,
            TimeLeft = FireballLifetime
        });
    }

    // Moves every fireball in a straight line. It dies on the first enemy (killing it),
    // on the first solid box, or when its time runs out. Hazards, pickups and the goal are ignored.
    public void UpdateFireballs(float deltaTime)
    {
        FireballMatrices.Clear();

        for (int i = Fireballs.Count - 1; i >= 0; i--)
        {
            Fireball f = Fireballs[i];
            f.TimeLeft -= deltaTime;
            bool destroy = f.TimeLeft <= 0f;

            Vector3 next = f.Position + Vector3.right * (f.Direction * f.Speed * deltaTime);

            if (!destroy)
            {
                CollisionManager.Instance.CheckCollision(f.Id, next, out List<int> hits);
                foreach (int hit in hits)
                {
                    if (enemiesById.TryGetValue(hit, out Enemy enemy))
                    {
                        KillEnemy(enemy);
                        destroy = true;
                    }
                    else if (hit != PlayerId && IsSolid(hit))
                    {
                        destroy = true;
                    }
                }
            }

            if (destroy)
            {
                RemoveFireballAt(i);
                continue;
            }

            f.Position = next;
            CollisionManager.Instance.UpdateCollider(f.Id, f.Position, ScaledSize(f.Scale));
            FireballMatrices.Add(f.Matrix);
        }
    }

    // Removes every fireball in flight. Used when the run restarts.
    public void ClearFireballs()
    {
        for (int i = Fireballs.Count - 1; i >= 0; i--) RemoveFireballAt(i);
        FireballMatrices.Clear();
    }

    private void RemoveFireballAt(int index)
    {
        int id = Fireballs[index].Id;
        CollisionManager.Instance.RemoveCollider(id);
        fireballIds.Remove(id);
        Fireballs.RemoveAt(index);
    }

    // ---------------------------------------------------------------- player + helpers

    // Called every frame by PlayerController to write the player's new position back.
    public void MovePlayer(Vector3 position)
    {
        Matrix4x4 matrix = Matrix4x4.TRS(position, Quaternion.identity, Vector3.one);
        PlayerMatrices[playerMatrixIndex] = matrix;
        CollisionManager.Instance.UpdateCollider(PlayerId, position, ScaledSize(Vector3.one));
        CollisionManager.Instance.UpdateMatrix(PlayerId, matrix);
    }

    private bool BlockedBySolid(int id, Vector3 position)
    {
        CollisionManager.Instance.CheckCollision(id, position, out List<int> hits);
        foreach (int hit in hits)
        {
            if (hit != PlayerId && IsSolid(hit)) return true;
        }
        return false;
    }

    private Vector3 ScaledSize(Vector3 scale) => new Vector3(width * scale.x, height * scale.y, depth * scale.z);

    private int AddBox(Vector3 position, Quaternion rotation, Vector3 scale, Vector3 colliderSize,
        bool isPlayer, List<Matrix4x4> targetList)
    {
        int id = CollisionManager.Instance.RegisterCollider(position, colliderSize, isPlayer);
        Matrix4x4 matrix = Matrix4x4.TRS(position, rotation, scale);
        targetList.Add(matrix);
        CollisionManager.Instance.UpdateMatrix(id, matrix);
        return id;
    }
}