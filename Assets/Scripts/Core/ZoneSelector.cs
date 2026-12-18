using System.Collections.Generic;

namespace HouseFlippin.Core
{
    public readonly struct ZoneCandidate
    {
        public readonly int Id;
        public readonly int Priority;

        public ZoneCandidate(int id, int priority)
        {
            Id = id;
            Priority = priority;
        }
    }

    /// <summary>
    /// Picks which camera zone (room) the player is in, given every zone that
    /// contains them this frame.
    /// - The highest priority zone wins (a room beats the whole house).
    /// - The current zone is kept while it still contains the player and nothing
    ///   higher priority does, so overlapping rooms don't flicker in doorways.
    /// - After leaving every zone, the old zone is kept for a short grace period
    ///   so stepping through a wall gap doesn't cut away and back.
    /// </summary>
    public sealed class ZoneSelector
    {
        public const int None = -1;

        public float ExitGraceSeconds { get; set; } = 0.25f;
        public int CurrentId { get; private set; } = None;

        private float _outsideSeconds;

        public int Update(IReadOnlyList<ZoneCandidate> containing, float deltaSeconds)
        {
            int count = containing?.Count ?? 0;
            if (count == 0)
            {
                if (CurrentId == None) return None;
                _outsideSeconds += deltaSeconds;
                if (_outsideSeconds >= ExitGraceSeconds) CurrentId = None;
                return CurrentId;
            }

            _outsideSeconds = 0f;
            int bestId = None;
            int bestPriority = int.MinValue;
            bool currentInside = false;
            int currentPriority = int.MinValue;

            for (int i = 0; i < count; i++)
            {
                var zone = containing[i];
                if (zone.Id == CurrentId)
                {
                    currentInside = true;
                    currentPriority = zone.Priority;
                }
                if (zone.Priority > bestPriority)
                {
                    bestPriority = zone.Priority;
                    bestId = zone.Id;
                }
            }

            if (currentInside && currentPriority >= bestPriority) return CurrentId;
            CurrentId = bestId;
            return CurrentId;
        }

        public void Reset()
        {
            CurrentId = None;
            _outsideSeconds = 0f;
        }
    }
}
