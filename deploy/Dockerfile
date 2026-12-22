# syntax=docker/dockerfile:1
# The API. The web pages (Next.js) become static files, and the API sends them.
FROM node:24-alpine AS web
WORKDIR /web
ENV NEXT_TELEMETRY_DISABLED=1
COPY web/package.json web/package-lock.json ./
RUN --mount=type=cache,target=/root/.npm npm ci
COPY web/ ./
# 1 puts "Demo: a student project" on every page, and keeps search engines away. Leave it out on a real server.
ARG NEXT_PUBLIC_DEMO
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo
COPY global.json Directory.Build.props ./
COPY src/ src/
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish src/CertVerify.Api --configuration Release --output /out --nologo
COPY --from=web /web/out/ /out/wwwroot/

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out/ ./
USER app
