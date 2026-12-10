# Docker image for the Sahyog Angular app.
# Two stages: build the app with Node, then serve the finished files with nginx.
# nginx also forwards every /api call to the API container, so the browser only ever
# talks to one address (no CORS needed, and the API itself is never exposed).

# ---- Stage 1: build ----
FROM node:26-alpine AS build
WORKDIR /src

# Install packages first so Docker can cache this layer when only code changes.
COPY package.json package-lock.json ./
RUN npm ci

COPY . ./
RUN npm run build

# ---- Stage 2: serve ----
# The "unprivileged" nginx image runs as a normal user (not root), so it uses ports above 1024.
FROM nginxinc/nginx-unprivileged:1.29-alpine AS runtime
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /src/dist/frontend/browser /usr/share/nginx/html
# 8080 for local visitors, 8081 for the Cloudflare tunnel container (see nginx.conf).
EXPOSE 8080 8081
