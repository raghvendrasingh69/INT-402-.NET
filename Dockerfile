FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY STM.csproj ./
RUN dotnet restore STM.csproj

COPY . .
RUN dotnet publish STM.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:10000
EXPOSE 10000
ENTRYPOINT ["dotnet", "STM.dll"]
