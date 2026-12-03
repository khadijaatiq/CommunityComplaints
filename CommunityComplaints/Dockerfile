# Builds the CommunityComplaints web app into a small, non-root runtime image.
# Run from the repository root (the build needs global.json and the Directory.*.props files):
#
#   docker build -t community-complaints -f CommunityComplaints/Dockerfile .
#
# Stage 1 (build) has the full .NET SDK; stage 2 (runtime) gets only the published app,
# so the final image has no compilers, no source code and no test projects.

# Packages normally come from nuget.org. On a PC that cannot reach nuget.org, pass a folder of
# .nupkg files as the "packages" build context and the restore uses that folder instead:
#   docker build --build-context packages=C:\path\to\nuget-offline-full -t community-complaints -f CommunityComplaints/Dockerfile .
FROM scratch AS packages

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, from the project and lock files only. Docker caches this layer, so later
# builds skip the download unless a package version changed.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY CommunityComplaints/CommunityComplaints.csproj CommunityComplaints/packages.lock.json CommunityComplaints/
RUN --mount=type=bind,from=packages,target=/packages \
    if ls /packages/*.nupkg > /dev/null 2>&1; then \
      dotnet restore CommunityComplaints/CommunityComplaints.csproj --locked-mode --source /packages -p:NuGetAudit=false; \
    else \
      dotnet restore CommunityComplaints/CommunityComplaints.csproj --locked-mode; \
    fi

COPY CommunityComplaints/ CommunityComplaints/
RUN dotnet publish CommunityComplaints/CommunityComplaints.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# HTTP on 8080 and HTTPS on 8443. HTTPS needs a certificate (see docker-compose.yml): the app's
# session cookie is HTTPS-only, so logging in only works over HTTPS.
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080 8443

# The .NET images ship a normal user called "app"; never run the web app as root.
USER $APP_UID
ENTRYPOINT ["dotnet", "CommunityComplaints.dll"]
