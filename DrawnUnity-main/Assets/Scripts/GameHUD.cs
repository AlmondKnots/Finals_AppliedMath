using UnityEngine;

// Only job: draw the timer, the HP hearts, powerup status and the win message using OnGUI (no Canvas needed).
// EnhancedMeshGenerator adds this to its own GameObject automatically.
public class GameHUD : MonoBehaviour
{
    private float elapsed;
    private bool running = true;
    private bool won;
    private bool lost;
    private int hp = 3;
    private int maxHp = 3;
    private float invincibleLeft;
    private bool hasFireball;

    private GUIStyle labelStyle;
    private GUIStyle bigStyle;
    private GUIStyle smallStyle;

    public void SetHp(int currentHp, int maximumHp)
    {
        hp = currentHp;
        maxHp = maximumHp;
    }

    // Called every frame: seconds of invincibility left (0 = none) and whether F shoots fireballs.
    public void SetStatus(float invincibleTimeLeft, bool fireballReady)
    {
        invincibleLeft = invincibleTimeLeft;
        hasFireball = fireballReady;
    }

    public void ShowWin()
    {
        running = false;
        won = true;
    }

    public void ShowLose()
    {
        running = false;
        lost = true;
    }

    public void ResetRun()
    {
        elapsed = 0f;
        running = true;
        won = false;
        lost = false;
    }

    void Update()
    {
        if (running) elapsed += Time.deltaTime;
    }

    void OnGUI()
    {
        EnsureStyles();

        float unit = Screen.height * 0.04f;

        // Timer (top-left)
        GUI.Label(new Rect(20, 15, 500, unit * 1.6f), "Time  " + FormatTime(elapsed), labelStyle);

        // HP hearts (red squares = HP left, dark squares = HP lost). Extra lives go past maxHp.
        float y = 15 + unit * 1.8f;
        float gap = unit * 0.3f;
        int shown = Mathf.Max(hp, maxHp);
        for (int i = 0; i < shown; i++)
        {
            Rect r = new Rect(20 + i * (unit + gap), y, unit, unit);
            GUI.color = i < hp ? new Color(0.9f, 0.15f, 0.15f) : new Color(0.25f, 0.25f, 0.25f, 0.8f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
        }
        GUI.color = Color.white;

        // Powerup status (under the hearts)
        float statusY = y + unit * 1.3f;
        if (invincibleLeft > 0f)
        {
            GUI.Label(new Rect(20, statusY, 600, unit * 1.6f), "INVINCIBLE  " + invincibleLeft.ToString("0.0") + "s", labelStyle);
            statusY += unit * 1.4f;
        }
        if (hasFireball)
        {
            GUI.Label(new Rect(20, statusY, 600, unit * 1.6f), "Fireball: press F", labelStyle);
        }

        // Win message (center)
        if (lost)
        {
            Color old = bigStyle.normal.textColor;
            bigStyle.normal.textColor = new Color(0.95f, 0.2f, 0.2f);
            GUI.Label(new Rect(0, Screen.height * 0.3f, Screen.width, unit * 3f), "YOU LOST!", bigStyle);
            bigStyle.normal.textColor = old;
            GUI.Label(new Rect(0, Screen.height * 0.3f + unit * 3f, Screen.width, unit * 1.5f),
                "Time " + FormatTime(elapsed), smallStyle);
            GUI.Label(new Rect(0, Screen.height * 0.3f + unit * 4.5f, Screen.width, unit * 1.5f),
                "Press R to restart", smallStyle);
        }

        if (won)
        {
            GUI.Label(new Rect(0, Screen.height * 0.3f, Screen.width, unit * 3f), "YOU WIN!", bigStyle);
            GUI.Label(new Rect(0, Screen.height * 0.3f + unit * 3f, Screen.width, unit * 1.5f),
                "Time " + FormatTime(elapsed), smallStyle);
            GUI.Label(new Rect(0, Screen.height * 0.3f + unit * 4.5f, Screen.width, unit * 1.5f),
                "Press R to play again", smallStyle);
        }
    }

    private void EnsureStyles()
    {
        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            labelStyle.normal.textColor = Color.white;

            bigStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            bigStyle.normal.textColor = Color.white;

            smallStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            smallStyle.normal.textColor = Color.white;
        }

        // Scale with the window so it looks right in any resolution.
        labelStyle.fontSize = Mathf.RoundToInt(Screen.height * 0.035f);
        bigStyle.fontSize = Mathf.RoundToInt(Screen.height * 0.1f);
        smallStyle.fontSize = Mathf.RoundToInt(Screen.height * 0.04f);
    }

    private static string FormatTime(float t)
    {
        int minutes = (int)(t / 60f);
        float seconds = t % 60f;
        return minutes.ToString("00") + ":" + seconds.ToString("00.0");
    }
}