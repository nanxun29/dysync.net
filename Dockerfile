ARG NODE_IMAGE=node:22-bookworm-slim
ARG DOTNET_SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:6.0
ARG DOTNET_RUNTIME_IMAGE=mcr.microsoft.com/dotnet/aspnet:6.0-bookworm-slim

FROM ${NODE_IMAGE} AS frontend-build
ARG SOURCE_DATE_EPOCH
ARG VITE_BUILD_TIMESTAMP
ENV VITE_BUILD_TIMESTAMP=${VITE_BUILD_TIMESTAMP}
WORKDIR /src/app
COPY app/package.json app/pnpm-lock.yaml app/pnpm-workspace.yaml ./
RUN npx --yes pnpm@11.28.11 install --frozen-lockfile
COPY app/ ./
RUN npm run build

FROM ${DOTNET_SDK_IMAGE} AS publish
ARG APP_VERSION
WORKDIR /src
COPY dy.net.csproj dy.net.sln ./
COPY lib/ ./lib/
RUN dotnet restore dy.net.csproj --disable-parallel
COPY . ./
COPY --from=frontend-build /src/app/dist/ ./app/dist/
RUN set -eu; \
    version="${APP_VERSION:-$(sed -n 's/.*<Version>\([^<]*\)<\/Version>.*/\1/p' dy.net.csproj | head -n 1)}"; \
    dotnet publish dy.net.csproj -c Release --no-restore \
      -p:Version="$version" -p:AssemblyVersion="$version.0" -p:FileVersion="$version.0" \
      -p:DebugType=None -p:DebugSymbols=false -o /out /maxcpucount:1; \
    sed -i -E "s/(\"deploy\"[[:space:]]*:[[:space:]]*)\"[^\"]*\"/\1\"docker\"/; s/(\"tagName\"[[:space:]]*:[[:space:]]*)\"[^\"]*\"/\1\"$version\"/" /out/appsettings.json

FROM ${DOTNET_RUNTIME_IMAGE}
ARG TARGETARCH
RUN set -eu; \
    intel_driver=""; \
    if [ "$TARGETARCH" = amd64 ]; then intel_driver=intel-media-va-driver; fi; \
    for source in /etc/apt/sources.list /etc/apt/sources.list.d/*.sources /etc/apt/sources.list.d/*.list; do \
        if [ -f "$source" ]; then sed -i 's|http://deb.debian.org|https://deb.debian.org|g' "$source"; fi; \
    done; \
    apt-get -o Acquire::Retries=5 update \
    && apt-get -o Acquire::Retries=5 install -y --no-install-recommends ca-certificates curl ffmpeg $intel_driver mesa-va-drivers vainfo unzip fontconfig \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY fonts.zip /tmp/dysync-fonts.zip
RUN unzip -oq /tmp/dysync-fonts.zip -d /usr/local/share/fonts/dysync && fc-cache -f && rm /tmp/dysync-fonts.zip
COPY --from=publish /out/ ./
ENV ASPNETCORE_URLS=http://0.0.0.0:10101 \
    DYSYNC_LISTEN_URL=http://0.0.0.0:10101 \
    TZ=Asia/Shanghai
VOLUME ["/data"]
EXPOSE 10101
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
  CMD curl -fsS http://127.0.0.1:10101/ >/dev/null || exit 1
ARG BUILD_TIME=""
ARG CHANGELOG=""
ENV DYSYNC_BUILD_TIME=${BUILD_TIME}
ENV DYSYNC_CHANGELOG=${CHANGELOG}
LABEL net.dysync.build-time=${BUILD_TIME}
LABEL net.dysync.changelog="${CHANGELOG}"
ENTRYPOINT ["dotnet", "dy.net.dll", "/data"]
