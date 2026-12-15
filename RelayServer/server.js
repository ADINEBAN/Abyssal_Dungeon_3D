'use strict';

// Abyssal Dungeon 3D — Zero-Dependency RFC 6455 WebSocket Room-Code Relay Server
// Compatible with .NET ClientWebSocket (Unity 2021.3.11f1), ws:// locally and wss:// behind Railway/Render/Fly TLS.

const http = require('http');
const crypto = require('crypto');

const PORT = parseInt(process.env.PORT || '8787', 10);
const HOST = process.env.HOST || '0.0.0.0';
const WS_GUID = '258EAFA5-E914-47DA-95CA-C5AB0DC85B11';
const CODE_ALPHABET = '0123456789';
const MAX_FRAME_BYTES = 262144; // 256 KB
const MAX_PLAYERS_PER_ROOM = 4;

/** @type {Map<string, { code: string, host: Peer, clients: Map<number, Peer>, nextPeerId: number, createdAt: number, lastActivity: number }>} */
const rooms = new Map();
/** @type {Set<Peer>} */
const allPeers = new Set();

function encodeWsFrame(opcode, payloadBuf) {
  const len = payloadBuf.length;
  let header;
  if (len < 126) {
    header = Buffer.alloc(2);
    header[0] = 0x80 | (opcode & 0x0f);
    header[1] = len;
  } else if (len < 65536) {
    header = Buffer.alloc(4);
    header[0] = 0x80 | (opcode & 0x0f);
    header[1] = 126;
    header.writeUInt16BE(len, 2);
  } else {
    header = Buffer.alloc(10);
    header[0] = 0x80 | (opcode & 0x0f);
    header[1] = 127;
    header.writeUInt32BE(0, 2);
    header.writeUInt32BE(len, 6);
  }
  return Buffer.concat([header, payloadBuf]);
}

function generateRoomCode() {
  for (let attempt = 0; attempt < 64; attempt++) {
    // Pure 6-digit numeric room code (100000 .. 999999) for fast, unmistakable sharing
    const num = 100000 + crypto.randomInt(0, 900000);
    const code = String(num);
    if (!rooms.has(code)) return code;
  }
  return String(100000 + (Date.now() % 900000));
}

class Peer {
  constructor(socket) {
    this.socket = socket;
    this.buffer = Buffer.alloc(0);
    this.fragChunks = [];
    this.fragOpcode = 0;
    this.closed = false;
    this.roomCode = null;
    this.isHost = false;
    this.peerId = 0;
    this.lastPong = Date.now();
    allPeers.add(this);

    socket.setNoDelay(true);
    socket.on('data', (chunk) => this.onData(chunk));
    socket.on('close', () => this.onClose());
    socket.on('error', () => this.onClose());
  }

  sendJson(obj) {
    if (this.closed) return;
    try {
      const buf = Buffer.from(JSON.stringify(obj), 'utf8');
      this.socket.write(encodeWsFrame(0x1, buf));
    } catch (_) {
      this.close();
    }
  }

  sendRawText(text) {
    if (this.closed) return;
    try {
      const buf = Buffer.from(text, 'utf8');
      this.socket.write(encodeWsFrame(0x1, buf));
    } catch (_) {
      this.close();
    }
  }

  sendPong(payload) {
    if (this.closed) return;
    try {
      this.socket.write(encodeWsFrame(0xA, payload || Buffer.alloc(0)));
    } catch (_) {
      this.close();
    }
  }

  sendPing() {
    if (this.closed) return;
    try {
      this.socket.write(encodeWsFrame(0x9, Buffer.alloc(0)));
    } catch (_) {
      this.close();
    }
  }

  close() {
    if (this.closed) return;
    this.closed = true;
    try {
      this.socket.write(encodeWsFrame(0x8, Buffer.alloc(0)));
    } catch (_) {}
    try {
      this.socket.destroy();
    } catch (_) {}
    this.onClose();
  }

  onData(chunk) {
    if (this.closed) return;
    this.buffer = this.buffer.length === 0 ? chunk : Buffer.concat([this.buffer, chunk]);
    if (this.buffer.length > MAX_FRAME_BYTES * 2) {
      this.close();
      return;
    }

    while (this.buffer.length >= 2) {
      const b0 = this.buffer[0];
      const b1 = this.buffer[1];
      const fin = (b0 & 0x80) !== 0;
      const opcode = b0 & 0x0f;
      const masked = (b1 & 0x80) !== 0;
      let payloadLen = b1 & 0x7f;
      let offset = 2;

      if (payloadLen === 126) {
        if (this.buffer.length < 4) return;
        payloadLen = this.buffer.readUInt16BE(2);
        offset = 4;
      } else if (payloadLen === 127) {
        if (this.buffer.length < 10) return;
        const hi = this.buffer.readUInt32BE(2);
        const lo = this.buffer.readUInt32BE(6);
        if (hi !== 0 || lo > MAX_FRAME_BYTES) {
          this.close();
          return;
        }
        payloadLen = lo;
        offset = 10;
      }

      if (payloadLen > MAX_FRAME_BYTES) {
        this.close();
        return;
      }

      const maskLen = masked ? 4 : 0;
      const frameLen = offset + maskLen + payloadLen;
      if (this.buffer.length < frameLen) return;

      let payload = Buffer.allocUnsafe(payloadLen);
      if (masked) {
        const mask0 = this.buffer[offset];
        const mask1 = this.buffer[offset + 1];
        const mask2 = this.buffer[offset + 2];
        const mask3 = this.buffer[offset + 3];
        const dataStart = offset + 4;
        for (let i = 0; i < payloadLen; i++) {
          const m = (i & 3) === 0 ? mask0 : (i & 3) === 1 ? mask1 : (i & 3) === 2 ? mask2 : mask3;
          payload[i] = this.buffer[dataStart + i] ^ m;
        }
      } else {
        this.buffer.copy(payload, 0, offset, offset + payloadLen);
      }

      this.buffer = this.buffer.subarray(frameLen);

      if (opcode === 0x8) {
        this.close();
        return;
      }
      if (opcode === 0x9) {
        this.sendPong(payload);
        continue;
      }
      if (opcode === 0xA) {
        this.lastPong = Date.now();
        continue;
      }

      if (opcode === 0x1 || opcode === 0x2) {
        this.fragOpcode = opcode;
        this.fragChunks = [payload];
      } else if (opcode === 0x0) {
        this.fragChunks.push(payload);
      } else {
        continue;
      }

      if (fin) {
        const full = this.fragChunks.length === 1 ? this.fragChunks[0] : Buffer.concat(this.fragChunks);
        this.fragChunks = [];
        if (this.fragOpcode === 0x1) {
          this.handleTextMessage(full.toString('utf8'));
        }
      }
    }
  }

  handleTextMessage(raw) {
    let msg;
    try {
      msg = JSON.parse(raw);
    } catch (_) {
      return;
    }
    if (!msg || typeof msg.op !== 'string') return;

    if (msg.op === 'relay_host') {
      detachFromRoom(this);
      const code = generateRoomCode();
      const version = typeof msg.version === 'string' ? msg.version.trim().slice(0, 24) : '';
      const room = {
        code,
        version,
        host: this,
        clients: new Map(),
        nextPeerId: 1,
        createdAt: Date.now(),
        lastActivity: Date.now(),
      };
      rooms.set(code, room);
      this.roomCode = code;
      this.isHost = true;
      this.peerId = 0;
      this.sendJson({ op: 'relay_hosted', code, peerId: 0, version });
      console.log(`[Relay] Hosted room ${code} v=${version || 'none'} (total rooms: ${rooms.size})`);
      return;
    }

    if (msg.op === 'relay_join') {
      detachFromRoom(this);
      const code = String(msg.code || '').trim().toUpperCase();
      const room = rooms.get(code);
      if (!room || !room.host || room.host.closed) {
        this.sendJson({ op: 'relay_error', reason: `Không tìm thấy phòng mã ${code}` });
        return;
      }
      const clientVer = typeof msg.version === 'string' ? msg.version.trim().slice(0, 24) : '';
      if (room.version && room.version !== clientVer) {
        const cliLabel = clientVer || 'cũ';
        this.sendJson({
          op: 'relay_error',
          code: 'version_mismatch',
          version: room.version,
          reason: `Phiên bản game không khớp (Bạn: v${cliLabel} · Chủ phòng: v${room.version}). Vui lòng cập nhật bản mới!`,
        });
        console.log(`[Relay] Rejected join to ${code}: version mismatch (client=${cliLabel}, host=${room.version})`);
        return;
      }
      if (1 + room.clients.size >= MAX_PLAYERS_PER_ROOM) {
        this.sendJson({ op: 'relay_error', reason: `Phòng ${code} đã đủ 4/4 người chơi` });
        return;
      }
      const peerId = room.nextPeerId++;
      this.roomCode = code;
      this.isHost = false;
      this.peerId = peerId;
      room.clients.set(peerId, this);
      room.lastActivity = Date.now();

      this.sendJson({ op: 'relay_joined', code, peerId });
      room.host.sendJson({
        op: 'join',
        peerId,
        name: String(msg.name || 'Hunter').slice(0, 24),
        classId: Number(msg.classId || 0),
        buildId: Number(msg.buildId || 0),
        level: Number(msg.level || 1),
        ready: Boolean(msg.ready),
      });
      console.log(`[Relay] Peer #${peerId} joined room ${code} (${1 + room.clients.size}/4)`);
      return;
    }

    if (msg.op === 'relay_ping') {
      this.sendJson({ op: 'relay_pong', ts: msg.ts || 0 });
      return;
    }

    // In-room forwarding (Host <-> Clients)
    if (!this.roomCode) return;
    const room = rooms.get(this.roomCode);
    if (!room) return;
    room.lastActivity = Date.now();

    if (this.isHost) {
      const targetPeer = typeof msg.targetPeerId === 'number' ? msg.targetPeerId : -1;
      if (targetPeer > 0) {
        const dest = room.clients.get(targetPeer);
        if (dest && !dest.closed) dest.sendRawText(raw);
      } else {
        for (const client of room.clients.values()) {
          if (!client.closed) client.sendRawText(raw);
        }
      }
    } else {
      // Stamp verified sender peerId so clients cannot spoof another peer
      if (room.host && !room.host.closed) {
        msg.peerId = this.peerId;
        room.host.sendJson(msg);
      }
    }
  }

  onClose() {
    this.closed = true;
    allPeers.delete(this);
    detachFromRoom(this);
  }
}

function detachFromRoom(peer) {
  if (!peer.roomCode) return;
  const code = peer.roomCode;
  const room = rooms.get(code);
  peer.roomCode = null;
  if (!room) return;

  if (peer.isHost && room.host === peer) {
    rooms.delete(code);
    for (const client of room.clients.values()) {
      client.roomCode = null;
      client.sendJson({ op: 'relay_host_left', reason: 'Chủ phòng đã đóng kết nối.' });
    }
    room.clients.clear();
    console.log(`[Relay] Closed room ${code} (host disconnected, rooms left: ${rooms.size})`);
  } else {
    room.clients.delete(peer.peerId);
    if (room.host && !room.host.closed) {
      room.host.sendJson({ op: 'peer_left', peerId: peer.peerId });
    }
    console.log(`[Relay] Peer #${peer.peerId} left room ${code}`);
  }
}

const server = http.createServer((req, res) => {
  if (req.url === '/health' || req.url === '/') {
    const body = JSON.stringify({
      service: 'abyssal-dungeon-relay',
      ok: true,
      protocol: 2,
      rooms: rooms.size,
      peers: allPeers.size,
      uptimeSec: Math.floor(process.uptime()),
    });
    res.writeHead(200, { 'Content-Type': 'application/json', 'Access-Control-Allow-Origin': '*' });
    res.end(body);
    return;
  }
  res.writeHead(404);
  res.end('Not Found');
});

server.on('upgrade', (req, socket) => {
  const key = req.headers['sec-websocket-key'];
  if (!key) {
    socket.write('HTTP/1.1 400 Bad Request\r\n\r\n');
    socket.destroy();
    return;
  }
  const accept = crypto.createHash('sha1').update(key + WS_GUID).digest('base64');
  socket.write(
    'HTTP/1.1 101 Switching Protocols\r\n' +
    'Upgrade: websocket\r\n' +
    'Connection: Upgrade\r\n' +
    `Sec-WebSocket-Accept: ${accept}\r\n\r\n`
  );
  new Peer(socket);
});

// Heartbeat & stale room cleanup every 25s
setInterval(() => {
  const now = Date.now();
  for (const peer of allPeers) {
    if (now - peer.lastPong > 90000) {
      peer.close();
    } else {
      peer.sendPing();
    }
  }
  for (const [code, room] of rooms.entries()) {
    if (now - room.lastActivity > 3600000) {
      if (room.host) room.host.close();
      rooms.delete(code);
    }
  }
}, 25000).unref();

server.listen(PORT, HOST, () => {
  console.log(`[Abyssal Relay] Listening on ws://${HOST}:${PORT} (health: http://${HOST}:${PORT}/health)`);
});
