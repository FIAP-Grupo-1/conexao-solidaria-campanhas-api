FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Só os arquivos que definem dependências: a restauração fica em cache enquanto eles não mudam.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/ConexaoSolidaria.Domain/ConexaoSolidaria.Domain.csproj src/ConexaoSolidaria.Domain/
COPY src/ConexaoSolidaria.Application/ConexaoSolidaria.Application.csproj src/ConexaoSolidaria.Application/
COPY src/ConexaoSolidaria.Infrastructure/ConexaoSolidaria.Infrastructure.csproj src/ConexaoSolidaria.Infrastructure/
COPY src/ConexaoSolidaria.API/ConexaoSolidaria.API.csproj src/ConexaoSolidaria.API/
# Cache dos pacotes NuGet: com a rede instável, uma nova tentativa não recomeça do zero.
RUN --mount=type=cache,id=conexao-solidaria-nuget,target=/root/.nuget/packages dotnet restore src/ConexaoSolidaria.API/ConexaoSolidaria.API.csproj

COPY src/ src/
RUN --mount=type=cache,id=conexao-solidaria-nuget,target=/root/.nuget/packages dotnet publish src/ConexaoSolidaria.API/ConexaoSolidaria.API.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "ConexaoSolidaria.API.dll"]
