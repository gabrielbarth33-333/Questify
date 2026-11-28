FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["src/Questify.API/Questify.API.csproj", "src/Questify.API/"]
COPY ["src/Questify.Application/Questify.Application.csproj", "src/Questify.Application/"]
COPY ["src/Questify.Domain/Questify.Domain.csproj", "src/Questify.Domain/"]
COPY ["src/Questify.Infrastructure/Questify.Infrastructure.csproj", "src/Questify.Infrastructure/"]
RUN dotnet restore "src/Questify.API/Questify.API.csproj"

COPY . .
RUN rm -f global.json \
    && dotnet publish "src/Questify.API/Questify.API.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends tzdata curl \
    && rm -rf /var/lib/apt/lists/*

RUN addgroup --system questify \
    && adduser --system --ingroup questify questify

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .
USER questify

ENTRYPOINT ["dotnet", "Questify.API.dll"]
