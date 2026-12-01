namespace ArtCore.Browser.Core
{
    public static partial class Loc
    {
        /// <summary>2.5: autofill like Edge, cards, form history, leaked passwords, clearing at close, efficiency, workspaces, imports.</summary>
        static void V25()
        {
            // the list under a field
            Add("af.noUser", "(без имени пользователя)", "(no user name)");
            Add("af.strong", "Предложить надёжный пароль", "Suggest a strong password");
            Add("af.managePw", "Управление паролями", "Manage passwords");
            Add("af.manageCards", "Управление картами", "Manage cards");
            Add("af.delete", "Удалить из подсказок (Shift+Delete)", "Remove from suggestions (Shift+Delete)");
            Add("pw.askUpdate", "Обновить сохранённый пароль для {1} на {0}?", "Update the saved password for {1} on {0}?");
            Add("pw.update", "Обновить", "Update");

            // cards
            Add("card.title", "Банковские карты", "Payment cards");
            Add("card.on", "Сохранять и заполнять данные карт", "Save and fill payment cards");
            Add("card.hint", "Номер хранится зашифрованным для вашей учётной записи Windows. Код CVC не сохраняется никогда.",
                "The number is kept encrypted for your Windows account. The CVC code is never saved.");
            Add("card.add", "Добавить карту", "Add card");
            Add("card.number", "Номер карты", "Card number");
            Add("card.exp", "Срок действия", "Expiry");
            Add("card.nick", "Название", "Nickname");
            Add("card.name", "Имя на карте", "Name on card");
            Add("card.none", "Сохранённых карт нет.", "No saved cards.");
            Add("card.badNumber", "Номер карты набран с ошибкой", "The card number has a mistake");
            Add("card.badExp", "Срок — в виде ММ/ГГ", "Expiry as MM/YY");
            Add("card.ask", "Сохранить карту {0} для оплаты на сайтах?", "Save the card {0} for paying on sites?");
            Add("card.saved", "Карта сохранена", "Card saved");

            // form history
            Add("fh.title", "Подсказки в полях сайтов", "Suggestions in site fields");
            Add("fh.on", "Запоминать то, что вводится в поля сайтов", "Remember what is typed into site fields");
            Add("fh.hint", "Имена, почта, поисковые запросы появятся под полем в следующий раз. Пароли и номера карт сюда не попадают. Убрать подсказку — Shift+Delete или крестик.",
                "Names, email, searches show under the field next time. Passwords and card numbers never get here. Remove a suggestion with Shift+Delete or its cross.");
            Add("fh.clear", "Очистить", "Clear");
            Add("fh.count", "Запомнено: {0}", "Remembered: {0}");

            // leaked passwords
            Add("leak.check", "Проверить на утечки", "Check for leaks");
            Add("leak.checking", "Проверяю пароли по базе утечек Have I Been Pwned…", "Checking the passwords against the Have I Been Pwned leak database…");
            Add("leak.found", "Найдено в утечках: {0}. Эти пароли стоит сменить.", "Found in leaks: {0}. Change these passwords.");
            Add("leak.none", "Ни один из {0} паролей не найден в известных утечках.", "None of the {0} passwords is in known leaks.");
            Add("leak.failed", "Не удалось проверить: нет связи с Have I Been Pwned.", "Couldn't check: no connection to Have I Been Pwned.");
            Add("leak.badge", "в утечке", "leaked");

            // clearing at close
            Add("coe.keep", "Не удалять cookie этих сайтов (остаётесь в них вошедшими)", "Keep the cookies of these sites (you stay signed in)");
            Add("coe.hint", "Через запятую или с новой строки. Отмеченное удаляется при закрытии браузера.", "Separated by commas or lines. What is ticked goes when the browser closes.");
            Add("coe.cookies", "Cookie", "Cookies");
            Add("coe.cache", "Кэш", "Cache");
            Add("coe.history", "Журнал", "History");
            Add("coe.downloads", "Список загрузок", "Download list");
            Add("coe.forms", "Подсказки в полях", "Field suggestions");

            // efficiency mode
            Add("eff.title", "Режим эффективности", "Efficiency mode");
            Add("eff.off", "Выключен", "Off");
            Add("eff.battery", "При работе от батареи", "On battery power");
            Add("eff.always", "Всегда", "Always");
            Add("eff.hint", "Фоновые вкладки засыпают через 5 минут, даже если усыпление выключено, — меньше нагрузка и дольше работает батарея. Пока режим работает, на панели виден листик.",
                "Background tabs fall asleep after 5 minutes, even with sleeping turned off — less load and longer battery. A leaf on the toolbar shows while it works.");
            Add("eff.on", "Режим эффективности работает", "Efficiency mode is on");

            // workspaces
            Add("ws.title", "Рабочие области", "Workspaces");
            Add("ws.tabs", "вкладок: {0}", "{0} tabs");
            Add("ws.hint", "Рабочая область — свой набор вкладок в отдельном окне: «Трекер», «Музыка», «ИИ». Вкладки сохраняются сами.",
                "A workspace is a set of tabs in a window of its own: \"Tracker\", \"Music\", \"AI\". The tabs save themselves.");
            Add("ws.namePh", "Название новой области", "New workspace name");
            Add("ws.new", "Создать рабочую область", "Create workspace");
            Add("ws.fromWindow", "Сделать это окно рабочей областью", "Make this window a workspace");
            Add("ws.default", "Область {0}", "Workspace {0}");
            Add("ws.delete", "Удалить рабочую область", "Delete workspace");
            Add("ws.deleteAsk", "Удалить рабочую область «{0}»? Открытое окно останется обычным окном.", "Delete the workspace \"{0}\"? An open window stays as an ordinary window.");

            // imports
            Add("imp.pw", "Пароли", "Passwords");
            Add("imp.cards", "Карты", "Cards");
            Add("imp.pwFromProfile", "паролей: {0}", "{0} passwords");
            Add("imp.cardsDone", "карт: {0}", "{0} cards");
            Add("imp.locked", "({0} защищены самим браузером — их можно перенести через экспорт в CSV)", "({0} are locked by that browser — move them with a CSV export)");
            Add("imp.noKey", "Ключ паролей этого браузера не найден", "This browser's password key wasn't found");
        }
    }
}
