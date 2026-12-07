FROM mcr.microsoft.com/dotnet/sdk:11.0
COPY bin/Release/net11.0/publish/ app/
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:80
ENTRYPOINT ["dotnet", "WellheadDynamics.WellStrap.HttpApi.Host.dll"]