FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["src/Services/BillingService/BillingService.csproj", "src/Services/BillingService/"]
COPY ["src/BuildingBlocks/Contracts/Contracts.csproj", "src/BuildingBlocks/Contracts/"]
RUN dotnet restore "src/Services/BillingService/BillingService.csproj"

COPY ["src/BuildingBlocks/Contracts/", "src/BuildingBlocks/Contracts/"]
COPY ["src/Services/BillingService/", "src/Services/BillingService/"]
WORKDIR "/src/src/Services/BillingService"
RUN dotnet publish "BillingService.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "BillingService.dll"]
