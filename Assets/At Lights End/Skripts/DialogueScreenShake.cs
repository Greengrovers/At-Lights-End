using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

namespace AtLightsEnd
{
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class DialogueScreenShake : MonoBehaviour
    {
        private static readonly Regex Pattern = new Regex(
            @"^Screenshake\s+([1-5])(?:\s+length\s*=\s*(\d+(?:[.,]\d+)?|[.,]\d+))?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly float[] PixelsAt1080 = { 2, 4, 7, 11, 16 };
        private Camera room;
        private float startTime;
        private Motion motion;
        private readonly DialogueZoom zoom = new DialogueZoom();
        private bool shifted;

        public readonly struct Motion
        {
            public readonly float Duration;
            private readonly float amplitude;

            internal Motion(int level, float seconds)
            {
                Duration = seconds;
                amplitude = PixelsAt1080[level - 1] / 1080f;
            }

            // Both the Inspector and the game measure displacement in screen heights.
            public Vector2 Sample(float t)
            {
                if (t < 0 || t >= Duration) return Vector2.zero;
                float decay = 1 - t / Duration;
                float x = Mathf.Cos(t * 91f) * .75f + Mathf.Cos(t * 157f) * .25f;
                float y = Mathf.Sin(t * 113f) * .55f + Mathf.Sin(t * 73f) * .2f;
                return new Vector2(x, y) * (amplitude * decay * decay);
            }
        }

        public static bool TryParse(string id, out Motion result)
        {
            result = default;
            if (string.IsNullOrWhiteSpace(id)) return false;
            var match = Pattern.Match(id.Trim());
            if (!match.Success) return false;
            float seconds = 1f;
            if (match.Groups[2].Success &&
                (!float.TryParse(match.Groups[2].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out seconds) || seconds <= 0 || float.IsInfinity(seconds))) return false;
            result = new Motion(match.Groups[1].Value[0] - '0', seconds);
            return true;
        }

        internal static bool TryPlay(Camera camera, string id)
        {
            if (!TryParse(id, out var motion)) return false;
            if (!camera || !MainMenuSettings.AnimationsEnabled) return true;
            if (!camera.TryGetComponent(out DialogueScreenShake shake))
                shake = camera.gameObject.AddComponent<DialogueScreenShake>();
            shake.room = camera;
            shake.startTime = Time.time;
            shake.motion = motion;
            shake.enabled = true;
            return true;
        }

        internal static void SetZoom(Camera camera, DialogueAsset.Line line, Vector2 frame)
        {
            if (!camera.TryGetComponent(out DialogueScreenShake fx))
            {
                if (line == null) return;
                fx = camera.gameObject.AddComponent<DialogueScreenShake>();
            }
            fx.room = camera;
            if (line == null) fx.zoom.Reset();
            else fx.zoom.Aim(line.zoomCenter, line.zoomPercent, frame);
            fx.enabled = true;
        }

        private void LateUpdate()
        {
            if (!MainMenuSettings.AnimationsEnabled) zoom.Reset();
            zoom.Tick(Time.deltaTime);
        }

        // Offset only the rendered room. Navigation, pointer rays and overlay UI
        // keep the original camera pose throughout the effect.
        private void OnPreCull()
        {
            Restore();
            float t = Time.time - startTime;
            if (!room || (!zoom.Active && t >= motion.Duration))
            {
                enabled = false;
                return;
            }
            Vector2 delta = PlayerSession.BlocksWorldInput || !MainMenuSettings.AnimationsEnabled
                ? Vector2.zero : motion.Sample(t);
            var offset = new Vector3(delta.x / room.aspect + zoom.Offset.x, delta.y - zoom.Offset.y, 0) * 2;
            var scale = new Vector3(zoom.Scale, zoom.Scale, 1);
            room.projectionMatrix = Matrix4x4.TRS(offset, Quaternion.identity, scale) * room.projectionMatrix;
            shifted = true;
        }

        private void OnPostRender() => Restore();
        private void OnDisable() => Restore();

        private void Restore()
        {
            if (shifted && room) room.ResetProjectionMatrix();
            shifted = false;
        }
    }
}
