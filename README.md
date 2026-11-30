# ArtCore Browser

Независимый браузер для Windows со **своим Chromium внутри** (CEF / CefSharp) — без Edge, WebView2 и сервисов Microsoft или Google. Интерфейс на **Bootstrap 5** и **Font Awesome 6**, вертикальные вкладки, встроенная блокировка рекламы, свой менеджер паролей. Программа семейства ArtCore — рядом с [ArtCore Client](https://github.com/Ruf790/artcore-torrent-client), Player, Music, Convert и Sound.

*An independent Windows browser with its own Chromium (CEF / CefSharp). English below.*

![Светлая тема, вертикальные вкладки](docs/screenshots/01-light-vertical-newtab.png)
![Тёмная тема, меню](docs/screenshots/03-dark-menu.png)

Ещё: [тёмная тема](docs/screenshots/02-dark-vertical-page.png), [вкладки сверху и загрузки](docs/screenshots/04-light-horizontal-downloads.png), [новая вкладка в тёмной теме](docs/screenshots/05-dark-horizontal-newtab.png), [настройки](docs/screenshots/06-light-settings.png), [избранное](docs/screenshots/07-light-favorites.png), [InPrivate](docs/screenshots/08-private-window.png).

## Возможности

- **Свой движок** — Chromium лежит в папке программы, обновляется вместе с ArtCore Browser.
- **Вкладки** — вертикальные (сворачиваются до значков, ширина меняется мышью) или сверху; закреплённые, перетаскивание, звук, «Закрыть другие / справа», недавно закрытые (Ctrl+Shift+T), ленивое восстановление сеанса.
- **Адресная строка** — адрес или поиск (Google, Bing, DuckDuckGo, Яндекс, Brave или свой), подсказки из журнала, избранного и поисковика; сведения о сайте; счётчик заблокированного.
- **Избранное** — звезда (Ctrl+D), панель избранного с папками, панель с поиском, импорт из Edge, Chrome, Opera, Brave, Vivaldi, Яндекса и HTML, экспорт в HTML.
- **Журнал, загрузки, поиск на странице** (Ctrl+F), масштаб, печать, полный экран, средства разработчика.
- **Блокировка рекламы** — EasyList, AdGuard Russian (EasyPrivacy по желанию), свои списки и фильтры, сайты-исключения, пропуск рекламы в видео YouTube; всплывающие окна без клика блокируются.
- **Пароли** — предложение сохранить при входе, автозаполнение; пароли зашифрованы для вашей учётной записи Windows.
- **ArtCore Client** — .torrent и магнет-ссылки сразу открываются в торрент-клиенте ArtCore.
- **InPrivate**, «не отслеживать» (DNT / GPC), блокировка сторонних cookie, удаление данных, очистка при закрытии.
- **Светлая и тёмная темы**, русский и английский интерфейс, браузер по умолчанию, автообновление, переносная версия.

**Ограничения встроенного Chromium:** нет кодеков H.264 / AAC (часть MP4-видео на сайтах не играет; YouTube работает) и нет Widevine DRM (Netflix, Spotify Web), нет магазина расширений Chrome.

## Установка

`ArtCoreBrowser-Setup-x.y.z.exe` (около 130 МБ) или `ArtCoreBrowser-portable.zip` со страницы [Releases](https://github.com/Ruf790/artcore-browser/releases). Нужна Windows 10 / 11 x64; .NET Framework 4.8 уже есть в Windows, Visual C++ runtime лежит рядом с программой.

Данные: настройки, избранное, журнал, пароли — `%APPDATA%\ArtCoreBrowser`; профиль Chromium (cookie, кэш) — `%LOCALAPPDATA%\ArtCoreBrowser`. В переносной версии всё в папке `Data` рядом с программой.

## Сборка

`build.bat` (нужны .NET SDK 8 и Inno Setup 6): тесты ядра → сборка → самопроверка собранного exe → установщик. GitHub Actions делает то же на каждый push и прикладывает установщик и zip к опубликованному релизу.

---

## English

An independent Windows browser with **its own Chromium** (CEF / CefSharp) — no Edge, no WebView2. Interface in **Bootstrap 5** + **Font Awesome 6**: vertical or horizontal tabs, address bar with suggestions, favorites with import from other browsers, history, downloads, find on page, built-in ad blocking (EasyList, AdGuard Russian, YouTube ad skipping), its own password manager (DPAPI-encrypted), torrents and magnet links straight to ArtCore Client, InPrivate windows, DNT / GPC, third-party cookie blocking, light and dark themes, Russian and English, auto-update, portable mode.

Limits of the bundled Chromium: no H.264 / AAC codecs, no Widevine DRM, no Chrome Web Store extensions.

## License

GNU GPL v3 — see [LICENSE](LICENSE) and [THIRD-PARTY.md](THIRD-PARTY.md).
