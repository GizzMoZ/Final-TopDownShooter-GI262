using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum EnemyType { Normal, MeleeOnly, RangedOnly }

public class EnemyHealth : MonoBehaviour, IDamageable
{
    // Raised once whenever an enemy dies (no details). Used by the Ace timer and the floor-clear check.
    public static event System.Action Killed;

    // Raised once whenever an enemy dies, with details. Used by the score.
    public static event System.Action<KillInfo> KilledWithInfo;

    // How many enemies are still alive in the scene
    public static int Alive { get; private set; }

    static readonly List<EnemyHealth> all = new List<EnemyHealth>();
    public static IReadOnlyList<EnemyHealth> All => all;   // every enemy that is still alive

    [SerializeField] EnemyType type = EnemyType.Normal;
    [SerializeField] int health = 1;

    [Header("Score")]
    [SerializeField] int scoreValue = 100;      // base points for killing this enemy

    [Header("Drop on death")]
    [SerializeField] WeaponData dropWeapon;     // only used if the enemy carries no weapon (EnemyWeapon)
    [SerializeField] int dropAmmo = 6;
    [SerializeField] WeaponPickup pickupPrefab; // REQUIRED for drops: drag your WeaponPickup prefab here

    public bool IsDead { get; private set; }
    public bool IsStunned { get; private set; }

    SpriteRenderer sr;
    Collider2D col;
    Rigidbody2D rb;
    Color baseColor;
    Coroutine flashRoutine;
    Coroutine stunRoutine;

    // Feedback tints. They multiply the sprite, so white = the sprite's normal look.
    static readonly Color StunColor = new Color(1f, 0.92f, 0.2f);         // yellow
    static readonly Color ImmuneFlashColor = new Color(0.4f, 0.4f, 0.4f); // dark flash when a hit doesn't work
    static readonly Color DeadColor = new Color(0.35f, 0.1f, 0.1f);       // dark red

    // a fresh Play session starts with no enemies counted
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Alive = 0;
        all.Clear();
    }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        rb = GetComponent<Rigidbody2D>();

        baseColor = sr.color;   // whatever you set on the Sprite Renderer
        Alive++;
        all.Add(this);
    }

    void OnDestroy()
    {
        all.Remove(this);

        // an enemy that is removed while still alive (scene reload, Destroy) no longer counts
        if (!IsDead) Alive = Mathf.Max(0, Alive - 1);
    }

    public void TakeDamage(int amount, DamageType damageType, KillStyle style = KillStyle.Gun)
    {
        if (IsDead) return;

        bool immune =
            (type == EnemyType.MeleeOnly && damageType == DamageType.Ranged) ||
            (type == EnemyType.RangedOnly && damageType == DamageType.Melee);

        if (immune)
        {
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(Flash());
            return;
        }

        health -= amount;
        if (health <= 0) Die(style);
    }

    // A finisher: kills this enemy whatever its type (the player executes a stunned enemy)
    public void Execute()
    {
        if (IsDead) return;
        Die(KillStyle.Finisher);
    }

    public void Stun(float duration)
    {
        if (IsDead) return;

        if (stunRoutine != null) StopCoroutine(stunRoutine);
        stunRoutine = StartCoroutine(StunRoutine(duration));
    }

    IEnumerator StunRoutine(float duration)
    {
        IsStunned = true;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        sr.color = StunColor;

        yield return new WaitForSeconds(duration);

        IsStunned = false;
        if (!IsDead) sr.color = baseColor;
    }

    IEnumerator Flash()
    {
        sr.color = ImmuneFlashColor;
        yield return new WaitForSeconds(0.08f);
        if (!IsDead) sr.color = IsStunned ? StunColor : baseColor;
    }

    void Die(KillStyle style)
    {
        // was it unaware of the player? (an enemy that is not chasing has not noticed you)
        var ai = GetComponent<EnemyAI>();
        bool unaware = ai != null && !ai.IsChasing;

        IsDead = true;
        IsStunned = false;
        Alive = Mathf.Max(0, Alive - 1);
        all.Remove(this);
        StopAllCoroutines();

        col.enabled = false;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
        }

        if (ai != null) ai.enabled = false;

        // Drop the weapon it is carrying with the ammo it has left.
        // No weapon on the enemy? Fall back to the Drop Weapon fields above.
        WeaponData dropW = dropWeapon;
        int dropA = dropAmmo;

        var gun = GetComponent<EnemyWeapon>();
        if (gun != null)
        {
            if (gun.Weapon != null)
            {
                dropW = gun.Weapon;
                dropA = gun.Ammo;
            }
            gun.Hide();
        }

        if (dropW != null && pickupPrefab == null)
            Debug.LogWarning(name + " had a weapon to drop but Pickup Prefab is not set on its Enemy Health.", this);

        if (dropW != null && pickupPrefab != null)
        {
            var p = Instantiate(pickupPrefab, transform.position, Quaternion.identity);
            p.Setup(dropW, dropA);
            p.Launch(Vector2.zero);
        }

        sr.color = DeadColor;
        sr.sortingOrder -= 1;

        // tell the score first, then everyone who only needs to know it died
        KilledWithInfo?.Invoke(new KillInfo
        {
            baseScore = scoreValue,
            style = style,
            unaware = unaware,
            position = transform.position
        });
        Killed?.Invoke();
    }
}