# Signaling Server

Minimal WebSocket relay for WebRTC signaling (SDP + ICE). No media passes through this server.

## Quick Start

```bash
cd signaling
npm install
npm start
```

Server listens on `ws://localhost:8080` by default.

## Configuration

| Variable | Default | Description              |
|----------|---------|--------------------------|
| `PORT`   | `8080`  | WebSocket listen port    |

Override with environment variable:

```bash
PORT=9000 npm start
```

## Message Protocol

All messages are JSON over WebSocket.

### Client → Server

| type   | Fields                                | Description                     |
|--------|---------------------------------------|---------------------------------|
| `join` | `room`, `role` ("sender"/"receiver")  | Join a room with a role         |
| `sdp`  | `room`, `sdpType` ("offer"/"answer"), `sdp` | Send SDP to the other peer |
| `ice`  | `room`, `candidate`                   | Send ICE candidate              |

### Server → Client

| type    | Fields    | Description                      |
|---------|-----------|----------------------------------|
| `info`  | `message` | Informational status message     |
| `error` | `message` | Error description                |
| `sdp`   | (relayed) | Forwarded SDP from the other peer|
| `ice`   | (relayed) | Forwarded ICE from the other peer|

## Behavior

- When a sender sends an offer before the receiver joins, the offer is buffered and forwarded when the receiver connects.
- Disconnections are logged and the remaining peer is notified.
- Empty rooms are cleaned up automatically.
