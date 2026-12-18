FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY NuGet.Config .
COPY src/PrintFlow.Gateway/PrintFlow.Gateway.csproj src/PrintFlow.Gateway/
RUN dotnet restore src/PrintFlow.Gateway/PrintFlow.Gateway.csproj

COPY src/PrintFlow.Gateway/ src/PrintFlow.Gateway/

RUN dotnet publish src/PrintFlow.Gateway/PrintFlow.Gateway.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "PrintFlow.Gateway.dll"]
