FROM mcr.microsoft.com/azure-functions/dotnet-isolated:4-dotnet-isolated8.0 AS base
WORKDIR /home/site/wwwroot
EXPOSE 80

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["src/Backend/AgentPlatform.Functions/AgentPlatform.Functions.csproj", "Backend/AgentPlatform.Functions/"]
COPY ["src/Backend/AgentPlatform.Core/AgentPlatform.Core.csproj", "Backend/AgentPlatform.Core/"]
COPY ["src/Backend/AgentPlatform.Agents/AgentPlatform.Agents.csproj", "Backend/AgentPlatform.Agents/"]
COPY ["src/Shared/AgentPlatform.Shared/AgentPlatform.Shared.csproj", "Shared/AgentPlatform.Shared/"]
RUN dotnet restore "Backend/AgentPlatform.Functions/AgentPlatform.Functions.csproj"
COPY src/ .
WORKDIR "/src/Backend/AgentPlatform.Functions"
RUN dotnet build "AgentPlatform.Functions.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "AgentPlatform.Functions.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /home/site/wwwroot
COPY --from=publish /app/publish .
ENV AzureWebJobsScriptRoot=/home/site/wwwroot \
    AzureFunctionsJobHost__Logging__Console__IsEnabled=true
