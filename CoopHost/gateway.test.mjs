import { spawn } from 'node:child_process';
import { once } from 'node:events';
import { createServer } from 'node:net';
import { randomBytes } from 'node:crypto';
import assert from 'node:assert/strict';
import test from 'node:test';
import { WebSocket } from 'ws';

const delay = ms => new Promise(resolve => setTimeout(resolve, ms));

async function freePort() {
  const listener = createServer();
  listener.listen(0, '127.0.0.1');
  await once(listener, 'listening');
  const { port } = listener.address();
  await new Promise(resolve => listener.close(resolve));
  return port;
}

async function connect(url, options) {
  const socket = new WebSocket(url, options);
  await once(socket, 'open');
  return socket;
}

test('six participants and one congested recipient leave the engine and other clients healthy', async () => {
  const code = randomBytes(18).toString('hex');
  const port = await freePort();
  const enginePort = await freePort();
  const child = spawn(process.execPath, ['gateway.mjs'], {
    env: { ...process.env, PORT: String(port), COOP_ENGINE_PORT: String(enginePort),
      COOP_JOIN_CODE: code, COOP_UNITY_EXECUTABLE: '' },
    stdio: 'ignore'
  });
  const clients = [];
  let engine;
  try {
    for (let i = 0; i < 50; i++) {
      try { engine = await connect('ws://127.0.0.1:' + enginePort + '/engine'); break; }
      catch { await delay(100); }
    }
    assert.ok(engine, 'engine socket connected');
    let joins = 0, departures = 0;
    engine.on('message', raw => {
      const packet = JSON.parse(raw);
      if (packet.left) departures++;
      else if (JSON.parse(packet.message).type === 'join') joins++;
    });
    const latest = Array(6).fill(-1);
    const notices = Array(6).fill(false);
    const endpoint = 'ws://127.0.0.1:' + port + '/play';
    const auth = { headers: { Authorization: 'Bearer ' + code } };
    for (let i = 0; i < 6; i++) {
      const client = await connect(endpoint, auth);
      clients.push(client);
      client.on('message', raw => {
        const message = raw.toString();
        if (message.startsWith('btsw:')) latest[i] = Number(message.slice(5, 10));
        else if (message === 'reliable') notices[i] = true;
      });
      client.send(JSON.stringify({ type: 'join' }));
    }
    await delay(100);
    assert.equal(joins, 6);
    await assert.rejects(() => connect(endpoint, auth));

    // Pause one underlying socket to reproduce a slow network receiver.
    clients[5]._socket.pause();
    for (let n = 0; n < 450; n++) {
      engine.send(JSON.stringify({
        peer: 0, message: 'btsw:' + String(n).padStart(5, '0') + 'a'.repeat(22000)
      }));
      await delay(1);
    }
    await delay(300);
    engine.send(JSON.stringify({ peer: 0, message: 'btsw:00999' }));
    engine.send(JSON.stringify({ peer: 0, message: 'reliable' }));
    await delay(300);
    for (let i = 0; i < 5; i++) {
      assert.equal(latest[i], 999);
      assert.ok(notices[i]);
      assert.equal(clients[i].readyState, WebSocket.OPEN);
    }
    clients[5]._socket.resume();
    clients[5].terminate();
    await delay(250);
    assert.ok(departures >= 1);
    assert.equal(engine.readyState, WebSocket.OPEN);
    assert.equal((await fetch('http://127.0.0.1:' + port + '/healthz')).status, 200);
  } finally {
    for (const client of clients) client.terminate();
    engine?.terminate();
    child.kill();
  }
});
