#!/usr/bin/env bash
set -euo pipefail
image_ref="${1:?image reference required}"
# A stalled layer must not occupy the entire release job. Finished blobs are reused.
for attempt in 1 2 3 4; do
  echo "Registry push attempt $attempt/4: $image_ref"
  if timeout --signal=TERM --kill-after=30s 15m docker push "$image_ref"; then
    exit 0
  fi
  echo "Push failed or timed out; retrying with already uploaded layers."
  sleep 15
done
echo "Registry upload failed after four bounded attempts." >&2
exit 1
