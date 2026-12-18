FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY NuGet.Config .
COPY src/PrintFlow.Contracts/PrintFlow.Contracts.csproj src/PrintFlow.Contracts/
COPY src/PrintFlow.BuildingBlocks/PrintFlow.BuildingBlocks.csproj src/PrintFlow.BuildingBlocks/
COPY src/PrintFlow.Identity/PrintFlow.Identity.csproj src/PrintFlow.Identity/
RUN dotnet restore src/PrintFlow.Identity/PrintFlow.Identity.csproj

COPY src/PrintFlow.Contracts/ src/PrintFlow.Contracts/
COPY src/PrintFlow.BuildingBlocks/ src/PrintFlow.BuildingBlocks/
COPY src/PrintFlow.Identity/ src/PrintFlow.Identity/

RUN dotnet publish src/PrintFlow.Identity/PrintFlow.Identity.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "PrintFlow.Identity.dll"]
