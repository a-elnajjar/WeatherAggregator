# ===== Build stage =====
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/WeatherAggregator.Api/WeatherAggregator.Api.csproj", "src/WeatherAggregator.Api/"]
RUN dotnet restore "src/WeatherAggregator.Api/WeatherAggregator.Api.csproj"

COPY . .
RUN dotnet publish "src/WeatherAggregator.Api/WeatherAggregator.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# ===== Runtime stage =====
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production

ENTRYPOINT ["dotnet", "WeatherAggregator.Api.dll"]
