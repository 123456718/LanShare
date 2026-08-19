#!/usr/bin/env bash
# Full-flow test: init → chunk×N → complete → list → download → preview → delete
# Also opens a WS in background and captures broadcast events.
set -e
BASE=http://localhost:58874
WORK=/tmp/lanshare-test
mkdir -p "$WORK"
cd "$WORK"

echo "=== 0. build test file (2.5MB, verifiable content) ==="
# 2.5MB file: content is a repeated pattern so we can verify byte-for-byte on download
python -c "
import os
data = (b'ABCDEFGHIJKLMNOP' * 64) * 2560  # 16*64 = 1024 bytes per row * 2560 = 2.56MB
open('sample.bin','wb').write(data)
print('size =', len(data))
print('sha256 =')
import hashlib
print(hashlib.sha256(data).hexdigest())
"
ORIG_SHA=$(sha256sum sample.bin | awk '{print $1}')
SIZE=$(stat -c%s sample.bin)
echo "size=$SIZE sha=$ORIG_SHA"

echo
echo "=== 1. WS listener (background) ==="
# python websocket-client not guaranteed. Use a small python script with pure sockets? Easier: skip WS, poll via /api/files.
# But we DO want to verify WS events, per spec. Use python's websockets if available.
python -c "import websockets" 2>/dev/null && HAS_WS=1 || HAS_WS=0
echo "HAS_WS=$HAS_WS"