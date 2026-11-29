# Frontend de NexTalent: compila con Vite y lo sirve nginx sin privilegios de root (puerto 8080).
# nginx también reenvía /api, /hubs y /whatsapp al gateway, así que el navegador ve un solo origen (sin CORS),
# igual que el proxy de `vite dev`.

FROM node:22-alpine AS compilacion
WORKDIR /app
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY frontend/ ./
# 'true' muestra el simulador de WhatsApp (solo sirve si los servicios corren en Development).
ARG VITE_SIMULADOR_WHATSAPP=false
ENV VITE_SIMULADOR_WHATSAPP=$VITE_SIMULADOR_WHATSAPP
RUN npm run build

FROM nginxinc/nginx-unprivileged:1.27-alpine
COPY docker/frontend/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=compilacion /app/dist /usr/share/nginx/html
EXPOSE 8080
