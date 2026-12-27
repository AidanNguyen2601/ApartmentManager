# ---------- Build ----------
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/ src/
RUN dotnet restore src/ApartmentManager.Web/ApartmentManager.Web.csproj
RUN dotnet publish src/ApartmentManager.Web/ApartmentManager.Web.csproj -c Release -o /app/publish --no-restore

# ---------- Runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080 \
    TZ=Asia/Ho_Chi_Minh \
    Storage__RootPath=/app/data/files \
    DataProtection__KeysPath=/app/data/keys
COPY --from=build /app/publish .
RUN mkdir -p /app/data/files /app/data/keys && chown -R $APP_UID /app/data
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "ApartmentManager.Web.dll"]
