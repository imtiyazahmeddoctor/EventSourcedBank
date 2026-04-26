FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Copy csproj files first for better layer caching
COPY EventSourcedBank.sln ./
COPY src/EventSourcedBank.Domain/*.csproj src/EventSourcedBank.Domain/
COPY src/EventSourcedBank.Application/*.csproj src/EventSourcedBank.Application/
COPY src/EventSourcedBank.Infrastructure/*.csproj src/EventSourcedBank.Infrastructure/
COPY src/EventSourcedBank.Api/*.csproj src/EventSourcedBank.Api/
COPY tests/EventSourcedBank.Domain.Tests/*.csproj tests/EventSourcedBank.Domain.Tests/
COPY tests/EventSourcedBank.Application.Tests/*.csproj tests/EventSourcedBank.Application.Tests/
COPY tests/EventSourcedBank.Integration.Tests/*.csproj tests/EventSourcedBank.Integration.Tests/

RUN dotnet restore src/EventSourcedBank.Api/EventSourcedBank.Api.csproj

COPY . .
RUN dotnet publish src/EventSourcedBank.Api/EventSourcedBank.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Docker
EXPOSE 8080
ENTRYPOINT ["dotnet", "EventSourcedBank.Api.dll"]
