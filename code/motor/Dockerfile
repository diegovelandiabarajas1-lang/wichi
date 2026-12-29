# Motor de Wichi: imagen mínima, usuario sin privilegios, datos en /data, trabajo en /workspace.
# Imagen base fijada por huella (reproducible; se actualiza a propósito, no por sorpresa)
FROM node:24-alpine@sha256:116b800c3754b440ee0aa3ed2f20f5bf3d99a554bfd9adeea09ea8017f6e85f5
RUN apk add --no-cache git perl docker-cli && addgroup -S motor && adduser -S motor -G motor \
 && mkdir -p /data /workspace && chown -R motor:motor /data /workspace
WORKDIR /app
COPY package.json ./
COPY src ./src
ENV NODE_ENV=production \
    MOTOR_PORT=4097 \
    MOTOR_HOST=0.0.0.0 \
    MOTOR_DATA=/data \
    MOTOR_WORKDIR=/workspace \
    MOTOR_NIM_BASE=http://host.docker.internal:8780/v1
USER motor
EXPOSE 4097
VOLUME ["/data"]
HEALTHCHECK --interval=30s --timeout=5s --start-period=5s CMD wget -qO- http://127.0.0.1:${MOTOR_PORT}/health >/dev/null || exit 1
CMD ["node", "--max-old-space-size=256", "src/server.js"]
