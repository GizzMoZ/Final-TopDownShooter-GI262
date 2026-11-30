using System.Collections.Generic;
using UnityEngine;

// What one cleared floor scored
public struct FloorResult
{
    public int floor;
    public int kills;
    public int bestChain;     // the longest chain of kills
    public float time;        // seconds
    public int killScore;     // points from kills
    public int timeBonus;     // points for finishing under the par time
    public int gradeValue;    // 0 = D, 1 = C, 2 = B, 3 = A, 4 = S

    public int FloorScore => killScore + timeBonus;
}

// Remembers the whole run while scenes change.
public static class RunData
{
    public static readonly List<FloorResult> Floors = new List<FloorResult>();

    // points from all the floors cleared so far
    public static int CarriedScore
    {
        get
        {
            int total = 0;
            for (int i = 0; i < Floors.Count; i++) total += Floors[i].FloorScore;
            return total;
        }
    }

    public static void Add(FloorResult result)
    {
        TrimTo(result.floor - 1);   // a floor played again replaces its old result
        Floors.Add(result);
    }

    // forget this floor and every floor after it (used when a floor starts or restarts)
    public static void TrimTo(int lastFloorToKeep)
    {
        Floors.RemoveAll(f => f.floor > lastFloorToKeep);
    }

    public static void Reset()
    {
        Floors.Clear();
    }

    // a fresh Play session starts a fresh run
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        Floors.Clear();
    }
}