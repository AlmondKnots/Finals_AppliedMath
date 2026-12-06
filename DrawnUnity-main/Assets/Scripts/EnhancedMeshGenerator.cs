using UnityEngine;

// Only job: read Inspector settings, build the pieces (mesh, world, player, renderers, HUD),
// and drive them from Start()/Update().
public class EnhancedMeshGenerator : MonoBehaviour
{
    [Header("Rendering")]
    [Tooltip("Base material. Used for platforms and walls, and copied for the other colors.")]
    public Material material;
    [Tooltip("Optional. Leave empty and a tinted copy of the main material is made for you.")]
    public Material playerMaterial;
    public Material groundMaterial;
    public Material deadlyMaterial;
    public Material goalMaterial;
    public Material enemyMaterial;
    public Color playerColor = new Color(1f, 0.9f, 0.1f);   // yellow
    public Color groundColor = new Color(0.25f, 0.65f, 0.25f);
    public Color deadlyColor = new Color(0.85f, 0.1f, 0.1f);
    public Color goalColor = new Color(0.2f, 0.5f, 1f);     // blue
    public Color enemyColor = new Color(1f, 0.45f, 0.05f);  // orange
    public Color instakillColor = new Color(0.03f, 0.03f, 0.03f);   // black
    public Color extraLifeColor = new Color(1f, 0.4f, 0.7f);        // pink
    public Color invincibilityColor = new Color(0.3f, 1f, 1f);      // cyan
    public Color fireballPickupColor = new Color(0.7f, 0.3f, 1f);   // purple
    public Color fireballColor = new Color(1f, 0.3f, 0f);           // red-orange
    public float width = 1f;
    public float height = 1f;
    public float depth = 1f;

    [Header("Player")]
    public float movementSpeed = 5f;
    [Tooltip("Gravity while rising. High = fast, snappy ascent.")]
    public float upGravity = 40f;
    [Tooltip("Initial upward speed of a jump. Jump height = v^2 / (2 * upGravity).")]
    public float jumpVelocity = 18f;
    [Tooltip("Gravity while falling = upGravity * this. Lower = slower, floatier fall.")]
    [Range(0.05f, 1f)] public float fallGravityScale = 0.3f;
    public int maxHp = 3;

    [Header("Enemies")]
    public float enemySpeed = 2f;

    [Header("Camera")]
    public PlayerCameraFollow cameraFollow;
    [Tooltip("Applied every time the game starts, so the camera can't be left under the ground.")]
    public Vector3 cameraOffset = new Vector3(0, 3, -15);

    [Header("World Layout")]
    [Tooltip("Everything shares this Z so the scene stays on one plane.")]
    public float constantZPosition = 0f;
    public float groundY = -20f;
    public float groundWidth = 200f;
    [Tooltip("Thin on purpose so the ground reads as a flat platform in a side view.")]
    public float groundZDepth = 4f;

    private BoxWorld world;
    private PlayerController player;
    private GameHUD hud;
    private InstancedBoxRenderer playerRenderer;
    private InstancedBoxRenderer boxRenderer;
    private InstancedBoxRenderer groundRenderer;
    private InstancedBoxRenderer deadlyRenderer;
    private InstancedBoxRenderer instakillRenderer;
    private InstancedBoxRenderer goalRenderer;
    private InstancedBoxRenderer enemyRenderer;
    private InstancedBoxRenderer extraLifeRenderer;
    private InstancedBoxRenderer invincibilityRenderer;
    private InstancedBoxRenderer fireballPickupRenderer;
    private InstancedBoxRenderer fireballRenderer;

    private float GroundTop => groundY + 0.5f;

    void Start()
    {
        if (material == null)
        {
            Debug.LogError("EnhancedMeshGenerator: assign a Material in the Inspector (it needs GPU Instancing ticked).", this);
            enabled = false; // stops Update from running with nothing set up
            return;
        }

        SetupCamera();

        Mesh mesh = CubeMeshBuilder.Build(width, height, depth);
        playerRenderer = new InstancedBoxRenderer(mesh, MakeTinted(playerMaterial, playerColor));
        boxRenderer = new InstancedBoxRenderer(mesh, material);
        groundRenderer = new InstancedBoxRenderer(mesh, MakeTinted(groundMaterial, groundColor));
        deadlyRenderer = new InstancedBoxRenderer(mesh, MakeTinted(deadlyMaterial, deadlyColor));
        instakillRenderer = new InstancedBoxRenderer(mesh, MakeTinted(null, instakillColor));
        goalRenderer = new InstancedBoxRenderer(mesh, MakeTinted(goalMaterial, goalColor));
        enemyRenderer = new InstancedBoxRenderer(mesh, MakeTinted(enemyMaterial, enemyColor));
        extraLifeRenderer = new InstancedBoxRenderer(mesh, MakeTinted(null, extraLifeColor));
        invincibilityRenderer = new InstancedBoxRenderer(mesh, MakeTinted(null, invincibilityColor));
        fireballPickupRenderer = new InstancedBoxRenderer(mesh, MakeTinted(null, fireballPickupColor));
        fireballRenderer = new InstancedBoxRenderer(mesh, MakeTinted(null, fireballColor));

        world = new BoxWorld(width, height, depth);

        Vector3 playerStart = new Vector3(0, GroundTop + 1.5f, constantZPosition);
        world.CreatePlayer(playerStart);
        world.CreateGround(new Vector3(0, groundY, constantZPosition), groundWidth, groundZDepth);
        BuildLevel();

        player = new PlayerController(world, cameraFollow, playerStart, movementSpeed,
            upGravity, jumpVelocity, fallGravityScale, maxHp);

        // HUD: timer + HP + powerup status + win message, all drawn from code.
        hud = GetComponent<GameHUD>();
        if (hud == null) hud = gameObject.AddComponent<GameHUD>();

        player.HpChanged += hud.SetHp;
        player.Died += OnPlayerDied;
        player.ReachedGoal += hud.ShowWin;
        hud.SetHp(player.Hp, player.MaxHp);
    }

    void Update()
    {
        // After winning or losing, press R to play again.
        if ((player.Finished || player.Dead) && Input.GetKeyDown(KeyCode.R))
        {
            player.ResetRun();
            hud.ResetRun();
            ResetWorldState();
        }

        float dt = Mathf.Min(Time.deltaTime, 0.033f);
        world.UpdateEnemies(dt);
        world.UpdateFireballs(dt);
        player.Tick(Time.deltaTime);

        hud.SetStatus(player.InvincibleTimeLeft, player.HasFireball);

        playerRenderer.Render(world.PlayerMatrices);
        boxRenderer.Render(world.Matrices);
        groundRenderer.Render(world.GroundMatrices);
        deadlyRenderer.Render(world.DeadlyMatrices);
        instakillRenderer.Render(world.InstakillMatrices);
        goalRenderer.Render(world.GoalMatrices);
        enemyRenderer.Render(world.EnemyMatrices);
        extraLifeRenderer.Render(world.ExtraLifeMatrices);
        invincibilityRenderer.Render(world.InvincibilityMatrices);
        fireballPickupRenderer.Render(world.FireballPickupMatrices);
        fireballRenderer.Render(world.FireballMatrices);
    }

    // Losing all HP shows the lose screen. Pressing R restarts (see Update).
    private void OnPlayerDied()
    {
        hud.ShowLose();
    }

    private void ResetWorldState()
    {
        world.ResetEnemies();
        world.ResetPowerups();
        world.ClearFireballs();
    }

    // ---------------------------------------------------------------- level

    // A straight, level course. x = position along the ground, h = height above ground.
    // Edit these lines to change the level. Keep steps under ~3 units and gaps under ~3.
    private void BuildLevel()
    {
        Spikes(-10f, 1f);                 // warm-up: jump over it
        Patroller(GroundTop, -7f, -3f);   // enemy on the ground between the start and the spike
        Pickup(PowerupType.FireballPickup, 3f, GroundTop);   // shoot the enemies on the platforms ahead

        // Five platforms in a straight row, all at the same height, with 2-unit gaps.
        float platformHeight = 2f;
        for (int i = 0; i < 5; i++)
        {
            Platform(9f + i * 6f, platformHeight, 4f);   // x = 9, 15, 21, 27, 33
        }
        Spikes(21f, 32f);                 // deadly floor under the whole row (x 5 to 37)
        Patroller(GroundTop + platformHeight, 20f, 22f);  // enemy on the platform at x = 21
        Patroller(GroundTop + platformHeight, 26f, 28f);  // enemy on the platform at x = 27
        Pickup(PowerupType.ExtraLife, 15f, GroundTop + platformHeight);   // reward for staying on the row

        Wall(42f, 2f);                    // jump over the wall
        Instakill(48f, 1f);               // black, instant death: jump over it
        Pickup(PowerupType.Invincibility, 49.8f, GroundTop);   // right after the spikes
        Patroller(GroundTop, 51f, 55f);   // last enemy before the goal

        Goal(58f);                        // touch it to win
    }

    // A flat solid platform whose top is "h" above the ground top.
    private void Platform(float x, float h, float w)
    {
        world.CreatePlatform(new Vector3(x, GroundTop + h - 0.5f, constantZPosition), new Vector3(w, 1f, 2f));
    }

    // A solid wall standing on the ground, "h" tall.
    private void Wall(float x, float h)
    {
        world.CreatePlatform(new Vector3(x, GroundTop + h * 0.5f, constantZPosition), new Vector3(1f, h, 2f));
    }

    // A red deadly strip lying on the ground, 1 tall. Touching it costs HP and sends you back.
    private void Spikes(float x, float w)
    {
        world.CreateDeadly(new Vector3(x, GroundTop + 0.5f, constantZPosition), new Vector3(w, 1f, 2f));
    }

    // A black strip lying on the ground, 1 tall. Touching it sets HP to 0: you lose.
    private void Instakill(float x, float w)
    {
        world.CreateInstakill(new Vector3(x, GroundTop + 0.5f, constantZPosition), new Vector3(w, 1f, 2f));
    }

    // A small pickup floating just above a surface whose top is at surfaceTop.
    private void Pickup(PowerupType type, float x, float surfaceTop)
    {
        world.CreatePowerup(type, new Vector3(x, surfaceTop + 0.6f, constantZPosition), Vector3.one * 0.6f);
    }

    // A tall blue pillar on the ground. Touching it wins.
    private void Goal(float x)
    {
        world.CreateGoal(new Vector3(x, GroundTop + 1.5f, constantZPosition), new Vector3(1.5f, 3f, 2f));
    }

    // An enemy that walks between minX and maxX on a surface whose top is at surfaceTop.
    // The tiny extra height keeps it from "touching" the surface, which would count as blocked.
    private void Patroller(float surfaceTop, float minX, float maxX)
    {
        float x = (minX + maxX) * 0.5f;
        world.CreateEnemy(new Vector3(x, surfaceTop + 0.5f + 0.001f, constantZPosition),
            Vector3.one, minX, maxX, enemySpeed);
    }

    // ---------------------------------------------------------------- helpers

    // Uses the custom material if given, otherwise makes a tinted copy of the main material.
    private Material MakeTinted(Material custom, Color color)
    {
        if (custom != null) return custom;

        Material copy = new Material(material);
        copy.enableInstancing = true;
        copy.color = color;
        if (copy.HasProperty("_BaseColor")) copy.SetColor("_BaseColor", color);
        return copy;
    }

    private void SetupCamera()
    {
        if (cameraFollow == null)
        {
            Camera mainCamera = Camera.main;
            if (mainCamera != null)
            {
                cameraFollow = mainCamera.GetComponent<PlayerCameraFollow>();
                if (cameraFollow == null)
                {
                    cameraFollow = mainCamera.gameObject.AddComponent<PlayerCameraFollow>();
                }
            }
            else
            {
                GameObject cameraObj = new GameObject("PlayerCamera");
                Camera cam = cameraObj.AddComponent<Camera>();
                cameraFollow = cameraObj.AddComponent<PlayerCameraFollow>();
                cam.tag = "MainCamera";
            }
        }

        cameraFollow.offset = cameraOffset;
        cameraFollow.followX = true;
        cameraFollow.followY = true;
        cameraFollow.followZ = true;
        cameraFollow.smoothSpeed = 0.1f;
        cameraFollow.transform.rotation = Quaternion.identity;
    }
}