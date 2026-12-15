ARG PROJECT=Hotel.Client

# ---------- Build ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG PROJECT
WORKDIR /src

# Restore (cached layer): only the .csproj files
COPY Hotel.Core/Hotel.Core.csproj Hotel.Core/
COPY ${PROJECT}/${PROJECT}.csproj ${PROJECT}/
RUN dotnet restore ${PROJECT}/${PROJECT}.csproj

# Copy only the source this app needs
COPY Hotel.Core/ Hotel.Core/
COPY ${PROJECT}/ ${PROJECT}/

# ---------- Publish ----------
FROM build AS publish
ARG PROJECT
RUN dotnet publish ${PROJECT}/${PROJECT}.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- Final: only the built app ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
ARG PROJECT
WORKDIR /app
COPY --from=publish /app/publish .
ENV APP_DLL=${PROJECT}.dll
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["sh", "-c", "dotnet $APP_DLL"]