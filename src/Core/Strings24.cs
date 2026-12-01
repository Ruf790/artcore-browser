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
        }
    }
}
