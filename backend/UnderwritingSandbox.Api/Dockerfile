FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY UnderwritingSandbox.Api/UnderwritingSandbox.Api.csproj UnderwritingSandbox.Api/
COPY UnderwritingSandbox.Domain/UnderwritingSandbox.Domain.csproj UnderwritingSandbox.Domain/
COPY UnderwritingSandbox.Application/UnderwritingSandbox.Application.csproj UnderwritingSandbox.Application/
COPY UnderwritingSandbox.Infrastructure/UnderwritingSandbox.Infrastructure.csproj UnderwritingSandbox.Infrastructure/
RUN dotnet restore UnderwritingSandbox.Api/UnderwritingSandbox.Api.csproj
COPY . ./
RUN dotnet publish UnderwritingSandbox.Api/UnderwritingSandbox.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./
EXPOSE 8080
ENTRYPOINT ["dotnet", "UnderwritingSandbox.Api.dll"]
