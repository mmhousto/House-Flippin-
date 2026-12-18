using HouseFlippin.Core;
using UnityEngine;

/// <summary>
/// One level, set up in the scene: its name, goal, time limit and camera.
/// The GameManager plays these in the order of its Levels list.
///
/// A level is complete when <see cref="flipsRequired"/> different objects whose
/// Flippable house number is in <see cref="goalHouseNumbers"/> have been flipped.
/// Flips made earlier in the game count too. Set flipsRequired to 0 for the finale.
/// </summary>
public class LevelStage : MonoBehaviour
{
    public string displayName = "New Level";
    [TextArea] public string objective = "Flip the house!";

    [Tooltip("Still-shot camera used when the player isn't inside a CameraZone.")]
    public GameObject levelCamera;

    [Tooltip("Optional. Where the player respawns after falling off the world. If empty, where they were when the level started.")]
    public Transform spawnPoint;

    [Tooltip("Flippable house numbers that count towards this level's goal.")]
    public int[] goalHouseNumbers = { 0 };

    [Tooltip("How many different goal objects must be flipped. 0 = finale (no goal, no timer).")]
    [Min(0)] public int flipsRequired = 1;

    [Tooltip("Seconds to finish the level. 0 = no time limit.")]
    [Min(0f)] public float timeLimitSeconds = 90f;

    public LevelDefinition ToDefinition()
    {
        return new LevelDefinition(displayName, objective, goalHouseNumbers, flipsRequired, timeLimitSeconds);
    }

    /// <summary>Copies a definition's values into this component (used by the scene setup tool).</summary>
    public void CopyFrom(LevelDefinition definition)
    {
        displayName = definition.Name;
        objective = definition.Objective;
        goalHouseNumbers = (int[])definition.GoalHouseNumbers.Clone();
        flipsRequired = definition.FlipsRequired;
        timeLimitSeconds = definition.TimeLimitSeconds;
    }

    private void OnDrawGizmos()
    {
        if (spawnPoint == null) return;
        Gizmos.color = new Color(1f, 0.85f, 0.2f);
        Gizmos.DrawWireSphere(spawnPoint.position, 0.3f);
        Gizmos.DrawLine(spawnPoint.position, spawnPoint.position + spawnPoint.forward * 0.8f);
    }
}
