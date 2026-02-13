# Receiver — Unity WebRTC XR Viewer

Unity project that receives a WebRTC video stream and renders it on a Quad in an XR scene using Meta XR Simulator.

---

## Prerequisites

| Requirement                 | Version / Notes                                     |
|-----------------------------|-----------------------------------------------------|
| **Unity Editor**            | 2022.3 LTS or newer (2023.x also works)            |
| **Render pipeline**         | Built-in (URP also works with minor shader changes) |
| **com.unity.webrtc**        | 3.0.0-pre.7+ (via Package Manager)                 |
| **NativeWebSocket**         | See install step below                              |
| **Meta XR SDK**             | Meta XR Core SDK + Meta XR Simulator                |
| **OpenXR Plugin**           | Via Package Manager                                 |

---

## Unity Project Setup (step-by-step)

### 1. Create a new Unity project

- Open Unity Hub → **New Project** → **3D (Built-in)** template.
- Name it (e.g., `receiver`) or use this folder directly.

### 2. Install required packages

Open **Window → Package Manager** and install:

#### a) Unity WebRTC
- Click **+ → Add package by name** → `com.unity.webrtc`
- Or add to `Packages/manifest.json`:
  ```json
  "com.unity.webrtc": "3.0.0-pre.7"
  ```

#### b) NativeWebSocket (for SignalingClient)
- Click **+ → Add package from git URL**:
  ```
  https://github.com/endel/NativeWebSocket.git#upm
  ```

#### c) OpenXR Plugin
- Search "OpenXR" in Package Manager → Install.

#### d) Meta XR SDK
- Download **Meta XR Core SDK** and **Meta XR Simulator** from the [Meta Developer Hub](https://developer.oculus.com/downloads/unity/) or via the Asset Store.
- Import them into the project.

### 3. Configure XR settings

1. **Edit → Project Settings → XR Plug-in Management**
   - Enable **OpenXR** for the Standalone (PC) platform.
2. **OpenXR settings** (under XR Plug-in Management → OpenXR):
   - Add **Meta Quest Touch Pro Controller Profile** (or any Meta profile).
   - Under **Features**, enable **Meta XR Simulator**.
3. **Window → Meta XR Simulator**
   - Open the simulator panel and make sure it's set to **Enabled**.

### 4. Copy scripts into the project

Copy the `Assets/Scripts/` folder (3 C# files) into your Unity project's `Assets/Scripts/` folder:

- `SignalingClient.cs`
- `WebRTCReceiver.cs`
- `VideoRenderer.cs`

### 5. Build the Demo scene

1. **Create a new scene** → Save as `Assets/Scenes/Demo.unity`.

2. **XR Rig:**
   - Delete the default Main Camera.
   - Add **XR → XR Origin (VR)** from the menu (or create an empty `XR Origin` with a `Camera` child).
   - Position at `(0, 0, 0)`.

3. **Video Quad:**
   - **GameObject → 3D Object → Quad**.
   - Position: `(0, 1.5, 3)` — about 2 m in front, eye height.
   - Scale: `(3.2, 1.8, 1)` — 16:9 aspect ratio.
   - Rotation: `(0, 180, 0)` — face the camera (if needed, adjust so the quad faces you).
   - Create a new **Unlit material** (right-click Assets → Create → Material):
     - Shader: **Unlit/Texture**.
     - Assign it to the Quad.

4. **Attach scripts to a manager object:**
   - **Create Empty** → name it `WebRTCManager`.
   - Add component: `SignalingClient` → set URL and room in Inspector.
   - Add component: `WebRTCReceiver`.
   - In `WebRTCReceiver`:
     - Drag the Quad's `VideoRenderer` into the **Video Renderer** field.
     - (Optional) Drag a UI Text into **Status Text**.

5. **Attach VideoRenderer to the Quad:**
   - Select the Quad → Add component: `VideoRenderer`.
   - The `Target Renderer` field auto-detects from the same GameObject.

6. **(Optional) Status UI:**
   - **GameObject → UI → Canvas** (World Space or Screen Space Overlay).
   - Add a **Text** element.
   - Drag it into `WebRTCReceiver.statusText`.

### 6. Run the demo

1. Start the signaling server (`cd signaling && npm start`).
2. Start the sender web app (`cd sender && npm start`), open in Chrome, start camera, connect.
3. In Unity, ensure **Meta XR Simulator is enabled**, open the Demo scene, and press **Play**.
4. The webcam feed should appear on the Quad within a few seconds.

---

## Troubleshooting

| Problem | Fix |
|---------|-----|
| Black quad / no video | Check Unity Console for errors; ensure sender is connected first |
| `NativeWebSocket` not found | Install via git URL (step 2b above) |
| `Unity.WebRTC` not found | Add package `com.unity.webrtc` (step 2a) |
| Simulator not showing | Enable Meta XR Simulator in Project Settings and the Simulator window |
| ICE stuck at "checking" | Ensure signaling server is running; try on localhost |
| Console error: "Texture null" | Video track may not have started; check sender is streaming |

---

## File Overview

| File | Purpose |
|------|---------|
| `SignalingClient.cs` | WebSocket connection to signaling server; sends/receives join, sdp, ice messages |
| `WebRTCReceiver.cs` | Manages RTCPeerConnection; handles offer→answer flow; receives remote video track |
| `VideoRenderer.cs` | Binds decoded video frames to a material's texture on a Quad |
