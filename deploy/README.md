# Wdrożenie NeverMind

```
telefon / komputer ──► https://nevermind.example.com ──► Cloudflare ─tunel─► VPS (Docker):
                                                          nginx (front, /downloads) → API (.NET 10) → PostgreSQL 17
```

W repozytorium nie ma sekretów ani danych konkretnej instalacji (domen, adresów, nazw). Są w dwóch miejscach:
`deploy/.env` na serwerze oraz Variables i Secrets w GitHub Actions. Domena `nevermind.example.com` to przykład.

## Gałęzie

```
feature/… ──PR──► develop ──PR──► main
           testy            testy, a po scaleniu wdrożenie
```

Po scaleniu PR do `main` rusza to, co się zmieniło:

| Co się zmieniło | Workflow | Co robi |
|---|---|---|
| `src/`, `tests/`, `deploy/` | **Deploy app** | testy, potem na serwerze `git` + `docker compose up --build` (migracje, API, front) |
| `android/` | **Deploy Android** | buduje i podpisuje nowy APK, wysyła go na serwer |

Zmiany frontu widać w zainstalowanej aplikacji (PWA i APK) bez nowego APK. Nowy APK jest potrzebny tylko po
zmianie ikony, nazwy, domeny lub bibliotek w `android/`. Można go też wydać ręcznie: Actions → Deploy Android → Run workflow.

Dopóki nie ma zmiennej `VPS_SSH_HOST`, oba wdrożenia są pomijane, a testy działają.

## 1. Repozytorium

Settings → Branches (Rulesets): dla `main` i `develop` wymagaj PR oraz zielonych testów `api`, `web`, `android`, `docker`.
PR z `develop` do `main` scalaj przez „Create a merge commit”, nie „Squash”, żeby gałęzie się nie rozjechały.

## 2. Cloudflare

Zero Trust → Networks → Tunnels: utwórz tunel `nevermind` i skopiuj jego token.
Public hostname: `nevermind.example.com` → `HTTP` → `web:8080`.

## 3. Serwer: pierwszy start

```sh
git clone <adres repozytorium> /opt/nevermind
cd /opt/nevermind/deploy
cp .env.example .env && chmod 600 .env
nano .env                 # hasła (openssl rand -hex 32), token tunelu, SMTP, Google/Facebook
free -m                   # stos potrzebuje ok. 300 MB, a budowanie więcej
docker compose --profile tunnel up -d --build
```

Sprawdź `https://nevermind.example.com/api/health`. Kopie bazy: instrukcja w `backup.sh`.
Repozytorium prywatne wymaga na serwerze klucza tylko do odczytu (GitHub → Settings → Deploy keys) i adresu `git@github.com:…`.

**Nigdy `docker compose down -v`**: usuwa bazę i klucze powiadomień.

## 4. Klucz podpisujący APK (raz)

Android przyjmuje aktualizację tylko z tym samym kluczem. **Zgubiony klucz oznacza odinstalowanie i instalację od nowa**,
więc zapisz plik i hasło w menedżerze haseł. Klucza nie dodawaj do repozytorium.

`keytool` jest w każdej Javie (np. Temurin 17). Program sam zapyta o hasło:

```powershell
keytool -genkeypair -storetype PKCS12 -keystore C:\bezpieczne\nevermind.p12 -alias nevermind -keyalg RSA -keysize 4096 -validity 10000 -dname "CN=NeverMind"
[Convert]::ToBase64String([IO.File]::ReadAllBytes('C:\bezpieczne\nevermind.p12')) | Set-Clipboard   # wklej do sekretu
```

Alias musi mieć nazwę `nevermind`.

## 5. Ustawienia GitHub

Settings → Secrets and variables → Actions.

| Variables | |
|---|---|
| `VPS_SSH_HOST`, `VPS_SSH_PORT`, `VPS_SSH_USER` | połączenie z serwerem |
| `VPS_APP_PATH` | katalog repozytorium na serwerze, np. `/opt/nevermind` |
| `ANDROID_HOSTNAME` | domena bez `https://` |
| `ANDROID_PACKAGE_ID` | stały identyfikator aplikacji, np. `com.example.nevermind` |

| Secrets | |
|---|---|
| `VPS_SSH_PRIVATE_KEY` | klucz prywatny do wdrożeń |
| `VPS_SSH_KNOWN_HOSTS` | wynik `ssh-keyscan -p PORT HOST` |
| `ANDROID_KEYSTORE_B64` | klucz APK w Base64 |
| `ANDROID_KEYSTORE_PASSWORD` | hasło klucza APK |

Potem uruchom ręcznie **Deploy app**, a po nim **Deploy Android**.

## Wersje APK

- Wersja to `nevermind.versionBase` z `android/gradle.properties` i numer uruchomienia workflow, np. `1.0.7`. Rośnie sama.
- Nie zmieniaj nazwy pliku `deploy-android.yml` ani `ANDROID_PACKAGE_ID`: numeracja albo tożsamość aplikacji zaczęłyby się od nowa.
- Na serwerze zostaje pięć ostatnich paczek w `deploy/downloads/`. Tam też są `android.json` (bieżąca wersja) i `assetlinks.json`.
- Link w stopce pojawia się sam po pierwszym wydaniu. Starszy APK pokazuje na stronie głównej „Jest nowa wersja aplikacji”.
- Pasek adresu w aplikacji oznacza, że `https://nevermind.example.com/.well-known/assetlinks.json` nie zgadza się z kluczem.
