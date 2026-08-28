# Both bases default to :latest — the API's own pipeline builds against the published
# framework. The framework's pipeline overrides them with the candidate tag it just
# pushed, which is the entire mechanism for "rebuild and test the API on a framework
# change" without the API repo knowing anything about it.
ARG BASE_BUILD=ghcr.io/drewlane-dev/framework/base-build:latest
ARG BASE_RUNTIME=ghcr.io/drewlane-dev/framework/base-runtime:latest

FROM ${BASE_BUILD} AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/ ./src/
# No -p:FrameworkLibPath here: the base image exports it as an env var and MSBuild
# picks it up as a property. See api/Directory.Build.props.
RUN dotnet publish src/Api/Api.csproj -c Release -o /app

FROM ${BASE_RUNTIME} AS runtime
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Api.dll"]
