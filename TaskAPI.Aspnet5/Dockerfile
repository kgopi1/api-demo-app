# Dockerfile for ASP.NET Core 8 application
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ./TaskAPI.csproj ./
RUN dotnet restore TaskAPI.csproj

COPY . ./
RUN dotnet publish TaskAPI.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./

EXPOSE 5000
ENV ASPNETCORE_URLS=http://+:5000
ENTRYPOINT ["dotnet", "TaskAPI.dll"]
