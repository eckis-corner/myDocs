# Spike M7.0: der echte Worker plus Python-UNO, um Verzeichnisse und Felder vor dem PDF zu aktualisieren.
# Build: docker build -t mydocs-worker-spike tools/spikes/m7-pdf/docker   (braucht mydocs-worker:dev)
FROM mydocs-worker:dev
USER root
RUN apt-get update \
    && apt-get install -y --no-install-recommends python3-uno \
    && rm -rf /var/lib/apt/lists/*
COPY convert.py /opt/spike/convert.py
USER $APP_UID
