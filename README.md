<p align="center">
  <img src="assets/app-256.png" width="112" alt="Значок Старт-пака">
</p>

<h1 align="center">Старт-пак</h1>

<p align="center">
  Нужные программы одной кнопкой: zapret, TG WS Proxy, Cloudflare WARP и другие VPN, Telegram, Discord и Spotify.<br>
  Для Windows 10 и 11. Бесплатно, без рекламы и без сбора данных.
</p>

<p align="center">
  <a href="https://github.com/hTTT9/StartPack/releases/latest"><img src="https://img.shields.io/github/v/release/hTTT9/StartPack?label=%D0%B2%D0%B5%D1%80%D1%81%D0%B8%D1%8F" alt="Последняя версия"></a>
  <a href="https://github.com/hTTT9/StartPack/actions/workflows/build.yml"><img src="https://github.com/hTTT9/StartPack/actions/workflows/build.yml/badge.svg" alt="Сборка"></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/hTTT9/StartPack?label=%D0%BB%D0%B8%D1%86%D0%B5%D0%BD%D0%B7%D0%B8%D1%8F" alt="Лицензия GPL-3.0"></a>
</p>

<p align="center">
  <img src="docs/screenshot.png" width="760" alt="Главное окно Старт-пака">
</p>

## Скачать

1. Откройте [последний выпуск](https://github.com/hTTT9/StartPack/releases/latest) и скачайте `StartPack-<версия>.zip`.
2. Откройте `StartPack.exe` (можно прямо из архива) и нажмите **«Установить и открыть»**. Права администратора не нужны.
3. Если Windows пишет «Система Windows защитила ваш компьютер» — **«Подробнее» → «Выполнить в любом случае»**.
   Так бывает с любой программой без платной цифровой подписи. Контрольные суммы файлов — в `SHA256SUMS.txt` в каждом выпуске.

Дальше Старт-пак обновляется сам: кнопка **«Обновить»** появится вверху окна, когда выйдет новая версия.

## Linux (бета)

Есть версия для Ubuntu, Debian, Fedora и РЕД ОС — **[скачать бету 1.0.0](https://github.com/hTTT9/StartPack/releases/tag/linux-v1.0.0)** (новые версии — в [выпусках с меткой linux-v](https://github.com/hTTT9/StartPack/releases)):

**Ubuntu, Debian, Linux Mint** — скачайте `startpack_1.0.0_amd64.deb` и откройте двойным щелчком или в терминале, в папке с файлом:

```bash
sudo apt install ./startpack_1.0.0_amd64.deb
```

**Fedora и РЕД ОС** — скачайте `startpack-1.0.0-1.x86_64.rpm` и в терминале, в папке с файлом:

```bash
sudo dnf install ./startpack-1.0.0-1.x86_64.rpm
```

**Любой другой Linux** — скачайте `StartPack-x86_64.AppImage`, сделайте исполняемым и запустите:

```bash
chmod +x StartPack-x86_64.AppImage
./StartPack-x86_64.AppImage
```

Если AppImage не запускается (в системе нет FUSE) — `./StartPack-x86_64.AppImage --appimage-extract-and-run`.

После установки «Старт-пак» появится в меню программ. Когда программа ставит или запускает zapret, система спросит пароль администратора — zapret работает как системная служба. Удалить: `sudo apt remove startpack` или `sudo dnf remove startpack`. Если что-то не так — пришлите журнал `~/.local/share/startpack/startpack.log` и название системы с версией.

zapret на Linux — [перенос стратегий Flowseal](https://github.com/Sergeydigl3/zapret-discord-youtube-linux), Старт-пак ставит его сам. Исходники — в папке [`linux/`](linux/).

## Что умеет

- **«Запустить всё»** — по порядку и с паузами: сначала обход блокировок, потом прокси и VPN, потом мессенджеры.
- **Запустить / Остановить** на каждой карточке. У VPN ещё «Подключить» и «Отключить». Порядок меняется мышью или стрелками.
- **Сам находит программы** на ПК, а чего нет — ставит с официальных сайтов, проверяя цифровую подпись или контрольную сумму установщика. Не вышло — кнопка «С сайта» откроет официальную страницу загрузки.
- **zapret**: выбор стратегии, подбор лучшей тестом (VPN на время теста отключается и потом подключается обратно), обновления с переносом ваших списков, уборка старых версий.
- **VPN**: Cloudflare WARP, Happ, INCY, Koala Clash. Автоподключение, выбор сервера прямо с карточки.
- **Связь**: пинг YouTube, Discord, Spotify и Telegram. Красная таблетка — нажмите: Старт-пак найдёт причину и предложит исправить одной кнопкой.
- **Оверлей** поверх окон: что запущено и как со связью; настраивается размер, прозрачность, состав, угол экрана.
- **Трей, Ctrl+Alt+S, запуск с Windows, профили**, перезапуск программ, если закрылись.
- **Экспорт и импорт настроек** — перенести всё на другой ПК в один файл.

## Конфиденциальность и безопасность

- Старт-пак ничего не отправляет «домой»: нет аналитики, нет учётных записей.
- В интернет он ходит только за обновлениями (GitHub), установщиками программ (их официальные сайты) и проверкой связи (сами сервисы).
- Скачанные установщики проверяются: цифровая подпись издателя или SHA-256, опубликованная разработчиком. Обновления самого Старт-пака — по SHA-256 из выпуска.
- Нашли уязвимость — см. [SECURITY.md](SECURITY.md).

## Сборка из исходников

Нужна только Windows: компилятор C# входит в .NET Framework 4.8.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1    # out\StartPack.exe
powershell -ExecutionPolicy Bypass -File pack.ps1     # out\StartPack-<версия>.zip и SHA256SUMS.txt
```

Выпуск собирает GitHub Actions: достаточно отправить тег `v<версия>` (например, `v3.8`) — версия в теге должна совпадать с `Core.Version`.
Как помочь проекту — [CONTRIBUTING.md](CONTRIBUTING.md). История изменений — [CHANGELOG.md](CHANGELOG.md).

## Важно

Старт-пак — только «пульт запуска»: он не обходит блокировки сам и не содержит чужих программ, а запускает то, что вы установили, и скачивает программы с их официальных страниц. Пользуйтесь ими в соответствии с законами вашей страны.

## Лицензия

[GNU GPL v3](LICENSE): пользоваться, изучать и менять можно свободно, но любая изменённая версия, которую распространяют, тоже должна быть открытой под GPL и сохранять указание авторства. Название «Старт-пак» и значок — авторства [hTTT9](https://github.com/hTTT9).
