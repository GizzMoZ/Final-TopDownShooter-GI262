using UnityEngine;

// The exit of a floor. It lights up once every enemy is dead, and walking into it ends the floor.
// Needs a Collider2D (a BoxCollider2D works). It is turned into a trigger for you.
[RequireComponent(typeof(Collider2D))]
public class FloorExit : MonoBehaviour
{
    [SerializeField] Color closedColor = new Color(0.4f, 0.4f, 0.4f, 0.25f);
    [SerializeField] Color openColor = new Color(0.3f, 1f, 0.5f, 0.85f);
    [SerializeField] bool showArrow = true;      // an arrow near the player pointing to the exit once the floor is cleared
    [SerializeField] int sortingOrder = 1;

    Collider2D col;
    SpriteRenderer marker;
    Camera cam;

    static Sprite squareSprite;
    static Texture2D arrowTexture;

    void Awake()
    {
        col = GetComponent<Collider2D>();
        col.isTrigger = true;
        cam = Camera.main;

        // use your own sprite if the object has one, otherwise draw a rectangle the size of the trigger
        marker = GetComponent<SpriteRenderer>();
        if (marker == null) marker = BuildMarker();
    }

    SpriteRenderer BuildMarker()
    {
        var go = new GameObject("ExitMarker");
        go.transform.SetParent(transform, false);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = SquareSprite();
        sr.sortingOrder = sortingOrder;

        Vector2 size;
        Vector3 center;
        var box = col as BoxCollider2D;
        if (box != null)
        {
            size = new Vector2(box.size.x * Mathf.Abs(transform.lossyScale.x), box.size.y * Mathf.Abs(transform.lossyScale.y));
            center = transform.TransformPoint(box.offset);
        }
        else
        {
            size = col.bounds.size;
            center = col.bounds.center;
        }

        go.transform.position = center;
        go.transform.localScale = new Vector3(
            size.x / Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.x)),
            size.y / Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y)),
            1f);

        return sr;
    }

    void Update()
    {
        if (LevelClear.IsCleared)
        {
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f);
            Color c = openColor;
            c.a *= pulse;
            marker.color = c;
        }
        else
        {
            marker.color = closedColor;
        }
    }

    // standing in the exit when the last enemy dies counts too, so this is Stay and not Enter
    void OnTriggerStay2D(Collider2D other)
    {
        if (!LevelClear.IsCleared) return;
        if (other.GetComponent<PlayerHealth>() == null) return;

        if (FloorFlow.Instance != null) FloorFlow.Instance.CompleteFloor();
    }

    // an arrow beside the player that points toward the exit
    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;

        if (!showArrow || !LevelClear.IsCleared) return;
        if (FloorFlow.Instance == null || !FloorFlow.Instance.IsPlaying) return;

        PlayerHealth hp = PlayerHealth.Instance;
        if (hp == null || hp.IsDead) return;

        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        Vector2 toExit = (Vector2)transform.position - (Vector2)hp.transform.position;
        float dist = toExit.magnitude;
        if (dist < 3f) return;   // close enough to see it

        Vector2 dir = toExit / dist;
        Vector3 player = cam.WorldToScreenPoint(hp.transform.position);

        float radius = Screen.height * (0.14f + 0.01f * Mathf.Sin(Time.unscaledTime * 6f));
        Vector2 center = new Vector2(player.x + dir.x * radius, Screen.height - player.y - dir.y * radius);
        float size = Screen.height * 0.05f;

        Matrix4x4 old = GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(-dir.y, dir.x) * Mathf.Rad2Deg, center);
        GUI.color = new Color(openColor.r, openColor.g, openColor.b, 0.95f);
        GUI.DrawTexture(new Rect(center.x - size / 2f, center.y - size / 2f, size, size), ArrowTexture());
        GUI.color = Color.white;
        GUI.matrix = old;
    }

    static Sprite SquareSprite()
    {
        if (squareSprite != null) return squareSprite;

        var tex = new Texture2D(4, 4);
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
                tex.SetPixel(x, y, Color.white);
        tex.Apply();

        squareSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        return squareSprite;
    }

    // a triangle pointing right
    static Texture2D ArrowTexture()
    {
        if (arrowTexture != null) return arrowTexture;

        const int s = 32;
        var tex = new Texture2D(s, s);
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = x / (s - 1f);
                float half = Mathf.Lerp(13f, 0f, u);
                bool inside = Mathf.Abs(y - (s - 1) / 2f) <= half;
                tex.SetPixel(x, y, inside ? Color.white : Color.clear);
            }
        tex.Apply();

        arrowTexture = tex;
        return arrowTexture;
    }
}