# Uwagi z przeglądu kodu — do poprawienia

## 1. Nakładka błędów może zawiesić przeglądarkę

**Gdzie:** `src/ImageTransmission.Infrastructure/SimulationService.cs` (`DecodeAll`, ok. l. 182–186),
`frontend/src/app/components/simulation-result/simulation-result.html` (ok. l. 95).

**Problem:** dla każdego poprawionego lub błędnego bloku tworzony jest osobny `ErrorRegion` 1×1 px,
a frontend renderuje każdy region jako osobny `<span>`. Przykład: obraz 512×512, Hamming (7,4), p = 0.05
to ok. 520 tys. bloków, z czego ~30% ma co najmniej jeden błąd, czyli ponad 150 tys. regionów w JSON i w DOM.
Dla Hamminga dwa bloki trafiają na ten sam piksel, więc regiony się dublują.

**Do zrobienia:**
- [ ] Agregować regiony w kafelki (np. 8×8 px) z licznikami `corrected` / `uncorrectable` / `undetected`
      i najgorszym statusem w kafelku **albo** rysować nakładkę na `<canvas>`.
- [ ] Usunąć duplikaty regionów dla kodów z `MessageLength < 8`.
- [ ] Ewentualnie ograniczyć liczbę zwracanych regionów i zwracać flagę `truncated`.

## 2. Uszkodzony / niebędący obrazem plik zwraca 500 zamiast 400

**Gdzie:** `src/ImageTransmission.Api/ApiEndpoints.cs`: `POST /api/simulations` (catch ok. l. 83),
`POST /api/images/grayscale` (brak obsługi błędów), `POST /api/simulations/{id}/exports`.

**Problem:** `Image.LoadAsync` rzuca `UnknownImageFormatException` / `InvalidImageContentException`,
które nie dziedziczą po `ArgumentException`, więc nie są łapane. `MockExportService` rzuca
`ArgumentException` (zły format) i `KeyNotFoundException` (brak symulacji), co też kończy się 500.

**Do zrobienia:**
- [ ] Łapać `ImageFormatException` (bazowy typ ImageSharp) w obu endpointach z uploadem → 400.
- [ ] W eksporcie: `ArgumentException` → 400, `KeyNotFoundException` → 404.
- [ ] Rozważyć jeden wspólny handler (`IExceptionHandler` / `ProblemDetails`) zamiast try/catch w każdym endpoincie.

## 3. Brak limitu wymiarów obrazu (ryzyko OOM)

**Gdzie:** `SimulationService.CreateResultAsync`, `ImageService.ConvertToGrayscaleAsync`.

**Problem:** frontend ogranicza plik do 10 MB, backend tylko do limitu Kestrela (30 MB). Mały PNG
może się rozpakować do ogromnych wymiarów. Bity trzymane są w `bool[]` (1 bajt na bit) i kopiowane
kilka razy (oryginał, surowy zaszumiony, zakodowany, zaszumiony zakodowany, zdekodowany).

**Do zrobienia:**
- [ ] Przed dekodowaniem sprawdzić wymiary przez `Image.IdentifyAsync` i odrzucać (400) obrazy
      powyżej np. 2048×2048 (stała w konfiguracji).
- [ ] Ustawić jawny limit rozmiaru żądania (`FormOptions.MultipartBodyLengthLimit` / `RequestSizeLimit`)
      spójny z limitem we frontendzie.
- [ ] Ograniczyć `burstCount` / `burstLength` do sensownych wartości (np. ≤ długość strumienia).

## 4. Wyniki nigdy nie są usuwane z pamięci

**Gdzie:** `SimulationService`, `ImageService`, `MockExportService`: `ConcurrentDictionary` w singletonach.

**Problem:** każda symulacja zostawia w pamięci 3 PNG i wynik (z listą regionów) aż do restartu procesu.

**Do zrobienia:**
- [ ] Zastąpić słowniki `IMemoryCache` z wygasaniem (np. sliding 30 min) i `SizeLimit`
      **albo** prostym limitem liczby wpisów (usuwanie najstarszych).

## 5. Frontend nie startuje, gdy API nie odpowiada

**Gdzie:** `frontend/src/app/app.config.ts` (`provideAppInitializer`),
`frontend/src/app/services/translation-service/translation.service.ts` (`initialize` / `loadLocale`).

**Problem:** initializer czeka na `GET /api/translations/{locale}`. Błąd HTTP odrzuca promise
i Angular nie uruchamia aplikacji (biała strona, zamiast np. komunikatu o niedostępnym API).

**Do zrobienia:**
- [ ] Łapać błąd w `initialize()` i zostawić pusty słownik (`translate` i tak zwraca klucz).
- [ ] Analogicznie w `toggleLocale()`: przy błędzie nie zmieniać języka i nie zostawiać nieobsłużonego promise'a.

---

## Weryfikacja po poprawkach

- [ ] `dotnet build` i `dotnet test` zielone.
- [ ] Testy integracyjne w `tests/ImageTransmission.Api.Tests` (obecnie pusty projekt), przez `WebApplicationFactory`:
  - poprawny `POST /api/simulations` z ustalonym seedem → 200 i deterministyczne metryki,
  - plik niebędący obrazem → 400,
  - obraz powyżej limitu wymiarów → 400,
  - eksport dla nieistniejącej symulacji → 404.
- [ ] Ręcznie: obraz ~1024×1024, Hamming (7,4), p = 0.1: wynik i nakładka renderują się płynnie.
- [ ] Ręcznie: wyłączone API → frontend się ładuje i pokazuje komunikat błędu.
