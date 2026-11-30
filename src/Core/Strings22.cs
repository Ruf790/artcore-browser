namespace ArtCore.Browser.Core
{
    public static partial class Loc
    {
        /// <summary>2.2: import from other browsers, sleeping tabs, tab sets, duplicate tabs, the source view.</summary>
        static void V22()
        {
            Add("settings.import", "Импорт и экспорт", "Import and export");
            Add("imp.offer", "Перенести избранное и журнал из {0}?", "Bring over favorites and history from {0}?");
            Add("imp.go", "Перенести", "Import");
            Add("imp.browsers", "Другие браузеры на этом компьютере", "Other browsers on this PC");
            Add("imp.hint", "Избранное попадает в отдельную папку на панели избранного (повторный импорт ничего не удваивает), журнал — за последние 90 дней. Браузер можно не закрывать.",
                "Favorites go into a folder on the favorites bar (importing again doubles nothing), history covers the last 90 days. The other browser can stay open.");
            Add("imp.fav", "Избранное", "Favorites");
            Add("imp.hist", "Журнал", "History");
            Add("imp.do", "Импорт", "Import");
            Add("imp.running", "Импортирую из {0}…", "Importing from {0}…");
            Add("imp.favDone", "избранное: {0}", "favorites: {0}");
            Add("imp.histDone", "журнал: {0} новых адресов", "history: {0} new addresses");
            Add("imp.passwords", "Пароли из файла CSV", "Passwords from a CSV file");
            Add("imp.pwHint", "Браузеры не отдают пароли напрямую. Сохраните их в файл: Chrome, Edge, Brave — Settings → Passwords → Export passwords; Firefox — about:logins → … → Export Logins. Подходят и файлы Bitwarden, KeePass. После импорта удалите этот файл: пароли в нём не зашифрованы.",
                "Browsers don't hand passwords over directly. Save them to a file: Chrome, Edge, Brave — Settings → Passwords → Export passwords; Firefox — about:logins → … → Export Logins. Bitwarden and KeePass files work too. Delete the file after importing: the passwords in it aren't encrypted.");
            Add("imp.pwPick", "Выбрать файл CSV…", "Choose a CSV file…");
            Add("imp.pwDone", "Импортировано паролей: {0}", "Passwords imported: {0}");
            Add("imp.html", "Файл HTML (любой браузер)", "HTML file (any browser)");

            Add("sleep.title", "Спящие вкладки", "Sleeping tabs");
            Add("sleep.on", "Усыплять неактивные вкладки, чтобы освободить память", "Put inactive tabs to sleep to free memory");
            Add("sleep.after", "Усыплять через", "Put to sleep after");
            Add("sleep.hint", "Страница спящей вкладки закрывается, а адрес, название и значок остаются; при открытии вкладка загружается заново. Не усыпляются вкладки со звуком, картинка в картинке, настройки и всё во время загрузок.",
                "A sleeping tab's page is closed, its address, title and icon stay; the tab loads again when opened. Tabs playing sound, picture in picture, settings, and anything while downloading are never put to sleep.");
            Add("sleep.except", "Сайты, которые никогда не усыплять (по одному на строку)", "Sites never put to sleep (one per line)");
            Add("sleep.min", "{0} мин", "{0} min");
            Add("sleep.hours", "{0} ч", "{0} h");
            Add("sleep.tab", "Усыпить вкладку", "Put tab to sleep");
            Add("sleep.others", "Усыпить остальные вкладки", "Put other tabs to sleep");
            Add("sleep.count", "{0} спят", "{0} asleep");
            Add("sleep.asleep", "Вкладка спит", "Sleeping tab");
            Add("sleep.done", "Усыплено вкладок: {0}", "Tabs put to sleep: {0}");

            Add("tabs.search", "Поиск среди вкладок ({0})", "Search tabs ({0})");
            Add("tabs.closeDupes", "Закрыть повторяющиеся вкладки", "Close duplicate tabs");
            Add("tabs.dupesClosed", "Закрыто повторяющихся вкладок: {0}", "Duplicate tabs closed: {0}");
            Add("sets.save", "Сохранить вкладки окна как набор…", "Save this window's tabs as a set…");
            Add("sets.name", "Название набора", "Set name");
            Add("sets.default", "Вкладки {0}", "Tabs {0}");
            Add("sets.saved", "Набор «{0}» сохранён ({1} вкл.)", "Set \"{0}\" saved ({1} tabs)");
            Add("sets.title", "Наборы вкладок", "Tab sets");
            Add("sets.open", "Открыть набор в новом окне", "Open the set in a new window");

            Add("src.wrap", "Переносить строки", "Wrap lines");
            Add("src.open", "Открыть страницу", "Open the page");
            Add("src.loading", "Загружаю код страницы…", "Loading the page source…");
            Add("src.lines", "строк: {0}", "{0} lines");
        }
    }
}
