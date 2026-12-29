# Nodo remoto: Wichinion completo (base de conocimiento, proyectos y procesos pesados). El contexto es la carpeta del paquete.
FROM node:24-alpine@sha256:116b800c3754b440ee0aa3ed2f20f5bf3d99a554bfd9adeea09ea8017f6e85f5
RUN apk add --no-cache git perl && addgroup -S motor && adduser -S motor -G motor \
 && mkdir -p /data /workspace && chown -R motor:motor /data /workspace
WORKDIR /app
COPY package.json ./
COPY nucleo ./src
ENV NODE_ENV=production MOTOR_PORT=4097 MOTOR_HOST=0.0.0.0 MOTOR_DATA=/data MOTOR_WORKDIR=/workspace \
    MOTOR_NIM_BASE=https://integrate.api.nvidia.com/v1
USER motor
EXPOSE 4097
VOLUME ["/data", "/workspace"]
HEALTHCHECK --interval=30s --timeout=5s --start-period=5s CMD wget -qO- http://127.0.0.1:4097/health >/dev/null || exit 1
CMD ["node", "src/server.js"]
