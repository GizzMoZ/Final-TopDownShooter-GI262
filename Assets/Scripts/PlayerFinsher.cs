using System.Collections;
using UnityEngine;

public class PlayerFinisher : MonoBehaviour
{
    public static bool IsLocked { get; private set; }

    [SerializeField] float strikeDelay = 0.12f;   // time until the hit lands
    [SerializeField] float lockTime = 0.35f;      // total time the player is locked
    [SerializeField] float hitStopTime = 0.06f;   // the short freeze when the hit lands

    PlayerController controller;
    Rigidbody2D rb;
    bool hitStopping;

    static Sprite ringSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { IsLocked = false; }

    void Awake()
    {
        controller = GetComponent<PlayerController>();
        rb = GetComponent<Rigidbody2D>();
        IsLocked = false;
    }

    void OnDisable()
    {
        // never leave the game frozen
        if (hitStopping)
        {
            Time.timeScale = 1f;
            hitStopping = false;
        }
    }

    void OnDestroy()
    {
        IsLocked = false;
    }

    public bool Begin(EnemyHealth target)
    {
        if (IsLocked || target == null || target.IsDead) return false;

        PlayerHealth hp = PlayerHealth.Instance;
        if (hp == null || hp.IsDead) return false;

        StartCoroutine(Execute(target));
        return true;
    }

    IEnumerator Execute(EnemyHealth target)
    {
        IsLocked = true;
        if (controller != null) controller.enabled = false;
        rb.linearVelocity = Vector2.zero;

        // face the enemy
        Vector2 to = (Vector2)target.transform.position - rb.position;
        if (to.sqrMagnitude > 0.0001f)
            rb.rotation = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg - 90f;

        // the combo timer doesn't run out during the execution
        ScoreManager.PauseCombo(lockTime + 0.3f);

        yield return new WaitForSeconds(strikeDelay);

        // the hit lands
        if (target != null && !target.IsDead)
        {
            Vector2 hitPos = target.transform.position;
            target.Execute();
            SpawnImpact(hitPos);

            hitStopping = true;
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(hitStopTime);
            Time.timeScale = 1f;
            hitStopping = false;
        }

        yield return new WaitForSeconds(Mathf.Max(0f, lockTime - strikeDelay));

        // control comes back (unless you died in the meantime)
        PlayerHealth hp = PlayerHealth.Instance;
        if (controller != null && hp != null && !hp.IsDead) controller.enabled = true;
        IsLocked = false;
    }

    // a ring that bursts out where the enemy died
    void SpawnImpact(Vector2 position)
    {
        var go = new GameObject("FinisherImpact");
        go.transform.position = position;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = RingSprite();
        sr.sortingOrder = 60;

        Destroy(go, 0.5f);
        StartCoroutine(ImpactRoutine(sr));
    }

    IEnumerator ImpactRoutine(SpriteRenderer sr)
    {
        float t = 0f;
        while (t < 1f && sr != null)
        {
            t += Time.unscaledDeltaTime / 0.25f;
            float c = Mathf.Clamp01(t);

            sr.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 2.4f, c);
            sr.color = new Color(1f, Mathf.Lerp(1f, 0.15f, c), Mathf.Lerp(1f, 0.15f, c), 1f - c);
            yield return null;
        }
    }

    static Sprite RingSprite()
    {
        if (ringSprite != null) return ringSprite;

        const int size = 128;
        var tex = new Texture2D(size, size);
        float r = size / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - Mathf.Abs(dist - (r - 6f)) / 5f);   // a thick ring
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();

        ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return ringSprite;
    }
}