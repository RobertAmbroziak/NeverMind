# One file, three images:
#   migrate - applies the PostgreSQL migrations and exits
#   api     - ASP.NET Core API with the reminder scheduler
#   web     - Nginx with the built frontend; forwards /api and /signin-* to the API
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api-build
WORKDIR /src
COPY src/Api/NeverMind.Api.csproj src/Api/
COPY src/Data/NeverMind.Data.csproj src/Data/
COPY src/Migrations.SqlServer/NeverMind.Migrations.SqlServer.csproj src/Migrations.SqlServer/
COPY src/Migrations.PostgreSql/NeverMind.Migrations.PostgreSql.csproj src/Migrations.PostgreSql/
RUN dotnet restore src/Api/NeverMind.Api.csproj
COPY src/Api src/Api
COPY src/Data src/Data
COPY src/Migrations.SqlServer src/Migrations.SqlServer
COPY src/Migrations.PostgreSql src/Migrations.PostgreSql
RUN dotnet publish src/Api/NeverMind.Api.csproj -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
# The PostgreSQL driver probes for Kerberos (GSSAPI) at startup; installing the library silences its error log.
RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /app/keys && chown -R app:app /app
COPY --from=api-build /out ./
USER app

FROM runtime AS migrate
ENTRYPOINT ["dotnet", "NeverMind.Api.dll", "--migrate"]

FROM runtime AS api
EXPOSE 8080
ENTRYPOINT ["dotnet", "NeverMind.Api.dll"]

FROM node:22-alpine AS web-build
WORKDIR /web
COPY src/web/package.json src/web/package-lock.json ./
RUN npm ci
COPY src/web ./
# Shown on the public legal pages, not secret. The API address stays empty: same origin.
ARG VITE_OPERATOR_NAME
ARG VITE_CONTACT_EMAIL
ARG VITE_HOSTING_PROVIDER
RUN CI=true npm run build

FROM nginx:stable-alpine AS web
COPY deploy/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=web-build /web/dist /usr/share/nginx/html
EXPOSE 8080
