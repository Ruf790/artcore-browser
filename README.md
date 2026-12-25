# ArtCore Browser

Независимый браузер для Windows со **своим Chromium внутри** (CEF / CefSharp) — без Edge, WebView2 и сервисов Microsoft или Google. Интерфейс на **Bootstrap 5** и **Font Awesome 6**, вертикальные вкладки, встроенная блокировка рекламы, свой менеджер паролей. Программа семейства ArtCore — рядом с [ArtCore Client](https://github.com/Ruf790/artcore-torrent-client), Player, Music, Convert и Sound.

*An independent Windows browser with its own Chromium (CEF / CefSharp). English below.*

![Светлая тема, вертикальные вкладки](docs/screenshots/01-light-vertical-newtab.png)
![Тёмная тема, меню](docs/screenshots/03-dark-menu.png)

![Группы вкладок](docs/screenshots/09-light-tab-groups.png)
![Режим чтения](docs/screenshots/12-sepia-reading-view.png)

Ещё: [панель вкладок](docs/screenshots/15-light-tabs-panel.png), [код страницы](docs/screenshots/16-light-source-view.png), [меню группы](docs/screenshots/10-light-group-menu.png), [видео в ArtCore Player](docs/screenshots/11-light-video-panel.png), [меню адресной строки](docs/screenshots/13-light-address-menu.png), [группы сверху](docs/screenshots/14-dark-horizontal-groups.png), [тёмная тема](docs/screenshots/02-dark-vertical-page.png), [вкладки сверху и загрузки](docs/screenshots/04-light-horizontal-downloads.png), [новая вкладка в тёмной теме](docs/screenshots/05-dark-horizontal-newtab.png), [настройки](docs/screenshots/06-light-settings.png), [избранное](docs/screenshots/07-light-favorites.png), [InPrivate](docs/screenshots/08-private-window.png).

## Возможности

- **3.3**: **журнал и вкладки между компьютерами** — через ту же зашифрованную папку, что избранное и пароли: удалённое на одном компьютере удаляется и на остальных, вкладки других компьютеров открываются из меню вкладок. **Движок Chromium** проверяется каждую неделю, и сборка с новым готовится сама.
- **3.2 — доводка**: меню больше не обрезаются (главное меню стало короче, остальное — в «Других инструментах»), в них видны ваши сочетания клавиш. **Видео, которое встроенный Chromium не показывает**, получает на своём месте кнопку «Смотреть в ArtCore Player». **Тёмная тема для сайта** — переключателем в меню «…», в меню страницы и у замка. Чёрные значки сайтов видны в тёмной теме, чистые углы страницы, настройки умещаются в узком окне, меню готовы до первого нажатия, время запуска — в диспетчере задач.
- **3.1.3**: страница больше не мигает белым каждые 12 секунд, журнал сохраняется в фоне.
- **3.1 — ускоренные загрузки**: файл качается в несколько потоков сразу (до 16), пауза сохраняет скачанное даже после закрытия браузера, общее ограничение скорости на все загрузки; сайт, который не отдаёт файл частями, качается обычным способом. **Пометки на снимках экрана** (кнопка «Пометки» после снимка): ручка, маркер, стрелка, рамка, овал, текст, скрытие размытием, обрезка, отмена; сохранить поверх или копией, копировать. **Видео, которое встроенный Chromium не может показать** (H.264/AAC), браузер сам предлагает открыть в ArtCore Player.
- **3.0 «Fluent» — внешний вид Microsoft Edge**: большие скруглённые вкладки, панель адреса на фоне окна, страница — карточка со скруглёнными углами, значки Fluent UI (как в Edge и Windows 11), меню и всплывающие панели в стиле Fluent, аватар профиля в заголовке, новая вкладка как в Edge, синий акцент Windows.

- **Свой движок** — Chromium лежит в папке программы, обновляется вместе с ArtCore Browser.
- **Вкладки** — вертикальные (сворачиваются до значков, ширина меняется мышью) или сверху; закреплённые, перетаскивание, звук, «Закрыть другие / справа», недавно закрытые (Ctrl+Shift+T), ленивое восстановление сеанса.
- **Адресная строка** — адрес или поиск (Google, Bing, DuckDuckGo, Яндекс, Brave или свой), подсказки из журнала, избранного и поисковика; сведения о сайте; счётчик заблокированного.
- **Избранное** — звезда (Ctrl+D), панель избранного с папками, панель с поиском, импорт из Edge, Chrome, Opera, Brave, Vivaldi, Яндекса и HTML, экспорт в HTML.
- **Журнал, загрузки, поиск на странице** (Ctrl+F), масштаб, печать, полный экран, средства разработчика.
- **Блокировка рекламы** — EasyList, AdGuard Russian (EasyPrivacy по желанию), свои списки и фильтры, сайты-исключения, пропуск рекламы в видео YouTube; всплывающие окна без клика блокируются.
- **Пароли** — предложение сохранить при входе, автозаполнение; пароли зашифрованы для вашей учётной записи Windows.
- **ArtCore Client** — .torrent и магнет-ссылки сразу открываются в торрент-клиенте ArtCore.
- **ArtCore Player, Music, Convert** — кнопка в адресной строке на страницах с видео (YouTube, Rutube, VK, Vimeo, Twitch…): смотреть в ArtCore Player без рекламы в выбранном качестве, скачать аудио в ArtCore Music, скачать видео и открыть в ArtCore Convert. Видео со страниц получает yt-dlp (скачивается при первом использовании).
- **Группы вкладок** с названиями и цветами — сворачиваются, сохраняются в сеансе, сохраняются в избранное.
- **Режим чтения** (F9) — статья без рекламы: шрифт, размер, ширина, светлый / сепия / тёмный фон.
- **Перевод страниц** через Google Переводчик, **снимки экрана** (Ctrl+Shift+S: область, видимая часть, вся страница), **картинка в картинке** для видео.
- **Импорт** из Edge, Chrome, Firefox, Opera, Brave, Vivaldi, Яндекса — из всех профилей: избранное и журнал; пароли — из файла CSV. При первом запуске браузер сам предлагает перенести данные.
- **Спящие вкладки** освобождают память, **наборы вкладок** сохраняют окно целиком, **поиск среди вкладок**, закрытие повторяющихся вкладок.
- **Просмотр кода страницы** во вкладке — с номерами строк и подсветкой.
- **Синхронизация** избранного, паролей, журнала и открытых вкладок между компьютерами через общую папку (Dropbox, OneDrive, флешка), файлы зашифрованы фразой-паролем (AES-256).
- **Своё меню страницы** (правая кнопка, как в Edge): сохранить как HTML / MHTML / PDF, печать и предпросмотр, QR-код, чтение вслух, перевод, снимок, «Другие инструменты», проверка правописания, надёжный пароль, заполнение адреса.
- **Разрешения сайтов** — камера, микрофон, местоположение, уведомления, всплывающие окна, JavaScript, картинки, звук; запоминаемый масштаб и тёмная тема для каждого сайта.
- **Только HTTPS**, **DNS через HTTPS**, **прокси**; генератор паролей и проверка слабых и повторяющихся паролей; адреса для автозаполнения форм.
- **Разделённый экран** (Ctrl+Shift+2), **боковая панель** с заметками, Telegram, ChatGPT и любыми сайтами (Ctrl+Shift+E), **список для чтения** с коллекциями, **чтение вслух** голосами Windows.
- **Палитра команд** (Ctrl+Q), **жесты мышью**, свои сочетания клавиш, ключевые слова поиска («w запрос»), тёмная тема для любого сайта, скрытие окон про cookie.
- **Страница журнала** с поиском, **диспетчер задач** (Shift+Esc), **несколько профилей** со своими cookie, избранным и паролями; загруженное видео и музыка — в ArtCore Player, Music и Convert прямо из панели загрузок.
- **Расширения Chrome** (экспериментально): по ссылке из Интернет-магазина Chrome или из распакованной папки.
- **Обновления сами загружаются** и ставятся при закрытии браузера; **восстановление вкладок** после сбоя; закреплённые вкладки всегда возвращаются.
- **Вкладки**: перетаскивание в другое окно и обратно без перезагрузки, ссылка или текст на панель вкладок — новая вкладка, превью при наведении, группировка по сайтам, заморозка групп.
- **Адресная строка**: `@вкладки`, `@журнал`, `@избранное`, «перейти на вкладку».
- **Сейчас играет**: медиа всех вкладок и медиаклавиши; окно поверх всех; «Скачать видео» в меню страницы.
- **Блокировщик**: статистика по сайтам, «Скрыть элемент на странице»; **цвет акцента**, фон новой вкладки (картинка дня Bing или своя), **кнопки панели инструментов** — порядок и видимость.
- **Автозаполнение как в Edge**: список под полем — аккаунты сайта, адреса, карты, то, что вводили раньше, надёжный пароль; «обновить пароль?»; карты хранятся зашифрованными, CVC не сохраняется.
- **Проверка паролей на утечки** (Have I Been Pwned, наружу уходят только 5 символов хэша), **очистка при закрытии** с исключениями, **режим эффективности**, **рабочие области**, импорт паролей и карт из Chrome / Edge.
- **InPrivate**, «не отслеживать» (DNT / GPC), блокировка сторонних cookie, удаление данных, очистка при закрытии.
- **Светлая и тёмная темы**, русский и английский интерфейс, браузер по умолчанию, автообновление, переносная версия.

**Ограничения встроенного Chromium:** нет кодеков H.264 / AAC (часть MP4-видео на сайтах не играет — на их месте кнопка ArtCore Player; YouTube работает) и нет Widevine DRM (Netflix, Spotify Web), нет магазина расширений Chrome.

## Установка

`ArtCoreBrowser-Setup-x.y.z.exe` (около 130 МБ) или `ArtCoreBrowser-portable.zip` со страницы [Releases](https://github.com/Ruf790/artcore-browser/releases). Нужна Windows 10 / 11 x64; .NET Framework 4.8 уже есть в Windows, Visual C++ runtime лежит рядом с программой.

Данные: настройки, избранное, журнал, пароли — `%APPDATA%\ArtCoreBrowser`; профиль Chromium (cookie, кэш) — `%LOCALAPPDATA%\ArtCoreBrowser`. В переносной версии всё в папке `Data` рядом с программой.

## Сборка

`build.bat` (нужны .NET SDK 8 и Inno Setup 6): тесты ядра → сборка → самопроверка собранного exe → установщик. GitHub Actions делает то же на каждый push и прикладывает установщик и zip к опубликованному релизу.

---

## English

An independent Windows browser with **its own Chromium** (CEF / CefSharp) — no Edge, no WebView2. Interface in **Bootstrap 5** + **Font Awesome 6**: vertical or horizontal tabs, address bar with suggestions, favorites with import from other browsers, history, downloads, find on page, built-in ad blocking (EasyList, AdGuard Russian, YouTube ad skipping), its own password manager (DPAPI-encrypted), torrents and magnet links straight to ArtCore Client, videos to ArtCore Player
(no ads, chosen quality), audio to ArtCore Music and videos to ArtCore Convert (via yt-dlp), tab groups with names and colors,
reading view, page translation, screenshots, picture in picture, sync of favorites, passwords, history and open tabs through a shared folder
(AES-256 with your passphrase), import from every profile of Edge, Chrome, Firefox, Opera, Brave, Vivaldi and Yandex (favorites,
history; passwords from CSV), sleeping tabs, tab sets, tab search, page source view, its own Edge-like page menu (save as HTML / MHTML / PDF, print preview, QR code,
read aloud with Windows voices), site permissions and per-site zoom / dark mode, HTTPS-only, DNS over HTTPS, proxy, password generator
and weak / reused check, address autofill, split screen, side panel (notes, Telegram, ChatGPT, any site), reading list with collections,
command palette (Ctrl+Q), mouse gestures, custom shortcuts, search keywords, cookie-window hiding, history page, task manager,
multiple profiles, Chrome extensions (experimental), self-installing updates, crash recovery, tabs dragged between windows,
tab previews, grouping by site and frozen groups, @tabs / @history / @favorites in the address bar, a "Now playing" panel with media keys,
always on top, video download from the page menu, blocking statistics and element hiding, accent colours, new tab backgrounds
(Bing picture of the day or your own), a customizable toolbar, Edge-style autofill (a list under fields: accounts, addresses, cards, form history, strong passwords),
leaked-password check, clearing at close with kept sites, efficiency mode, workspaces, passwords and cards imported from Chrome / Edge, InPrivate windows, DNT / GPC, third-party cookie blocking, light and dark themes, Russian and English, auto-update, portable mode.

Limits of the bundled Chromium: no H.264 / AAC codecs (such videos get a "Watch in ArtCore Player" button in their place), no Widevine DRM, no Chrome Web Store extensions.

## License

GNU GPL v3 — see [LICENSE](LICENSE) and [THIRD-PARTY.md](THIRD-PARTY.md).
