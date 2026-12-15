FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["src/Services/OrderService/OrderService.csproj", "src/Services/OrderService/"]
COPY ["src/BuildingBlocks/Contracts/Contracts.csproj", "src/BuildingBlocks/Contracts/"]
RUN dotnet restore "src/Services/OrderService/OrderService.csproj"

COPY ["src/BuildingBlocks/Contracts/", "src/BuildingBlocks/Contracts/"]
COPY ["src/Services/OrderService/", "src/Services/OrderService/"]
WORKDIR "/src/src/Services/OrderService"
RUN dotnet publish "OrderService.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "OrderService.dll"]
