FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore IdleQuest.sln
RUN dotnet publish src/IdleQuest.API/IdleQuest.API.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
ENV ConnectionStrings__IdleQuest="Data Source=/data/idlequest.db"
EXPOSE 8080
RUN mkdir -p /data && chmod 0777 /data
VOLUME /data
ENTRYPOINT ["dotnet", "IdleQuest.API.dll"]