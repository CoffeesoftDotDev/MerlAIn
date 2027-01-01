FROM node:24-alpine AS web-build
WORKDIR /src/web
ARG NPM_REGISTRY=https://registry.npmjs.org/
COPY web/package.json web/package-lock.json ./
RUN npm ci --registry="${NPM_REGISTRY}"
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api-build
WORKDIR /src
ARG NUGET_SOURCE=https://api.nuget.org/v3/index.json
COPY src/MerlAIn.Api/MerlAIn.Api.csproj src/MerlAIn.Api/
RUN dotnet restore src/MerlAIn.Api/MerlAIn.Api.csproj --runtime linux-x64 --source "${NUGET_SOURCE}"
COPY src/MerlAIn.Api/ src/MerlAIn.Api/
RUN dotnet publish src/MerlAIn.Api/MerlAIn.Api.csproj \
    --configuration Release \
    --runtime linux-x64 \
    --no-restore \
    --output /out \
    -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
RUN sed -i \
      -e 's|http://archive.ubuntu.com/ubuntu|https://archive.ubuntu.com/ubuntu|g' \
      -e 's|http://security.ubuntu.com/ubuntu|https://security.ubuntu.com/ubuntu|g' \
      /etc/apt/sources.list.d/ubuntu.sources \
    && apt-get update \
    && apt-get install -y --no-install-recommends \
      ca-certificates \
      curl \
      tesseract-ocr \
      tesseract-ocr-eng \
      tesseract-ocr-fra \
    && rm -rf /var/lib/apt/lists/*
COPY --from=api-build --chown=app:app /out/ /app/
COPY --from=web-build --chown=app:app /src/web/dist/ /app/wwwroot/
# Data Protection key ring of the conversations: a volume mounted here takes this owner when it is first created.
RUN mkdir /keys && chown app:app /keys
ENV ASPNETCORE_HTTP_PORTS=8080
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=4s --start-period=45s --retries=3 \
    CMD ["curl", "--fail", "--silent", "http://127.0.0.1:8080/health"]
USER app
ENTRYPOINT ["dotnet", "MerlAIn.Api.dll"]
