using HouseFlippin.Core;
using UnityEngine;

/// <summary>
/// Puts a run's <see cref="Twist"/>s into effect: gravity, the player's speed and jump, flip force and bouncy
/// buildings. Gravity is global and outlives the scene, so <see cref="ResetAll"/> runs every time the game
/// scene starts and when it's left.
/// </summary>
public static class RunTwists
{
    private static Vector3? defaultGravity;
    private static PhysicsMaterial bouncy;

    public static Twist Active { get; private set; }

    /// <summary>Back to normal rules.</summary>
    public static void ResetAll()
    {
        if (defaultGravity == null) defaultGravity = Physics.gravity;
        Physics.gravity = defaultGravity.Value;
        CanFlip.ForceScale = CanFlip.SpeedScale = CanFlip.JumpScale = 1f;
        Active = Twist.None;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        if (defaultGravity != null) Physics.gravity = defaultGravity.Value;
        defaultGravity = null;
        Active = Twist.None;
        CanFlip.ForceScale = CanFlip.SpeedScale = CanFlip.JumpScale = 1f;
    }

    /// <summary>Applies the twists to the world and the player. Call once, at the start of the run.</summary>
    public static void Apply(Twist twists, Transform player)
    {
        ResetAll();
        Active = twists;
        var controller = player != null ? player.GetComponent<StarterAssets.ThirdPersonController>() : null;

        if ((twists & Twist.LowGravity) != 0)
        {
            Physics.gravity = defaultGravity.Value * Twists.LowGravityScale;
            CanFlip.JumpScale = 1.8f;
            if (controller != null)
            {
                controller.Gravity *= Twists.LowGravityScale;
                controller.JumpHeight *= CanFlip.JumpScale;
            }
        }
        if ((twists & Twist.Speedy) != 0)
        {
            CanFlip.SpeedScale = Twists.SpeedyScale;
            if (controller != null)
            {
                controller.MoveSpeed *= Twists.SpeedyScale;
                controller.SprintSpeed *= Twists.SpeedyScale;
            }
        }
        if ((twists & Twist.MegaFlips) != 0) CanFlip.ForceScale = Twists.MegaFlipScale;
    }

    /// <summary>Bouncy twist: called as something is launched.</summary>
    public static void OnLaunched(Flippable flippable)
    {
        if ((Active & Twist.Bouncy) == 0 || flippable == null) return;
        if (bouncy == null)
        {
            bouncy = new PhysicsMaterial("Bouncy Twist")
            {
                bounciness = Twists.Bounciness,
                bounceCombine = PhysicsMaterialCombine.Maximum,
                dynamicFriction = 0.3f,
                staticFriction = 0.3f,
            };
        }
        foreach (var c in flippable.GetComponentsInChildren<Collider>())
            if (!c.isTrigger) c.sharedMaterial = bouncy;
    }
}
