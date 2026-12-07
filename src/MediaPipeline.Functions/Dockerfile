FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/MediaPipeline.Core/MediaPipeline.Core.csproj src/MediaPipeline.Core/
COPY src/MediaPipeline.Functions/MediaPipeline.Functions.csproj src/MediaPipeline.Functions/
RUN dotnet restore src/MediaPipeline.Functions/MediaPipeline.Functions.csproj
COPY src/MediaPipeline.Core/ src/MediaPipeline.Core/
COPY src/MediaPipeline.Functions/ src/MediaPipeline.Functions/
RUN dotnet publish src/MediaPipeline.Functions/MediaPipeline.Functions.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
ENV AzureWebJobsScriptRoot=/app
ENV FUNCTIONS_WORKER_RUNTIME=dotnet-isolated
ENTRYPOINT ["dotnet", "MediaPipeline.Functions.dll"]
