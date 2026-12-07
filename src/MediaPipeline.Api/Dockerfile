FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/MediaPipeline.Core/MediaPipeline.Core.csproj src/MediaPipeline.Core/
COPY src/MediaPipeline.Api/MediaPipeline.Api.csproj src/MediaPipeline.Api/
RUN dotnet restore src/MediaPipeline.Api/MediaPipeline.Api.csproj
COPY src/MediaPipeline.Core/ src/MediaPipeline.Core/
COPY src/MediaPipeline.Api/ src/MediaPipeline.Api/
RUN dotnet publish src/MediaPipeline.Api/MediaPipeline.Api.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "MediaPipeline.Api.dll"]
