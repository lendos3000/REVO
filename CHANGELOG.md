# REVO 1.7

[English](#english) · [Русский](#русский) · [Polski](#polski)

## English

- **Intel and AMD graphics.** Record and save replays with Intel Quick Sync on supported integrated graphics and Intel Arc, or AMD AMF on supported integrated Radeon graphics and Radeon RX. NVIDIA NVENC remains available. REVO tries the GPU connected to your display first. Hardware H.264 encoding requires a compatible GPU and driver.
- **Automatic fallback.** If the hardware paths fail, REVO uses the CPU at up to 30 FPS. When encoding keeps falling behind, the target can step down from 60 to 30, 20 or 15 FPS for that session. Resolution, saved settings and completed replay segments stay intact. Restarting the encoder can leave a brief gap.
- **Audio under load.** A separate queue holds up to two seconds of system and microphone audio during brief video stalls. This reduces the risk of crackling or missing audio.
- **Check the encoder.** While recording or buffering a replay, press **Alt + Z → ⓘ** to see the active encoder and target FPS.

**Updating** — Save any replay you want to keep, finish recording and exporting, exit REVO from the system tray and run `REVO-1.7-Setup.exe` in the existing installation folder. The Windows x64 installer is unsigned.

## Русский

- **Графика Intel и AMD.** Для записи и откатов REVO поддерживает Intel Quick Sync на совместимой встроенной графике Intel и картах Arc, а также AMD AMF на совместимой встроенной графике Radeon и картах Radeon RX. Поддержка NVIDIA NVENC сохранена. Сначала REVO пробует графику выбранного монитора. Для аппаратного кодирования H.264 нужны совместимый графический чип и драйвер.
- **Автоматический резервный режим.** Если аппаратные способы не сработали, REVO кодирует видео на процессоре с частотой до 30 кадров/с. При длительной перегрузке частота может ступенчато снизиться с 60 до 30, 20 или 15 кадров/с до конца сеанса. Разрешение, настройки и готовые фрагменты отката сохраняются. При перезапуске кодировщика возможен короткий пропуск.
- **Звук под нагрузкой.** Если запись видео ненадолго задержалась, отдельная очередь удерживает до двух секунд звука системы и микрофона. Это снижает риск треска и пропусков звука.
- **Проверка кодировщика.** Во время записи или накопления отката нажми **Alt + Z → ⓘ**. Там видны активный кодировщик и целевая частота кадров.

**Обновление** — Сохрани нужный откат, заверши запись и экспорт, выйди из REVO через трей. Запусти `REVO-1.7-Setup.exe` и выбери текущую папку установки. Установщик для Windows x64 без цифровой подписи.

## Polski

- **Grafika Intel i AMD.** Do nagrań i powtórek REVO obsługuje Intel Quick Sync na zgodnych zintegrowanych układach Intel i kartach Arc oraz AMD AMF na zgodnych zintegrowanych układach Radeon i kartach Radeon RX. Nadal działa też NVIDIA NVENC. REVO najpierw sprawdza układ podłączony do wybranego monitora. Sprzętowe kodowanie H.264 wymaga zgodnego układu i sterownika.
- **Tryb awaryjny.** Jeśli kodowanie sprzętowe się nie powiedzie, REVO korzysta z procesora i nagrywa do 30 kl./s. Przy dłuższym przeciążeniu docelowa liczba klatek może stopniowo spaść z 60 do 30, 20 lub 15 kl./s do końca sesji. Rozdzielczość, ustawienia i gotowe fragmenty powtórki zostają zachowane. Ponowne uruchomienie kodera może spowodować krótką przerwę.
- **Dźwięk pod obciążeniem.** Przy krótkich opóźnieniach obrazu oddzielna kolejka przechowuje do dwóch sekund dźwięku systemu i mikrofonu. Zmniejsza to ryzyko trzasków i przerw w dźwięku.
- **Sprawdzanie kodera.** Podczas nagrywania lub buforowania powtórki naciśnij **Alt + Z → ⓘ**, aby zobaczyć aktywny koder i docelową liczbę klatek na sekundę.

**Aktualizacja** — Zapisz potrzebną powtórkę, zakończ nagrywanie i eksport, a następnie zamknij REVO z poziomu zasobnika systemowego. Uruchom `REVO-1.7-Setup.exe` i wybierz obecny folder instalacji. Instalator dla Windows x64 nie ma podpisu cyfrowego.

---

[REVO 1.6](https://github.com/lendos3000/REVO/blob/v1.6/CHANGELOG.md)
