using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.WebRTC;

// ─────────────────────────────────────────────────────────────────────────────
// WebRTCReceiver.cs
//
// Manages the RTCPeerConnection on the receiver side:
//   1. Listens for SDP offer from signaling.
//   2. Sets remote description, creates answer, sets local description.
//   3. Exchanges ICE candidates.
//   4. When a remote video track arrives, forwards it to VideoRenderer.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>
/// WebRTC receiver that pairs with SignalingClient to complete the handshake
/// and obtain the remote video track.
/// </summary>
[RequireComponent(typeof(SignalingClient))]
public class WebRTCReceiver : MonoBehaviour
{
    // ── Inspector refs ──────────────────────────────────────────────────────
    [Header("Rendering")]
    [Tooltip("VideoRenderer that will display the received texture")]
    public VideoRenderer videoRenderer;

    [Header("Status UI (optional)")]
    [Tooltip("Assign a UI Text to display connection status")]
    public UnityEngine.UI.Text statusText;

    // ── Internal ────────────────────────────────────────────────────────────
    private SignalingClient _signaling;
    private RTCPeerConnection _pc;
    private List<RTCIceCandidate> _pendingCandidates = new List<RTCIceCandidate>();
    private bool _remoteDescSet;

    // ICE servers
    private readonly RTCIceServer[] _iceServers = new[]
    {
        new RTCIceServer { urls = new[] { "stun:stun.l.google.com:19302" } }
    };

    // ════════════════════════════════════════════════════════════════════════
    //  Lifecycle
    // ════════════════════════════════════════════════════════════════════════

    private void Awake()
    {
        _signaling = GetComponent<SignalingClient>();
    }

    private IEnumerator Start()
    {
        // Initialize WebRTC
        WebRTC.Initialize();
        Debug.Log("[Receiver] WebRTC initialized");

        // Subscribe to signaling events
        _signaling.OnMessage += OnSignalingMessage;
        _signaling.OnConnected += () => SetStatus("Signaling connected");
        _signaling.OnDisconnected += () => SetStatus("Signaling disconnected");

        // Wait a frame then connect
        yield return null;
        _signaling.Connect();
    }

    private void OnDestroy()
    {
        _pc?.Dispose();
        WebRTC.Dispose();
    }

    // ════════════════════════════════════════════════════════════════════════
    //  Signaling message handler
    // ════════════════════════════════════════════════════════════════════════

    private void OnSignalingMessage(SignalingMessage msg)
    {
        switch (msg.type)
        {
            case "sdp":
                if (msg.sdpType == "offer")
                {
                    Debug.Log("[Receiver] Received SDP offer");
                    HandleOffer(msg.sdp);
                }
                break;

            case "ice":
                HandleIceCandidate(msg);
                break;

            case "info":
                Debug.Log($"[Receiver] Info: {msg.message}");
                break;

            case "error":
                Debug.LogError($"[Receiver] Error: {msg.message}");
                break;
        }
    }

    // ════════════════════════════════════════════════════════════════════════
    //  WebRTC handshake
    // ════════════════════════════════════════════════════════════════════════

    private void HandleOffer(string sdp)
    {
        SetStatus("Processing offer…");

        // Create peer connection
        var config = new RTCConfiguration { iceServers = _iceServers };
        _pc = new RTCPeerConnection(ref config);

        // ICE candidate callback
        _pc.OnIceCandidate = (candidate) =>
        {
            Debug.Log("[Receiver] Sending ICE candidate");
            string json = $"{{\"type\":\"ice\",\"room\":\"{_signaling.room}\",\"candidate\":{{\"candidate\":\"{EscapeJson(candidate.Candidate)}\",\"sdpMid\":\"{candidate.SdpMid}\",\"sdpMLineIndex\":{candidate.SdpMLineIndex ?? 0}}}}}";
            _signaling.SendRaw(json);
        };

        // ICE connection state
        _pc.OnIceConnectionChange = (state) =>
        {
            Debug.Log($"[Receiver] ICE state: {state}");
            SetStatus($"ICE: {state}");
        };

        // Connection state
        _pc.OnConnectionStateChange = (state) =>
        {
            Debug.Log($"[Receiver] Connection state: {state}");
            SetStatus($"WebRTC: {state}");
        };

        // Remote track received
        _pc.OnTrack = (trackEvent) =>
        {
            Debug.Log($"[Receiver] Remote track received: {trackEvent.Track.Kind}");
            if (trackEvent.Track is VideoStreamTrack videoTrack)
            {
                Debug.Log("[Receiver] Video track received — binding to renderer");
                if (videoRenderer != null)
                {
                    videoRenderer.SetVideoTrack(videoTrack);
                }
                else
                {
                    Debug.LogWarning("[Receiver] No VideoRenderer assigned!");
                }
            }
        };

        // Add receive-only transceiver for video
        _pc.AddTransceiver(TrackKind.Video);

        // Set remote description (offer) and create answer
        StartCoroutine(SetRemoteAndAnswer(sdp));
    }

    private IEnumerator SetRemoteAndAnswer(string sdp)
    {
        // Set remote description
        var remoteDesc = new RTCSessionDescription { type = RTCSdpType.Offer, sdp = sdp };
        var setRemoteOp = _pc.SetRemoteDescription(ref remoteDesc);
        yield return setRemoteOp;

        if (setRemoteOp.IsError)
        {
            Debug.LogError($"[Receiver] SetRemoteDescription failed: {setRemoteOp.Error.message}");
            yield break;
        }

        Debug.Log("[Receiver] Remote description set");
        _remoteDescSet = true;

        // Apply any buffered ICE candidates
        foreach (var c in _pendingCandidates)
        {
            _pc.AddIceCandidate(c);
            Debug.Log("[Receiver] Added buffered ICE candidate");
        }
        _pendingCandidates.Clear();

        // Create answer
        var answerOp = _pc.CreateAnswer();
        yield return answerOp;

        if (answerOp.IsError)
        {
            Debug.LogError($"[Receiver] CreateAnswer failed: {answerOp.Error.message}");
            yield break;
        }

        var answer = answerOp.Desc;

        // Set local description
        var setLocalOp = _pc.SetLocalDescription(ref answer);
        yield return setLocalOp;

        if (setLocalOp.IsError)
        {
            Debug.LogError($"[Receiver] SetLocalDescription failed: {setLocalOp.Error.message}");
            yield break;
        }

        Debug.Log("[Receiver] Local description set — sending answer");
        SetStatus("Answer sent");

        // Send answer via signaling
        _signaling.Send(new SignalingMessage
        {
            type = "sdp",
            room = _signaling.room,
            sdpType = "answer",
            sdp = answer.sdp
        });
    }

    // ════════════════════════════════════════════════════════════════════════
    //  ICE candidates
    // ════════════════════════════════════════════════════════════════════════

    private void HandleIceCandidate(SignalingMessage msg)
    {
        // Parse candidate from raw JSON (JsonUtility can't handle nested objects well)
        try
        {
            var parsed = JsonUtility.FromJson<IceCandidateData>(
                ExtractCandidateJson(msg._rawJson)
            );

            var init = new RTCIceCandidateInit
            {
                candidate = parsed.candidate,
                sdpMid = parsed.sdpMid,
                sdpMLineIndex = parsed.sdpMLineIndex
            };

            var candidate = new RTCIceCandidate(init);

            if (_remoteDescSet && _pc != null)
            {
                _pc.AddIceCandidate(candidate);
                Debug.Log("[Receiver] Added ICE candidate");
            }
            else
            {
                _pendingCandidates.Add(candidate);
                Debug.Log("[Receiver] Buffered ICE candidate (remote desc not set yet)");
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[Receiver] ICE parse error: {ex.Message}");
        }
    }

    // ════════════════════════════════════════════════════════════════════════
    //  Helpers
    // ════════════════════════════════════════════════════════════════════════

    private void SetStatus(string text)
    {
        if (statusText != null)
            statusText.text = text;
    }

    /// <summary>Extract the "candidate" object from the raw signaling JSON.</summary>
    private string ExtractCandidateJson(string rawJson)
    {
        // Find "candidate":{ ... } in the raw JSON
        int idx = rawJson.IndexOf("\"candidate\":{");
        if (idx < 0)
        {
            // Try alternate: the whole candidate field might be the object
            idx = rawJson.IndexOf("\"candidate\": {");
        }
        if (idx < 0)
        {
            Debug.LogWarning("[Receiver] Could not find candidate object in JSON, attempting full parse");
            return rawJson;
        }

        // Find the opening brace
        int braceStart = rawJson.IndexOf('{', idx);
        int depth = 0;
        int braceEnd = braceStart;
        for (int i = braceStart; i < rawJson.Length; i++)
        {
            if (rawJson[i] == '{') depth++;
            else if (rawJson[i] == '}') depth--;
            if (depth == 0) { braceEnd = i; break; }
        }

        return rawJson.Substring(braceStart, braceEnd - braceStart + 1);
    }

    /// <summary>Escape a string for embedding in JSON.</summary>
    private string EscapeJson(string s)
    {
        if (s == null) return "";
        return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r");
    }
}

// ── Helper DTOs ─────────────────────────────────────────────────────────────

[Serializable]
public class IceCandidateData
{
    public string candidate;
    public string sdpMid;
    public int sdpMLineIndex;
}
