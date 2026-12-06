<div align="center">

# 📌 UniBoard

**Elektroniczna tablica ogłoszeń studenckich**

[![Tests](https://github.com/oleksandrperemybida-hub/UniBoard/actions/workflows/tests.yml/badge.svg)](https://github.com/oleksandrperemybida-hub/UniBoard/actions/workflows/tests.yml)
![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-Razor%20Pages-512BD4?logo=dotnet&logoColor=white)
![EF Core](https://img.shields.io/badge/EF%20Core-8.0-512BD4)
![SQL Server](https://img.shields.io/badge/SQL%20Server-LocalDB-CC2927?logo=microsoftsqlserver&logoColor=white)
![Bootstrap](https://img.shields.io/badge/Bootstrap-5-7952B3?logo=bootstrap&logoColor=white)
![xUnit](https://img.shields.io/badge/Tests-xUnit-25A162)

*Aplikacja webowa umożliwiająca studentom publikowanie, przeglądanie, filtrowanie, wyszukiwanie oraz moderowanie ogłoszeń uczelnianych.*

</div>

---

## ✨ Główne funkcjonalności

- **Konta i role (ASP.NET Core Identity)** — rejestracja, logowanie, wylogowanie oraz podział uprawnień na role `User` i `Administrator`.
- **Zarządzanie ogłoszeniami (CRUD)** — dodawanie, edycja i usuwanie własnych ogłoszeń, walidacja formularzy oraz strona szczegółów ogłoszenia.
- **Przeglądanie, filtrowanie, wyszukiwanie i sortowanie**:
  - responsywna lista kart ze stronicowaniem (9 ogłoszeń na stronę),
  - filtrowanie po kategoriach (w tym domyślne kategorie zasiane migracją),
  - wyszukiwanie po słowach kluczowych (tytuł i opis),
  - sortowanie po dacie (najnowsze / najstarsze) oraz po cenie (rosnąco / malejąco).
- **Panel administratora (`/Admin`)** — moderacja i usuwanie ogłoszeń użytkowników oraz pełne zarządzanie kategoriami (`/Admin/Categories`).
- **Ochrona stron i obsługa błędów** — autoryzacja dostępu, strony błędów `403` / `404` oraz ochrona przed nadpisaniem pól (overposting) i CSRF.
- **Testy automatyczne i CI** — zestaw testów jednostkowych i integracyjnych uruchamiany automatycznie w GitHub Actions.

---

## 🛠️ Stack technologiczny

| Warstwa | Technologia |
| :--- | :--- |
| **Backend** | ASP.NET Core 8.0 (Razor Pages), C# 12 |
| **Baza danych & ORM** | SQL Server LocalDB, Entity Framework Core 8 |
| **Autoryzacja** | ASP.NET Core Identity (role `Administrator`, `User`) |
| **Frontend** | Razor, Bootstrap 5, CSS3 |
| **Testy** | xUnit, `WebApplicationFactory`, SQLite In-Memory |
| **CI/CD** | GitHub Actions, Dependabot |

---

## 📁 Struktura projektu

```text
UniBoard/
├── .github/                  # Workflow CI (tests.yml), Dependabot, szablony PR i Issues
├── Areas/Identity/           # Widoki i logika ASP.NET Core Identity
├── Data/                     # ApplicationDbContext, DbSeeder (role i konto admina)
├── Migrations/               # Migracje EF Core (schemat bazy + domyślne kategorie)
├── Models/                   # Modele domenowe: Announcement, Category, ApplicationUser, AppRoles
├── Pages/
│   ├── Admin/                # Panel administratora (moderacja ogłoszeń i kategorii)
│   ├── Announcements/        # Create, Details, Edit, Delete
│   ├── Shared/               # _Layout, _LoginPartial, skrypty walidacji
│   └── Index.cshtml(.cs)     # Strona główna: lista, filtr, wyszukiwarka, sortowanie, paginacja
├── UniBoard.Tests/           # Testy jednostkowe (Unit/) i integracyjne (Integration/)
├── wwwroot/                  # Zasoby statyczne (CSS, JS, Bootstrap)
├── Program.cs                # Konfiguracja DI, pipeline HTTP i seedera
└── UniBoard.sln              # Solucja .NET
```

---

## 🚀 Szybki start

### Wymagania

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- SQL Server LocalDB (Windows) lub kompatybilny serwer SQL Server
- Narzędzie `dotnet-ef`:

```bash
dotnet tool install --global dotnet-ef --version 8.0.*
```

### 1. Sklonowanie repozytorium i migracja bazy danych

```bash
git clone https://github.com/oleksandrperemybida-hub/UniBoard.git
cd UniBoard
dotnet ef database update
```

> Domyślny connection string w `appsettings.json` wskazuje na `(localdb)\MSSQLLocalDB` i bazę `UniBoard`.
> Po każdym `git pull` z nowymi migracjami uruchom ponownie `dotnet ef database update`.

### 2. Konfiguracja konta administratora (`user-secrets`)

Dane konta administratora **nie są przechowywane w repozytorium**. Ustaw je lokalnie w katalogu głównym projektu (obok `UniBoard.csproj`):

```bash
dotnet user-secrets init
dotnet user-secrets set "Admin:Email" "admin@uniboard.local"
dotnet user-secrets set "Admin:Password" "TwojeHaslo1!"
```

- Hasło musi spełniać wymagania ASP.NET Core Identity (min. 6 znaków, wielka i mała litera, cyfra, znak specjalny).
- Role (`Administrator`, `User`) oraz konto administratora są tworzone automatycznie przy starcie aplikacji.
- Jeśli sekrety nie są ustawione, aplikacja uruchomi się normalnie, ale konto administratora nie zostanie utworzone (ostrzeżenie w logach).
- Panel administratora jest dostępny pod adresem `/Admin`.

### 3. Uruchomienie aplikacji

```bash
dotnet run
```

Domyślne adresy lokalne (`Properties/launchSettings.json`):
- HTTP: `http://localhost:5041`
- HTTPS: `https://localhost:7039`

---

## 🧪 Uruchamianie testów

Projekt zawiera testy jednostkowe oraz integracyjne oparte na **xUnit** i **SQLite In-Memory** (nie wymagają uruchomionego LocalDB):

```bash
# Wszystkie stabilne testy (tak samo jak w GitHub Actions CI)
dotnet test UniBoard.Tests/UniBoard.Tests.csproj --configuration Release --filter "Category!=KnownBug"

# Wszystkie testy (łącznie z oznaczonymi jako KnownBug)
dotnet test UniBoard.Tests/UniBoard.Tests.csproj
```

Szczegółowa dokumentacja testów znajduje się w [UniBoard.Tests/README.md](UniBoard.Tests/README.md).

---

## 👥 Zespół projektowy

| Osoba | Obszar prac |
| :--- | :--- |
| **Oleksandr Peremybida** | Szkielet projektu, Identity, Panel Admina, Ochrona stron / błędy, Wyszukiwarka i sortowanie, CI/CD |
| **Vladyslav Chehodar** | Konfiguracja SQL Server & EF Core, Model danych, Role, Kategorie domyślne |
| **Dominika Shostatska** | Layout aplikacji, Strona szczegółów ogłoszenia, Filtrowanie po kategorii |
| **Mamchenko** | Formularz dodawania, Lista ogłoszeń, Edycja i usuwanie własnych ogłoszeń |
| **Priesnietsov** | Testy jednostkowe i integracyjne (Sprint 1 & Sprint 2), raporty jakości |

---

## 🤝 Zasady współpracy

Szczegółowe zasady tworzenia gałęzi, commitów i Pull Requestów opisano w pliku [CONTRIBUTING.md](CONTRIBUTING.md).
