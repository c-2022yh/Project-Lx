using System;

namespace ProjectLx.PlayerRuntime
{
    // Presentation-only filtering. Never changes physical grounding or jump eligibility.
    public struct PlayerAirborneAnimationState
    {
        private float airborneTime;
        private float descendingTime;

        public bool IsGrounded { get; private set; }
        public bool IsFalling { get; private set; }
        public float VerticalVelocity { get; private set; }

        public void Reset(bool grounded = true)
        {
            airborneTime = 0f;
            descendingTime = 0f;
            IsGrounded = grounded;
            IsFalling = false;
            VerticalVelocity = 0f;
        }

        public void Step(bool grounded, float verticalVelocity, float deltaTime,
            float minimumAirTime, float minimumFallSpeed, float fallConfirmationTime)
        {
            if (grounded)
            {
                Reset();
                return;
            }

            float elapsed = Math.Max(0f, deltaTime);
            airborneTime += elapsed;
            bool rising = verticalVelocity > 0.5f;
            bool descending = verticalVelocity <= -Math.Max(0.01f, minimumFallSpeed);
            descendingTime = descending ? descendingTime + elapsed : 0f;

            bool airborneConfirmed = airborneTime >= Math.Max(0f, minimumAirTime);
            IsGrounded = !rising && !airborneConfirmed;
            IsFalling = airborneConfirmed && descending
                && descendingTime >= Math.Max(0f, fallConfirmationTime);
            VerticalVelocity = IsGrounded ? 0f
                : verticalVelocity > 0f ? verticalVelocity
                : IsFalling ? verticalVelocity : 0f;
        }
    }
}
