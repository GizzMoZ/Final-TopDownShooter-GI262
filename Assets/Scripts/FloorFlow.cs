using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Runs one floor: counts kills and time, shows the results screens, and loads the next floor.
// Put this on an empty GameObject in every floor scene.
public class FloorFlow : MonoBehaviour
{
    public static FloorFlow Instance { get; private set; }

    [Header("This floor")]
    [SerializeField] int floorNumber = 1;
    [SerializeField] int totalFloors = 3;
    [SerializeField] string nextSceneName = "Floor2";    // the scene after this one (leave empty on the last floor)
    [SerializeField] string firstSceneName = "Floor1";   // where "play again" goes

    [Header("Time bonus")]
    [SerializeField] float parTime = 90f;                // finish faster than this (in seconds) for a bonus
    [SerializeField] int bonusPerSecond = 10;

    [Header("Grades (floor score needed)")]
    [SerializeField] int scoreForS = 3500;
    [SerializeField] int scoreForA = 2500;
    [SerializeField] int scoreForB = 1500;
    [SerializeField] int scoreForC = 700;

    [Header("Screen")]
    [SerializeField] bool showFloorLabel = true;

    enum Phase { Playing, FloorResults, FinalResults }

    public bool IsPlaying => phase == Phase.Playing;

    Phase phase = Phase.Playing;
    float elapsed;
    int kills;
    float phaseStart;
    FloorResult result;

    const float FirstRow = 0.35f;   // when the first results row appears
    const float RowDelay = 0.3f;    // time between rows

    // ---------- Setup ----------

    void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;   // a floor that follows a results screen starts running again

        // a new run starts on the first floor. A restart (R) forgets this floor's old result.
        if (floorNumber <= 1) RunData.Reset();
        else RunData.TrimTo(floorNumber - 1);
    }

    void OnEnable() { EnemyHealth.Killed += OnKill; }
    void OnDisable() { EnemyHealth.Killed -= OnKill; }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void OnKill()
    {
        if (phase == Phase.Playing) kills++;
    }

    // ---------- Running the floor ----------

    void Update()
    {
        if (phase == Phase.Playing)
        {
            // the floor timer runs until the last enemy dies
            PlayerHealth hp = PlayerHealth.Instance;
            bool dead = hp != null && hp.IsDead;
            if (!LevelClear.IsCleared && !dead) elapsed += Time.deltaTime;
            return;
        }

        // a results screen: wait for a button
        float t = Time.unscaledTime - phaseStart;
        if (t < 0.4f) return;   // ignore a button that was already down when the screen came up

        var kb = Keyboard.current;
        var mouse = Mouse.current;
        bool pressed = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                    || (mouse != null && mouse.leftButton.wasPressedThisFrame);
        if (!pressed) return;

        if (t < RevealTime())
            phaseStart = Time.unscaledTime - RevealTime();   // the first press skips the animation
        else
            Continue();
    }

    // Called by FloorExit when the player walks into the exit after clearing the floor
    public void CompleteFloor()
    {
        if (phase != Phase.Playing) return;

        ScoreManager sm = ScoreManager.Instance;
        int killScore = sm != null ? sm.Score : 0;
        int bestChain = sm != null ? sm.BestChain : 0;

        // finishing under the par time earns points, rounded to the nearest 10
        int timeBonus = Mathf.Max(0, Mathf.RoundToInt((parTime - elapsed) * bonusPerSecond / 10f) * 10);

        result = new FloorResult
        {
            floor = floorNumber,
            kills = kills,
            bestChain = bestChain,
            time = elapsed,
            killScore = killScore,
            timeBonus = timeBonus
        };
        result.gradeValue = GradeValue(result.FloorScore);

        PlayerHealth php = PlayerHealth.Instance;
        var shooting = php != null ? php.GetComponent<PlayerShooting>() : null;
        if (shooting != null) shooting.SaveLoadout();

        LockPlayer();
        Time.timeScale = 0f;
        phase = Phase.FloorResults;
        phaseStart = Time.unscaledTime;
    }

    void Continue()
    {
        if (phase == Phase.FloorResults)
        {
            RunData.Add(result);

            if (floorNumber >= totalFloors)
            {
                phase = Phase.FinalResults;   // the last floor: show the whole run
                phaseStart = Time.unscaledTime;
            }
            else
            {
                LoadScene(nextSceneName);
            }
        }
        else if (phase == Phase.FinalResults)
        {
            // a new run: forget the card so it can be picked again
            LoadoutData.Clear();
            RunData.Reset();
            CardManager.Clear();
            LoadScene(firstSceneName);
        }
    }

    void LoadScene(string sceneName)
    {
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("FloorFlow: the scene '" + sceneName + "' is not in File > Build Profiles > Scene List, or the name is wrong.", this);
            return;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    // the player can't move or fight on a results screen
    void LockPlayer()
    {
        PlayerHealth hp = PlayerHealth.Instance;
        if (hp == null) return;

        var rb = hp.GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;

        Disable<PlayerController>(hp);
        Disable<PlayerShooting>(hp);
        Disable<PlayerParry>(hp);
        Disable<PlayerFinisher>(hp);
        Disable<PlayerInteract>(hp);
    }

    static void Disable<T>(Component from) where T : Behaviour
    {
        var component = from.GetComponent<T>();
        if (component != null) component.enabled = false;
    }

    // ---------- Grades ----------

    int GradeValue(int score)
    {
        if (score >= scoreForS) return 4;
        if (score >= scoreForA) return 3;
        if (score >= scoreForB) return 2;
        if (score >= scoreForC) return 1;
        return 0;
    }

    static string GradeLetter(int value)
    {
        switch (value)
        {
            case 4: return "S";
            case 3: return "A";
            case 2: return "B";
            case 1: return "C";
            default: return "D";
        }
    }

    static Color GradeColor(int value)
    {
        switch (value)
        {
            case 4: return new Color(1f, 0.85f, 0.2f);
            case 3: return new Color(0.4f, 1f, 0.5f);
            case 2: return new Color(0.4f, 0.9f, 1f);
            case 1: return Color.white;
            default: return new Color(1f, 0.35f, 0.35f);
        }
    }

    // ---------- Screens ----------

    // how many rows the current results screen has, and when it is fully revealed
    int RowCount() { return phase == Phase.FloorResults ? 6 : RunData.Floors.Count + 1; }
    float GradeAppear() { return FirstRow + RowCount() * RowDelay + 0.2f; }
    float RevealTime() { return GradeAppear() + 0.4f; }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;

        GUI.depth = -100;   // draw on top of the other screens

        if (phase == Phase.Playing) DrawPlaying();
        else if (phase == Phase.FloorResults) DrawFloorResults();
        else DrawFinalResults();
    }

    // while playing: a small floor label, and a big title at the start
    void DrawPlaying()
    {
        if (!CardManager.HasChosen && Time.timeScale == 0f) return;   // behind the card pick screen

        float h = Screen.height;

        if (showFloorLabel)
        {
            int small = Mathf.RoundToInt(h * 0.028f);
            Label(new Rect(0, h - small * 2.2f, Screen.width, small * 1.5f),
                  "FLOOR " + floorNumber + " / " + totalFloors, small, new Color(1f, 1f, 1f, 0.55f), TextAnchor.UpperCenter);
        }

        if (elapsed < 2f)
        {
            float alpha = Mathf.Clamp01(2f - elapsed);              // fades out during the second second
            float pop = Mathf.Clamp01(elapsed / 0.2f);
            pop = 1f - (1f - pop) * (1f - pop);
            int size = Mathf.RoundToInt(h * 0.13f * Mathf.Lerp(1.6f, 1f, pop));

            Color c = Neon(elapsed * 1.5f);
            c.a = alpha;
            Label(new Rect(0, h * 0.25f, Screen.width, size * 1.4f), "FLOOR " + floorNumber, size, c, TextAnchor.UpperCenter);
        }
    }

    void DrawFloorResults()
    {
        float w = Screen.width, h = Screen.height;
        float t = Time.unscaledTime - phaseStart;

        Dim();

        int titleSize = Mathf.RoundToInt(h * 0.075f);
        Label(new Rect(0, h * 0.06f, w, titleSize * 1.4f), "FLOOR " + floorNumber + " CLEARED",
              titleSize, Neon(t * 0.8f), TextAnchor.UpperCenter);

        float panelWidth = Mathf.Min(w * 0.7f, h * 1.1f);
        float left = (w - panelWidth) / 2f;
        float y = h * 0.2f;
        float line = h * 0.07f;
        int size = Mathf.RoundToInt(h * 0.042f);

        int total = RunData.CarriedScore + result.FloorScore;

        DrawRow(0, left, panelWidth, y + line * 0, size, t, "KILLS", Count(result.kills, t, 0), Color.white);
        DrawRow(1, left, panelWidth, y + line * 1, size, t, "BEST COMBO",
                result.bestChain + (result.bestChain == 1 ? " KILL" : " KILLS"), Color.white);
        DrawRow(2, left, panelWidth, y + line * 2, size, t, "TIME", FormatTime(result.time), Color.white);
        DrawRow(3, left, panelWidth, y + line * 3, size, t, "TIME BONUS", "+" + Count(result.timeBonus, t, 3), new Color(0.4f, 0.9f, 1f));
        DrawRow(4, left, panelWidth, y + line * 4, size, t, "FLOOR SCORE", Count(result.FloorScore, t, 4), new Color(1f, 0.9f, 0.3f));
        DrawRow(5, left, panelWidth, y + line * 5, size, t, "TOTAL", Count(total, t, 5), Neon(t * 1.2f));

        DrawGrade(result.gradeValue, y + line * 6.1f, t);
        DrawPrompt("PRESS SPACE TO CONTINUE", t);
    }

    void DrawFinalResults()
    {
        float w = Screen.width, h = Screen.height;
        float t = Time.unscaledTime - phaseStart;

        Dim();

        int titleSize = Mathf.RoundToInt(h * 0.085f);
        Label(new Rect(0, h * 0.06f, w, titleSize * 1.4f), "RUN COMPLETE", titleSize, Neon(t * 0.8f), TextAnchor.UpperCenter);

        float panelWidth = Mathf.Min(w * 0.7f, h * 1.1f);
        float left = (w - panelWidth) / 2f;
        float y = h * 0.22f;
        float line = h * 0.08f;
        int size = Mathf.RoundToInt(h * 0.045f);

        int total = 0;
        int gradeSum = 0;
        int count = RunData.Floors.Count;

        for (int i = 0; i < count; i++)
        {
            FloorResult f = RunData.Floors[i];
            total += f.FloorScore;
            gradeSum += f.gradeValue;

            DrawRow(i, left, panelWidth, y + line * i, size, t, "FLOOR " + f.floor,
                    Count(f.FloorScore, t, i) + "   " + GradeLetter(f.gradeValue), Color.white);
        }

        DrawRow(count, left, panelWidth, y + line * count, size, t, "TOTAL SCORE", Count(total, t, count), Neon(t * 1.2f));

        int overall = count > 0 ? Mathf.RoundToInt(gradeSum / (float)count) : 0;
        DrawGrade(overall, y + line * (count + 1.1f), t);
        DrawPrompt("PRESS SPACE TO PLAY AGAIN", t);
    }

    // one line of the results: a label on the left and a value on the right, appearing in turn
    void DrawRow(int index, float left, float width, float y, int size, float t, string label, string value, Color valueColor)
    {
        float appear = FirstRow + index * RowDelay;
        if (t < appear) return;

        float a = Mathf.Clamp01((t - appear) / 0.15f);
        float slide = (1f - a) * 60f;

        Label(new Rect(left - slide, y, width, size * 1.4f), label, size, new Color(1f, 1f, 1f, 0.85f * a), TextAnchor.UpperLeft);

        valueColor.a = a;
        Label(new Rect(left + slide, y, width, size * 1.4f), value, size, valueColor, TextAnchor.UpperRight);
    }

    // the grade letter stamps in big, then settles
    void DrawGrade(int gradeValue, float y, float t)
    {
        float gt = t - GradeAppear();
        if (gt < 0f) return;

        float h = Screen.height;
        float pop = Mathf.Clamp01(gt / 0.25f);
        pop = 1f - (1f - pop) * (1f - pop);

        int size = Mathf.RoundToInt(h * 0.14f * Mathf.Lerp(3f, 1f, pop));
        Color c = GradeColor(gradeValue);
        c.a = pop;

        Label(new Rect(0, y, Screen.width, size * 1.3f), GradeLetter(gradeValue), size, c, TextAnchor.UpperCenter);
    }

    void DrawPrompt(string text, float t)
    {
        if (t < RevealTime()) return;

        float h = Screen.height;
        int size = Mathf.RoundToInt(h * 0.035f);
        float alpha = 0.55f + 0.45f * Mathf.PingPong(Time.unscaledTime * 1.5f, 1f);
        Label(new Rect(0, h * 0.91f, Screen.width, size * 1.4f), text, size, new Color(1f, 1f, 1f, alpha), TextAnchor.UpperCenter);
    }

    void Dim()
    {
        GUI.color = new Color(0f, 0f, 0f, 0.88f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    // a number that counts up from 0 while its row appears
    static string Count(int value, float t, int rowIndex)
    {
        float appear = FirstRow + rowIndex * RowDelay;
        float k = Mathf.Clamp01((t - appear) / 0.45f);
        return Mathf.RoundToInt(Mathf.Lerp(0f, value, k)).ToString("N0");
    }

    static string FormatTime(float seconds)
    {
        int minutes = Mathf.FloorToInt(seconds / 60f);
        float rest = seconds - minutes * 60f;
        return minutes + ":" + rest.ToString("00.0", CultureInfo.InvariantCulture);
    }

    // ---------- Text helpers ----------

    static GUIStyle labelStyle;

    static void Label(Rect rect, string text, int size, Color color, TextAnchor anchor)
    {
        if (labelStyle == null)
            labelStyle = new GUIStyle(GUI.skin.label)
            { fontStyle = FontStyle.BoldAndItalic, wordWrap = false, clipping = TextClipping.Overflow };

        labelStyle.fontSize = size;
        labelStyle.alignment = anchor;

        float o = Mathf.Max(2f, size * 0.06f);
        labelStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f * color.a);
        GUI.Label(new Rect(rect.x + o, rect.y + o, rect.width, rect.height), text, labelStyle);

        labelStyle.normal.textColor = color;
        GUI.Label(rect, text, labelStyle);
    }

    // hot pink -> cyan -> yellow, cycling
    static readonly Color[] NeonPalette =
    {
        new Color(1f, 0.18f, 0.58f),
        new Color(0f, 0.9f, 1f),
        new Color(1f, 0.9f, 0f)
    };

    static Color Neon(float t)
    {
        float k = Mathf.Repeat(t, NeonPalette.Length);
        int i = Mathf.FloorToInt(k);
        return Color.Lerp(NeonPalette[i], NeonPalette[(i + 1) % NeonPalette.Length], k - i);
    }
}