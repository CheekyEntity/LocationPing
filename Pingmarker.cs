using UnityEngine;
using UnityEngine.UI;

namespace LocationPing
{
    /// <summary>
    /// Attached to each spawned ping marker GameObject.
    ///  • Faces the camera every frame (billboard)
    ///  • Pulses scale for the first second to draw attention
    ///  • Fades out over the last second before destruction
    ///  • Destroys itself after LIFETIME seconds
    /// </summary>
    public class PingMarker : MonoBehaviour
    {
        private const float LIFETIME   = 8f;   // seconds before the marker disappears
        private const float FADE_START = 6f;   // when to begin fading (seconds after spawn)
        private const float PULSE_END  = 1f;   // how long the spawn-pulse lasts

        private float _elapsed = 0f;
        private Vector3 _baseScale;

        // Cached references
        private UnityEngine.UI.Image _image;
        private UnityEngine.UI.Text  _label;

        public PingMarker(System.IntPtr ptr) : base(ptr) { }

        private void Start()
        {
            _baseScale = transform.localScale;
            _image     = GetComponentInChildren<UnityEngine.UI.Image>();
            _label     = GetComponentInChildren<UnityEngine.UI.Text>();
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;

            // ── Billboard: always face the camera ────────────────────────────
            Camera cam = Camera.main;
            if (cam != null)
                transform.rotation = Quaternion.LookRotation(
                    transform.position - cam.transform.position
                );

            // ── Spawn pulse (scale up then settle) ───────────────────────────
            if (_elapsed < PULSE_END)
            {
                float t      = _elapsed / PULSE_END;
                float pulse  = 1f + 0.3f * Mathf.Sin(t * Mathf.PI);  // 0 → peak → 1
                transform.localScale = _baseScale * pulse;
            }
            else
            {
                transform.localScale = _baseScale;
            }

            // ── Fade out ─────────────────────────────────────────────────────
            if (_elapsed >= FADE_START)
            {
                float alpha = 1f - Mathf.Clamp01((_elapsed - FADE_START) / (LIFETIME - FADE_START));
                SetAlpha(alpha);
            }

            // ── Self-destruct ─────────────────────────────────────────────────
            if (_elapsed >= LIFETIME)
                Destroy(gameObject);
        }

        private void SetAlpha(float alpha)
        {
            if (_image != null)
            {
                Color c = _image.color;
                c.a = alpha;
                _image.color = c;
            }
            if (_label != null)
            {
                Color c = _label.color;
                c.a = alpha;
                _label.color = c;
            }
        }
    }
}