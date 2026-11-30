using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance { get; private set; }

    [Header("Combo")]
    [SerializeField] float comboWindow = 3f;    
    [SerializeField] float multiplierStep = 0.5f;  
    [SerializeField] float maxMultiplier = 5f;

    [Header("Style bonuses (points added before the multiplier)")]
    [SerializeField] int meleeBonus = 50;
    [SerializeField] int thrownBonus = 100;
    [SerializeField] int reflectedBonus = 150;
    [SerializeField] int pierceBonus = 100;
    [SerializeField] int finisherBonus = 200;
    [SerializeField] int ambushBonus = 50;          // the enemy had not noticed you

    [Header("Screen")]
    [SerializeField] bool showHud = true;

    public int Score { get; private set; }
    public int Chain { get; private set; }     
    public int BestChain { get; private set; }
    public float Multiplier => Chain <= 0 ? 1f : Mathf.Min(maxMultiplier, 1f + multiplierStep * (Chain - 1));

    class Award { public string text; public Color color; public float born; }
    class Popup { public string text; public Vector2 world; public Color color; public float born; }

    readonly List<Award> awards = new List<Award>();
    readonly List<Popup> popups = new List<Popup>();

    float comboTimer;
    float pauseUntil;
    float displayScore;   // the number on screen, counting up toward Score
    float scorePop;       // animation timers (seconds left)
    float multPop;
    float endFlash;
    float lastMultiplier = 1f;
    Camera cam;

    const float ScorePopTime = 0.35f;
    const float MultPopTime = 0.3f;
    const float EndFlashTime = 0.6f;

    // ---------- Hooks other scripts can call ----------

    // the chain is lost (for example the King's crown breaks)
    public static void BreakCombo()
    {
        if (Instance != null) Instance.EndChain();
    }

    // the chain timer is filled up again (for example after a parry)
    public static void RefillCombo()
    {
        if (Instance != null && Instance.Chain > 0) Instance.comboTimer = Instance.comboWindow;
    }

    // the chain timer stops for a moment (during a finisher)
    public static void PauseCombo(float seconds)
    {
        if (Instance != null) Instance.pauseUntil = Mathf.Max(Instance.pauseUntil, Time.time + seconds);
    }

    // ---------- Setup ----------

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        cam = Camera.main;
        displayScore = RunData.CarriedScore;   // later floors start from the score you carried in
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void OnEnable() { EnemyHealth.KilledWithInfo += OnKill; }
    void OnDisable() { EnemyHealth.KilledWithInfo -= OnKill; }

    // ---------- Scoring ----------

    void OnKill(KillInfo k)
    {
        // continue the chain, or start a new one
        Chain = Chain > 0 ? Chain + 1 : 1;
        BestChain = Mathf.Max(BestChain, Chain);
        comboTimer = comboWindow;

        // style bonuses
        int bonus = 0;
        string label = "";
        switch (k.style)
        {
            case KillStyle.Melee: bonus += meleeBonus; label = "MELEE"; break;
            case KillStyle.Thrown: bonus += thrownBonus; label = "THROWN"; break;
            case KillStyle.Reflected: bonus += reflectedBonus; label = "REFLECTED"; break;
            case KillStyle.PierceExtra: bonus += pierceBonus; label = "PIERCE"; break;
            case KillStyle.Finisher: bonus += finisherBonus; label = "FINISHER"; break;
        }
        if (k.unaware)
        {
            bonus += ambushBonus;
            label = label.Length > 0 ? label + " + AMBUSH" : "AMBUSH";
        }

        // the multiplier for this kill's place in the chain
        float mult = Multiplier;
        lastMultiplier = mult;

        int points = Mathf.RoundToInt((k.baseScore + bonus) * mult);
        Score += points;

        // screen feedback
        scorePop = ScorePopTime;
        multPop = MultPopTime;

        float now = Time.unscaledTime;
        Color color = StyleColor(k.style);

        string text = "+" + points
                    + (label.Length > 0 ? "  " + label : "")
                    + (mult > 1f ? "  ×" + F(mult) : "");
        awards.Insert(0, new Award { text = text, color = color, born = now });
        if (awards.Count > 4) awards.RemoveRange(4, awards.Count - 4);

        popups.Add(new Popup { text = "+" + points, world = k.position, color = color, born = now });
    }

    void EndChain()
    {
        if (Chain <= 0) return;

        Chain = 0;
        comboTimer = 0f;
        endFlash = EndFlashTime;
    }

    void Update()
    {
        // the chain's timer (it stops during a finisher)
        if (Chain > 0 && Time.time >= pauseUntil)
        {
            comboTimer -= Time.deltaTime;
            if (comboTimer <= 0f) EndChain();
        }

        // animations run in real time so a hit-pause doesn't freeze them
        float dt = Time.unscaledDeltaTime;
        float target = RunData.CarriedScore + Score;   // the run total: floors cleared so far plus this floor
        displayScore = Mathf.MoveTowards(displayScore, target, Mathf.Max(40f, Mathf.Abs(target - displayScore) * 5f) * dt);
        scorePop = Mathf.Max(0f, scorePop - dt);
        multPop = Mathf.Max(0f, multPop - dt);
        endFlash = Mathf.Max(0f, endFlash - dt);

        float now = Time.unscaledTime;
        for (int i = popups.Count - 1; i >= 0; i--) if (now - popups[i].born > 1f) popups.RemoveAt(i);
        for (int i = awards.Count - 1; i >= 0; i--) if (now - awards[i].born > 3.2f) awards.RemoveAt(i);
    }

    // ---------- Screen ----------

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;

        if (!showHud) return;
        if (!CardManager.HasChosen && Time.timeScale == 0f) return;   // behind the card pick screen

        DrawScore();
        DrawMultiplier();
        DrawPopups();
    }

    // top right: the score, counting up, and the feed of recent awards
    void DrawScore()
    {
        float h = Screen.height;
        float now = Time.unscaledTime;

        int size = Mathf.RoundToInt(h * 0.07f);
        float pop = Mathf.Clamp01(scorePop / ScorePopTime);
        pop *= pop;                                              // big right after points, settles fast
        int popSize = Mathf.RoundToInt(size * (1f + 0.3f * pop));

        // white when calm, neon right after points
        Color color = Color.Lerp(Color.white, Neon(now * 0.8f), 0.3f + 0.7f * pop);

        float right = Screen.width - h * 0.03f;
        float width = 800f;
        float top = h * 0.02f;

        Label(new Rect(right - width, top, width, size * 1.4f),
              Mathf.RoundToInt(displayScore).ToString("N0") + " PTS", popSize, color, TextAnchor.UpperRight);

        // recent awards under the score, newest first
        int line = Mathf.RoundToInt(h * 0.032f);
        float y = top + size * 1.5f;
        for (int i = 0; i < awards.Count; i++)
        {
            Award a = awards[i];
            float age = now - a.born;

            float alpha = Mathf.Clamp01(1f - (age - 2.2f));      // fades in the last second
            float slide = Mathf.Lerp(60f, 0f, 1f - Mathf.Pow(1f - Mathf.Clamp01(age / 0.15f), 2f));

            Color c = a.color;
            c.a = alpha;
            Label(new Rect(right - width + slide, y, width, line * 1.4f), a.text, line, c, TextAnchor.UpperRight);
            y += line * 1.25f;
        }
    }

    // top left: the multiplier and the timer bar
    void DrawMultiplier()
    {
        bool live = Chain > 0;
        if (!live && endFlash <= 0f) return;

        float h = Screen.height;
        float mult = live ? Multiplier : lastMultiplier;
        float alpha = live ? 1f : endFlash / EndFlashTime;       // fades out when the chain ends

        float pop = Mathf.Clamp01(multPop / MultPopTime);
        pop *= pop;
        int size = Mathf.RoundToInt(h * 0.1f * (1f + 0.35f * pop));

        Color color = MultiplierColor(mult);
        color.a = alpha;

        float x = h * 0.03f;
        float y = h * 0.02f;
        float shake = live ? 0f : Mathf.Sin(Time.unscaledTime * 80f) * 4f * alpha;   // it shakes as it is lost

        Label(new Rect(x + shake, y, 600f, size * 1.3f), "×" + F(mult), size, color, TextAnchor.UpperLeft);

        // the timer bar
        Rect bar = new Rect(x, y + size * 1.25f, h * 0.3f, Mathf.Max(6f, h * 0.014f));
        float fill = live ? Mathf.Clamp01(comboTimer / comboWindow) : 0f;

        GUI.color = new Color(0f, 0f, 0f, 0.6f * alpha);
        GUI.DrawTexture(new Rect(bar.x - 2f, bar.y - 2f, bar.width + 4f, bar.height + 4f), Texture2D.whiteTexture);
        GUI.color = new Color(color.r, color.g, color.b, alpha);
        GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * fill, bar.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        // how long the chain is
        if (live)
        {
            int small = Mathf.RoundToInt(h * 0.03f);
            Label(new Rect(x, bar.yMax + 6f, 600f, small * 1.4f),
                  Chain + (Chain == 1 ? " KILL" : " KILLS"), small, new Color(1f, 1f, 1f, 0.9f), TextAnchor.UpperLeft);
        }
    }

    // "+300" floating up from where each kill happened
    void DrawPopups()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        float now = Time.unscaledTime;
        int size = Mathf.RoundToInt(Screen.height * 0.04f);

        for (int i = 0; i < popups.Count; i++)
        {
            Popup p = popups[i];
            float age = Mathf.Clamp01(now - p.born);

            Vector3 screen = cam.WorldToScreenPoint(p.world);
            float y = Screen.height - screen.y - age * Screen.height * 0.08f;

            Color c = p.color;
            c.a = 1f - age * age;
            Label(new Rect(screen.x - 150f, y, 300f, size * 1.4f), p.text, size, c, TextAnchor.UpperCenter);
        }
    }

    // ---------- Helpers ----------

    // text with a dark shadow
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

    Color MultiplierColor(float mult)
    {
        if (mult >= maxMultiplier) return Neon(Time.unscaledTime * 3f);   // maxed out: flashing
        if (mult >= 4f) return new Color(1f, 0.2f, 0.6f);
        if (mult >= 3f) return new Color(1f, 0.55f, 0.1f);
        if (mult >= 2f) return new Color(1f, 0.9f, 0.2f);
        return Color.white;
    }

    static Color StyleColor(KillStyle style)
    {
        switch (style)
        {
            case KillStyle.Finisher: return new Color(1f, 0.25f, 0.5f);
            case KillStyle.Reflected: return new Color(0.4f, 0.9f, 1f);
            case KillStyle.Melee:
            case KillStyle.Thrown:
            case KillStyle.PierceExtra: return new Color(1f, 0.9f, 0.3f);
            default: return Color.white;
        }
    }

    static string F(float v)
    {
        return v.ToString("0.#", CultureInfo.InvariantCulture);
    }
}