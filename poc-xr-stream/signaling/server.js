/**
 * Minimal WebRTC Signaling Server
 *
 * Relays SDP offers/answers and ICE candidates between a sender and receiver
 * in the same room. Does NOT touch media — only signaling messages.
 *
 * Message schema (JSON over WebSocket):
 *   { type: "join",  room, role }
 *   { type: "sdp",   room, sdpType, sdp }
 *   { type: "ice",   room, candidate }
 *   { type: "error", message }
 *   { type: "info",  message }
 */

const { WebSocketServer } = require("ws");

const PORT = parseInt(process.env.PORT, 10) || 8080;

// ── Room storage ────────────────────────────────────────────────────────────
// rooms = { "demo": { sender: ws|null, receiver: ws|null, bufferedOffer: obj|null } }
const rooms = {};

function getOrCreateRoom(name) {
  if (!rooms[name]) {
    rooms[name] = { sender: null, receiver: null, bufferedOffer: null };
  }
  return rooms[name];
}

function oppositeRole(role) {
  return role === "sender" ? "receiver" : "sender";
}

// ── Helpers ─────────────────────────────────────────────────────────────────
function sendJSON(ws, obj) {
  if (ws && ws.readyState === ws.OPEN) {
    ws.send(JSON.stringify(obj));
  }
}

function log(tag, msg) {
  const ts = new Date().toISOString();
  console.log(`[${ts}] [${tag}] ${msg}`);
}

// ── WebSocket Server ────────────────────────────────────────────────────────
const wss = new WebSocketServer({ port: PORT });

wss.on("listening", () => {
  log("SERVER", `Signaling server listening on ws://localhost:${PORT}`);
});

wss.on("connection", (ws) => {
  let clientRoom = null;
  let clientRole = null;

  log("CONN", "New WebSocket connection");

  ws.on("message", (raw) => {
    let msg;
    try {
      msg = JSON.parse(raw);
    } catch {
      sendJSON(ws, { type: "error", message: "Invalid JSON" });
      return;
    }

    switch (msg.type) {
      // ── JOIN ──────────────────────────────────────────────────────────
      case "join": {
        const { room, role } = msg;
        if (!room || !role || !["sender", "receiver"].includes(role)) {
          sendJSON(ws, {
            type: "error",
            message: 'join requires { room, role: "sender"|"receiver" }',
          });
          return;
        }

        const r = getOrCreateRoom(room);

        // Disconnect previous client in same slot (if any)
        if (r[role] && r[role] !== ws) {
          sendJSON(r[role], {
            type: "info",
            message: `Replaced by new ${role}`,
          });
          r[role].close();
        }

        r[role] = ws;
        clientRoom = room;
        clientRole = role;

        log("JOIN", `${role} joined room "${room}"`);
        sendJSON(ws, {
          type: "info",
          message: `Joined room "${room}" as ${role}`,
        });

        // Notify the other peer if already present
        const other = r[oppositeRole(role)];
        if (other) {
          sendJSON(ws, {
            type: "info",
            message: `${oppositeRole(role)} is already in the room`,
          });
          sendJSON(other, {
            type: "info",
            message: `${role} has joined the room`,
          });
        }

        // If receiver just joined and there is a buffered offer, forward it
        if (role === "receiver" && r.bufferedOffer) {
          log("RELAY", `Sending buffered offer to receiver in "${room}"`);
          sendJSON(ws, r.bufferedOffer);
          r.bufferedOffer = null;
        }
        break;
      }

      // ── SDP ───────────────────────────────────────────────────────────
      case "sdp": {
        if (!clientRoom || !clientRole) {
          sendJSON(ws, {
            type: "error",
            message: "Must join a room before sending SDP",
          });
          return;
        }
        const r = rooms[clientRoom];
        const target = r[oppositeRole(clientRole)];

        // Buffer the offer if receiver hasn't joined yet
        if (!target && msg.sdpType === "offer") {
          r.bufferedOffer = msg;
          log("BUFFER", `Offer buffered in room "${clientRoom}" (receiver not connected)`);
          sendJSON(ws, {
            type: "info",
            message: "Offer buffered — waiting for receiver to join",
          });
          return;
        }

        if (!target) {
          sendJSON(ws, {
            type: "info",
            message: `Waiting for ${oppositeRole(clientRole)} to join`,
          });
          return;
        }

        log("RELAY", `SDP ${msg.sdpType} from ${clientRole} → ${oppositeRole(clientRole)} in "${clientRoom}"`);
        sendJSON(target, msg);
        break;
      }

      // ── ICE ───────────────────────────────────────────────────────────
      case "ice": {
        if (!clientRoom || !clientRole) {
          sendJSON(ws, {
            type: "error",
            message: "Must join a room before sending ICE",
          });
          return;
        }
        const r = rooms[clientRoom];
        const target = r[oppositeRole(clientRole)];

        if (!target) {
          // ICE candidates before other peer joins — just drop (peer will re-gather)
          return;
        }

        log("RELAY", `ICE from ${clientRole} → ${oppositeRole(clientRole)} in "${clientRoom}"`);
        sendJSON(target, msg);
        break;
      }

      default:
        sendJSON(ws, {
          type: "error",
          message: `Unknown message type: "${msg.type}"`,
        });
    }
  });

  ws.on("close", () => {
    log("CLOSE", `${clientRole || "unknown"} disconnected from room "${clientRoom || "?"}"`);
    if (clientRoom && clientRole && rooms[clientRoom]) {
      const r = rooms[clientRoom];
      if (r[clientRole] === ws) {
        r[clientRole] = null;
      }
      // Notify the other peer
      const other = r[oppositeRole(clientRole)];
      if (other) {
        sendJSON(other, {
          type: "info",
          message: `${clientRole} has disconnected`,
        });
      }
      // Clean up empty rooms
      if (!r.sender && !r.receiver) {
        delete rooms[clientRoom];
        log("ROOM", `Room "${clientRoom}" deleted (empty)`);
      }
    }
  });

  ws.on("error", (err) => {
    log("ERROR", `WebSocket error: ${err.message}`);
  });
});
