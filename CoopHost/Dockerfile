FROM node:24-bookworm-slim
RUN apt-get update && apt-get install -y --no-install-recommends libatomic1 libgcc-s1 libstdc++6 \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci --omit=dev
COPY gateway.mjs ./
COPY --chown=node:node Build/ ./game/
RUN chmod 755 game/BelowTheSurfaceServer
USER node
ENV COOP_UNITY_EXECUTABLE=/app/game/BelowTheSurfaceServer
EXPOSE 10000
CMD ["node", "gateway.mjs"]
