using UnityEngine;
using Unity.WebRTC;

// ─────────────────────────────────────────────────────────────────────────────
// VideoRenderer.cs
//
// Receives a VideoStreamTrack from WebRTCReceiver and renders each decoded
// frame onto a target Renderer's material (typically a Quad or Plane).
//
// Attach this to the Quad that should display the video.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Renders a WebRTC VideoStreamTrack onto a material's main texture.
/// </summary>
public class VideoRenderer : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("Renderer whose material will show the video. Auto-detected from this GameObject if null.")]
    public Renderer targetRenderer;

    // ── Internal ────────────────────────────────────────────────────────────
    private VideoStreamTrack _videoTrack;
    private Texture _currentTexture;

    private void Awake()
    {
        if (targetRenderer == null)
        {
            targetRenderer = GetComponent<Renderer>();
        }

        if (targetRenderer == null)
        {
            Debug.LogError("[VideoRenderer] No Renderer found — assign one in the Inspector.");
        }
    }

    /// <summary>
    /// Called by WebRTCReceiver when the remote video track is available.
    /// </summary>
    public void SetVideoTrack(VideoStreamTrack track)
    {
        _videoTrack = track;
        _videoTrack.OnVideoReceived += OnVideoFrame;
        Debug.Log("[VideoRenderer] Video track bound — waiting for frames");
    }

    private void OnVideoFrame(Texture texture)
    {
        if (texture == null) return;

        _currentTexture = texture;

        if (targetRenderer != null)
        {
            targetRenderer.material.mainTexture = texture;
        }
    }

    private void OnDestroy()
    {
        if (_videoTrack != null)
        {
            _videoTrack.OnVideoReceived -= OnVideoFrame;
        }
    }
}
