#!/usr/bin/env bash
set -euo pipefail

package=${1:?Specify the FPK file}
repository=${2:?Specify the repository name}
: "${OPENLIST_USERNAME:?Missing OPENLIST_USERNAME}"
: "${OPENLIST_PASSWORD:?Missing OPENLIST_PASSWORD}"

base=https://openlist.nxsir.cn
api() {
  curl --silent --show-error --fail --connect-timeout 20 --max-time 900 "$@"
}
if ! token=$(
  jq -nc '{username: env.OPENLIST_USERNAME, password: env.OPENLIST_PASSWORD}' |
    api -H 'Content-Type: application/json' --data-binary @- "$base/api/auth/login" |
    jq -er 'select(.code == 200) | .data.token | select(type == "string" and length > 0)'
); then
  echo 'OpenList login did not return a token.' >&2
  exit 1
fi
if [[ ${GITHUB_ACTIONS:-} == true ]]; then
  printf '::add-mask::%s\n' "$token"
fi

post_path() {
  jq -nc --arg path "$2" '{path: $path}' |
    api -H "Authorization: $token" -H 'Content-Type: application/json' \
      --data-binary @- "$base/api/fs/$1"
}

path=/yidongpan
for segment in 构建产物 "$repository" dy.net fnos amd64; do
  path="$path/$segment"
  if post_path get "$path" | jq -e '.code == 200 and .data.is_dir == true' >/dev/null; then
    continue
  fi
  if ! post_path mkdir "$path" | jq -e '.code == 200' >/dev/null; then
    # Another release may have created the directory after the lookup.
    if ! post_path get "$path" | jq -e '.code == 200 and .data.is_dir == true' >/dev/null; then
      echo "OpenList could not access or create $path" >&2
      exit 1
    fi
  fi
done

remote_path="$path/$(basename "$package")"
encoded_path=$(jq -nr --arg path "$remote_path" '$path | split("/") | map(@uri) | join("/")')
if ! api -H "Authorization: $token" -H "File-Path: $encoded_path" \
  -H 'As-Task: false' --upload-file "$package" "$base/api/fs/put" |
  jq -e '.code == 200' >/dev/null; then
  echo "OpenList rejected upload to $remote_path" >&2
  exit 1
fi
printf 'Uploaded %s\n' "$remote_path"
