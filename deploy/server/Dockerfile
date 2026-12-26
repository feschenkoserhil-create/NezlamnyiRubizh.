FROM ubuntu:24.04
RUN apt-get update && apt-get install -y --no-install-recommends ca-certificates libatomic1 libgcc-s1 libstdc++6 && rm -rf /var/lib/apt/lists/*
WORKDIR /game
COPY build/ ./
RUN chmod +x ./*.x86_64 && test -d ./NezlamnyiRubizhServer_Data
EXPOSE 7777/udp
ENTRYPOINT ["./run-server.sh"]
