FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY NuGet.Config .
COPY src/PrintFlow.Contracts/PrintFlow.Contracts.csproj src/PrintFlow.Contracts/
COPY src/PrintFlow.BuildingBlocks/PrintFlow.BuildingBlocks.csproj src/PrintFlow.BuildingBlocks/
COPY src/PrintFlow.Orders/PrintFlow.Orders.csproj src/PrintFlow.Orders/
RUN dotnet restore src/PrintFlow.Orders/PrintFlow.Orders.csproj

COPY src/PrintFlow.Contracts/ src/PrintFlow.Contracts/
COPY src/PrintFlow.BuildingBlocks/ src/PrintFlow.BuildingBlocks/
COPY src/PrintFlow.Orders/ src/PrintFlow.Orders/

RUN dotnet publish src/PrintFlow.Orders/PrintFlow.Orders.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "PrintFlow.Orders.dll"]
