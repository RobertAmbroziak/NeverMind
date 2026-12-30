# NeverMind

Osobisty asystent złożony z niezależnych modułów. Działa jako PWA na telefonie i komputerze, powiadamia przez Web Push.

| Moduł | Co robi |
|---|---|
| Przypomnienia | płatności cykliczne, rocznice i inne terminy; dowolna liczba powiadomień przed terminem i po nim; „Wykonane” i „Odłóż” prosto z powiadomienia |
| Zadania (Kanban) | tablice, kolumny, przeciąganie, termin, priorytet, notatka |

Tablice i zadania można też tworzyć z ChatGPT i Claude (MCP).

Planowane: ćwiczenia, imieniny, koncerty, promocje z gazetek.

Stos: .NET 10, EF Core (SQL Server lub PostgreSQL), React 19 + TypeScript (Vite, PWA), Docker.

## Uruchomienie lokalne (SQL Server LocalDB)

Wymagania: .NET SDK 10, Node.js 22, LocalDB.

```powershell
# raz: klucz podpisujący sesje (trafia do user-secrets, poza repozytorium)
dotnet user-secrets set "Jwt:Key" "<losowy ciąg, min. 32 znaki>" --project src/Api

# terminal 1: API na http://localhost:5240; baza NeverMindDev i tabele powstają same
dotnet run --project src/Api

# terminal 2: aplikacja na http://localhost:5180
cd src/web
npm install
npm run dev
```

- **E-maile** (potwierdzenie konta, reset hasła) zapisują się lokalnie jako pliki `.eml` w `src/Api/artifacts/mail/`.
- **Powiadomienia** działają na `localhost` w Chrome i Edge. Na telefonie potrzebny jest adres HTTPS.
- **PostgreSQL lokalnie:** ustaw `Database__Provider=PostgreSql` i `ConnectionStrings__Default`.

### Logowanie Google i Facebook

Bez kluczy przyciski są ukryte. Lokalnie:

```powershell
dotnet user-secrets set "Authentication:Google:ClientId" "…" --project src/Api
dotnet user-secrets set "Authentication:Google:ClientSecret" "…" --project src/Api
dotnet user-secrets set "Authentication:Facebook:AppId" "…" --project src/Api
dotnet user-secrets set "Authentication:Facebook:AppSecret" "…" --project src/Api
```

Adresy zwrotne do wpisania u dostawcy: `http://localhost:5240/signin-google` i `/signin-facebook`,
a na produkcji `https://nevermind.example.com/signin-google` i `/signin-facebook`.

## Asystenci AI (MCP)

Serwer MCP działa pod `/mcp`, z logowaniem OAuth 2.1 (rejestracja klienta, PKCE, zgoda w aplikacji).
Instrukcje łączenia są w aplikacji: Ustawienia → Asystenci AI.

| Gdzie | Adres |
|---|---|
| Produkcja (ChatGPT, Claude) | `https://nevermind.example.com/mcp` |
| Lokalnie (tylko programy na tym komputerze) | `http://localhost:5240/mcp` |

```powershell
claude mcp add --transport http nevermind http://localhost:5240/mcp   # potem w Claude Code: /mcp → nevermind → Authenticate
```

- Włącznik: `Mcp__Enabled` (na serwerze `MCP_ENABLED` w `deploy/.env`). Adres pochodzi z `App__PublicApiUrl`.
- Asystent widzi tylko tablice i zadania użytkownika, który dał zgodę. Zgodę cofa się w aplikacji.
- Zapis wymaga `operationId`, więc ponowione żądanie nie tworzy duplikatu.

## Testy i migracje

```powershell
dotnet test
cd src/web; npm run lint; npm run build
```

Po zmianie encji utwórz migrację dla **obu** baz:

```powershell
dotnet tool restore
$env:Database__Provider='SqlServer';  dotnet ef migrations add Nazwa --project src/Migrations.SqlServer  --startup-project src/Api
$env:Database__Provider='PostgreSql'; dotnet ef migrations add Nazwa --project src/Migrations.PostgreSql --startup-project src/Api
```

## Docker

Cały stos: PostgreSQL, migracje, API, Nginx z frontendem. Potrzebne są kontenery **Linux**.

```sh
cd deploy
cp .env.example .env      # uzupełnij; lokalnie PUBLIC_ORIGIN=http://localhost:8088
docker compose up -d --build
```

Serwer, automatyczne wdrożenia z `main`, klucz i wersje APK: [`deploy/README.md`](deploy/README.md).
**Nie używaj `docker compose down -v`**: usuwa bazę i klucze, bez których urządzenia przestaną dostawać powiadomienia.

## Instalacja na telefonie

Wymaga adresu HTTPS, czyli wdrożonej aplikacji.

- **Android, PWA:** przycisk „Zainstaluj na tym urządzeniu” na stronie powitalnej lub w Ustawieniach.
- **Android, APK:** link w stopce. Telefon poprosi o zgodę na instalację spoza sklepu.
- **iPhone:** Safari → Udostępnij → „Do ekranu początkowego”. Powiadomienia działają dopiero z tej ikony.

Projekt APK jest w `android/`: to okno (TWA) na stronę. Jedyny własny kod ustawia dźwięk i wibrację powiadomień.

## Nowy moduł

1. **Dane:** `src/Data/<Moduł>/` – encje i `IEntityTypeConfiguration` (wykrywane same), potem migracje.
2. **API:** `src/Api/<Moduł>/` – klasa implementująca `IAppModule` (wykrywana sama, adres `/api/<id>`).
3. **Asystenci AI (opcjonalnie):** klasa z narzędziami MCP, podłączona w `IAppModule.AddMcpTools` (wzór: `KanbanTools`).
4. **Front:** `src/web/src/modules/<moduł>/` – obiekt `AppModule`, dopisany do `modules/index.ts`.

Moduły nie odwołują się do siebie nawzajem. Korzystają ze wspólnego: `CurrentUser`, `PushService`, komponentów `ui/`.
