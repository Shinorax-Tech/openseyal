FROM oven/bun:1 AS frontend-build
WORKDIR /src/frontend
COPY frontend/package.json frontend/bun.lock ./
RUN bun install --frozen-lockfile
COPY frontend/ ./
ARG VITE_CLERK_PUBLISHABLE_KEY
ARG VITE_API_URL=
ENV VITE_CLERK_PUBLISHABLE_KEY=${VITE_CLERK_PUBLISHABLE_KEY}
ENV VITE_API_URL=${VITE_API_URL}
RUN bun run generate:api && bun run build

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS backend-build
WORKDIR /src
COPY backend/global.json ./
COPY backend/Seyal/Seyal.csproj backend/Seyal/
RUN dotnet restore backend/Seyal/Seyal.csproj
COPY backend/ ./backend/
RUN dotnet publish backend/Seyal/Seyal.csproj -c Release -o /app/publish /p:UseAppHost=false
COPY --from=frontend-build /src/frontend/dist/ /app/publish/wwwroot/

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app
COPY --from=backend-build /app/publish/ ./
EXPOSE 8080
ENTRYPOINT ["dotnet", "Seyal.dll"]
