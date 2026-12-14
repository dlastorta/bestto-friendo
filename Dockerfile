FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY backend/ backend/
RUN dotnet publish backend/TournamentManager.Api -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out/ ./
ENV ASPNETCORE_HTTP_PORTS=8080 ASPNETCORE_ENVIRONMENT=Staging Deployment__HealthOnly=true
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "TournamentManager.Api.dll"]
