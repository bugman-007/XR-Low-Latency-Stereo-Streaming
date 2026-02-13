/**
 * XR Stream — Sender (main.js)
 *
 * Captures the local webcam, creates a WebRTC peer connection, and sends the
 * video track to a remote receiver via the signaling server.
 */

// ── DOM refs ────────────────────────────────────────────────────────────────
const signalingUrlInput = document.getElementById("signalingUrl");
const roomIdInput = document.getElementById("roomId");
const btnCamera = document.getElementById("btnCamera");
const btnConnect = document.getElementById("btnConnect");
const localVideo = document.getElementById("localVideo");
const cameraStatusEl = document.getElementById("cameraStatus");
const signalingStatusEl = document.getElementById("signalingStatus");
const webrtcStatusEl = document.getElementById("webrtcStatus");
const statsOutput = document.getElementById("statsOutput");

// ── State ───────────────────────────────────────────────────────────────────
let localStream = null;
let ws = null;
let pc = null;
let statsInterval = null;

// ── ICE servers ─────────────────────────────────────────────────────────────
const ICE_SERVERS = [{ urls: "stun:stun.l.google.com:19302" }];

// ════════════════════════════════════════════════════════════════════════════
//  Camera
// ════════════════════════════════════════════════════════════════════════════

btnCamera.addEventListener("click", async () => {
  try {
    localStream = await navigator.mediaDevices.getUserMedia({
      video: {
        width: { ideal: 1280 },
        height: { ideal: 720 },
        frameRate: { ideal: 30 },
      },
      audio: false,
    });
    localVideo.srcObject = localStream;
    cameraStatusEl.textContent = "active";
    btnCamera.disabled = true;
    btnConnect.disabled = false;
    console.log("[Sender] Camera started");
  } catch (err) {
    cameraStatusEl.textContent = "error";
    console.error("[Sender] Camera error:", err);
    alert("Camera access failed: " + err.message);
  }
});

// ════════════════════════════════════════════════════════════════════════════
//  Connect (signaling + WebRTC)
// ════════════════════════════════════════════════════════════════════════════

btnConnect.addEventListener("click", () => {
  if (ws) {
    console.warn("[Sender] Already connected — ignoring");
    return;
  }
  connectSignaling();
});

// ── Signaling ───────────────────────────────────────────────────────────────

function connectSignaling() {
  const url = signalingUrlInput.value.trim();
  const room = roomIdInput.value.trim();

  console.log(`[Sender] Connecting to signaling: ${url}`);
  signalingStatusEl.textContent = "connecting…";

  ws = new WebSocket(url);

  ws.onopen = () => {
    signalingStatusEl.textContent = "connected";
    console.log("[Sender] Signaling connected");

    // Join room as sender
    wsSend({ type: "join", room, role: "sender" });

    // Create peer connection and offer
    createPeerConnection(room);
  };

  ws.onmessage = (evt) => {
    let msg;
    try {
      msg = JSON.parse(evt.data);
    } catch {
      console.warn("[Sender] Non-JSON from signaling:", evt.data);
      return;
    }
    handleSignalingMessage(msg);
  };

  ws.onclose = () => {
    signalingStatusEl.textContent = "disconnected";
    console.log("[Sender] Signaling disconnected");
    ws = null;
  };

  ws.onerror = (err) => {
    signalingStatusEl.textContent = "error";
    console.error("[Sender] Signaling error:", err);
  };
}

function wsSend(obj) {
  if (ws && ws.readyState === WebSocket.OPEN) {
    ws.send(JSON.stringify(obj));
  }
}

// ── Signaling message handler ───────────────────────────────────────────────

function handleSignalingMessage(msg) {
  const room = roomIdInput.value.trim();

  switch (msg.type) {
    case "sdp":
      if (msg.sdpType === "answer") {
        console.log("[Sender] Received SDP answer");
        pc.setRemoteDescription(
          new RTCSessionDescription({ type: "answer", sdp: msg.sdp })
        ).catch((err) => console.error("[Sender] setRemoteDescription error:", err));
      }
      break;

    case "ice":
      if (msg.candidate) {
        console.log("[Sender] Received ICE candidate");
        pc.addIceCandidate(new RTCIceCandidate(msg.candidate)).catch((err) =>
          console.error("[Sender] addIceCandidate error:", err)
        );
      }
      break;

    case "info":
      console.log("[Sender] Info:", msg.message);
      break;

    case "error":
      console.error("[Sender] Server error:", msg.message);
      break;

    default:
      console.warn("[Sender] Unknown message type:", msg.type);
  }
}

// ── WebRTC ───────────────────────────────────────────────────────────────────

function createPeerConnection(room) {
  pc = new RTCPeerConnection({ iceServers: ICE_SERVERS });

  // Add local tracks
  localStream.getTracks().forEach((track) => {
    pc.addTrack(track, localStream);
    console.log(`[Sender] Added track: ${track.kind}`);
  });

  // Prefer H.264 if the browser supports setCodecPreferences
  try {
    const transceivers = pc.getTransceivers();
    for (const t of transceivers) {
      if (t.sender && t.sender.track && t.sender.track.kind === "video") {
        const codecs = RTCRtpSender.getCapabilities("video")?.codecs || [];
        const h264 = codecs.filter(
          (c) => c.mimeType.toLowerCase() === "video/h264"
        );
        if (h264.length > 0 && typeof t.setCodecPreferences === "function") {
          // Put H.264 first, keep others as fallback
          const rest = codecs.filter(
            (c) => c.mimeType.toLowerCase() !== "video/h264"
          );
          t.setCodecPreferences([...h264, ...rest]);
          console.log("[Sender] H.264 codec preferred");
        }
      }
    }
  } catch (err) {
    console.warn("[Sender] Could not set codec preferences:", err.message);
  }

  // ICE candidates
  pc.onicecandidate = (evt) => {
    if (evt.candidate) {
      wsSend({
        type: "ice",
        room,
        candidate: evt.candidate.toJSON(),
      });
    }
  };

  // Connection state
  pc.oniceconnectionstatechange = () => {
    const state = pc.iceConnectionState;
    webrtcStatusEl.textContent = state;
    console.log(`[Sender] ICE connection state: ${state}`);
  };

  pc.onconnectionstatechange = () => {
    const state = pc.connectionState;
    console.log(`[Sender] Connection state: ${state}`);
    if (state === "connected") {
      startStatsPolling();
    }
    if (state === "disconnected" || state === "failed" || state === "closed") {
      stopStatsPolling();
    }
  };

  // Create and send offer
  pc.createOffer()
    .then((offer) => pc.setLocalDescription(offer))
    .then(() => {
      console.log("[Sender] Sending SDP offer");
      wsSend({
        type: "sdp",
        room,
        sdpType: "offer",
        sdp: pc.localDescription.sdp,
      });
    })
    .catch((err) => console.error("[Sender] Offer creation error:", err));
}

// ── Stats polling ───────────────────────────────────────────────────────────

function startStatsPolling() {
  if (statsInterval) return;
  statsInterval = setInterval(async () => {
    if (!pc) return;
    try {
      const stats = await pc.getStats();
      let output = "";
      stats.forEach((report) => {
        if (report.type === "outbound-rtp" && report.kind === "video") {
          output += `Codec: ${report.codecId || "?"}\n`;
          output += `Frames sent: ${report.framesEncoded || 0}\n`;
          output += `Bytes sent: ${report.bytesSent || 0}\n`;
          output += `FPS: ${report.framesPerSecond || "?"}\n`;
          output += `Packets sent: ${report.packetsSent || 0}\n`;
        }
        if (report.type === "candidate-pair" && report.state === "succeeded") {
          output += `RTT: ${report.currentRoundTripTime ? (report.currentRoundTripTime * 1000).toFixed(1) + " ms" : "?"}\n`;
        }
      });
      statsOutput.textContent = output || "Collecting…";
    } catch {
      /* ignore stats errors */
    }
  }, 2000);
}

function stopStatsPolling() {
  if (statsInterval) {
    clearInterval(statsInterval);
    statsInterval = null;
  }
}
