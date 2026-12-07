# Azure deployment runbook (Team G2)

Deploys the two apps as containers on Azure App Service, one Azure SQL database, secrets in Key Vault, logs in Application Insights.
Run everything from **Terminal on your Mac, inside your clone of the repo (branch `main`)**. Images are built *in Azure* with
`az acr build`, so Docker Desktop is not needed for this.

| What | Azure resource | Name used below |
|---|---|---|
| MVC app | App Service (Linux container) | `g2-mvc-$SUFFIX` |
| WebAPI | App Service (Linux container) | `g2-api-$SUFFIX` |
| Database | Azure SQL Database | `g2-database` on server `g2-sql-$SUFFIX` |
| Images | Azure Container Registry | `g2registry$SUFFIX` |
| Secrets | Key Vault | `g2-kv-$SUFFIX` |
| Monitoring | Application Insights | `g2-insights` |

`$SUFFIX` makes names globally unique (App Service, SQL and registry names are shared worldwide).

**Cost (rough):** B1 App Service plan ≈ CAD 17/month, SQL Basic ≈ 7, Container Registry Basic ≈ 7, rest ≈ 0. A few days costs a few dollars.
When the course is graded, delete everything with one command (last section).

## 0. One-time setup
```bash
brew install azure-cli          # skip if `az --version` already works
az login                        # opens the browser, sign in with the account that has the credits
az account show --query "{name:name, id:id}" -o table     # check it is the right subscription
```
Allowed regions on this subscription (from your lab notes): `canadacentral, northcentralus, norwayeast, belgiumcentral, swedencentral`.
Use `canadacentral` first. If a step says a region/quota is not available, repeat that step with the next region on the list.

## 1. Variables (re-run this block whenever you open a new Terminal tab)
```bash
SUFFIX=elr7                     # any 3-5 lowercase letters/digits you like; keep it the same every time
LOC=canadacentral
RG=g2-rg
SQLSRV=g2-sql-$SUFFIX;  DB=g2-database;  SQLADMIN=g2sqladmin
PLAN=g2-plan
API=g2-api-$SUFFIX;  MVC=g2-mvc-$SUFFIX
ACR=g2registry$SUFFIX
KV=g2-kv-$SUFFIX
AI=g2-insights
```
Generate the secrets **once** and save them in your password manager (do not put them in the repo). Never re-generate them later:
```bash
SQLPASS="G2Aa1-$(openssl rand -hex 10)"
JWTKEY="$(openssl rand -base64 48 | tr -d '\n')"
ADMINPW="Ad1-$(openssl rand -hex 6)Zz"
PATIENTPW="Pa1-$(openssl rand -hex 6)Zz"
echo "SQLPASS=$SQLPASS"; echo "JWTKEY=$JWTKEY"; echo "ADMINPW=$ADMINPW"; echo "PATIENTPW=$PATIENTPW"   # copy these somewhere safe now
```
If you open a new tab later, paste these four values back in (`SQLPASS='...'` etc.) before continuing.

## 2. Resource group, database, registry
```bash
az group create -n $RG -l $LOC

az sql server create -g $RG -n $SQLSRV -l $LOC -u $SQLADMIN -p "$SQLPASS"
az sql db create -g $RG -s $SQLSRV -n $DB --service-objective Basic
az sql server firewall-rule create -g $RG -s $SQLSRV -n AllowAzureServices --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0

az acr create -g $RG -n $ACR --sku Basic --admin-enabled true
```
If `az sql server create` says the region does not allow provisioning, use another allowed region for the SQL server only (`-l northcentralus`); the apps can stay in Canada.

## 3. Build both images in Azure (from the repo root)
```bash
az acr build -r $ACR -t g2-api:latest MedicalAppointmentSystem.Api
az acr build -r $ACR -t g2-mvc:latest MedicalAppointmentSystem
```
Each takes 2-4 minutes. Each folder contains its own Dockerfile.

## 4. App Service plan and the two web apps
```bash
az appservice plan create -g $RG -n $PLAN --is-linux --sku B1 -l $LOC
```
If this fails with a quota error, re-run with another region from the list (also change `-l` for the apps below).
```bash
ACRUSER=$(az acr credential show -n $ACR --query username -o tsv)
ACRPASS=$(az acr credential show -n $ACR --query "passwords[0].value" -o tsv)

az webapp create -g $RG -p $PLAN -n $API --deployment-container-image-name $ACR.azurecr.io/g2-api:latest
az webapp create -g $RG -p $PLAN -n $MVC --deployment-container-image-name $ACR.azurecr.io/g2-mvc:latest

az webapp config container set -g $RG -n $API \
  --container-image-name $ACR.azurecr.io/g2-api:latest \
  --container-registry-url https://$ACR.azurecr.io \
  --container-registry-user $ACRUSER --container-registry-password "$ACRPASS"

az webapp config container set -g $RG -n $MVC \
  --container-image-name $ACR.azurecr.io/g2-mvc:latest \
  --container-registry-url https://$ACR.azurecr.io \
  --container-registry-user $ACRUSER --container-registry-password "$ACRPASS"
```
(If `az` complains about an option name, run `az webapp config container set -h` and use the names it lists.)

## 5. App settings (this is the configuration the code reads)
```bash
CONN="Server=tcp:$SQLSRV.database.windows.net,1433;Database=$DB;User ID=$SQLADMIN;Password=$SQLPASS;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;"

# WebAPI
az webapp config appsettings set -g $RG -n $API --settings \
  WEBSITES_PORT=8080 ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
  "ConnectionStrings__DefaultConnection=$CONN" "Jwt__Key=$JWTKEY" \
  Database__MigrateOnStartup=true Database__Seed=true

# MVC (same database, same JWT key; talks to the API's public address)
az webapp config appsettings set -g $RG -n $MVC --settings \
  WEBSITES_PORT=8080 ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
  "ConnectionStrings__DefaultConnection=$CONN" "Jwt__Key=$JWTKEY" \
  "Api__BaseUrl=https://$API.azurewebsites.net" \
  Database__MigrateOnStartup=true Database__Seed=true \
  "SeedUsers__0__Email=admin@clinic.test"    "SeedUsers__0__Password=$ADMINPW"   "SeedUsers__0__Role=Admin" \
  "SeedUsers__1__Email=patient1@clinic.test" "SeedUsers__1__Password=$PATIENTPW" "SeedUsers__1__Role=Patient" \
  "SeedUsers__2__Email=patient2@clinic.test" "SeedUsers__2__Password=$PATIENTPW" "SeedUsers__2__Role=Patient"

az webapp restart -g $RG -n $API
az webapp restart -g $RG -n $MVC
```
Why these: `WEBSITES_PORT=8080` tells App Service which port the container listens on. `ASPNETCORE_FORWARDEDHEADERS_ENABLED`
makes ASP.NET see that the outer connection is HTTPS (without it the HTTPS-only login cookie breaks).
`Database__MigrateOnStartup` / `Seed` create the tables and demo data on first start. The apps run in Production mode, so the
`/api/dev/token` helper is **off** (correct for a deployed system).

## 6. Check that it works
Wait about 2 minutes after the restart (first start pulls the image and migrates the database).
```bash
curl -s -o /dev/null -w "API without token (expect 401): %{http_code}\n" https://$API.azurewebsites.net/api/slots
echo "Open: https://$MVC.azurewebsites.net"
```
In the browser log in as `admin@clinic.test` (password = `$ADMINPW`) and as `patient1@clinic.test` (password = `$PATIENTPW`), then run the
demo: book a slot as patient 1, try the same slot as patient 2 (conflict), cancel, and look at all appointments as admin.

If something is wrong, look at the logs:
```bash
az webapp log config -g $RG -n $API --docker-container-logging filesystem
az webapp log tail -g $RG -n $API        # Ctrl+C to stop; same for $MVC
```
Common causes: wrong `Api__BaseUrl` (must be the API's `https://...azurewebsites.net`, no trailing path), a password typo in `CONN`,
or the container still starting (wait and refresh).

## 7. Key Vault (secrets out of the app settings) and Application Insights
Do this **after** step 6 works.
```bash
az keyvault create -g $RG -n $KV -l $LOC --enable-rbac-authorization false
az keyvault secret set --vault-name $KV -n JwtKey -v "$JWTKEY"
az keyvault secret set --vault-name $KV -n SqlConnection -v "$CONN"

for APP in $API $MVC; do
  PID=$(az webapp identity assign -g $RG -n $APP --query principalId -o tsv)
  az keyvault set-policy -n $KV --object-id $PID --secret-permissions get list
  az webapp config appsettings set -g $RG -n $APP --settings \
    "Jwt__Key=@Microsoft.KeyVault(VaultName=$KV;SecretName=JwtKey)" \
    "ConnectionStrings__DefaultConnection=@Microsoft.KeyVault(VaultName=$KV;SecretName=SqlConnection)"
done
az webapp restart -g $RG -n $API; az webapp restart -g $RG -n $MVC
```
Re-run the checks from step 6. In the portal, each app's *Environment variables* page should show a green "Key Vault Reference" tick.

Application Insights:
```bash
az monitor app-insights component create -a $AI -g $RG -l $LOC --application-type web
AICS=$(az monitor app-insights component show -a $AI -g $RG --query connectionString -o tsv)
for APP in $API $MVC; do
  az webapp config appsettings set -g $RG -n $APP --settings "APPLICATIONINSIGHTS_CONNECTION_STRING=$AICS"
done
```
(The apps also need the `Microsoft.ApplicationInsights.AspNetCore` package and `builder.Services.AddApplicationInsightsTelemetry();`
in each `Program.cs` before telemetry actually shows up in the portal.)

## 8. Redeploy after a code change
```bash
git pull
az acr build -r $ACR -t g2-api:latest MedicalAppointmentSystem.Api      # and/or the MVC one
az webapp restart -g $RG -n $API
```

## 9. Clean up when the course is over (stops all charges)
```bash
az group delete -n $RG --yes --no-wait
```
