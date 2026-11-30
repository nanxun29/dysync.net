FROM mcr.microsoft.com/dotnet/aspnet:6.0-bookworm-slim
WORKDIR /app
EXPOSE 10101

RUN printf '%s\n' \
      "deb https://deb.debian.org/debian bookworm main contrib non-free non-free-firmware" \
      "deb https://deb.debian.org/debian bookworm-updates main contrib non-free non-free-firmware" \
      "deb https://deb.debian.org/debian-security bookworm-security main contrib non-free non-free-firmware" \
      > /etc/apt/sources.list && \
    rm -f /etc/apt/sources.list.d/debian.sources && \
    apt-get -o Acquire::Retries=5 update && \
    apt-get -o Acquire::Retries=5 install -y --no-install-recommends ffmpeg intel-media-va-driver-non-free mesa-va-drivers vainfo && \
    ffmpeg -version && \
    rm -rf /var/lib/apt/lists/*

COPY . .
ENV ASPNETCORE_URLS=http://*:10101
ENV TZ=Asia/Shanghai
ENTRYPOINT ["dotnet", "dy.net.dll"]
