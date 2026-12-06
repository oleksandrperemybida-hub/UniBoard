# Zasady współpracy (Contributing)

Dziękujemy za wkład w rozwój projektu **UniBoard**! Poniżej znajdziesz krótkie wytyczne dotyczące pracy z repozytorium.

## 🌿 Nazewnictwo gałęzi

Twórz osobne gałęzie od aktualnego `main`:

- `feature/<numer>-<krotki-opis>` — nowa funkcjonalność (np. `feature/19-search-and-sort`)
- `fix/<krotki-opis>` — poprawka błędu
- `chore/<krotki-opis>` — konfiguracja, CI, zależności
- `docs/<krotki-opis>` — dokumentacja

## 💬 Konwencja commitów

Stosujemy zwięzłe komunikaty w stylu Conventional Commits:

- `feat: Task 19 - Wyszukiwarka i sortowanie ogłoszeń`
- `fix: poprawka walidacji ceny ogłoszenia`
- `test: dodanie testów integracyjnych dla wyszukiwarki`
- `docs: aktualizacja README`
- `chore(ci): konfiguracja Dependabot`

## ✅ Przed otwarciem Pull Requesta

1. Upewnij się, że gałąź jest aktualna względem `main`.
2. Uruchom testy lokalnie:
   ```bash
   dotnet test UniBoard.Tests/UniBoard.Tests.csproj --configuration Release --filter "Category!=KnownBug"
   ```
3. Nie commituj danych wrażliwych (haseł, `user-secrets`, plików lokalnych ani raportów tymczasowych).
4. Wypełnij szablon Pull Requesta i opisz krótko zakres zmian oraz sposób weryfikacji.
