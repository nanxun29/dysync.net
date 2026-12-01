#!/usr/bin/env bash
set -euo pipefail
IMAGE_REF=${1:?usage: smoke-docker-image.sh image architecture version}
EXPECTED_ARCH=${2:?architecture is required}
EXPECTED_VERSION=${3:?version is required}
SMOKE_NAME="dysync-release-smoke-${GITHUB_RUN_ID:-local}-${GITHUB_RUN_ATTEMPT:-1}-${EXPECTED_ARCH}-$$"
cleanup() {
    result=$?
    if [ "$result" -ne 0 ]; then docker logs "$SMOKE_NAME" 2>/dev/null || true; fi
    docker rm -fv "$SMOKE_NAME" >/dev/null 2>&1 || true
}
trap cleanup EXIT
test "$(docker image inspect --format '{{.Architecture}}' "$IMAGE_REF")" = "$EXPECTED_ARCH"
docker run -d --name "$SMOKE_NAME" -p 127.0.0.1::10101 "$IMAGE_REF" >/dev/null
host_port=$(docker port "$SMOKE_NAME" 10101/tcp | sed -n 's/.*://p' | head -n 1)
test -n "$host_port"
check_ready() {
    local attempt
    for attempt in $(seq 1 60); do
        if curl --silent --fail "http://127.0.0.1:$host_port/" >/dev/null; then return 0; fi
        [ "$(docker inspect --format '{{.State.Running}}' "$SMOKE_NAME")" = true ] || return 1
        if [ "$attempt" -eq 60 ]; then return 1; fi
        sleep 2
    done
    return 1
}
check_ready
docker exec "$SMOKE_NAME" cat /app/appsettings.json |
    python3 -c 'import json,sys; c=json.load(sys.stdin); assert c["deploy"]=="docker"; assert c["tagName"]==sys.argv[1]' "$EXPECTED_VERSION"
docker exec "$SMOKE_NAME" ffmpeg -version >/dev/null
docker exec "$SMOKE_NAME" ffprobe -version >/dev/null
docker restart "$SMOKE_NAME" >/dev/null
# Docker may assign a new ephemeral host port when the container restarts.
host_port=$(docker port "$SMOKE_NAME" 10101/tcp | sed -n 's/.*://p' | head -n 1)
test -n "$host_port"
check_ready
printf 'Docker startup/restart verified: %s (%s, version %s)\n' "$IMAGE_REF" "$EXPECTED_ARCH" "$EXPECTED_VERSION"
