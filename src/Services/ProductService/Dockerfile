FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["src/Services/ProductService/ProductService.csproj", "src/Services/ProductService/"]
RUN dotnet restore "src/Services/ProductService/ProductService.csproj"

COPY ["src/Services/ProductService/", "src/Services/ProductService/"]
WORKDIR "/src/src/Services/ProductService"
RUN dotnet publish "ProductService.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ProductService.dll"]
