import { spawn } from 'node:child_process';
import { timingSafeEqual } from 'node:crypto';
import { createServer } from 'node:http';
import { WebSocket, WebSocketServer } from 'ws';

const joinCode = process.env.COOP_JOIN_CODE;
if (!/^[A-Za-z0-9_-]{12,96}$/.test(joinCode ?? '')) {
  throw new Error('Set COOP_JOIN_CODE to a private code of 12–96 letters, numbers, underscores, or hyphens.');
}

const port = Number(process.env.PORT ?? 10000);
const enginePort = Number(process.env.COOP_ENGINE_PORT ?? 10001);
const authorization = Buffer.from(`Bearer ${joinCode}`);
const players = new Map();
let engine;
let nextPeer = 0;
let unity;

const publicSockets = new WebSocketServer({ noServer: true, maxPayload: 2048 });
const engineSockets = new WebSocketServer({ noServer: true, maxPayload: 128 * 1024 });

function reject(socket, status) {
  socket.end(`HTTP/1.1 ${status}\r\nConnection: close\r\nContent-Length: 0\r\n\r\n`);
}

function send(socket, message, disposable = false) {
  if (socket?.readyState !== WebSocket.OPEN) return;
  // A slow recipient can miss old world frames without affecting other clients.
  if (disposable && socket.bufferedAmount > 32 * 1024) return;
  if (socket.bufferedAmount > 128 * 1024) {
    socket.terminate();
    return;
  }
  socket.send(message, { binary: false });
}

const publicServer = createServer((request, response) => {
  if (request.url !== '/healthz') {
    response.writeHead(404).end();
    return;
  }
  const ready = engine?.readyState === WebSocket.OPEN;
  if (process.env.RENDER_GIT_COMMIT) response.setHeader('X-Game-Revision', process.env.RENDER_GIT_COMMIT);
  response.writeHead(ready ? 200 : 503, { 'Content-Type': 'text/plain' }).end(ready ? 'ready\n' : 'starting\n');
});

publicServer.on('upgrade', (request, socket, head) => {
  if (request.url !== '/play') return reject(socket, '404 Not Found');
  const supplied = Buffer.from(request.headers.authorization ?? '');
  if (supplied.length !== authorization.length || !timingSafeEqual(supplied, authorization)) {
    return reject(socket, '401 Unauthorized');
  }
  if (engine?.readyState !== WebSocket.OPEN) return reject(socket, '503 Service Unavailable');
  if (players.size >= 6) return reject(socket, '409 Conflict');
  publicSockets.handleUpgrade(request, socket, head, player => {
    const peer = ++nextPeer;
    players.set(peer, player);
    player.alive = true;
    let windowStart = Date.now();
    let messages = 0;
    player.on('pong', () => { player.alive = true; });
    player.on('error', () => player.terminate());
    player.on('message', (data, binary) => {
      const now = Date.now();
      if (now - windowStart >= 1000) { windowStart = now; messages = 0; }
      if (binary || ++messages > 60) return player.close(1008, 'Invalid message or rate.');
      if (engine?.readyState !== WebSocket.OPEN) return player.close(1012, 'Game server unavailable.');
      const message = data.toString();
      if (engine.bufferedAmount > 128 * 1024) {
        let command;
        try { command = JSON.parse(message); } catch { return player.close(1008); }
        if (command?.type === 'move') return;
        // Do not terminate the shared engine connection because one player sent
        // an action while the server was backlogged.
        return player.close(1013, 'Server busy. Rejoin in a moment.');
      }
      engine.send(JSON.stringify({ peer, message }), { binary: false });
    });
    player.on('close', () => {
      players.delete(peer);
      if (engine?.readyState === WebSocket.OPEN)
        engine.send(JSON.stringify({ peer, left: true }), { binary: false });
    });
  });
});

const engineServer = createServer((_, response) => response.writeHead(404).end());
engineServer.on('upgrade', (request, socket, head) => {
  if (request.url !== '/engine' || engine) return reject(socket, '403 Forbidden');
  engineSockets.handleUpgrade(request, socket, head, connection => {
    engine = connection;
    connection.on('error', () => connection.terminate());
    connection.on('message', data => {
      let packet;
      try { packet = JSON.parse(data.toString()); } catch { return; }
      if (typeof packet?.message !== 'string' || !Number.isSafeInteger(packet.peer)) return;
      if (packet.peer === 0) {
        for (const player of players.values()) send(player, packet.message, packet.message.startsWith('btsw:'));
      } else {
        send(players.get(packet.peer), packet.message);
      }
    });
    connection.on('close', () => {
      engine = undefined;
      for (const player of players.values()) player.close(1012, 'Game server restarted.');
    });
  });
});

const heartbeat = setInterval(() => {
  for (const player of players.values()) {
    if (!player.alive) player.terminate();
    else { player.alive = false; player.ping(); }
  }
}, 15_000);
heartbeat.unref();

engineServer.listen(enginePort, '127.0.0.1', () => {
  publicServer.listen(port, '0.0.0.0');
  const executable = process.env.COOP_UNITY_EXECUTABLE;
  if (executable) {
    unity = spawn(executable, ['-batchmode', '-nographics', '-coop-server', '-logFile', '-'], {
      stdio: 'inherit', env: { ...process.env, COOP_ENGINE_URL: `ws://127.0.0.1:${enginePort}/engine` }
    });
    unity.on('error', error => { console.error(error.message); process.exit(1); });
    unity.on('exit', code => process.exit(code ?? 1));
  }
});

for (const signal of ['SIGINT', 'SIGTERM']) {
  process.on(signal, () => {
    if (unity) unity.kill('SIGTERM');
    else process.exit(0);
  });
}
