FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY MedicalAppointmentSystem.csproj ./
RUN dotnet restore MedicalAppointmentSystem.csproj
COPY . ./
RUN dotnet publish MedicalAppointmentSystem.csproj --configuration Release --output /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./
USER $APP_UID
EXPOSE 8080 8443
ENTRYPOINT ["dotnet", "MedicalAppointmentSystem.dll"]
