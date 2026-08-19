#!/usr/bin/env python3
"""WS event capture - runs until killed, prints each message."""
import asyncio, sys, json
import websockets

URL = sys.argv[1]

async def main():
    async with websockets.connect(URL) as ws:
        print("WS_CONNECTED", flush=True)
        try:
            async for msg in ws:
                d = json.loads(msg)
                print(f"WS_EVENT {d.get('type')} {json.dumps(d.get('data'))[:200]}", flush=True)
        except Exception as e:
            print(f"WS_ERROR {e}", flush=True)

asyncio.run(main())
