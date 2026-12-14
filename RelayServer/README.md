# Abyssal Dungeon 3D — Online Relay Server

Zero-dependency Node.js RFC 6455 WebSocket Room-Code Relay Server for 2–4 player Internet co-op.

## Run Locally (Testing / LAN)
```bash
node server.js
```
Listens on `ws://0.0.0.0:8787` (`GET /health` returns JSON status).

## Deploy Publicly to Internet (Zero VPN / Zero Port Forward)
1. **Railway**: Connect or deploy the `RelayServer/` folder → Railway auto-detects `package.json` (`npm start`) and gives a public TLS domain (`https://your-relay.up.railway.app`).
2. **Render / Fly.io / VPS**: Run `node server.js` (reads `PORT` env automatically).
3. In Abyssal Dungeon 3D **Lobby**, paste `wss://your-relay.up.railway.app` into the Relay URL box (saved automatically in `PlayerPrefs`), click **Tạo Phòng Online**, copy the 6-character **Mã Phòng**, and send it to friends!
