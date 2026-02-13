# Sender — WebRTC Webcam Streamer

Plain HTML/JS web app that captures your webcam and sends the video over WebRTC to a receiver.

## Quick Start

```bash
cd sender
npm install
npm start
```

Opens a static server at `http://localhost:3000`.

## Usage

1. Open `http://localhost:3000` in Chrome.
2. Set the **Signaling URL** (default `ws://localhost:8080`) and **Room** (default `demo`).
3. Click **Start Camera** and allow webcam access.
4. Click **Connect** to join the room and send an SDP offer.
5. Once the receiver connects and exchanges the answer, the status shows `connected`.

## Notes

- **H.264 preferred** — the sender tries to set H.264 as the preferred codec for better Unity decode compatibility. Falls back gracefully if unavailable.
- **STUN** — uses Google's public STUN server (`stun:stun.l.google.com:19302`). No TURN server is configured (LAN/localhost only).
- **localhost exempt from HTTPS** — `getUserMedia` works on `http://localhost` without HTTPS.
- **Stats panel** — expand the Stats section at the bottom to see frames sent, FPS, RTT, and bytes sent.

## Common Issues

| Problem | Fix |
|---------|-----|
| Camera access denied | Check browser permissions, ensure no other app holds the webcam |
| Signaling won't connect | Make sure the signaling server is running on the correct port |
| WebRTC stuck on "checking" | Firewall may be blocking UDP; try on the same machine first |
