FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

COPY src/SkipMaster.Domain/*.csproj SkipMaster.Domain/
COPY src/SkipMaster.Services/*.csproj SkipMaster.Services/
COPY src/SkipMaster.Student/*.csproj SkipMaster.Student/
RUN dotnet restore SkipMaster.Services && dotnet restore SkipMaster.Student

COPY src/SkipMaster.Domain/ SkipMaster.Domain/
COPY src/SkipMaster.Services/ SkipMaster.Services/
COPY src/SkipMaster.Student/ SkipMaster.Student/
RUN dotnet publish SkipMaster.Services -c Release --no-restore -o /out/services \
    && dotnet publish SkipMaster.Student -c Release --no-restore -o /out/student

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine
WORKDIR /app
COPY --from=build /out/ .
USER $APP_UID
ENTRYPOINT ["dotnet"]
