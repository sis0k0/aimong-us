FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY AImongUs.Server.csproj .
RUN dotnet restore
COPY . .
RUN dotnet publish -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# Cloud Run sends traffic to $PORT (8080 by default), which is also the aspnet image default.
ENV ASPNETCORE_HTTP_PORTS=8080
ENTRYPOINT ["dotnet", "AImongUs.Server.dll"]
