# syntax=docker/dockerfile:1
# One file for the .NET apps. APP picks the app: Api, AdminPortal or Worker.
# The web pages (Next.js) become static files, and the API sends them.
FROM node:24-alpine AS web
WORKDIR /web
ENV NEXT_TELEMETRY_DISABLED=1
COPY web/package.json web/package-lock.json ./
RUN --mount=type=cache,target=/root/.npm npm ci
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo
COPY global.json Directory.Build.props ./
COPY src/ src/
RUN --mount=type=cache,target=/root/.nuget/packages \
    for app in Api AdminPortal Worker; do \
        dotnet publish "src/CertVerify.$app" --configuration Release --output "/out/$app" --nologo || exit 1; \
    done
COPY --from=web /web/out/ /out/Api/wwwroot/

FROM mcr.microsoft.com/dotnet/aspnet:10.0
ARG APP
WORKDIR /app
COPY --from=build /out/${APP}/ ./
# The portals keep their cookie keys here (a volume), so a restart does not sign everyone out.
RUN mkdir -p /home/app/.aspnet/DataProtection-Keys && chown -R app:app /home/app/.aspnet
USER app
