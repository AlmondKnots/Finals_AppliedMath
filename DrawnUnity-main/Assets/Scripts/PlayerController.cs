using System;
using System.Collections.Generic;
using UnityEngine;

// Only job: read input, apply gravity, move the player against CollisionManager,
// and track HP / hazards / enemies / goal / powerups.
public class PlayerController
{
    private readonly BoxWorld world;
    private readonly PlayerCameraFollow cameraFollow;
    private readonly float speed;
    private readonly float upGravity;     // strong -> fast rise
    private readonly float downGravity;   // weak   -> slow, floaty fall
    private readonly float jumpVelocity;
    private readonly float maxFallSpeed = 20f;
    private readonly Vector3 startPosition;
    private readonly int maxHp;

    private const float AirSpeedMultiplier = 0.5f;  // half speed in the air
    private const float Skin = 0.001f;              // gap left after landing
    private const float GroundProbe = 0.02f;        // must be > Skin
    private const float KillHeightBelowStart = 60f; // fell off the world
    private const float DamageCooldown = 1f;        // seconds of protection after taking damage
    private const int HazardDamage = 1;             // red deadly boxes
    private const int EnemyDamage = 1;
    private const float StompBounce = 0.6f;         // bounce after stomping, as a share of jump speed
    private const float SafeSpotRadius = 1.5f;      // checkpoints must be this far from hazards
    private const float InvincibleDuration = 5f;    // seconds of invincibility from the pickup
    private const float FireballCooldown = 0.4f;    // seconds between shots
    private const float FireballSpawnOffset = 0.8f; // how far in front of the player a fireball appears
    private const int MaxAirJumps = 1;              // extra jumps in the air (1 = double jump)

    private static readonly float[] SafeProbeOffsets = { -SafeSpotRadius, 0f, SafeSpotRadius };

    private Vector3 position;
    private Vector3 velocity;
    private Vector3 checkpoint;   // last safe spot the player stood on
    private bool isGrounded;
    private int hp;
    private bool finished;
    private float invulnerableUntil;
    private float invincibleUntil;   // powerup: no damage, enemies die on touch
    private bool hasFireball;        // powerup: F shoots a fireball
    private float nextShotTime;
    private int facing = 1;          // 1 = right, -1 = left
    private int airJumpsUsed;        // resets whenever the player lands
    private bool dead;               // HP hit 0: frozen until the run is restarted

    public Vector3 Position => position;
    public bool Dead => dead;
    public bool IsGrounded => isGrounded;
    public int Hp => hp;
    public int MaxHp => maxHp;
    public bool Finished => finished;
    public bool IsInvincible => Time.time < invincibleUntil;
    public float InvincibleTimeLeft => Mathf.Max(0f, invincibleUntil - Time.time);
    public bool HasFireball => hasFireball;

    public event Action<int, int> HpChanged;  // (current, max)
    public event Action Died;                 // HP hit 0; the player is frozen until ResetRun (press R)
    public event Action ReachedGoal;

    public PlayerController(BoxWorld world, PlayerCameraFollow cameraFollow, Vector3 startPosition,
        float speed, float gravity, float jumpVelocity = 14f, float fallGravityScale = 0.3f, int maxHp = 3)
    {
        this.world = world;
        this.cameraFollow = cameraFollow;
        this.speed = speed;
        this.upGravity = gravity;
        this.downGravity = gravity * fallGravityScale;
        this.jumpVelocity = jumpVelocity;
        this.startPosition = startPosition;
        this.maxHp = maxHp;
        position = startPosition;
        checkpoint = startPosition;
        hp = maxHp;
    }

    // Call from Update (not FixedUpdate), or GetKeyDown can miss presses.
    public void Tick(float deltaTime)
    {
        if (finished || dead) return; // player is frozen after reaching the goal or losing

        deltaTime = Mathf.Min(deltaTime, 0.033f); // avoid tunneling on lag spikes

        HandleJump();
        HandleShoot();
        ApplyGravity(deltaTime);
        MoveHorizontal(deltaTime);
        MoveVertical(deltaTime);
        UpdateGrounded();
        if (isGrounded) TrySaveCheckpoint();
        CheckOverlaps();

        world.MovePlayer(position);
        cameraFollow?.SetPlayerPosition(position);
    }

    // Reduces HP. Ignored while in the short protection window after a hit, or while invincible.
    public void TakeDamage(int amount)
    {
        ApplyDamage(amount);
    }

    // Instant death, ignoring the protection window. The player stays dead until ResetRun.
    public void Kill()
    {
        if (dead) return;
        dead = true;
        hp = 0;
        velocity = Vector3.zero;
        invincibleUntil = 0f;
        HpChanged?.Invoke(hp, maxHp);
        Died?.Invoke();
    }

    // Back to the start with full HP and no powerups. Used by the "press R" restart after winning or losing.
    public void ResetRun()
    {
        dead = false;
        airJumpsUsed = 0;
        position = startPosition;
        checkpoint = startPosition;
        velocity = Vector3.zero;
        isGrounded = false;
        finished = false;
        invulnerableUntil = 0f;
        invincibleUntil = 0f;
        hasFireball = false;
        facing = 1;
        hp = maxHp;
        HpChanged?.Invoke(hp, maxHp);
    }

    // Returns true if this hit ended the run (HP reached 0 and the run was reset).
    private bool ApplyDamage(int amount)
    {
        if (finished || dead || IsInvincible || Time.time < invulnerableUntil) return false;

        hp -= amount;
        invulnerableUntil = Time.time + DamageCooldown;

        if (hp <= 0)
        {
            Kill();
            return true;
        }

        HpChanged?.Invoke(hp, maxHp);
        return false;
    }

    private void HandleJump()
    {
        if (!Input.GetKeyDown(KeyCode.Space)) return;

        if (isGrounded)
        {
            velocity.y = jumpVelocity;
            isGrounded = false;
        }
        else if (airJumpsUsed < MaxAirJumps)
        {
            airJumpsUsed++;               // double jump: one extra jump in the air
            velocity.y = jumpVelocity;
        }
    }

    // F shoots a fireball in the direction the player last moved, once the pickup was collected.
    private void HandleShoot()
    {
        if (!hasFireball || !Input.GetKeyDown(KeyCode.F) || Time.time < nextShotTime) return;

        nextShotTime = Time.time + FireballCooldown;
        world.SpawnFireball(position + Vector3.right * (facing * FireballSpawnOffset), facing);
    }

    private void ApplyGravity(float deltaTime)
    {
        if (isGrounded && velocity.y <= 0f)
        {
            velocity.y = 0f;
            return;
        }

        float g = velocity.y > 0f ? upGravity : downGravity;
        velocity.y -= g * deltaTime;
        velocity.y = Mathf.Max(velocity.y, -maxFallSpeed);
    }

    private void MoveHorizontal(float deltaTime)
    {
        float input = 0;
        if (Input.GetKey(KeyCode.A)) input -= 1;
        if (Input.GetKey(KeyCode.D)) input += 1;

        if (input != 0) facing = input > 0 ? 1 : -1;

        float currentSpeed = isGrounded ? speed : speed * AirSpeedMultiplier;

        Vector3 target = position;
        target.x += input * currentSpeed * deltaTime;

        if (!IsBlocked(target, out _))
        {
            position.x = target.x;
        }
    }

    private void MoveVertical(float deltaTime)
    {
        Vector3 target = position;
        target.y += velocity.y * deltaTime;

        if (IsBlocked(target, out List<int> hits))
        {
            if (velocity.y < 0f)
                SnapToTopOf(hits);   // landed

            velocity.y = 0f;         // landed or bumped head
        }
        else
        {
            position.y = target.y;
        }
    }

    private void SnapToTopOf(List<int> hits)
    {
        var cm = CollisionManager.Instance;
        if (!cm.TryGetBounds(world.PlayerId, out AABBBounds me)) return;

        float highestTop = float.MinValue;
        foreach (int id in hits)
        {
            if (cm.TryGetBounds(id, out AABBBounds other))
                highestTop = Mathf.Max(highestTop, other.Max.y);
        }

        if (highestTop > float.MinValue)
            position.y = highestTop + me.Extents.y + Skin;
    }

    private void UpdateGrounded()
    {
        // Only "grounded" if not rising and something solid is just below the feet.
        Vector3 probe = position + Vector3.down * GroundProbe;
        isGrounded = velocity.y <= 0f && IsBlocked(probe, out _);
        if (isGrounded) airJumpsUsed = 0;
    }

    // Remember where the player last stood, but only on a spot that is not next to a
    // hazard or an enemy, so teleporting back never drops the player into trouble.
    private void TrySaveCheckpoint()
    {
        if ((position - checkpoint).sqrMagnitude < 0.0001f) return;

        foreach (float dx in SafeProbeOffsets)
        {
            CollisionManager.Instance.CheckCollision(world.PlayerId, position + new Vector3(dx, 0f, 0f), out List<int> hits);
            foreach (int id in hits)
            {
                if (world.IsDeadly(id) || world.IsInstakill(id) || world.IsEnemy(id)) return;
            }
        }

        checkpoint = position;
    }

    // Falling out of the world, instakill and deadly boxes, powerups, enemies, and the goal.
    private void CheckOverlaps()
    {
        if (position.y < startPosition.y - KillHeightBelowStart)
        {
            HitHazard();
            return;
        }

        CollisionManager.Instance.CheckCollision(world.PlayerId, position, out List<int> hits);
        foreach (int id in hits)
        {
            if (world.IsInstakill(id))
            {
                if (IsInvincible) continue;
                Kill();
                return; // the run was reset, stop using the old hit list
            }
            if (world.IsDeadly(id))
            {
                if (IsInvincible) continue;
                HitHazard();
                return;
            }
            if (world.IsGoal(id))
            {
                Finish();
                return;
            }
            if (world.TryGetPowerup(id, out Powerup powerup))
            {
                Collect(powerup);
                continue;
            }
            if (world.TryGetEnemy(id, out Enemy enemy) && HitEnemy(enemy))
            {
                return; // the run was reset, stop using the old hit list
            }
        }
    }

    private void Collect(Powerup powerup)
    {
        world.CollectPowerup(powerup);

        switch (powerup.Type)
        {
            case PowerupType.ExtraLife:
                hp++; // may go above maxHp
                HpChanged?.Invoke(hp, maxHp);
                break;
            case PowerupType.Invincibility:
                invincibleUntil = Time.time + InvincibleDuration;
                break;
            case PowerupType.FireballPickup:
                hasFireball = true;
                break;
        }
    }

    // Spikes: lose HP (if not protected) and go back to the last safe spot.
    private void HitHazard()
    {
        if (ApplyDamage(HazardDamage)) return; // died: run already reset

        position = checkpoint;
        velocity = Vector3.zero;
        isGrounded = false;
        invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + DamageCooldown);
    }

    // Invincible: touching an enemy kills it. Otherwise, landing on top kills it and bounces
    // the player, and touching it any other way hurts. Returns true if the run was reset.
    private bool HitEnemy(Enemy enemy)
    {
        if (IsInvincible)
        {
            world.KillEnemy(enemy);
            return false;
        }

        bool stomp = false;
        if (velocity.y < 0f && CollisionManager.Instance.TryGetBounds(world.PlayerId, out AABBBounds me))
        {
            stomp = (position.y - me.Extents.y) > enemy.Position.y; // feet are above the enemy's middle
        }

        if (stomp)
        {
            world.KillEnemy(enemy);
            velocity.y = jumpVelocity * StompBounce;
            isGrounded = false;
            airJumpsUsed = 0; // a stomp gives the double jump back
            return false;
        }

        return ApplyDamage(EnemyDamage);
    }

    private void Finish()
    {
        finished = true;
        velocity = Vector3.zero;
        ReachedGoal?.Invoke();
    }

    // "Blocked" only counts SOLID boxes, so the player can touch hazards, enemies, pickups and the goal.
    private bool IsBlocked(Vector3 proposedPosition, out List<int> hits)
    {
        CollisionManager.Instance.CheckCollision(world.PlayerId, proposedPosition, out hits);
        hits.RemoveAll(id => !world.IsSolid(id));
        return hits.Count > 0;
    }
}