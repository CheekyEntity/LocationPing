using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Photon.Pun;
using Photon.Realtime;
using ExitGames.Client.Photon;
using Il2CppInterop.Runtime;

namespace LocationPing
{
    public class PingManager : MonoBehaviour
    {
        private const byte  PING_EVENT_CODE = 220;
        private const float PING_COOLDOWN   = 2f;

        private float _lastPingTime = -999f;
        private Sprite _pingSprite;

        private Il2CppSystem.Action<EventData> _eventHandler;
        private bool _subscribed = false;

        private readonly Queue<(Vector3 pos, string name)> _pendingPings = new();

        public PingManager(System.IntPtr ptr) : base(ptr) { }

        // ── Lifecycle ──────────────────────────────────────────────────────────

        private void OnDisable()  => Unsubscribe();
        private void OnDestroy()  => Unsubscribe();

        private void TrySubscribe()
        {
            if (_subscribed || PhotonNetwork.NetworkingClient == null) return;

            _eventHandler = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<EventData>>(
                new System.Action<EventData>(OnPhotonEvent));

            PhotonNetwork.NetworkingClient.EventReceived += _eventHandler;
            _subscribed = true;
            Plugin.Log.LogInfo("[LocationPing] Subscribed to Photon events.");
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            if (PhotonNetwork.NetworkingClient != null && _eventHandler != null)
                PhotonNetwork.NetworkingClient.EventReceived -= _eventHandler;
            _subscribed = false;
        }

        // ── Update (main thread) ───────────────────────────────────────────────

        private void Update()
        {
            TrySubscribe();

            lock (_pendingPings)
            {
                while (_pendingPings.Count > 0)
                {
                    var (pos, name) = _pendingPings.Dequeue();
                    SpawnMarker(pos, name);
                }
            }

            if (!UnityEngine.Input.GetMouseButtonDown(2)) return;
            if (!PhotonNetwork.InRoom) return;
            if (Time.time - _lastPingTime < PING_COOLDOWN) return;

            TryPing();
        }

        // ── Send ───────────────────────────────────────────────────────────────

        private void TryPing()
        {
            Camera cam = Camera.main ?? FindObjectOfType<Camera>();
            if (cam == null) { Plugin.Log.LogWarning("[LocationPing] No camera found."); return; }

            Ray ray = cam.ScreenPointToRay(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f));
            Vector3 pingPos = Physics.Raycast(ray, out RaycastHit hit, 200f)
                ? hit.point
                : ray.GetPoint(10f);

            _lastPingTime = Time.time;

            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string payload =
                $"{pingPos.x.ToString(inv)}," +
                $"{pingPos.y.ToString(inv)}," +
                $"{pingPos.z.ToString(inv)}," +
                $"{PhotonNetwork.LocalPlayer.ActorNumber}";

            RaiseEventOptions opts = new RaiseEventOptions { Receivers = ReceiverGroup.All };
            PhotonNetwork.RaiseEvent(PING_EVENT_CODE, payload, opts, SendOptions.SendReliable);

            Plugin.Log.LogInfo($"[LocationPing] Ping sent at {pingPos}");
        }

        // ── Receive (network thread — enqueue only) ────────────────────────────

        private void OnPhotonEvent(EventData photonEvent)
        {
            if (photonEvent.Code != PING_EVENT_CODE) return;

            string raw = photonEvent.CustomData?.ToString();
            if (string.IsNullOrEmpty(raw)) return;

            string[] parts = raw.Split(',');
            if (parts.Length < 4) return;

            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (!float.TryParse(parts[0], System.Globalization.NumberStyles.Float, inv, out float x) ||
                !float.TryParse(parts[1], System.Globalization.NumberStyles.Float, inv, out float y) ||
                !float.TryParse(parts[2], System.Globalization.NumberStyles.Float, inv, out float z) ||
                !int.TryParse(parts[3], out int actorNum))
                return;

            string senderName = "Player";
            if (PhotonNetwork.CurrentRoom != null)
            {
                foreach (var kv in PhotonNetwork.CurrentRoom.Players)
                {
                    if (kv.Value.ActorNumber == actorNum)
                    {
                        senderName = string.IsNullOrEmpty(kv.Value.NickName) ? "Player" : kv.Value.NickName;
                        break;
                    }
                }
            }

            lock (_pendingPings)
                _pendingPings.Enqueue((new Vector3(x, y, z), senderName));
        }

        // ── Marker spawning ────────────────────────────────────────────────────

        private void SpawnMarker(Vector3 worldPos, string senderName)
        {
            Vector3 markerPos = worldPos + Vector3.up * 0.4f;

            // ── Root + world-space Canvas ──────────────────────────────────────
            // Use non-generic AddComponent(Il2CppType.Of<T>()) throughout.
            // The generic AddComponent<T>() has a broken static initializer in
            // this version of BepInEx/Il2CppInterop for IL2CPP-native Unity types.
            GameObject root = new GameObject("PingMarker");
            root.transform.position = markerPos;

            Canvas canvas = root.AddComponent(Il2CppType.Of<Canvas>()).Cast<Canvas>();
            canvas.renderMode   = RenderMode.WorldSpace;
            canvas.sortingOrder = 100;

            RectTransform canvasRect = root.GetComponent<RectTransform>();
            canvasRect.sizeDelta  = new Vector2(200f, 200f);
            canvasRect.localScale = Vector3.one * 0.005f;

            root.AddComponent(Il2CppType.Of<CanvasScaler>());
            root.AddComponent(Il2CppType.Of<GraphicRaycaster>());

            // ── Icon ──────────────────────────────────────────────────────────
            GameObject iconGO = new GameObject("Icon");
            iconGO.transform.SetParent(root.transform, false);

            RectTransform iconRect = iconGO.AddComponent(Il2CppType.Of<RectTransform>()).Cast<RectTransform>();
            iconRect.anchoredPosition = new Vector2(0f, 20f);
            iconRect.sizeDelta        = new Vector2(80f, 80f);

            Image img = iconGO.AddComponent(Il2CppType.Of<Image>()).Cast<Image>();
            img.color = new Color(0.2f, 0.85f, 1f, 1f);

            if (_pingSprite == null) _pingSprite = FindSprite("UIFoldoutOpened");
            if (_pingSprite != null) img.sprite = _pingSprite;

            // ── Label ─────────────────────────────────────────────────────────
            GameObject labelGO = new GameObject("Label");
            labelGO.transform.SetParent(root.transform, false);

            RectTransform labelRect = labelGO.AddComponent(Il2CppType.Of<RectTransform>()).Cast<RectTransform>();
            labelRect.anchoredPosition = new Vector2(0f, -55f);
            labelRect.sizeDelta        = new Vector2(200f, 50f);

            TextMeshProUGUI tmp = labelGO.AddComponent(Il2CppType.Of<TextMeshProUGUI>()).Cast<TextMeshProUGUI>();
            tmp.text      = senderName;
            tmp.fontSize  = 24f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color     = Color.white;

            // Use non-generic AddComponent for all types to avoid Il2CppInterop issues
            root.AddComponent(Il2CppType.Of<PingMarker>());

            Plugin.Log.LogInfo($"[LocationPing] Marker spawned for '{senderName}' at {worldPos}");
        }

        private static Sprite FindSprite(string spriteName)
        {
            foreach (var s in Resources.FindObjectsOfTypeAll<Sprite>())
                if (s.name == spriteName) return s;
            return null;
        }
    }
}