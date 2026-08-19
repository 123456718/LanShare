"""
Simulate two clients (PC + App) connecting via LAN.
PC opens a WS. App opens a WS. Both subscribe to /ws.
Then:
  1. App sends text  → PC's WS should receive text.created
  2. PC sends text   → App's WS should receive text.created
  3. App uploads a file (init + chunks + complete) → PC receives file.created/progress/completed
  4. PC deletes the file → App receives file.deleted
  5. App downloads it (before delete) → verify sha
"""
import asyncio, json, hashlib, os
import aiohttp
import websockets

BASE = "http://localhost:54729"
WS   = "ws://localhost:54729/ws"

async def collect_ws(name, events, ready):
    async with websockets.connect(WS) as ws:
        print(f"[{name}] WS connected", flush=True)
        ready.set()
        try:
            while True:
                msg = json.loads(await ws.recv())
                events.append(msg)
                print(f"[{name}] recv {msg['type']} data={json.dumps(msg['data'])[:120]}", flush=True)
        except Exception as e:
            print(f"[{name}] closed: {e}", flush=True)

async def main():
    pc_events, app_events = [], []
    pc_ready, app_ready = asyncio.Event(), asyncio.Event()
    pc_task  = asyncio.create_task(collect_ws("PC",  pc_events,  pc_ready))
    app_task = asyncio.create_task(collect_ws("App", app_events, app_ready))
    await asyncio.wait_for(asyncio.gather(pc_ready.wait(), app_ready.wait()), timeout=5)
    await asyncio.sleep(0.3)  # tolerate late upgrade

    async with aiohttp.ClientSession() as s:
        # ---- 1) App -> text ----
        print("\n=== [test] App 发送文本 ===")
        async with s.post(f"{BASE}/api/texts", json={"content":"hi from app","fromDevice":"App"}) as r:
            t_from_app = await r.json()
        await asyncio.sleep(0.5)
        assert any(e["type"]=="text.created" and e["data"]["id"]==t_from_app["id"] for e in pc_events), \
            "PC did not receive text.created from App"
        print("  ✓ PC 收到 text.created")

        # ---- 2) PC -> text ----
        print("\n=== [test] PC 发送文本 ===")
        async with s.post(f"{BASE}/api/texts", json={"content":"hi from pc","fromDevice":"PC"}) as r:
            t_from_pc = await r.json()
        await asyncio.sleep(0.5)
        assert any(e["type"]=="text.created" and e["data"]["id"]==t_from_pc["id"] for e in app_events), \
            "App did not receive text.created from PC"
        print("  ✓ App 收到 text.created")

        # ---- 3) App -> file ----
        print("\n=== [test] App 上传文件(1.5MB, 分块) ===")
        payload = os.urandom(1_500_000)
        sha_up = hashlib.sha256(payload).hexdigest()
        async with s.post(f"{BASE}/api/files/init",
                          json={"name":"payload.bin","size":len(payload),"fromDevice":"App"}) as r:
            init = await r.json()
        fid = init["id"]
        CHUNK = 500_000
        for off in range(0, len(payload), CHUNK):
            async with s.put(f"{BASE}/api/files/{fid}/chunk?offset={off}",
                             data=payload[off:off+CHUNK]) as r:
                assert r.status == 200, f"chunk failed at {off}"
        async with s.post(f"{BASE}/api/files/{fid}/complete") as r:
            done = await r.json()
        assert done["status"] == "done"
        print(f"  ✓ 上传完成 status=done size={done['size']}")

        await asyncio.sleep(0.5)
        # PC should have seen created + 3 progress + completed
        pc_types = [e["type"] for e in pc_events if e["type"].startswith("file.") and e["data"].get("id")==fid]
        assert "file.created"   in pc_types, f"PC 未收到 file.created; got {pc_types}"
        assert "file.progress"  in pc_types, f"PC 未收到 file.progress; got {pc_types}"
        assert "file.completed" in pc_types, f"PC 未收到 file.completed; got {pc_types}"
        n_prog = pc_types.count("file.progress")
        print(f"  ✓ PC 收到 file.created + {n_prog}×file.progress + file.completed")

        # ---- 4) PC downloads (verify byte-for-byte) ----
        print("\n=== [test] PC 下载 App 上传的文件 ===")
        async with s.get(f"{BASE}/api/files/{fid}") as r:
            body = await r.read()
        sha_down = hashlib.sha256(body).hexdigest()
        assert sha_up == sha_down, f"sha mismatch! up={sha_up} down={sha_down}"
        print(f"  ✓ sha256 一致 ({sha_up[:16]}…)")

        # ---- 5) PC deletes -> App gets file.deleted ----
        print("\n=== [test] PC 删除文件 ===")
        async with s.delete(f"{BASE}/api/files/{fid}") as r:
            assert r.status == 200
        await asyncio.sleep(0.5)
        assert any(e["type"]=="file.deleted" and e["data"]["id"]==fid for e in app_events), \
            "App did not receive file.deleted"
        print("  ✓ App 收到 file.deleted")

        # ---- 6) App tries to download deleted -> 404 ----
        async with s.get(f"{BASE}/api/files/{fid}") as r:
            assert r.status == 404
        print("  ✓ 删除后 App 下载返回 404")

    pc_task.cancel(); app_task.cancel()
    print("\n════════════════════════════════")
    print("✅ 全部通过:PC ↔ App 双向文本 + 文件传输、实时事件同步 OK")

asyncio.run(main())
