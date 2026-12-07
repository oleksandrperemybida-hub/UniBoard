# UniBoard

[![Tests](https://github.com/oleksandrperemybida-hub/UniBoard/actions/workflows/tests.yml/badge.svg)](https://github.com/oleksandrperemybida-hub/UniBoard/actions/workflows/tests.yml)

Studencka tablica ogłoszeń napisana w ASP.NET Core (.NET 8, Razor Pages) z bazą danych SQL Server i uwierzytelnianiem przez ASP.NET Core Identity.

## Funkcjonalności

- Przeglądanie listy ogłoszeń ze stronicowaniem (9 na stronę), filtrowaniem po kategorii, wyszukiwaniem po tytule i opisie oraz sortowaniem po dacie i cenie.
- Dodawanie, edycja i usuwanie własnych ogłoszeń przez zalogowanych użytkowników.
- Rejestracja, logowanie i zarządzanie kontem w oparciu o ASP.NET Core Identity z rolami `User` oraz `Administrator`.
- Panel administratora (`/Admin`) do moderacji ogłoszeń oraz zarządzania kategoriami (`/Admin/Categories`).
- Zgłaszanie ogłoszeń (przycisk „Zgłoś”) i lista zgłoszeń w panelu administratora (`/Admin/Reports`).

## Stos technologiczny

- .NET 8 / ASP.NET Core Razor Pages
- Entity Framework Core 8, SQL Server (LocalDB)
- ASP.NET Core Identity
- Bootstrap 5
- xUnit, `Microsoft.AspNetCore.Mvc.Testing`, EF Core SQLite (testy jednostkowe i integracyjne)

## Uruchomienie lokalne

### Wymagania

- .NET 8 SDK
- SQL Server LocalDB
- narzędzie `dotnet-ef`:

```bash
dotnet tool install --global dotnet-ef --version 8.0.*
```

### Baza danych

Domyślny connection string w `appsettings.json` wskazuje na `(localdb)\MSSQLLocalDB` (baza `UniBoard`). Po sklonowaniu repozytorium lub pobraniu nowych migracji wykonaj:

```bash
dotnet ef database update
```

### Konto administratora (opcjonalnie)

Dane konta administratora nie są przechowywane w repozytorium. Aby utworzyć je przy starcie aplikacji, ustaw sekrety w katalogu projektu (`UniBoard.csproj`):

```bash
dotnet user-secrets init
dotnet user-secrets set "Admin:Email" "admin@uniboard.local"
dotnet user-secrets set "Admin:Password" "TwojeHaslo1!"
```

Hasło musi spełniać wymagania Identity (min. 6 znaków, wielka i mała litera, cyfra, znak specjalny). Role (`Administrator`, `User`) i konto administratora tworzą się automatycznie przy starcie aplikacji. Jeśli sekrety nie są ustawione, aplikacja uruchamia się normalnie, ale konto administratora nie zostanie utworzone.

### Uruchomienie aplikacji

```bash
dotnet run
```

Domyślne adresy lokalne: `http://localhost:5041` oraz `https://localhost:7039`.

### Testy

Testy korzystają z SQLite In-Memory i nie wymagają uruchomionego LocalDB:

```bash
dotnet test
```

Aby uruchomić ten sam zestaw co w CI (z pominięciem testów oznaczonych jako `KnownBug`):

```bash
dotnet test UniBoard.Tests/UniBoard.Tests.csproj --configuration Release --filter "Category!=KnownBug"
```
