<p align="center"><a href="../README.md">English</a> &nbsp; · &nbsp; <a href="README.ru.md">Русский</a> &nbsp; · &nbsp; <b>Polski</b></p>

![REVO 1.2 by Lendos](revo-header.svg)

<p align="center"><b><a href="https://github.com/lendos3000/REVO/releases/download/v1.2/REVO-1.2-Setup.exe">Pobierz REVO 1.2 dla Windows x64</a></b> &nbsp; · &nbsp; <a href="https://github.com/lendos3000/REVO/releases/tag/v1.2">Zmiany i suma kontrolna</a></p>

**Naciśnij Alt + F10, aby zapisać ostatnie pięć minut z ekranu.** REVO nagrywa jeden wybrany monitor w systemie Windows 10 lub 11. Powtórkę można zapisać również podczas dłuższego nagrania.

**Nowość w wersji 1.2** Gdy przełączasz się między grą pełnoekranową a pulpitem za pomocą Alt + Tab, REVO zachowuje historię powtórki i kontynuuje nagrywanie. Jeśli Windows przestanie dostarczać klatki, licznik zmieni kolor na bursztynowy. Podczas przywracania przechwytywania nadal możesz zapisać gotowe fragmenty. W filmie może zabraknąć obrazu z czasu przerwy.

<p align="center"><img src="pl-panel.png" width="300" alt="Panel REVO z przyciskiem zapisywania powtórki"></p>

## Pierwsza powtórka

1. Pobierz **REVO-1.2-Setup.exe** z linku powyżej. Instalator nie ma podpisu cyfrowego. Zawiera .NET i FFmpeg. Przed aktualizacją zapisz powtórkę, zakończ nagrywanie i zamknij REVO z menu w zasobniku systemowym.
2. Uruchom instalator. Wybierz pusty folder na dysku lokalnym lub pozostaw `%LOCALAPPDATA%\Programs\REVO`. Przy aktualizacji zachowaj dotychczasową lokalizację. Po instalacji REVO uruchomi się automatycznie. Możesz wtedy usunąć instalator.
3. Naciśnij **Alt + Z** i wybierz monitor. Przy pierwszym uruchomieniu interfejs jest po angielsku. Otwórz [ustawienia](pl-settings.png), kliknij globus i wybierz **Polski**. Dostępne są również English i Русский.
4. Po kilku sekundach naciśnij **Alt + F10**. Otwórz galerię i przewijaj klipy kółkiem myszy. Domyślnie REVO zapisuje je w folderze `Wideo\REVO`, w osobnych podfolderach dla gier i pulpitu.

> Przy pierwszym uruchomieniu **powtórka, nagrywanie dźwięku systemowego i start z systemem Windows są włączone**. Mikrofon jest wyciszony. Na nagraniu może być widać wszystko, co pojawia się na wybranym ekranie, w tym panel REVO. Wyłącz powtórkę przed otwarciem prywatnych materiałów.

## Skróty klawiszowe

| Klawisze | Działanie |
| --- | --- |
| **Alt + Z** | Pokaż lub ukryj panel |
| **Alt + F10** | Zapisz do pięciu minut powtórki |
| **Alt + F9** | Rozpocznij lub zatrzymaj nagrywanie |
| **Alt + F1** | Zapisz zrzut ekranu w formacie PNG bez panelu |

Jeśli skrót jest zajęty, sprawdź aktywne skróty w sekcji **ⓘ**. Niektóre gry wymagają trybu okienkowego lub okna bez ramek.

## Obraz i dźwięk

- **Ekran** — REVO zachowuje proporcje obrazu na monitorach pionowych i poziomych. W ustawieniach wybierz 30 lub 60 klatek na sekundę i przepływność. REVO korzysta z NVIDIA NVENC, gdy jest dostępny. Może też kodować obraz programowo w H.264. Wydajność zależy od sprzętu.
- **Dźwięk** — REVO przechwytuje dźwięk z dostępnych urządzeń odtwarzających systemu Windows. Gra i rozmowa mogą być słyszalne razem, nawet jeśli aplikacje są na różnych monitorach. Plik MP4 zawiera trzy ścieżki stereo AAC — domyślny miks, system i mikrofon. Ten sam dźwięk skierowany do kilku urządzeń może się dublować.
- **Mikrofon** — Wybierz urządzenie i kliknij czerwoną ikonę mikrofonu. Lokalna redukcja szumów ogranicza stały szum tylko w nagraniach REVO. Nie zawsze potrafi oddzielić głosy rozmówców. Wyłącz ją, aby nagrać głos bez obróbki.
- **Pliki** — Folder galerii możesz zmienić w ustawieniach. Tymczasowe fragmenty trafiają do `%LOCALAPPDATA%\REVO\Buffer`. Zostaw miejsce na nie i na gotowy plik MP4. **Zapisz powtórkę przed zmianą monitora, liczby klatek lub przepływności**. Każda z tych zmian zeruje bufor.

## Odinstalowanie

Zakończ nagrywanie i eksport, a następnie zapisz potrzebną powtórkę. Otwórz **Ustawienia → Aplikacje**, potem **Zainstalowane aplikacje** w Windows 11 lub **Aplikacje i funkcje** w Windows 10. Wybierz **REVO 1.2 → Odinstaluj**. Nagrania, zrzuty ekranu i ustawienia pozostaną na dysku. Aby przenieść aplikację na inny dysk, odinstaluj ją i ponownie uruchom instalator.

## Kompilacja i licencja

[Instrukcja kompilacji i testów po angielsku](Building.md) · [Konfiguracja FFmpeg](FFmpeg-build.txt) · [Licencja NAudio](../NAudio-LICENSE.txt)

[Licencja REVO](../LICENSE) pozwala bezpłatnie korzystać z programu w domu i w pracy, zmieniać kod oraz udostępniać kopie za darmo z zachowaniem licencji i informacji o prawach autorskich. **Nie wolno sprzedawać REVO, jego modyfikacji, dostępu do programu ani produktów, które w istotnym zakresie kopiują chronione elementy jego szaty graficznej.** Na własnych nagraniach, zrzutach ekranu i transmisjach można zarabiać. Komponenty innych dostawców mają własne licencje.
