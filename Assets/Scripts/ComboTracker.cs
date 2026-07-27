using UnityEngine;

namespace ParryRivals
{
    public sealed class ComboTracker
    {
        public bool IsActive { get; private set; }
        public int Current { get; private set; }
        public int Best { get; private set; }
        public float Remaining { get; private set; }

        public void Begin(float window)
        {
            IsActive = true;
            Current = 0;
            Remaining = Mathf.Max(0f, window);
        }

        public bool RecordHit(float window)
        {
            if (!IsActive)
            {
                return false;
            }

            Current++;
            Best = Mathf.Max(Best, Current);
            Remaining = Mathf.Max(0f, window);
            return true;
        }

        public bool Tick(float deltaTime)
        {
            if (!IsActive)
            {
                return false;
            }

            Remaining -= Mathf.Max(0f, deltaTime);
            if (Remaining > 0f)
            {
                return false;
            }

            Cancel();
            return true;
        }

        public void Cancel()
        {
            IsActive = false;
            Current = 0;
            Remaining = 0f;
        }
    }
}
