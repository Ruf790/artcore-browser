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
            Add("grp.freezeCollapsed", "Свёрнутая группа засыпает (освобождает память)", "A collapsed group falls asleep (frees memory)");
        }
    }
}
