using UnityEngine;

// Remembers weapon last floor
public static class LoadoutData
{
    public static bool HasSaved;
    public static WeaponData melee;
    public static WeaponData ranged;
    public static int rangedAmmo;
    public static bool holdingMelee;

    public static void Clear()
    {
        HasSaved = false;
        melee = null;
        ranged = null;
        rangedAmmo = 0;
        holdingMelee = false;
    }

    // a fresh Play session starts with no saved weapons
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() { Clear(); }
}