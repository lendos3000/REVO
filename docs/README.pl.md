<p align="center"><a href="../README.md">English</a> &nbsp; · &nbsp; <a href="README.ru.md">Русский</a> &nbsp; · &nbsp; <b>Polski</b></p>

![REVO 1.7 by Lendos](revo-header.svg)

<p align="center"><b><a href="https://github.com/lendos3000/REVO/releases">Pobierz REVO dla systemu Windows x64</a> &nbsp; · &nbsp; <a href="../CHANGELOG.md#polski">Zmiany w wersji 1.7</a></b></p>

**Naciśnij Alt + F10, aby zapisać ostatnie pięć minut z ekranu.** REVO nagrywa jeden wybrany monitor w systemie Windows 10 lub 11. Powtórkę można zapisać również podczas dłuższego nagrania.

**Nowości w wersji 1.7** REVO obsługuje Intel Quick Sync i AMD AMF na zgodnych zintegrowanych i dedykowanych układach graficznych. Nadal działa też NVIDIA NVENC. Podczas nagrywania naciśnij **Alt + Z → ⓘ**, aby sprawdzić koder i docelową liczbę klatek na sekundę.

<p align="center"><img src="pl-panel.png" width="300" alt="Panel REVO z przyciskiem zapisywania powtórki"></p>

## Pierwsza powtórka

1. Pobierz instalator wybranej wersji ze strony wydań. Instalator nie ma podpisu cyfrowego. Zawiera .NET i FFmpeg. Przed aktualizacją zapisz powtórkę, zakończ nagrywanie i zamknij REVO z menu w zasobniku systemowym.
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

## Co oznaczają ikony

Kolejne ikony od góry oznaczają **mikrofon**, **powtórkę** i **nagrywanie ręczne**. Widać tylko aktywne funkcje. Ikona mikrofonu pozostaje widoczna podczas przerw w mówieniu, dopóki REVO odbiera dane z mikrofonu. Gdy wyłączysz wszystkie funkcje, wskaźnik zniknie.

<p align="center"><img src="overlay.png" width="588" alt="Siedem kombinacji ikon mikrofonu, powtórki i nagrywania w powiększeniu"></p>

Otwórz paletę w lewym górnym rogu i wybierz jeden z 18 kolorów. REVO zapamięta Twój wybór. Gdy na wybranym monitorze grasz na pełnym ekranie, ikony stanu przesuwają się bliżej dolnej krawędzi. Po powrocie na pulpit znów znajdą się nad paskiem zadań.

Wskaźnik przepuszcza kliknięcia i może być widoczny na nagraniach. Jeśli gra w trybie pełnoekranowym na wyłączność go zasłania, wypróbuj tryb okna bez ramek.

## Obraz i dźwięk

- **Ekran** — W ustawieniach wybierz 30 lub 60 kl./s i przepływność. REVO zachowuje proporcje obrazu na monitorach pionowych i poziomych. Jeśli sprzętowe kodowanie H.264 jest niedostępne, REVO używa procesora i nagrywa do 30 kl./s. Przy dłuższym przeciążeniu liczba klatek może spaść do 30, 20 lub 15 kl./s do końca sesji. Dwusekundowy bufor dźwięku pomaga przy krótkich opóźnieniach obrazu.
- **Dźwięk** — W sekcji **Słuchawki** wybierz jedno wyjście dźwięku lub pozostaw opcję **Wszystkie urządzenia**, aby nagrywać aplikacje korzystające z różnych wyjść. Domyślnie plik MP4 zawiera jedną ścieżkę stereo AAC z dźwiękiem systemu i mikrofonu. Włącz **Oddzielne ścieżki audio**, aby dodać dwie ścieżki do montażu. Po odłączeniu wybranego urządzenia REVO czeka na ponowne połączenie i nadal nagrywa obraz oraz dźwięk włączonego mikrofonu.
- **Mikrofon** — Wybierz urządzenie i kliknij czerwoną ikonę mikrofonu. Lokalna redukcja szumów ogranicza stały szum tylko w nagraniach REVO. Nie zawsze potrafi oddzielić głosy rozmówców. Wyłącz ją, aby nagrać głos bez obróbki.
- **Pliki** — Folder galerii możesz zmienić w ustawieniach. Tymczasowe fragmenty trafiają do `%LOCALAPPDATA%\REVO\Buffer`. Zostaw miejsce na nie i na gotowy plik MP4. **Zapisz powtórkę przed zmianą monitora, liczby klatek lub przepływności**. Każda z tych zmian zeruje bufor.

## Odinstalowanie

Zakończ nagrywanie i eksport, a następnie zapisz potrzebną powtórkę. Otwórz **Ustawienia → Aplikacje**, potem **Zainstalowane aplikacje** w Windows 11 lub **Aplikacje i funkcje** w Windows 10. Wybierz **REVO 1.7 → Odinstaluj**. Nagrania, zrzuty ekranu i ustawienia pozostaną na dysku. Aby przenieść aplikację na inny dysk, odinstaluj ją i ponownie uruchom instalator.

## Kompilacja i licencja

[Instrukcja kompilacji i testów po angielsku](Building.md) · [Konfiguracja FFmpeg](FFmpeg-build.txt) · [Licencja NAudio](../NAudio-LICENSE.txt)

[Licencja REVO](../LICENSE) pozwala bezpłatnie korzystać z programu w domu i w pracy, zmieniać kod oraz udostępniać kopie za darmo z zachowaniem licencji i informacji o prawach autorskich. **Nie wolno sprzedawać REVO, jego modyfikacji, dostępu do programu ani produktów, które w istotnym zakresie kopiują chronione elementy jego szaty graficznej.** Na własnych nagraniach, zrzutach ekranu i transmisjach można zarabiać. Komponenty innych dostawców mają własne licencje.
