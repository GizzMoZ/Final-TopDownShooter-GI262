using UnityEngine;
using UnityEngine.InputSystem;

// E opens doors and executes stunned enemies. Also shows the prompts and the keys you carry.
// Add this to the Player object (next to PlayerFinisher).
public class PlayerInteract : MonoBehaviour
{
    [SerializeField] float doorReach = 1.8f;       // how close you must be to a doorway
    [SerializeField] float finisherReach = 1.4f;   // how close you must be to a stunned enemy

    Camera cam;
    PlayerFinisher finisher;
    Door doorTarget;
    EnemyHealth enemyTarget;

    void Awake()
    {
        cam = Camera.main;
        finisher = GetComponent<PlayerFinisher>();
    }

    void Update()
    {
        doorTarget = null;
        enemyTarget = null;

        PlayerHealth hp = PlayerHealth.Instance;
        if (hp == null || hp.IsDead) return;
        if (PlayerFinisher.IsLocked) return;   // busy executing

        Vector2 me = transform.position;

        // the nearest stunned enemy within reach
        if (finisher != null)
        {
            float bestEnemy = finisherReach * finisherReach;
            var enemies = EnemyHealth.All;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyHealth e = enemies[i];
                if (e == null || e.IsDead || !e.IsStunned) continue;

                float d = (me - (Vector2)e.transform.position).sqrMagnitude;
                if (d <= bestEnemy)
                {
                    bestEnemy = d;
                    enemyTarget = e;
                }
            }
        }

        // the nearest doorway within reach (measured from the fixed doorway, so a swinging door doesn't matter)
        float bestDoor = doorReach * doorReach;
        var doors = Door.All;
        for (int i = 0; i < doors.Count; i++)
        {
            float d = (me - doors[i].DoorwayCenter).sqrMagnitude;
            if (d <= bestDoor)
            {
                bestDoor = d;
                doorTarget = doors[i];
            }
        }

        var kb = Keyboard.current;
        if (kb != null && kb.eKey.wasPressedThisFrame)
        {
            if (enemyTarget != null) finisher.Begin(enemyTarget);          // an execution comes first
            else if (doorTarget != null) doorTarget.Interact(me);
        }
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;

        PlayerHealth hp = PlayerHealth.Instance;
        if (hp == null || hp.IsDead) return;

        int size = Mathf.RoundToInt(Screen.height * 0.028f);

        // the prompt: above the stunned enemy, or above the doorway
        if (cam != null && !PlayerFinisher.IsLocked)
        {
            if (enemyTarget != null)
                DrawPrompt(enemyTarget.transform.position, "E  Execute", new Color(1f, 0.35f, 0.5f), size);
            else if (doorTarget != null)
                DrawPrompt(doorTarget.DoorwayCenter, doorTarget.PromptText(),
                           doorTarget.CanOpen ? Color.white : new Color(1f, 0.55f, 0.55f), size);
        }

        // the keys you carry, bottom left above the other lines
        string list = string.Join("  ", PlayerKeys.All);
        if (list.Length > 0)
        {
            float lineHeight = Mathf.RoundToInt(Screen.height * 0.03f) * 1.5f;
            float x = Screen.height * 0.03f;
            float y = Screen.height - Screen.height * 0.03f - lineHeight * 4f;

            var keys = new GUIStyle(GUI.skin.label)
            { fontSize = Mathf.RoundToInt(Screen.height * 0.03f), fontStyle = FontStyle.Bold };

            keys.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(x + 2, y + 2, 700, lineHeight), "KEYS: " + list, keys);
            keys.normal.textColor = new Color(1f, 0.85f, 0.2f);
            GUI.Label(new Rect(x, y, 700, lineHeight), "KEYS: " + list, keys);
        }
    }

    void DrawPrompt(Vector2 worldPoint, string text, Color color, int size)
    {
        Vector3 screen = cam.WorldToScreenPoint(worldPoint);

        var prompt = new GUIStyle(GUI.skin.label)
        { alignment = TextAnchor.MiddleCenter, fontSize = size, fontStyle = FontStyle.Bold };
        Rect r = new Rect(screen.x - 250f, Screen.height - screen.y - size * 3f, 500f, size * 1.6f);

        prompt.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, prompt);

        prompt.normal.textColor = color;
        GUI.Label(r, text, prompt);
    }
}