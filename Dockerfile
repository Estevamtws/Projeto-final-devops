# syntax=docker/dockerfile:1

# ---------- Etapa 1: build (SDK .NET 10) ----------
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Restaura dependências em uma camada separada (melhor aproveitamento de cache).
COPY src/TaskFlow.API/TaskFlow.API.csproj src/TaskFlow.API/
RUN dotnet restore src/TaskFlow.API/TaskFlow.API.csproj

COPY src/ src/

# SHA do commit, informado pelo pipeline (--build-arg GIT_SHA=...). Fica gravado no
# assembly e é exibido em GET /api/version, identificando a imagem em execução.
ARG GIT_SHA=""
RUN dotnet publish src/TaskFlow.API/TaskFlow.API.csproj \
        --configuration Release --no-restore --output /app/publish \
        -p:UseAppHost=false \
        -p:SourceRevisionId="${GIT_SHA}" \
    && mkdir -p /data

# ---------- Etapa 2: runtime (ASP.NET Core 10) ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
ARG GIT_SHA=""
LABEL org.opencontainers.image.title="TaskFlow API" \
      org.opencontainers.image.source="https://github.com/Estevamtws/Projeto-final-devops" \
      org.opencontainers.image.revision="${GIT_SHA}"

WORKDIR /app

# Configuração por variáveis de ambiente (podem ser sobrescritas no compose ou no docker run).
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    ConnectionStrings__DefaultConnection="Data Source=/data/taskflow.db" \
    Swagger__Enabled=true \
    DOTNET_NOLOGO=true

# Diretório do banco SQLite, gravável apenas pelo usuário não root "app" da imagem oficial.
COPY --from=build --chown=$APP_UID:$APP_UID /data /data
COPY --from=build /app/publish .

VOLUME ["/data"]
EXPOSE 8080
USER $APP_UID

ENTRYPOINT ["dotnet", "TaskFlow.API.dll"]
