using System;

namespace HouseFlippin.Core
{
    /// <summary>
    /// Decides which camera yaw "forward" on the stick is relative to.
    ///
    /// With fixed room cameras, the camera can cut to a very different angle as
    /// the player walks through a doorway. If movement followed the new camera
    /// straight away, holding "up" would suddenly point somewhere else and the
    /// player could bounce back through the door. So after a cut we keep the old
    /// direction until the stick is released or pushed a different way.
    /// </summary>
    public sealed class MovementFrame
    {
        /// <summary>A camera turn bigger than this in one frame counts as a cut.</summary>
        public float CutThresholdDegrees { get; set; } = 30f;
        /// <summary>Turning the stick more than this from where it was at the cut ends the hold.</summary>
        public float ReleaseAngleDegrees { get; set; } = 45f;
        public float DeadZone { get; set; } = 0.1f;

        public bool IsHolding { get; private set; }
        public float ReferenceYaw { get; private set; }

        private bool _initialized;
        private float _lastCameraYaw;
        private float _heldInputX;
        private float _heldInputY;

        /// <summary>Returns the yaw, in degrees, to treat as "forward" this frame.</summary>
        public float Update(float cameraYaw, float inputX, float inputY)
        {
            if (!_initialized)
            {
                _initialized = true;
                _lastCameraYaw = cameraYaw;
                ReferenceYaw = cameraYaw;
            }

            float cameraTurn = Math.Abs(DeltaAngle(_lastCameraYaw, cameraYaw));
            _lastCameraYaw = cameraYaw;

            bool hasInput = inputX * inputX + inputY * inputY > DeadZone * DeadZone;
            if (!hasInput)
            {
                IsHolding = false;
                ReferenceYaw = cameraYaw;
                return ReferenceYaw;
            }

            if (IsHolding)
            {
                if (InputAngle(_heldInputX, _heldInputY, inputX, inputY) > ReleaseAngleDegrees)
                {
                    IsHolding = false;
                    ReferenceYaw = cameraYaw;
                }
                return ReferenceYaw;
            }

            if (cameraTurn > CutThresholdDegrees)
            {
                // Keep last frame's reference; remember the stick direction we're holding.
                IsHolding = true;
                _heldInputX = inputX;
                _heldInputY = inputY;
                return ReferenceYaw;
            }

            ReferenceYaw = cameraYaw;
            return ReferenceYaw;
        }

        /// <summary>Shortest signed difference between two angles, in degrees (-180..180].</summary>
        public static float DeltaAngle(float from, float to)
        {
            float delta = (to - from) % 360f;
            if (delta > 180f) delta -= 360f;
            if (delta <= -180f) delta += 360f;
            return delta;
        }

        private static float InputAngle(float ax, float ay, float bx, float by)
        {
            double a = Math.Atan2(ax, ay) * 180.0 / Math.PI;
            double b = Math.Atan2(bx, by) * 180.0 / Math.PI;
            return Math.Abs(DeltaAngle((float)a, (float)b));
        }
    }
}
