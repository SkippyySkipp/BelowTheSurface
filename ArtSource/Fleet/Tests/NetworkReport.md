# Below the Surface multiplayer verification

## Findings and changes

The local branch was behind Jimmy’s c702a53. The working copy still sent 10 Hz JSON over Steam. Main was fast-forwarded to that revision and the local gameplay changes were integrated on top. All players need the same version. The atmosphere update uses Steam lobby and gameplay version 37, LAN version 36 and dedicated engine version 31. The ascent hunter uses the existing predator fields. Personal sights and sounds stay on the observing client.

- Preserved Steam Networking Sockets and Datagram Relay, 20 Hz unreliable world updates, reliable ordered commands and purchases, local movement prediction with replay of unacknowledged inputs during reconciliation, buffered boat, climb, fish, drop and predator movement, and the guest F4 display.
- The old jitter estimate could treat missing snapshots as timing noise. Playback now uses actual host timestamp differences and reserves extra time after underruns. Server movement uses elapsed-time credit and only acknowledges accepted steps.
- The packet now carries both vessels, crew IDs, habitat locks, light settings, hazards, recovery and repair state, migration courses and the expedition seed. Fish presentation coordinates use centimetres near the lead boat and full floats at distance. Catch validation stays on the host. Oversized Steam worlds use 8 KiB unreliable blocks, with only the newest incomplete world retained.
- Public LAN and dedicated broadcasts exclude inventory fields. Reliable personal updates carry bags, journal, tutorial progress and cargo. Shared purchases check population, boat revision, player revision, cargo revision, station, price and balance. Each boat has independent upgrades, winch, rescue queue and habitat.
- Both boats use the existing seven-light terrain budget, prioritizing nearby lights. Floor geometry streams up to 49 tiles instead of 124. A bounded 128 by 128 vertex cache serves repeated fish and movement queries. Region guidance refreshes at most every 0.15 s. High detail presets are unchanged.

## Measured payloads

Unity Editor 6000.7.0f1, synthetic fixtures from NetworkCheck.cs. Jimmy’s encoder ran on the same inputs and omits newer state. The JSON column measures the current LAN world alone. The earlier local JSON fixture for four divers and 90 fish measured 21,585 bytes. Jimmy’s representative 3.6 KB baseline reproduced at 3,626 bytes.

| Divers | Fish | Active habitats and migration | JSON bytes | Jimmy bytes | New Steam bytes | Steam kB/s per guest before → after |
| ---: | ---: | --- | ---: | ---: | ---: | ---: |
| 2 | 45 | No | 11,327 | 1,978 | 1,496 | 39.56 → 29.92 |
| 4 | 90 | No | 20,607 | 3,626 | 2,717 | 72.52 → 54.34 |
| 4 | 90 | Yes | 20,638 | 3,626 | 2,789 | 72.52 → 55.78 |
| 4 | 380 | Yes | 68,205 | 11,746 | 7,429 | 234.92 → 148.58 |
| 4 | 650 | Yes | 112,695 | 19,306 | 11,749 | 386.12 → 234.98 |
| 6 | 150 | Yes | 32,415 | unsupported | 4,139 | 82.78 |

Estimates multiply bytes by 20 updates/s using decimal kB. Four-player host world upload for three guests falls from 217.56 to 163.02 kB/s without habitats or 167.34 with them. At six players and 150 fish, five guests require about 413.90 kB/s. Excludes transport, retransmission, voice, private transactions and 9 bytes per oversized block. A 3,900-fish stress fixture round-tripped 84,723 bytes in reverse block order. This tests the codec, not a sustainable live rate.

Movement fell from 394 bytes of current JSON to 30 binary bytes, or 11.82 to 0.90 kB/s at 30 commands/s. Mono voice changed from 1,033 to 521 bytes per 512 samples at 16 kHz using μ-law, about 32.28 to 16.28 kB/s per continuous talker before relay fan-out.

## Tests and remaining work

NetworkCheck ran 48 paired 60-second playback simulations. Host rates were 30 and 60 FPS, guest rates 60 and 180 FPS. Each run added 0–38 ms of irregular delay and occasional 69 ms spikes. Values show the mean percentage of guest frames that reached the latest available snapshot after a two-second warmup. This measures buffer starvation. It does not measure GPU frame time, round-trip action delays or real packet loss.

| Simulated RTT | 1% loss before → after | 3% loss | 5% loss |
| --- | --- | --- | --- |
| 50 ms | 0.012 → 0.000 | 0.036 → 0.000 | 0.062 → 0.000 |
| 100 ms | 0.007 → 0.000 | 0.043 → 0.000 | 0.371 → 0.072 |
| 150 ms | 0.000 → 0.000 | 0.007 → 0.000 | 0.055 → 0.000 |
| 200 ms | 0.000 → 0.000 | 0.045 → 0.000 | 0.151 → 0.000 |

Unity compiled in an isolated copy with no C# or shader errors. FleetCheck passed 1,338 assertions across 18 hulls, seeded shelves, rescue, habitat, medical, wildlife, six simulated seats, second-crew guest placement, duplicate rejection, reconnect, concurrent upgrade requests and private data boundaries. After the shallow fish distribution change, all 57 targeted crew checks passed, including actual added fish and observer assignment for both vessels. The Editor logged an unrelated UnityEditor.Search.SearchDatabase exception at startup and lifecycle warnings. A separate local WebSocket gateway test used a mock engine and six sockets, checked the seventh was rejected, replaced a disconnected client and verified private and broadcast routing.

Use two physical machines with distinct Steam accounts to test real relay routing, late join under load, hands and ropes during boarding, vacuum feedback, pressure rescue, weather and headset quality. Check six real clients with both crews spread out and searchlights and propellers active. F4 shows guest FPS, update rate, jitter, buffer and stalls. Steam also reports ping when available, payload rates, snapshot bytes, sequence gaps and corrections above 2 cm. Gaps include skipped and reordered updates. Measure frame times, allocations and GPU load at 1080p on a GTX 1650. These hardware and live Steam checks remain unverified.

## Expedition tuning

Cooperative now seats up to six divers on one vessel. A successful suit purchase shares the unlocked tier with the crew at no extra charge. Competitive keeps one boat per diver and individual suits. Visitors return home as the anchor lifts. Every additional diver increases shared prices by 15% of base, rounded up. Suits retain their listed prices, as do personal food, tools, storage and other personal upgrades. Shared prices cover hulls, winch and rescue gear, refrigeration, habitat, lights, propellers and hull repair stock.

Each extra diver adds a quarter of the configured roaming slots per zone, rounded up. Predator cooldowns divide by 1 + 0.2 per extra diver. At six players eligible sharks, eels and anglers recover in half the solo interval. The existing single active hunt limit, protection windows and biome rules remain in place.
