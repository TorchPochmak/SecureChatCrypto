FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
RUN apt-get update && apt-get install -y bash
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["SecureChat/SecureChat.Server/SecureChat.Server.csproj", "SecureChat/SecureChat.Server/"]
COPY ["SecureChat/SecureChat.Common/SecureChat.Common.csproj", "SecureChat/SecureChat.Common/"]
COPY ["SecureChat/SecureChat.Database/SecureChat.Database.csproj", "SecureChat/SecureChat.Database/"]
COPY ["SecureChat/SecureChat.Broker/SecureChat.Broker.csproj", "SecureChat/SecureChat.Broker/"]
RUN dotnet restore "SecureChat/SecureChat.Server/SecureChat.Server.csproj"
COPY . .
WORKDIR "/src/SecureChat/SecureChat.Server"
RUN dotnet build "SecureChat.Server.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "SecureChat.Server.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "SecureChat.Server.dll"]
