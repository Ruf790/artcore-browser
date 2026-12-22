namespace ArtCore.Browser.Core
{
    public static partial class Loc
    {
        /// <summary>2.3: the page menu, sites and security, forms, convenience tools, profiles.</summary>
        static void V23()
        {
            // commands (shortcuts, palette, gestures)
            Add("cmd.newTab", "Новая вкладка", "New tab");
            Add("cmd.newWindow", "Новое окно", "New window");
            Add("cmd.newPrivate", "Новое окно InPrivate", "New InPrivate window");
            Add("cmd.closeTab", "Закрыть вкладку", "Close tab");
            Add("cmd.reopen", "Открыть закрытую вкладку", "Reopen closed tab");
            Add("cmd.nextTab", "Следующая вкладка", "Next tab");
            Add("cmd.prevTab", "Предыдущая вкладка", "Previous tab");
            Add("cmd.reload", "Обновить", "Refresh");
            Add("cmd.hardReload", "Обновить без кэша", "Hard refresh");
            Add("cmd.back", "Назад", "Back");
            Add("cmd.forward", "Вперёд", "Forward");
            Add("cmd.home", "Домашняя страница", "Home");
            Add("cmd.focusAddress", "Адресная строка", "Address bar");
            Add("cmd.find", "Найти на странице", "Find on page");
            Add("cmd.print", "Печать", "Print");
            Add("cmd.printPreview", "Предпросмотр печати (PDF)", "Print preview (PDF)");
            Add("cmd.savePage", "Сохранить страницу как…", "Save page as…");
            Add("cmd.star", "Добавить в избранное", "Add to favorites");
            Add("cmd.favorites", "Избранное", "Favorites");
            Add("cmd.history", "Журнал", "History");
            Add("cmd.historyPage", "Страница журнала", "History page");
            Add("cmd.downloads", "Загрузки", "Downloads");
            Add("cmd.zoomIn", "Увеличить", "Zoom in");
            Add("cmd.zoomOut", "Уменьшить", "Zoom out");
            Add("cmd.zoomReset", "Масштаб 100%", "Reset zoom");
            Add("cmd.fullscreen", "Во весь экран", "Full screen");
            Add("cmd.devtools", "Средства разработчика", "Developer tools");
            Add("cmd.viewSource", "Просмотр кода страницы", "View page source");
            Add("cmd.capture", "Снимок экрана", "Screenshot");
            Add("cmd.reader", "Режим чтения", "Reading view");
            Add("cmd.readAloud", "Читать вслух", "Read aloud");
            Add("cmd.palette", "Палитра команд", "Command palette");
            Add("cmd.split", "Разделить экран", "Split screen");
            Add("cmd.sidebar", "Боковая панель", "Side panel");
            Add("cmd.readingList", "Список для чтения", "Reading list");
            Add("cmd.addReading", "Добавить в список для чтения", "Add to reading list");
            Add("cmd.taskManager", "Диспетчер задач браузера", "Browser task manager");
            Add("cmd.toggleVertical", "Вертикальные вкладки", "Vertical tabs");
            Add("cmd.settings", "Настройки", "Settings");
            Add("cmd.qr", "QR-код страницы", "QR code for this page");
            Add("cmd.darkSite", "Тёмная тема для сайта", "Dark mode for the site");
            Add("cmd.translate", "Перевести страницу", "Translate page");
            Add("cmd.siteSettings", "Настройки сайта", "Site settings");
            Add("cmd.profiles", "Профили", "Profiles");
            Add("cmd.media", "Видео: ArtCore Player, Music, Convert", "Video: ArtCore Player, Music, Convert");
            Add("cmd.pip", "Картинка в картинке", "Picture in picture");
            Add("cmd.sleepOthers", "Усыпить остальные вкладки", "Put other tabs to sleep");
            Add("cmd.closeDuplicates", "Закрыть повторяющиеся вкладки", "Close duplicate tabs");
            Add("cmd.saveSet", "Сохранить вкладки как набор", "Save tabs as a set");
            Add("cmd.clearData", "Удалить данные браузера", "Clear browsing data");
            Add("cmd.scrollTop", "В начало страницы", "Scroll to top");
            Add("cmd.scrollBottom", "В конец страницы", "Scroll to bottom");

            // the page menu
            Add("ctx.viewSource", "Просмотр кода страницы", "View page source");
            Add("pm.moreTools", "Другие инструменты", "More tools");
            Add("pm.siteSettings", "Настройки сайта", "Site settings");
            Add("pm.linkSplit", "Открыть ссылку в разделённом экране", "Open link in split screen");
            Add("pm.linkReading", "Добавить ссылку в список для чтения", "Add link to reading list");
            Add("pm.imageCopy", "Копировать изображение", "Copy image");
            Add("pm.videoSave", "Сохранить видео как…", "Save video as…");
            Add("pm.videoCopyLink", "Копировать ссылку на видео", "Copy video link");
            Add("pm.noSpell", "Нет вариантов", "No suggestions");
            Add("pm.addWord", "Добавить в словарь", "Add to dictionary");
            Add("pm.pastePlain", "Вставить как обычный текст", "Paste as plain text");
            Add("pm.genPassword", "Предложить надёжный пароль", "Suggest a strong password");
            Add("pm.fill", "Заполнить: {0}", "Fill in: {0}");
            Add("pm.addAddress", "Добавить адрес для заполнения…", "Add an address for forms…");
            Add("pm.translateSel", "Перевести выделенное", "Translate selection");
            Add("pm.readSel", "Прочитать выделенное вслух", "Read selection aloud");
            Add("pm.inReading", "Уже в списке для чтения", "Already in the reading list");
            Add("qr.hint", "Наведите камеру телефона, чтобы открыть страницу на нём.", "Point your phone's camera at it to open the page there.");
            Add("qr.save", "Сохранить картинку", "Save image");
            Add("btn.edit", "Изменить", "Edit");

            // sites, permissions
            Add("settings.sites", "Разрешения сайтов", "Site permissions");
            Add("sites.hint", "Решения по отдельным сайтам: что им можно, масштаб, тёмная тема. Сайт без решений спрашивает сам, когда ему что-то нужно.",
                "What you decided for single sites: what they may do, zoom, dark mode. A site without decisions asks when it needs something.");
            Add("sites.none", "Пока ни для одного сайта ничего не решено.", "Nothing decided for any site yet.");
            Add("site.perms", "Разрешения", "Permissions");
            Add("site.zoom", "Масштаб {0}%", "Zoom {0}%");
            Add("site.reset", "Сбросить настройки сайта", "Reset site settings");
            Add("perm.Camera", "Камера", "Camera");
            Add("perm.Microphone", "Микрофон", "Microphone");
            Add("perm.Location", "Местоположение", "Location");
            Add("perm.Notifications", "Уведомления", "Notifications");
            Add("perm.Popups", "Всплывающие окна", "Pop-ups");
            Add("perm.JavaScript", "JavaScript", "JavaScript");
            Add("perm.Images", "Изображения", "Images");
            Add("perm.Sound", "Звук", "Sound");
            Add("perm.v.ask", "Спрашивать", "Ask");
            Add("perm.v.allow", "Разрешить", "Allow");
            Add("perm.v.block", "Запретить", "Block");
            Add("perm.ask", "Сайт {0} просит доступ: {1}", "{0} wants to use: {1}");
            Add("perm.allow", "Разрешить", "Allow");
            Add("perm.block", "Запретить", "Block");

            // security
            Add("settings.security", "Безопасность и сеть", "Security and network");
            Add("https.only", "Только HTTPS", "HTTPS-only mode");
            Add("https.onlyHint", "Сайты открываются по защищённому соединению. Если сайт его не поддерживает, браузер предложит открыть его по HTTP и запомнит выбор. Локальные адреса не меняются.",
                "Sites open over a secure connection. When a site doesn't support it, the browser offers to open it over HTTP and remembers the choice. Local addresses are left alone.");
            Add("https.continue", "Открыть по HTTP", "Open over HTTP");
            Add("https.hint", "Включён режим «Только HTTPS», а этот сайт не открылся по защищённому соединению. По HTTP данные передаются без шифрования.",
                "HTTPS-only mode is on and this site didn't open over a secure connection. Over HTTP the data travels unencrypted.");
            Add("doh.title", "DNS через HTTPS", "DNS over HTTPS");
            Add("doh.mode", "Режим", "Mode");
            Add("doh.off", "Выключено (DNS провайдера)", "Off (your provider's DNS)");
            Add("doh.auto", "Если поддерживается", "When available");
            Add("doh.secure", "Всегда", "Always");
            Add("doh.server", "Сервер", "Server");
            Add("doh.hint", "Адреса сайтов узнаются через зашифрованный запрос — провайдер не видит, какие сайты вы открываете, и не может подменить ответ. Включается после перезапуска браузера.",
                "Site addresses are looked up over an encrypted request — the provider can't see which sites you open or swap the answer. Takes effect after the browser restarts.");
            Add("proxy.title", "Прокси-сервер", "Proxy server");
            Add("proxy.system", "Как в Windows", "As set in Windows");
            Add("proxy.direct", "Без прокси", "No proxy");
            Add("proxy.manual", "Свой прокси", "My own proxy");
            Add("proxy.server", "адрес:порт или socks5://адрес:порт", "host:port or socks5://host:port");
            Add("proxy.bypass", "Без прокси для (через ;)", "No proxy for (separated by ;)");
            Add("proxy.hint", "Прокси меняется сразу, без перезапуска.", "The proxy changes right away, no restart.");
            Add("net.applied", "Применено", "Applied");
            Add("net.failed", "Не всё применилось: {0}", "Not everything applied: {0}");

            // passwords
            Add("pw.generated", "Надёжный пароль вставлен и скопирован. Браузер предложит сохранить его, когда вы отправите форму.",
                "A strong password is filled in and copied. The browser offers to save it when you send the form.");
            Add("pw.weak", "слабый", "weak");
            Add("pw.reused", "повторяется", "reused");
            Add("pw.health", "Слабых паролей: {0}, повторяющихся на разных сайтах: {1}. Их стоит сменить.", "Weak passwords: {0}, reused on several sites: {1}. Worth changing.");
            Add("pw.healthy", "Слабых и повторяющихся паролей нет.", "No weak or reused passwords.");
            Add("gen.title", "Генератор паролей", "Password generator");
            Add("gen.hint", "На странице регистрации нажмите правой кнопкой в поле пароля → «Предложить надёжный пароль».", "On a sign-up page right-click the password field → \"Suggest a strong password\".");
            Add("gen.symbols", "Со знаками (!#$%)", "With symbols (!#$%)");
            Add("gen.make", "Создать", "Generate");

            // forms, spelling
            Add("settings.forms", "Формы и правописание", "Forms and spelling");
            Add("addr.title", "Адреса и контакты", "Addresses and contacts");
            Add("addr.on", "Предлагать заполнение форм в меню правой кнопки", "Offer form filling in the right-click menu");
            Add("addr.hint", "Нажмите правой кнопкой в поле формы → «Заполнить» — имя, почта, телефон и адрес встанут в подходящие поля.",
                "Right-click a form field → \"Fill in\" — name, email, phone and address go into the matching fields.");
            Add("addr.add", "Добавить адрес", "Add address");
            Add("addr.f.Label", "Название (Дом, Работа)", "Label (Home, Work)");
            Add("addr.f.Name", "Имя и фамилия", "Full name");
            Add("addr.f.Company", "Организация", "Company");
            Add("addr.f.Email", "Почта", "Email");
            Add("addr.f.Phone", "Телефон", "Phone");
            Add("addr.f.Street", "Улица, дом, квартира", "Street address");
            Add("addr.f.City", "Город", "City");
            Add("addr.f.Region", "Область, регион", "Region, state");
            Add("addr.f.Zip", "Индекс", "Postal code");
            Add("addr.f.Country", "Страна", "Country");
            Add("spell.title", "Проверка правописания", "Spell check");
            Add("spell.on", "Подчёркивать ошибки в полях ввода", "Underline mistakes in text fields");
            Add("spell.hint", "Словари загружаются при первом использовании. Варианты исправления — в меню правой кнопки.",
                "Dictionaries download on first use. Corrections are in the right-click menu.");
            Add("lang.enUS", "Английский (США)", "English (US)");
            Add("lang.enGB", "Английский (Великобритания)", "English (UK)");

            // shortcuts, gestures, keywords
            Add("settings.shortcuts", "Клавиши и жесты", "Keys and gestures");
            Add("keys.title", "Сочетания клавиш", "Keyboard shortcuts");
            Add("keys.resetAll", "Вернуть как было", "Restore defaults");
            Add("keys.hint", "Нажмите на поле и затем нужное сочетание; Backspace — убрать сочетание.", "Click a field, then press the combination; Backspace removes it.");
            Add("keys.press", "Нажмите сочетание клавиш", "Press a key combination");
            Add("keys.default", "Вернуть: {0}", "Restore: {0}");
            Add("gest.title", "Жесты мышью", "Mouse gestures");
            Add("gest.on", "Жесты правой кнопкой мыши", "Right-button mouse gestures");
            Add("gest.hint", "Зажмите правую кнопку и проведите мышью. Без движения правая кнопка открывает меню как обычно.",
                "Hold the right button and move the mouse. Without moving, the right button opens the menu as usual.");
            Add("kw.title", "Ключевые слова для поиска", "Search keywords");
            Add("kw.hint", "Слово и пробел в адресной строке ищут на нужном сайте: «w Пушкин» — в Википедии, «y котики» — на YouTube. %s в адресе — место для запроса.",
                "A word and a space in the address bar search a site: \"w Pushkin\" — Wikipedia, \"y cats\" — YouTube. %s in the address is where the query goes.");
            Add("kw.key", "Слово", "Keyword");
            Add("kw.name", "Название", "Name");
            Add("kw.url", "Адрес поиска", "Search address");
            Add("kw.add", "Добавить", "Add");

            // dark sites, cookie windows
            Add("dark.title", "Тёмная тема для сайтов", "Dark mode for sites");
            Add("dark.all", "Делать светлые сайты тёмными", "Make light sites dark");
            Add("dark.hint", "Цвета светлых страниц переворачиваются, картинки и видео остаются как есть. Для отдельного сайта — в меню «…», в меню страницы (правая кнопка) и у замка в адресной строке.",
                "Light pages get inverted colors, pictures and video stay as they are. For a single site — in the site menu (the lock in the address bar).");
            Add("dark.site", "Тёмная тема для этого сайта", "Dark mode for this site");
            Add("dark.on", "Включить тёмную тему для сайта", "Turn on dark mode for the site");
            Add("dark.off", "Выключить тёмную тему для сайта", "Turn off dark mode for the site");
            Add("dark.forcedOn", "тёмная тема", "dark mode");
            Add("dark.forcedOff", "без тёмной темы", "no dark mode");
            Add("cookie.hide", "Скрывать окна «Мы используем cookie»", "Hide \"We use cookies\" windows");
            Add("cookie.hint", "Список Fanboy Cookiemonster убирает эти окна; согласие при этом не даётся.", "The Fanboy Cookiemonster list removes these windows; no consent is given.");

            // save, print, reading list, read aloud
            Add("save.mhtml", "Веб-страница полностью, один файл (MHTML)", "Web page, complete, single file (MHTML)");
            Add("save.html", "Только HTML", "HTML only");
            Add("save.done", "Сохранено: {0}", "Saved: {0}");
            Add("save.failed", "Не удалось сохранить: {0}", "Couldn't save: {0}");
            Add("rl.title", "Список для чтения", "Reading list");
            Add("rl.addThis", "Добавить эту", "Add this one");
            Add("rl.added", "Страница добавлена в список для чтения", "Page added to the reading list");
            Add("rl.open", "Открыть список", "Open list");
            Add("rl.unread", "Непрочитанные", "Unread");
            Add("rl.read", "Прочитанные", "Read");
            Add("rl.all", "Все", "All");
            Add("rl.allCollections", "Все коллекции", "All collections");
            Add("rl.newCollection", "Новая коллекция", "New collection");
            Add("rl.collectionName", "Название коллекции", "Collection name");
            Add("rl.removeCollection", "Удалить коллекцию (страницы останутся)", "Remove collection (pages stay)");
            Add("rl.move", "В коллекцию", "To collection");
            Add("rl.markRead", "Прочитано", "Mark as read");
            Add("rl.markUnread", "Снова непрочитано", "Mark as unread");
            Add("rl.empty", "Здесь пусто. Добавляйте статьи, чтобы прочитать их позже.", "Nothing here. Add articles to read later.");
            Add("ra.title", "Чтение вслух", "Read aloud");
            Add("ra.voice", "Голос", "Voice");
            Add("ra.auto", "По языку страницы", "By the page's language");
            Add("ra.rate", "Скорость", "Speed");
            Add("ra.test", "Послушать", "Listen");
            Add("ra.hint", "Голоса Windows. Русский голос добавляется в Settings → Time & language → Speech → Add voices.",
                "Windows voices. More are added in Settings → Time & language → Speech → Add voices.");
            Add("ra.sample", "Привет! Так ArtCore Browser читает страницы вслух.", "Hello! This is how ArtCore Browser reads pages aloud.");
            Add("ra.reading", "Читаю вслух · {0}", "Reading aloud · {0}");
            Add("ra.stop", "Остановить чтение", "Stop reading");
            Add("ra.nothing", "Здесь нечего читать", "There's nothing to read here");
            Add("ra.failed", "Чтение вслух не получилось: {0}", "Read aloud failed: {0}");

            // side panel
            Add("side.title", "Боковая панель", "Side panel");
            Add("side.button", "Показывать полосу приложений справа", "Show the app bar on the right");
            Add("side.hint", "Заметки, мессенджеры и любые сайты рядом со страницей. «+» на полосе добавляет сайт, правая кнопка мыши на значке убирает его.",
                "Notes, messengers and any site next to the page. \"+\" on the bar adds a site, right-click an icon to remove it.");
            Add("side.notes", "Заметки", "Notes");
            Add("side.notesHint", "Пишите здесь — всё сохраняется само.", "Write here — it saves itself.");
            Add("side.saved", "Сохранено", "Saved");
            Add("side.add", "Добавить сайт на панель", "Add a site to the panel");
            Add("side.name", "Название", "Name");
            Add("side.url", "Адрес", "Address");
            Add("side.toTab", "Открыть во вкладке", "Open in a tab");

            // palette
            Add("pal.placeholder", "Команда, вкладка, избранное или журнал…", "A command, tab, favorite or history…");
            Add("pal.commands", "Команды", "Commands");
            Add("pal.tabs", "Открытые вкладки", "Open tabs");
            Add("pal.favs", "Избранное", "Favorites");
            Add("pal.history", "Журнал", "History");
            Add("pal.search", "Поиск", "Search");

            // history page, task manager
            Add("hp.title", "Журнал", "History");
            Add("hp.search", "Поиск в журнале", "Search history");
            Add("hp.all", "За всё время", "All time");
            Add("hp.today", "Сегодня", "Today");
            Add("hp.yesterday", "Вчера", "Yesterday");
            Add("hp.week", "Последние 7 дней", "Last 7 days");
            Add("hp.month", "Последние 30 дней", "Last 30 days");
            Add("hp.count", "страниц: {0}", "{0} pages");
            Add("hp.deleteSel", "Удалить выбранное", "Delete selected");
            Add("hp.deleteSite", "Удалить всё с {0}", "Delete everything from {0}");
            Add("hp.clear", "Очистить", "Clear");
            Add("hp.lastHour", "За последний час", "Last hour");
            Add("hp.lastDay", "За последние сутки", "Last 24 hours");
            Add("hp.lastWeek", "За последнюю неделю", "Last week");
            Add("hp.everything", "Весь журнал", "Everything");
            Add("hp.more", "Показать ещё", "Show more");
            Add("hp.empty", "Ничего не найдено", "Nothing found");
            Add("tm.title", "Диспетчер задач", "Task manager");
            Add("tm.hint", "Сколько памяти занимает каждая страница (JavaScript) и насколько она нагружает процессор. Тяжёлые вкладки можно усыпить или закрыть.",
                "How much memory each page takes (JavaScript) and how much processor it uses. Heavy tabs can be put to sleep or closed.");
            Add("tm.tab", "Вкладка", "Tab");
            Add("tm.js", "Память JS", "JS memory");
            Add("tm.nodes", "Элементы", "Elements");
            Add("tm.cpu", "Процессор", "CPU");
            Add("tm.total", "Весь браузер: {0} МБ · процессов: {1}", "The whole browser: {0} MB · processes: {1}");
            Add("tm.go", "Перейти", "Go to");
            Add("tm.close", "Закрыть", "Close");

            // downloads to the ArtCore apps
            Add("dl.toPlayer", "Открыть в ArtCore Player", "Open in ArtCore Player");
            Add("dl.toMusic", "Открыть в ArtCore Music", "Open in ArtCore Music");
            Add("dl.openFile", "Открыть файл", "Open file");
            Add("dl.toClient", "Открыть в ArtCore Client", "Open in ArtCore Client");
            Add("dl.missing", "Файла больше нет на месте", "The file isn't there anymore");
            Add("dl.toConvert", "Открыть в ArtCore Convert", "Open in ArtCore Convert");

            // profiles
            Add("prof.title", "Профили", "Profiles");
            Add("prof.main", "Основной", "Main");
            Add("prof.add", "Добавить профиль", "Add profile");
            Add("prof.name", "Название профиля (Работа, Дом)", "Profile name (Work, Home)");
            Add("prof.remove", "Удалить профиль", "Remove profile");
            Add("prof.removeAsk", "Удалить профиль «{0}» вместе с его избранным, журналом, паролями и cookie?", "Remove the profile \"{0}\" with its favorites, history, passwords and cookies?");
            Add("prof.hint", "У каждого профиля свои cookie, избранное, журнал и пароли; он открывается в отдельном окне.",
                "Each profile has its own cookies, favorites, history and passwords; it opens in a window of its own.");
        }
    }
}
