FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY NuGet.Config .
COPY src/PrintFlow.Contracts/PrintFlow.Contracts.csproj src/PrintFlow.Contracts/
COPY src/PrintFlow.BuildingBlocks/PrintFlow.BuildingBlocks.csproj src/PrintFlow.BuildingBlocks/
COPY src/PrintFlow.Catalog/PrintFlow.Catalog.csproj src/PrintFlow.Catalog/
RUN dotnet restore src/PrintFlow.Catalog/PrintFlow.Catalog.csproj

COPY src/PrintFlow.Contracts/ src/PrintFlow.Contracts/
COPY src/PrintFlow.BuildingBlocks/ src/PrintFlow.BuildingBlocks/
COPY src/PrintFlow.Catalog/ src/PrintFlow.Catalog/

RUN dotnet publish src/PrintFlow.Catalog/PrintFlow.Catalog.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "PrintFlow.Catalog.dll"]
