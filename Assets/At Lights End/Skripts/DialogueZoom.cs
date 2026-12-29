using UnityEngine;

namespace AtLightsEnd
{
    // Target points use the room artwork's top-left origin, independent of letterboxing.
    public sealed class DialogueZoom
    {
        private const float Duration = .65f;
        private static readonly Vector3 Rest = new Vector3(0, 0, 1);
        private Vector3 from = Rest, target = Rest, current = Rest;
        private float time = Duration;
        public bool Moving => time < Duration;
        public bool Active => Moving || current != Rest;
        public float Scale => current.z;
        public Vector2 Offset => new Vector2(current.x, current.y);

        public void Aim(Vector2 point, float percent, Vector2 frame)
        {
            float scale = Mathf.Clamp(percent / 100f, 1, 4);
            Vector2 offset = Vector2.Scale(Vector2.one * .5f - point, frame) * scale;
            // Keep the frame inside the artwork when aiming near a wall.
            Vector2 limit = Vector2.Max(Vector2.zero, (frame * scale - Vector2.one) * .5f);
            SetTarget(new Vector3(Mathf.Clamp(offset.x, -limit.x, limit.x),
                Mathf.Clamp(offset.y, -limit.y, limit.y), scale));
        }

        public void Reset() => SetTarget(Rest);

        private void SetTarget(Vector3 value)
        {
            if (value == target) return;
            from = current;
            target = value;
            time = 0;
        }

        public void Tick(float seconds)
        {
            if (!Moving) return;
            time += seconds;
            current = Moving ? Vector3.Lerp(from, target, Mathf.SmoothStep(0, 1, time / Duration)) : target;
        }
    }
}
