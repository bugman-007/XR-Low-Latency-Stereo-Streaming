# poc-xr-stream

**Minimal WebRTC proof-of-concept**: stream a PC webcam into a Unity XR scene rendered in the Meta XR Simulator.

```
PC Webcam  ──WebRTC──►  Unity Receiver  ──►  Video Quad in XR Scene
               ▲                ▲
               └── Signaling ───┘
                  (WebSocket)
```

---

## What It Does

1. A **sender** web page captures your webcam and encodes it via WebRTC.
2. A **signaling server** relays SDP offers/answers and ICE candidates between sender and receiver (no media flows through it).
3. A **Unity receiver** decodes the WebRTC stream and renders it as a texture on a Quad, viewed through the Meta XR Simulator.

---

## Prerequisites

| Tool | Version | Notes |
|------|---------|-------|
| **Node.js** | 18+ (LTS recommended) | For signaling server and sender dev server |
| **npm** | Comes with Node.js | |
| **Chrome** | Latest | For the sender web app (webcam + WebRTC) |
| **Unity** | 2022.3 LTS+ | For the receiver project |
| **Unity WebRTC** | `com.unity.webrtc` 3.0.0-pre.7+ | Via Package Manager |
| **NativeWebSocket** | endel/NativeWebSocket | Via git URL in Package Manager |
| **Meta XR Core SDK** | Latest | From Meta Developer Hub |
| **Meta XR Simulator** | Latest | From Meta Developer Hub |
| **OpenXR Plugin** | Via Unity Package Manager | |

---

## Project Structure

```
poc-xr-stream/
├── signaling/          # Node.js WebSocket signaling server
│   ├── server.js
│   ├── package.json
│   └── README.md
├── sender/             # Browser-based webcam sender
│   ├── index.html
│   ├── src/
│   │   ├── main.js
│   │   └── styles.css
│   ├── package.json
│   └── README.md
├── receiver/           # Unity project (C# scripts)
│   └── Assets/
│       ├── Scripts/
│       │   ├── SignalingClient.cs
│       │   ├── WebRTCReceiver.cs
│       │   └── VideoRenderer.cs
│       ├── Scenes/     # Create Demo.unity here
│       ├── Materials/  # Create Unlit material here
│       └── README.md
├── .gitignore
└── README.md           # ← You are here
```

---

## Quick Start

### Step 1 — Start Signaling Server

```bash
cd signaling
npm install
npm start
```

Output: `Signaling server listening on ws://localhost:8080`

### Step 2 — Start Sender Web App

```bash
cd sender
npm install
npm start
```

Opens at `http://localhost:3000`.

### Step 3 — Open Sender in Browser

1. Open `http://localhost:3000` in Chrome.
2. Click **Start Camera** → allow webcam access.
3. Click **Connect** → status should show "connected" once the receiver joins.

### Step 4 — Run Unity Receiver

1. Open the `receiver/` folder as a Unity project (or copy `Assets/Scripts/` into a new project).
2. Install required packages (see `receiver/Assets/README.md` for detailed steps):
   - `com.unity.webrtc`
   - `NativeWebSocket` (git URL: `https://github.com/endel/NativeWebSocket.git#upm`)
   - `OpenXR Plugin`
   - `Meta XR Core SDK` + `Meta XR Simulator`
3. Configure **XR Plug-in Management** → enable **OpenXR** + **Meta XR Simulator**.
4. Build the Demo scene (see `receiver/Assets/README.md` for scene setup):
   - XR Origin camera rig
   - Quad at `(0, 1.5, 3)` with Unlit material
   - Empty `WebRTCManager` with `SignalingClient` + `WebRTCReceiver`
   - `VideoRenderer` on the Quad
5. Press **Play** in the Editor.
6. The webcam feed appears on the Quad in the XR Simulator view.

---

## Architecture

```
┌─────────────────┐       WebSocket        ┌─────────────────┐
│  Sender (Web)   │◄─────────────────────►  │ Signaling Server│
│  - getUserMedia  │   SDP + ICE relay      │ (Node.js + ws)  │
│  - RTCPeerConn   │                        └────────┬────────┘
│  - Send video    │                                 │
└────────┬────────┘                        WebSocket │
         │                                           │
         │  WebRTC (P2P, UDP)              ┌─────────▼────────┐
         └─────────────────────────────────►  Receiver (Unity) │
                  H.264 video               │  - RTCPeerConn    │
                                            │  - VideoStreamTrack│
                                            │  - Quad texture   │
                                            └──────────────────┘
```

- **Signaling** carries only control messages (SDP + ICE). No media.
- **Media** flows peer-to-peer via WebRTC (typically UDP on LAN).
- **H.264** is preferred (sender sets codec preference) for best Unity decode compatibility.

---

## Troubleshooting

### Webcam not working
- `getUserMedia` requires HTTPS in production, but `http://localhost` is exempt.
- Ensure no other app is using the webcam.

### WebSocket won't connect
- Check the signaling server is running and the port matches.
- Firewall may block port 8080.

### ICE connection stuck on "checking"
- Both peers must be on the same network (LAN/localhost).
- STUN server (`stun.l.google.com:19302`) needs internet access.
- No TURN server is configured — this is LAN-only.

### Black Quad / no video in Unity
- Check Unity Console for errors.
- Ensure the sender is streaming before pressing Play in Unity.
- Verify `VideoRenderer` is assigned on the Quad and linked in `WebRTCReceiver`.
- Check that `com.unity.webrtc` is installed correctly.

### Unity packages not found
- `Unity.WebRTC` → add via Package Manager: `com.unity.webrtc`
- `NativeWebSocket` → add via git URL: `https://github.com/endel/NativeWebSocket.git#upm`

---

## Non-Goals (POC scope)

- No authentication or authorization
- No TURN server (LAN/localhost only)
- No adaptive bitrate control
- No stereo rendering (mono webcam; stereo XR is simulated)
- No production deployment

---

## License

This is a proof-of-concept. Use at your own risk.
