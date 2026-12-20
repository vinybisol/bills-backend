# syntax=docker/dockerfile:1.29.0@sha256:572cebbc2b15e6f84c077742952674889cb63cd5e9b80abdffcbe587b6f19183
#
# API image:  docker build -t vinybisol/bills-backend:local .
#
# Base images are pinned by tag + digest (ADR 20). The application version comes only from the
# build (ADR 19): pass --build-arg VERSION=X.Y.Z; without it the image reports 0.0.0-local.

# ---------- build ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0.404@sha256:8c6edfb26c85153f236d26efebd9ad349aec403583f343f201ee67838b23658d AS build
WORKDIR /src

# Restore in its own layer: it is only invalidated when a project or package file changes.
COPY global.json nuget.config Directory.Packages.props ./
COPY src/Domain/Domain.csproj src/Domain/
COPY src/Application/Application.csproj src/Application/
COPY src/Data/Data.csproj src/Data/
COPY src/Api/Api.csproj src/Api/
RUN dotnet restore src/Api/Api.csproj

COPY src/ src/

ARG VERSION=0.0.0-local
ARG INFORMATIONAL_VERSION=${VERSION}
RUN dotnet publish src/Api/Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    -p:UseAppHost=false \
    -p:Version=${VERSION} \
    -p:InformationalVersion=${INFORMATIONAL_VERSION}

# ---------- Geração do bundle ----------
FROM build AS bundle-build

COPY .config/dotnet-tools.json .config/dotnet-tools.json
RUN dotnet tool restore

# Configuração fictícia apenas para construir o contexto.
# Nenhuma conexão real ou segredo deve ser usado durante o build.
RUN ConnectionStrings__Neon="Host=localhost;Database=placeholder;Username=placeholder;Password=placeholder" \
    Version="${VERSION}" InformationalVersion="${INFORMATIONAL_VERSION}" \
    dotnet ef migrations bundle \
      --project src/Data/Data.csproj \
      --startup-project src/Api/Api.csproj \
      --configuration Release \
      --self-contained \
      --target-runtime linux-x64 \
      --output /app/bundle/efbundle

# ---------- Imagem de migrations ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0.15-resolute-chiseled@sha256:d70c784fef20c2427f9620d75a0951b4b73e0c48dcef03ab25d34929a175b394 AS migrations
WORKDIR /app

ARG VERSION=0.0.0-local
ARG INFORMATIONAL_VERSION=${VERSION}
LABEL org.opencontainers.image.title="bills-backend-migrations" \
      org.opencontainers.image.source="https://github.com/vinybisol/bills-backend" \
      org.opencontainers.image.version="${INFORMATIONAL_VERSION}"

COPY --from=bundle-build /app/bundle/efbundle ./efbundle
COPY --from=build /app/publish/appsettings.json ./appsettings.json

USER $APP_UID
ENTRYPOINT ["./efbundle"]

# ---------- final ----------
# Chiseled: distroless Ubuntu (no shell, no package manager), non-root by default. No ICU/tzdata:
# globalization is invariant. Switch to the -extra variant if time zones/cultures are needed.
FROM mcr.microsoft.com/dotnet/aspnet:10.0.15-resolute-chiseled@sha256:d70c784fef20c2427f9620d75a0951b4b73e0c48dcef03ab25d34929a175b394 AS final
WORKDIR /app

ARG VERSION=0.0.0-local
ARG INFORMATIONAL_VERSION=${VERSION}
LABEL org.opencontainers.image.title="bills-backend" \
      org.opencontainers.image.source="https://github.com/vinybisol/bills-backend" \
      org.opencontainers.image.version="${INFORMATIONAL_VERSION}"

COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Api.dll"]