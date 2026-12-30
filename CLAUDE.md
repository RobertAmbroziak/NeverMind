# NeverMind – zasady dla agentów

Opis, uruchomienie i dodawanie modułów: `README.md`.

- Moduły są niezależne: żadnych odwołań między `Reminders` i `Kanban` (ani w API, ani we froncie).
- Każde zapytanie filtruj po użytkowniku (`CurrentUser.Id`); cudzy zasób to 404.
- `DateTime` w bazie zawsze w UTC. Terminy to `DateOnly` + `TimeOnly` w strefie użytkownika; przeliczenia tylko w `UserTime` i `Schedule`.
- Zmiany w `Schedule` i `WebPushCrypto` wymagają testów. Nie zastępuj `WebPushCrypto` pakietem `WebPush`: ten nie obsługuje `aes128gcm` wymaganego przez iPhone'y.
- Logika modułu jest w serwisie (`KanbanService`), wspólnym dla API i narzędzi MCP. Odmowy zgłaszaj przez `ModuleException`.
- Narzędzia MCP uruchamiaj przez `McpToolRunner` (uprawnienia, `operationId`, język). Tokeny MCP nie działają w `/api`, a sesja aplikacji nie działa w `/mcp`.
- Migracje twórz dla obu baz (SQL Server i PostgreSQL).
- Harmonogram działa wewnątrz API, więc API ma jedną instancję.
- Teksty dwujęzyczne: `L.T(pl, en)` w C#, `tr(pl, en)` w TypeScript.
- Kolory tylko przez zmienne CSS z `index.css`.
- Repo jest publiczne i ogólne: żadnych domen, adresów, nazw serwerów ani innych danych konkretnej instalacji. W przykładach `example.com`.
- Gałęzie: PR do `develop` (testy), potem PR `develop` → `main` (wdrożenie).
- Sekrety: lokalnie user-secrets, na serwerze `deploy/.env`. Nigdy w repozytorium.
