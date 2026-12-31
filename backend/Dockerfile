FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ColdWatch.sln ./
COPY src/ColdWatch.Domain/ColdWatch.Domain.csproj src/ColdWatch.Domain/
COPY src/ColdWatch.Application/ColdWatch.Application.csproj src/ColdWatch.Application/
COPY src/ColdWatch.Infrastructure/ColdWatch.Infrastructure.csproj src/ColdWatch.Infrastructure/
COPY src/ColdWatch.Api/ColdWatch.Api.csproj src/ColdWatch.Api/
COPY tests/ColdWatch.UnitTests/ColdWatch.UnitTests.csproj tests/ColdWatch.UnitTests/
RUN dotnet restore src/ColdWatch.Api/ColdWatch.Api.csproj

COPY src/ src/
RUN dotnet publish src/ColdWatch.Api/ColdWatch.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./

ENV ASPNETCORE_URLS=http://+:5057
EXPOSE 5057
ENTRYPOINT ["dotnet", "ColdWatch.Api.dll"]
