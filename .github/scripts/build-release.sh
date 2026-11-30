#!/usr/bin/env bash
set -euo pipefail

target=${1:?Specify docker-amd64, docker-arm64, or fpk-amd64}
version=${2:?Specify the release version}
output=${3:?Specify an absolute output directory}
[[ $version =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]
[[ $output = /* && ! -e $output ]]

case "$target" in
  docker-amd64) rid=linux-x64; dockerfile=Dockerfile; settings=appsettings.json ;;
  docker-arm64) rid=linux-arm64; dockerfile=Dockerfile-arm; settings=appsettings-arm.json ;;
  fpk-amd64) rid=linux-x64; settings=appsettings.json ;;
  *) echo "Unsupported release target: $target" >&2; exit 1 ;;
esac

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
if [[ $target == fpk-amd64 ]]; then
  dotnet publish dy.net.csproj -c Release -r "$rid" --self-contained true \
    -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o "$work/server"
else
  dotnet publish dy.net.csproj -c Release -r "$rid" --self-contained false -o "$work/server"
fi

server="$work/server"
rm -f "$server"/{Dockerfile,Dockerfile-arm,build-all.ps1,appsettings-arm.json,*.pdb}
mkdir -p "$server/app" "$server/mp3" "$server/mp3_0"
cp -a app/dist "$server/app/"
for dir in mp3 mp3_0; do
  cp "$dir/silent_10.mp3" "$server/$dir/"
done
test -s "$server/app/dist/index.html"

mkdir -p "$output"
if [[ $target == docker-* ]]; then
  sed -E "s/^([[:space:]]*\"tagName\":[[:space:]]*)\"[^\"]*\"/\1\"v$version\"/" "$settings" > "$server/appsettings.json"
  cp "$dockerfile" "$server/Dockerfile"
  mv "$server" "$output/context"
  exit
fi

sed -E -e 's/^([[:space:]]*"deploy":[[:space:]]*)"docker"/\1"fn"/' \
  -e "s/^([[:space:]]*\"fnVersion\":[[:space:]]*)\"[^\"]*\"/\1\"$version\"/" "$settings" > "$server/appsettings.json"
test -x "$server/dy.net"

# Use the fnOS metadata, lifecycle hooks, and desktop assets linked by the README.
# Only the current checkout's published server is included as the application payload.
template="$work/template"
git init -q "$template"
git -C "$template" fetch -q --depth=1 https://github.com/jianzhichu/FnDepot.git 46ed64377dd56d8aef690801bf2262f5e03ebc23
git -C "$template" show FETCH_HEAD:dy.net/dy.net.fpk > "$work/template.fpk"

package="$work/package"
payload="$work/payload"
mkdir -p "$package" "$payload"
tar -xzf "$work/template.fpk" -C "$package" --no-same-owner --no-same-permissions \
  app.tgz cmd config ICON.PNG ICON_256.PNG manifest wizard
tar -xzf "$package/app.tgz" -C "$payload" --no-same-owner --no-same-permissions ui www config
find "$payload" -name .DS_Store -delete
mv "$server" "$payload/server"
rm "$package/app.tgz"
chmod 755 "$package"/cmd/*
tar -czf "$package/app.tgz" -C "$payload" config server ui www
checksum=$(md5sum "$package/app.tgz" | cut -d ' ' -f 1)
sed -i -E -e 's/\r$//' \
  -e "s/^(version[[:space:]]*=[[:space:]]*).*/\1$version/" \
  -e "s/^(checksum[[:space:]]*=[[:space:]]*).*/\1$checksum/" "$package/manifest"
tar -czf "$output/dy.net-${version}-amd64.fpk" -C "$package" \
  app.tgz cmd config ICON.PNG ICON_256.PNG manifest wizard
