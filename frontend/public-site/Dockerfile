# syntax=docker/dockerfile:1
FROM node:24-alpine AS build
WORKDIR /site
ENV NEXT_TELEMETRY_DISABLED=1
COPY package.json package-lock.json ./
RUN --mount=type=cache,target=/root/.npm npm ci
COPY . .
RUN npm run build

FROM node:24-alpine
WORKDIR /site
ENV NODE_ENV=production NEXT_TELEMETRY_DISABLED=1 HOSTNAME=0.0.0.0 PORT=8080
COPY --from=build /site/.next/standalone ./
COPY --from=build /site/.next/static ./.next/static
USER node
CMD ["node", "server.js"]
