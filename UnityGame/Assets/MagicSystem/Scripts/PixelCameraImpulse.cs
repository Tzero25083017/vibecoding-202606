using UnityEngine;

namespace WordRpg.Magic
{
    /// <summary>A short, quantized world-camera impulse. Overlay UI stays stationary.</summary>
    public class PixelCameraImpulse : MonoBehaviour
    {
        private static PixelCameraImpulse owner;
        private Camera target;
        private Vector3 origin;
        private float strength;
        private float duration;
        private float elapsed;
        private float pixelStep;
        private int frame;

        public void Initialize(MagicVisualSettings settings)
        {
            target = Camera.main;
            if (target == null || settings.shakeStrength <= 0f) return;
            if (owner != null) owner.Restore();
            owner = this;
            origin = target.transform.localPosition;
            strength = settings.shakeStrength;
            duration = settings.shakeDuration;
            pixelStep = 1f / Mathf.Max(1f, settings.logicalPixelsPerUnit);
        }

        private void LateUpdate()
        {
            if (owner != this || target == null || Time.timeScale == 0f) return;
            elapsed += Time.deltaTime;
            if (elapsed >= duration)
            {
                Restore();
                return;
            }
            int tick = Mathf.FloorToInt(elapsed * 24f);
            if (tick == frame) return;
            frame = tick;
            float amount = Mathf.Round(strength * (1f - elapsed / Mathf.Max(0.01f, duration)) / pixelStep) * pixelStep;
            target.transform.localPosition = origin + new Vector3(tick % 2 == 0 ? amount : -amount,
                tick % 3 == 0 ? amount : 0f, 0f);
        }

        private void Restore()
        {
            if (owner != this) return;
            if (target != null) target.transform.localPosition = origin;
            owner = null;
        }

        private void OnDisable() => Restore();
    }
}
