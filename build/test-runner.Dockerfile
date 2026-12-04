# A Linux image with everything the test suites need: the .NET 10 SDK and Chrome with a matching
# ChromeDriver. Use it to run the tests on a PC that cannot run them directly (for example when
# Windows Smart App Control blocks test programs). CI does not use it: GitHub's runners have both.
#
#   docker build -t cc-test-runner -f build/test-runner.Dockerfile build
#
# The image's default user is Selenium's normal user, not root. The test run needs root only to
# reach the Docker socket that Testcontainers uses, so ask for it on that one command:
#   docker run --user root ... cc-test-runner ...
#
# Both base images come from registries that work without nuget.org: Docker Hub and mcr.microsoft.com.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS sdk

# Selenium's official image: Chrome and the ChromeDriver for that exact Chrome version.
FROM selenium/standalone-chrome:158.0-20261124

# Installing files needs root; the image switches back to a normal user at the end.
USER root
COPY --from=sdk /usr/share/dotnet /usr/share/dotnet
# .NET (and SQL Server's client library) needs ICU for cultures; take it from the SDK image too.
COPY --from=sdk /usr/lib/x86_64-linux-gnu/libicu* /usr/lib/x86_64-linux-gnu/
RUN ln -s /usr/share/dotnet/dotnet /usr/local/bin/dotnet
ENV DOTNET_ROOT=/usr/share/dotnet \
    DOTNET_NOLOGO=true \
    DOTNET_CLI_TELEMETRY_OPTOUT=true

# The Selenium image starts a browser grid by default; here we only want a shell.
ENTRYPOINT []
CMD ["bash"]

# Selenium's own non-root user, so containers from this image do not run as root by default.
USER seluser
