namespace ArtCore.Browser.Core
{
    public static partial class Loc
    {
        /// <summary>2.4: updates, crash recovery, extensions, tabs, media, blocker, themes, toolbar.</summary>
        static void V24()
        {
            // updates, crash recovery
            Add("upd.auto", "Загружать обновления самостоятельно", "Download updates by itself");
            Add("upd.autoHint", "Новая версия загружается в фоне и ставится, когда вы закрываете браузер. «Перезапустить» в меню «…» — поставить сразу, вкладки вернутся.",
                "A new version downloads in the background and installs when you close the browser. \"Restart\" in the \"…\" menu installs it now, the tabs come back.");
            Add("upd.ready", "ArtCore Browser {0} загружен и установится при закрытии браузера.", "ArtCore Browser {0} is downloaded and installs when the browser closes.");
            Add("upd.restart", "Перезапустить", "Restart");
            Add("upd.menu", "Перезапустить, чтобы обновить до {0}", "Restart to update to {0}");
            Add("crash.ask", "Браузер в прошлый раз закрылся неожиданно. Открыть вкладки, которые были открыты ({0})?", "The browser didn't close properly last time. Open the tabs you had ({0})?");
            Add("crash.restore", "Восстановить", "Restore");
            Add("crash.restored", "Браузер в прошлый раз закрылся неожиданно — вкладки восстановлены.", "The browser didn't close properly last time — your tabs are back.");

            // extensions
            Add("settings.extensions", "Расширения", "Extensions");
            Add("ext.on", "Включить расширения Chrome (экспериментально)", "Turn on Chrome extensions (experimental)");
            Add("ext.hint", "Вставьте ссылку на расширение из Интернет-магазина Chrome или откройте его страницу в браузере — появится кнопка «Добавить». Расширения начинают работать после перезапуска. Работают не все: встроенный Chromium поддерживает их не полностью.",
                "Paste the link of an extension from the Chrome Web Store, or open its page in the browser — an \"Add\" button appears. Extensions start working after a restart. Not all of them work: the built-in Chromium supports them only in part.");
            Add("ext.urlPh", "https://chromewebstore.google.com/detail/… или ID расширения", "https://chromewebstore.google.com/detail/… or the extension ID");
            Add("ext.add", "Добавить", "Add");
            Add("ext.openStore", "Интернет-магазин Chrome", "Chrome Web Store");
            Add("ext.folder", "Распакованное расширение…", "Unpacked extension…");
            Add("ext.pickFolder", "Папка расширения (с manifest.json)", "The extension's folder (with manifest.json)");
            Add("ext.none", "Расширений пока нет.", "No extensions yet.");
            Add("ext.unpacked", "распакованное", "unpacked");
            Add("ext.missing", "Папка расширения пропала", "The extension's folder is gone");
            Add("ext.options", "Параметры", "Options");
            Add("ext.manage", "Управление расширениями", "Manage extensions");
            Add("ext.remove", "Удалить расширение", "Remove extension");
            Add("ext.removeAsk", "Удалить расширение «{0}» вместе с его данными?", "Remove the extension \"{0}\" with its data?");
            Add("ext.installing", "Загружаю расширение…", "Downloading the extension…");
            Add("ext.installed", "Расширение «{0}» добавлено. Оно заработает после перезапуска браузера.", "The extension \"{0}\" is added. It works after the browser restarts.");
            Add("ext.failed", "Не удалось добавить расширение: {0}", "Couldn't add the extension: {0}");
            Add("ext.badLink", "Это не ссылка на расширение в Интернет-магазине Chrome", "This isn't a link to an extension in the Chrome Web Store");
            Add("ext.restart", "Изменения расширений вступят в силу после перезапуска браузера.", "Extension changes take effect after the browser restarts.");
            Add("ext.storeOffer", "Добавить это расширение в ArtCore Browser?", "Add this extension to ArtCore Browser?");

            // tabs
            Add("pv.on", "Показывать превью вкладки при наведении", "Show a tab preview on hover");
            Add("pv.asleep", "Вкладка спит — откроется заново", "The tab is asleep — it loads again");
            Add("grp.bySite", "Сгруппировать вкладки по сайтам", "Group tabs by site");
            Add("grp.bySiteDone", "Создано групп: {0}", "Groups made: {0}");
            Add("grp.bySiteNone", "Нет сайтов, открытых в двух вкладках и больше", "No site is open in two tabs or more");
            Add("grp.freeze", "Заморозить группу", "Freeze group");
            Add("grp.frozen", "Вкладок усыплено: {0}", "Tabs put to sleep: {0}");
            Add("ext.restartAny", "Изменение вступит в силу после перезапуска браузера.", "The change takes effect after the browser restarts.");

            // address bar scopes
            Add("scope.tabs", "поиск по открытым вкладкам", "search open tabs");
            Add("scope.history", "поиск в журнале", "search history");
            Add("scope.favorites", "поиск в избранном", "search favorites");
            Add("scope.switch", "перейти на вкладку", "switch to tab");
            Add("scope.nothing", "Ничего не найдено", "Nothing found");

            // media
            Add("np.title", "Сейчас играет", "Now playing");
            Add("np.none", "Ни одна вкладка ничего не играет.", "No tab is playing anything.");
            Add("np.play", "Воспроизвести", "Play");
            Add("np.pause", "Пауза", "Pause");
            Add("np.next", "Следующее", "Next");
            Add("np.prev", "Предыдущее", "Previous");
            Add("np.pip", "Картинка в картинке", "Picture in picture");
            Add("np.keys", "Медиаклавиши клавиатуры управляют этой вкладкой, когда браузер на переднем плане.", "The keyboard's media keys control this tab while the browser is in front.");
            Add("np.keysSystem", "Медиаклавиши и панель мультимедиа Windows управляют вкладками.", "Media keys and the Windows media overlay control the tabs.");
            Add("np.system", "Медиаклавиши и панель мультимедиа Windows для вкладок (всегда)", "Media keys and the Windows media overlay for tabs (always)");
            Add("np.systemHint", "Клавиши работают и когда браузер свёрнут, но могут перехватывать их у ArtCore Music. Без этого клавиши работают, пока браузер на переднем плане. Нужен перезапуск.",
                "The keys work even with the browser minimized, but may take them from ArtCore Music. Without it they work while the browser is in front. Needs a restart.");
            Add("top.on", "Окно поверх всех окон", "The window stays on top");
            Add("top.off", "Окно больше не поверх всех", "The window no longer stays on top");
            Add("pm.videoDownload", "Скачать видео", "Download video");
            Add("cmd.alwaysOnTop", "Поверх всех окон", "Always on top");
            Add("cmd.nowPlaying", "Сейчас играет", "Now playing");
            Add("cmd.groupBySite", "Сгруппировать вкладки по сайтам", "Group tabs by site");
            Add("cmd.pickElement", "Скрыть элемент на странице", "Hide an element on the page");
            Add("cmd.extensions", "Расширения", "Extensions");
            // blocker
            Add("stats.title", "Статистика блокировки", "Blocking statistics");
            Add("stats.total", "Заблокировано: {0}", "Blocked: {0}");
            Add("stats.since", "с {0}", "since {0}");
            Add("stats.reset", "Обнулить", "Reset");
            Add("stats.none", "Пока ничего не заблокировано.", "Nothing blocked yet.");
            Add("stats.site", "На этом сайте заблокировано всего: {0}", "Blocked on this site in all: {0}");
            Add("pick.hint", "Щёлкните по элементу, который нужно скрыть · Esc — отмена", "Click the element to hide · Esc to cancel");
            Add("pick.done", "Элемент скрыт — он больше не появится на этом сайте.", "The element is hidden — it won't come back on this site.");
            Add("pick.undo", "Отменить", "Undo");
            Add("pick.hintSettings", "Чтобы скрыть баннер или блок на сайте, нажмите на щит в адресной строке → «Скрыть элемент на странице». Правило добавится в «Мои фильтры».",
                "To hide a banner or a block on a site, click the shield in the address bar → \"Hide an element on the page\". The rule goes into \"My filters\".");

            // themes, toolbar
            Add("acc.title", "Цвет акцента", "Accent colour");
            Add("acc.default", "Стандартный", "Standard");
            Add("ntb.title", "Фон новой вкладки", "New tab background");
            Add("ntb.none", "Без картинки", "No picture");
            Add("ntb.bing", "Картинка дня Bing", "Bing picture of the day");
            Add("ntb.image", "Своя картинка", "My own picture");
            Add("ntb.pick", "Выбрать…", "Choose…");
            Add("ntb.filter", "Картинки", "Pictures");
            Add("tb.buttons", "Кнопки панели инструментов", "Toolbar buttons");
            Add("tb.hint", "Порядок — стрелками. «Авто» — кнопка появляется, когда есть что показать (что-то играет, идёт загрузка, есть расширения).",
                "Order them with the arrows. \"Auto\" — the button shows when there is something (something plays, a download runs, there are extensions).");
            Add("tb.show", "Показывать", "Show");
            Add("tb.hide", "Скрыть", "Hide");
            Add("tb.auto", "Авто", "Auto");
            Add("tb.split", "Разделить экран", "Split screen");
            Add("tb.read", "Список для чтения", "Reading list");
            Add("tb.fav", "Избранное", "Favorites");
            Add("tb.hist", "Журнал", "History");
            Add("tb.now", "Сейчас играет", "Now playing");
            Add("tb.ext", "Расширения", "Extensions");
            Add("tb.capture", "Снимок экрана", "Screenshot");
            Add("tb.top", "Поверх всех окон", "Always on top");
            Add("tb.dl", "Загрузки", "Downloads");
            Add("grp.freezeCollapsed", "Свёрнутая группа засыпает (освобождает память)", "A collapsed group falls asleep (frees memory)");
        }
    }
}
