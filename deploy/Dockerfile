# syntax=docker/dockerfile:1
# One file for all four apps. APP picks the app: Api, AdminPortal, PublicPortal or Worker.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo
COPY global.json Directory.Build.props ./
COPY src/ src/
RUN --mount=type=cache,target=/root/.nuget/packages \
    for app in Api AdminPortal PublicPortal Worker; do \
        dotnet publish "src/CertVerify.$app" --configuration Release --output "/out/$app" --nologo || exit 1; \
    done

FROM mcr.microsoft.com/dotnet/aspnet:10.0
ARG APP
WORKDIR /app
COPY --from=build /out/${APP}/ ./
# The portals keep their cookie keys here (a volume), so a restart does not sign everyone out.
RUN mkdir -p /home/app/.aspnet/DataProtection-Keys && chown -R app:app /home/app/.aspnet
USER app
