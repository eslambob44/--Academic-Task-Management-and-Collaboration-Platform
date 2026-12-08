FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
# Copy all project files first for restore
COPY ["Backend/api-layer/api-layer.csproj", "Backend/api-layer/"]
COPY ["Backend/Business-Layer/Business-Layer.csproj", "Backend/Business-Layer/"]
COPY ["Backend/DataAccess-Layer/DataAccess-Layer.csproj", "Backend/DataAccess-Layer/"]
RUN dotnet restore "Backend/api-layer/api-layer.csproj"
# Copy all source
COPY . .
WORKDIR "/src/Backend/api-layer"
RUN dotnet publish "api-layer.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "api-layer.dll"]