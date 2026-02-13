using System;
using System.Collections.Generic;
using UnityEngine;

// ─────────────────────────────────────────────────────────────────────────────
// SignalingClient.cs
//
// Manages the WebSocket connection to the signaling server.
// Sends/receives JSON signaling messages (join, sdp, ice, info, error).
//
// Uses Unity's built-in System.Net.WebSockets (available from .NET Standard 2.1
// / .NET Framework in Unity 2021+). A thin wrapper keeps the rest of the code
// decoupled from the transport.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Lightweight WebSocket signaling client.
/// Attach to a GameObject; configure URL and room in the Inspector.
/// </summary>
public class SignalingClient : MonoBehaviour
{
    // ── Inspector fields ────────────────────────────────────────────────────
    [Header("Signaling")]
    [Tooltip("WebSocket URL of the signaling server")]
    public string serverUrl = "ws://localhost:8080";

    [Tooltip("Room name to join")]
    public string room = "demo";

    // ── Events ──────────────────────────────────────────────────────────────
    /// <summary>Fired on the main thread when a complete JSON message arrives.</summary>
    public event Action<SignalingMessage> OnMessage;

    /// <summary>Fired when the WebSocket connection opens.</summary>
    public event Action OnConnected;

    /// <summary>Fired when the WebSocket connection closes.</summary>
    public event Action OnDisconnected;

    // ── Internal ────────────────────────────────────────────────────────────
    private NativeWebSocket.WebSocket _ws;
    private bool _connected;

    // ════════════════════════════════════════════════════════════════════════
    //  Lifecycle
    // ════════════════════════════════════════════════════════════════════════

    /// <summary>Call this to initiate the connection.</summary>
    public async void Connect()
    {
        if (_ws != null)
        {
            Debug.LogWarning("[Signaling] Already connected or connecting.");
            return;
        }

        Debug.Log($"[Signaling] Connecting to {serverUrl}");

        _ws = new NativeWebSocket.WebSocket(serverUrl);

        _ws.OnOpen += () =>
        {
            Debug.Log("[Signaling] Connected");
            _connected = true;
            OnConnected?.Invoke();

            // Auto-join room as receiver
            Send(new SignalingMessage
            {
                type = "join",
                room = room,
                role = "receiver"
            });
        };

        _ws.OnMessage += (bytes) =>
        {
            string json = System.Text.Encoding.UTF8.GetString(bytes);
            try
            {
                var msg = JsonUtility.FromJson<SignalingMessage>(json);

                // JsonUtility doesn't handle nested objects well for 'candidate',
                // so we keep the raw JSON and parse candidate separately.
                msg._rawJson = json;

                OnMessage?.Invoke(msg);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Signaling] Parse error: {ex.Message}\nRaw: {json}");
            }
        };

        _ws.OnClose += (code) =>
        {
            Debug.Log($"[Signaling] Disconnected (code: {code})");
            _connected = false;
            _ws = null;
            OnDisconnected?.Invoke();
        };

        _ws.OnError += (err) =>
        {
            Debug.LogError($"[Signaling] Error: {err}");
        };

        await _ws.Connect();
    }

    private void Update()
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        _ws?.DispatchMessageQueue();
#endif
    }

    private async void OnDestroy()
    {
        if (_ws != null)
        {
            await _ws.Close();
            _ws = null;
        }
    }

    // ════════════════════════════════════════════════════════════════════════
    //  Send
    // ════════════════════════════════════════════════════════════════════════

    public async void Send(SignalingMessage msg)
    {
        if (_ws == null || !_connected) return;
        string json = JsonUtility.ToJson(msg);
        await _ws.SendText(json);
        Debug.Log($"[Signaling] Sent: {msg.type}");
    }

    /// <summary>Send a raw JSON string (for messages with nested objects like ICE candidates).</summary>
    public async void SendRaw(string json)
    {
        if (_ws == null || !_connected) return;
        await _ws.SendText(json);
    }

    // ════════════════════════════════════════════════════════════════════════
    //  Status
    // ════════════════════════════════════════════════════════════════════════

    public bool IsConnected => _connected;
}

// ─────────────────────────────────────────────────────────────────────────────
// Message DTO — kept flat for JsonUtility compatibility.
// For ICE candidates (nested JSON), use _rawJson and manual parsing.
// ─────────────────────────────────────────────────────────────────────────────

[Serializable]
public class SignalingMessage
{
    public string type;      // "join", "sdp", "ice", "info", "error"
    public string room;
    public string role;      // "sender" or "receiver" (for join)
    public string sdpType;   // "offer" or "answer" (for sdp)
    public string sdp;       // SDP string (for sdp)
    public string message;   // info/error text
    public string candidate; // ICE candidate (serialized)

    /// <summary>Raw JSON string preserved for manual nested parsing.</summary>
    [NonSerialized] public string _rawJson;
}
