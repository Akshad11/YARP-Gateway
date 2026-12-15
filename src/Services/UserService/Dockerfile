FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["src/Services/UserService/UserService.csproj", "src/Services/UserService/"]
RUN dotnet restore "src/Services/UserService/UserService.csproj"

COPY ["src/Services/UserService/", "src/Services/UserService/"]
WORKDIR "/src/src/Services/UserService"
RUN dotnet publish "UserService.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "UserService.dll"]
