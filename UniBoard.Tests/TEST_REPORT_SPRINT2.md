# UniBoard - raport z testów Sprintu 2

Zakres (na podstawie komentarzy w kodzie): Task 11 (edycja własnego ogłoszenia), Task 12 (usuwanie własnego
ogłoszenia), Task 13 (kategorie domyślne w migracji), Task 14 (filtrowanie po kategorii),
Task 15 (panel admina - ogłoszenia), Task 16 (panel admina - kategorie) oraz strony błędów 403/404.

Metoda i konwencje jak w `TEST_REPORT.md` (Sprint 1): przegląd kodu + testy xUnit (jednostkowe i integracyjne,
SQLite w pamięci) + testy manualne. Testy znanych błędów mają `[Trait("Category", "KnownBug")]` i są
celowo czerwone, dopóki błąd nie zostanie naprawiony (w CI są pomijane).

## 1. Stan błędów ze Sprintu 1 (sprawdzone w kodzie)

| ID | Stan | Uwagi |
|---|---|---|
| BUG-01 (500 na szczegółach) | **naprawiony** | `Details.cshtml` nie używa już `Substring(0, 1)` na pustym nazwisku; test regresji jest zwykłym testem |
| BUG-02 (kontakt = e-mail konta autora) | **nadal otwarty** | `Details.cshtml` dalej pokazuje `Author?.Email` zamiast `Announcement.Contact` |
| BUG-03 (cena 0 = "0 zł" na szczegółach) | **nadal otwarty** | |
| BUG-04 (linki /MyAnnouncements, /Favorites, /Contact -> 404) | **nadal otwarty** | `_Layout.cshtml` bez zmian |
| BUG-05 (Trim po walidacji, dodawanie) | **nadal otwarty** | `Create.cshtml.cs` bez zmian |
| BUG-06 (Range(int) na decimal) | do potwierdzenia | zależy od wyniku testu `BUG06_...` |

## 2. Nowe znaleziska

| ID | Waga | Gdzie | Krótko | Właściciel |
|---|---|---|---|---|
| BUG-07 | Niski | `Pages/Announcements/Edit.cshtml.cs` | Ten sam problem co BUG-05: walidacja długości przed `Trim()`. Tytuł `" ab "` przechodzi i zapisuje się jako `"ab"` (2 znaki < minimum 3) | Task 11 |

Poprawka BUG-05 i BUG-07 naraz: wspólna metoda w `CreateModel.AnnouncementInput` albo przycinanie pól przed walidacją
(`Input.Title = Input.Title.Trim(); ModelState.Clear(); TryValidateModel(Input);`).

### Uwagi (nie błędy, do decyzji zespołu)

- Wejście bezpośrednio na `/Error` (bez parametru) zwraca **403** i pokazuje "Brak dostępu" - skutek tego, że
  `ErrorModel` traktuje brak `statusCode` jako przekierowanie z `AccessDeniedPath`. Zwykły użytkownik nie trafi tam sam,
  ale wygląda to dziwnie. (Zachowanie opisane testem `ErrorModelTests`.)
- Panel `/Admin` pokazuje datę dodania w UTC, lista publiczna w czasie lokalnym.
- Panel `/Admin` wczytuje wszystkie ogłoszenia naraz (bez stronicowania) - przy dużej bazie będzie wolny.
- Kategorie domyślne dodaje teraz migracja, nie `DbSeeder`. Baza utworzona inaczej niż przez `dotnet ef database update`
  (np. `EnsureCreated`) nie będzie ich miała - dotyczy to też testów (dlatego testy same tworzą kategorie).
- Unikalność nazwy kategorii bez względu na wielkość liter opiera się na kolacji SQL Server; w testach na SQLite
  funkcja `lower()` nie obsługuje polskich znaków, więc ten przypadek da się sprawdzić tylko ręcznie (TC-38).
- Pole ceny w edycji nadal ma `step="1"` (nie da się wpisać groszy).
- Komentarze w `Program.cs` i `Error.cshtml.cs` są po rosyjsku, reszta kodu po polsku (kosmetyka).
- Pozytywnie: autor jest sprawdzany także przy POST (edycja, usuwanie), nie tylko przy ukrywaniu przycisków; formularze mają antiforgery.

## 3. Pokrycie testami automatycznymi

Pliki oznaczone * były już w repozytorium (zrobione przez zespół); pozostałe są nowe.

| Plik | Zakres |
|---|---|
| `Unit/EditModelTests.cs` | tylko autor edytuje (Forbid dla obcego i anonima), wypełnienie formularza, zapis z trim, autor i data bez zmian, błędna kategoria, BUG-07 |
| `Unit/DeleteModelTests.cs` | tylko autor usuwa, 404, usuwa tylko wybrane ogłoszenie, nie usuwa kategorii/użytkownika |
| `Unit/AdminAnnouncementsModelTests.cs` | lista wszystkich ogłoszeń (bez limitu 9), usuwanie cudzych, 404, atrybuty `[Authorize(Roles)]` stron admina |
| `Unit/IndexFilterAndErrorModelTests.cs` | filtr kategorii (liczba, strony, kolejność, pusta/nieznana kategoria), logika strony błędów 403/404/500 |
| `Unit/AdminCategoriesModelTests.cs` * | Task 16, logika |
| `Unit/SeedDefaultCategoriesMigrationTests.cs` * | Task 13, SQL migracji |
| `Integration/EditDeleteAnnouncementPageTests.cs` | HTTP: dostęp, zapis, overposting, antiforgery, widoczność przycisków Edytuj/Usuń tylko dla autora |
| `Integration/FilterAdminErrorPageTests.cs` | HTTP: filtr + stronicowanie z zachowaniem kategorii, panel admina (lista, usuwanie, odmowy), strony 404/403 |
| `Integration/AdminCategoriesPageTests.cs` * | Task 16, HTTP |

## 4. Testy manualne Sprintu 2

Przygotowanie: `dotnet ef database update` (migracja kategorii), user-secrets admina (README), dwa konta zwykłe (A i B) i admin.

| ID | Zadanie | Kroki | Oczekiwany wynik | Wynik |
|---|---|---|---|---|
| TC-22 | #11 | Zaloguj jako A, otwórz własne ogłoszenie, kliknij "Edytuj" | Formularz wypełniony aktualnymi danymi | |
| TC-23 | #11 | Zmień tytuł, cenę, kategorię, zapisz | Przekierowanie na szczegóły, zielony komunikat, nowe dane; autor i data bez zmian | |
| TC-24 | #11 | Zapisz formularz z pustym tytułem / złym e-mailem | Komunikaty walidacji, nic nie zapisano | |
| TC-25 | #11 | Zaloguj jako B, wpisz ręcznie adres `/Announcements/Edit/{id ogłoszenia A}` | Strona 403 "Brak dostępu" | |
| TC-26 | #11 | Jako B otwórz szczegóły ogłoszenia A | Brak przycisków "Edytuj" i "Usuń" | |
| TC-27 | #11 | Edytuj tytuł na ` ab ` (spacje) | Powinien być błąd (**BUG-07**) | |
| TC-28 | #12 | Jako A na szczegółach kliknij "Usuń", potem "Anuluj" | Okno się zamyka, ogłoszenie zostaje | |
| TC-29 | #12 | Jako A kliknij "Usuń", potem "Usuń ogłoszenie" | Przekierowanie na listę, komunikat, ogłoszenia nie ma | |
| TC-30 | #12 | Jako B wpisz `/Announcements/Delete/{id ogłoszenia A}` | Strona 403 | |
| TC-31 | #12 | Otwórz szczegóły usuniętego ogłoszenia | Strona 404 (własna) | |
| TC-32 | #14 | Na liście wybierz kategorię z listy rozwijanej | Tylko ogłoszenia tej kategorii, licznik zgodny | |
| TC-33 | #14 | Filtr na kategorii z >9 ogłoszeniami, przejdź na stronę 2 | Filtr zostaje, strona 2 pokazuje resztę | |
| TC-34 | #14 | Wybierz kategorię bez ogłoszeń, potem "Wyczyść filtr" | Komunikat o braku ogłoszeń; po wyczyszczeniu lista pełna | |
| TC-35 | #15 | Admin: `/Admin` | Tabela wszystkich ogłoszeń, zakładki "Ogłoszenia"/"Kategorie" | |
| TC-36 | #15 | Admin usuwa cudze ogłoszenie (z potwierdzeniem) | Ogłoszenie znika, komunikat | |
| TC-37 | #16 | Admin: dodaj kategorię, zmień jej nazwę, usuń pustą | Wszystko działa, komunikaty | |
| TC-38 | #16 | Dodaj kategorię `elektronika` gdy jest `Elektronika`; potem `KSIĄŻKI I NOTATKI` | Komunikat "już istnieje" w obu przypadkach | |
| TC-39 | #16 | Kategoria z ogłoszeniami | Przycisk "Usuń" nieaktywny | |
| TC-40 | #16 | Zwykły użytkownik wchodzi na `/Admin/Categories` | Strona 403 | |
| TC-41 | #13 | Pusta baza: `dotnet ef database update`, uruchom aplikację | Jest 6 kategorii domyślnych; ponowne `update` nie dubluje | |
| TC-42 | błędy | Wpisz nieistniejący adres | Własna strona 404 z przyciskiem powrotu | |
