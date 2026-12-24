FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore using project manifests first for better layer caching
COPY Domain/MajiLedger.Domain.csproj Domain/
COPY Application/MajiLedger.Application.csproj Application/
COPY Infrastructure/MajiLedger.Infrastructure.csproj Infrastructure/
COPY WebAPI/MajiLedger.WebAPI.csproj WebAPI/
RUN dotnet restore WebAPI/MajiLedger.WebAPI.csproj

# Copy source and publish Release build
COPY Domain/ Domain/
COPY Application/ Application/
COPY Infrastructure/ Infrastructure/
COPY WebAPI/ WebAPI/
RUN dotnet publish WebAPI/MajiLedger.WebAPI.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV PORT=8080
EXPOSE 8080

USER $APP_UID
ENTRYPOINT ["dotnet", "MajiLedger.WebAPI.dll"]
